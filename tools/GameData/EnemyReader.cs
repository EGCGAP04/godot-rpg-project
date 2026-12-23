using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads an enemy's <c>.tres</c> as the <see cref="EnemyValues"/> it stands for, with its
/// skills and how often it chooses each.
/// </summary>
public static class EnemyReader
{
	/// <summary>What <c>EnemyData</c> exports.</summary>
	public static IReadOnlyList<string> Properties { get; } = new[]
	{
		"Id", "NameKey", "HealthPoints", "AttackDamage", "Armor", "ManaPoints", "Agility", "Luck", "HitRate", "Experience", "AttackWeight", "Skills"
	};

	/// <summary>What <c>EnemySkill</c>, an entry of its list of skills, exports.</summary>
	public static IReadOnlyList<string> EntryProperties { get; } = new[] { "Skill", "Weight" };

	/// <summary>Every enemy file of the game, by its path inside <c>Game/</c>.</summary>
	public static Dictionary<string, string> Files() => GameFiles.Resources("EnemyData");

	/// <summary>The enemy a file stands for, or the reasons it is not one.</summary>
	/// <param name="skillFiles">The skill files its entries may name, by their path inside <c>Game/</c>.</param>
	public static (EnemyValues Enemy, List<string> Problems) Read(string text, IReadOnlyDictionary<string, string> skillFiles)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		var numbers = new Dictionary<string, long>();

		foreach ((string name, string written) in resource.Properties)
		{
			if (!Properties.Contains(name))
				problems.Add($"it writes '{name}', which EnemyData does not have.");
			else if (name is "Id" or "NameKey" or "Skills")
				continue;
			else if (!long.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
				problems.Add($"{name} is '{written}', not a whole number.");
			else if (name != "Experience" && (number < int.MinValue || number > int.MaxValue))
				problems.Add($"{name} is {written}, which does not fit a stat.");
			else
				numbers.Add(name, number);
		}

		List<EnemySkillValues> skills = ReadSkills(sections, resource.Values.GetValueOrDefault("Skills"), skillFiles, problems);

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			int Stat(string name) => (int)numbers.GetValueOrDefault(name);

			var stats = new BaseStats(Stat("HealthPoints"), Stat("AttackDamage"), Stat("Armor"), Stat("ManaPoints"), Stat("Agility"), Stat("Luck"), Stat("HitRate"));
			return (new EnemyValues(resource.Text("Id"), resource.Text("NameKey"), stats, numbers.GetValueOrDefault("Experience"), Stat("AttackWeight"), skills), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>
	/// The skills an enemy's file lists, as <paramref name="written"/> (a <c>Skills = …</c>
	/// value, or null when the file leaves the list out) names them among its sub-resources,
	/// each an <c>EnemySkill</c> pointing at a skill file with its weight.
	/// </summary>
	private static List<EnemySkillValues> ReadSkills(List<ResourceSection> sections, string written, IReadOnlyDictionary<string, string> skillFiles, List<string> problems)
	{
		const string Script = "res://Enemy/EnemySkill.cs";

		var skills = new List<EnemySkillValues>();
		string[] entries = ResourceText.ListEntries(sections, written, Script, "its skills are", problems);

		for (int i = 0; i < entries.Length; i++)
		{
			string name = $"its skill entry {i + 1}";
			ResourceSection entry = ResourceText.SubResource(sections, entries[i]);

			if (entry == null || entry.Values.GetValueOrDefault("script") != $"ExtResource(\"{ResourceText.ScriptId(sections, Script)}\")")
			{
				problems.Add($"{name}, '{entries[i]}', is not an EnemySkill of the file.");
				continue;
			}

			int before = problems.Count;
			int weight = 0;

			foreach ((string property, string value) in entry.Properties)
			{
				if (!EntryProperties.Contains(property))
					problems.Add($"{name} writes '{property}', which EnemySkill does not have.");
				else if (property == "Weight" && !int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out weight))
					problems.Add($"{name}'s Weight is '{value}', not a whole number.");
			}

			SkillValues skill = null;

			if (entry.Values.TryGetValue("Skill", out string named))
				skill = SkillReader.ReadReference(sections, named, skillFiles, name, problems);
			else
				problems.Add($"{name} names no skill.");

			if (problems.Count > before)
				continue;

			try
			{
				skills.Add(new EnemySkillValues(skill, weight));
			}
			catch (ArgumentException exception)
			{
				problems.Add($"{name}: {exception.Message}");
			}
		}

		return skills;
	}
}
