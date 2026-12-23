using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads a character's <c>.tres</c> as the <see cref="CharacterValues"/> it stands for: its
/// id, the key of its name, its age, and its stats and skills in each world.
/// </summary>
public static class CharacterReader
{
	/// <summary>What <c>CharacterData</c> exports.</summary>
	public static IReadOnlyList<string> Properties { get; } = new[]
	{
		"Id", "NameKey", "RealAge", "Real", "Fantasy", "Nightmare", "RealSkills", "FantasySkills", "NightmareSkills"
	};

	/// <summary>What <c>StatGrowth</c>, its stats in one world, exports.</summary>
	public static IReadOnlyList<string> GrowthProperties { get; } = new[]
	{
		"HealthPointsBase", "HealthPointsGrowth",
		"AttackDamageBase", "AttackDamageGrowth",
		"ArmorBase", "ArmorGrowth",
		"ManaPointsBase", "ManaPointsGrowth",
		"AgilityBase", "AgilityGrowth",
		"LuckBase", "LuckGrowth",
		"HitRateBase", "HitRateGrowth"
	};

	private static readonly string[] Worlds = { "Real", "Fantasy", "Nightmare" };

	/// <summary>Every character's file of the game, by its path inside <c>Game/</c>.</summary>
	public static Dictionary<string, string> Files() => GameFiles.Resources("CharacterData");

	/// <summary>The character a file stands for, or the reasons it is not one.</summary>
	/// <param name="skillFiles">The skill files its lists may name, by their path inside <c>Game/</c>.</param>
	public static (CharacterValues Character, List<string> Problems) Read(string text, IReadOnlyDictionary<string, string> skillFiles)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !Properties.Contains(name)))
			problems.Add($"it writes '{name}', which CharacterData does not have.");

		var skills = Worlds.ToDictionary(
			world => world,
			world => SkillReader.ReadList(sections, resource.Values.GetValueOrDefault($"{world}Skills"), skillFiles, $"the {world} world's skills", problems));

		Dictionary<string, StatGrowthValues> growths = ReadGrowths(sections, resource, problems);
		string id = resource.Text("Id");
		string nameKey = resource.Text("NameKey");

		if (!int.TryParse(resource.Values.GetValueOrDefault("RealAge", "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int realAge))
			problems.Add($"RealAge is '{resource.Values["RealAge"]}', not a whole number.");

		if (nameKey != $"speaker.{id}")
			problems.Add($"the NameKey is '{nameKey}', not 'speaker.{id}'.");

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new CharacterValues(id, nameKey, realAge, growths["Real"], growths["Fantasy"], growths["Nightmare"], skills["Real"], skills["Fantasy"], skills["Nightmare"]), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>The stats the file gives in each world, each a sub-resource of its own.</summary>
	private static Dictionary<string, StatGrowthValues> ReadGrowths(List<ResourceSection> sections, ResourceSection resource, List<string> problems)
	{
		string script = ResourceText.ScriptId(sections, "res://Stats/StatGrowth.cs");
		var growths = new Dictionary<string, StatGrowthValues>();
		var used = new HashSet<ResourceSection>(ReferenceEqualityComparer.Instance);

		foreach (string world in Worlds)
		{
			ResourceSection growth = ResourceText.SubResource(sections, resource.Values.GetValueOrDefault(world));

			if (growth == null)
			{
				problems.Add($"no stats for the {world} world.");
				continue;
			}

			if (!used.Add(growth))
				problems.Add($"the {world} world shares its stats with another world.");

			if (script == null || growth.Values.GetValueOrDefault("script") != $"ExtResource(\"{script}\")")
				problems.Add($"the {world} world's stats are not a StatGrowth.");

			var numbers = new Dictionary<string, double>();

			foreach ((string name, string written) in growth.Properties)
			{
				if (!GrowthProperties.Contains(name))
					problems.Add($"the {world} world writes '{name}', which StatGrowth does not have.");
				else if (!double.TryParse(written, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
					problems.Add($"the {world} world's {name} is '{written}', not a number.");
				else
					numbers.Add(name, number);
			}

			try
			{
				StatLine Line(string stat) => StatLine.From(numbers.GetValueOrDefault(stat + "Base"), numbers.GetValueOrDefault(stat + "Growth"));

				growths.Add(world, new StatGrowthValues(Line("HealthPoints"), Line("AttackDamage"), Line("Armor"), Line("ManaPoints"), Line("Agility"), Line("Luck"), Line("HitRate")));
			}
			catch (ArgumentException exception)
			{
				problems.Add($"the {world} world: {exception.Message}");
			}
		}

		return growths;
	}
}
