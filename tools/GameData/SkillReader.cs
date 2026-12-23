using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads a skill's <c>.tres</c> as the <see cref="SkillValues"/> it stands for, and the
/// references other files make to one. The effects are read here too, for skills and items
/// alike, because both hold the same sub-resource.
/// </summary>
public static class SkillReader
{
	/// <summary>What <c>SkillData</c> exports.</summary>
	public static IReadOnlyList<string> Properties { get; } = new[] { "Id", "NameKey", "ManaCost", "Target", "Effects" };

	/// <summary>What <c>EffectData</c> exports.</summary>
	public static IReadOnlyList<string> EffectProperties { get; } = new[] { "Kind", "Amount", "PerLevelPercent", "DrainPercent" };

	/// <summary>Every skill file of the game, by its path inside <c>Game/</c>.</summary>
	public static Dictionary<string, string> Files() => GameFiles.Resources("SkillData");

	/// <summary>The skill a file stands for, or the reasons it is not one.</summary>
	public static (SkillValues Skill, List<string> Problems) Read(string text)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		var numbers = new Dictionary<string, int>();

		foreach ((string name, string written) in resource.Properties)
		{
			if (!Properties.Contains(name))
				problems.Add($"it writes '{name}', which SkillData does not have.");
			else if (name is "Id" or "NameKey" or "Effects")
				continue;
			else if (!int.TryParse(written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
				problems.Add($"{name} is '{written}', not a whole number.");
			else
				numbers.Add(name, number);
		}

		List<EffectValues> effects = ReadEffects(sections, resource.Values.GetValueOrDefault("Effects"), problems);

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			// Godot writes an enum as its number.
			var skill = new SkillValues(resource.Text("Id"), resource.Text("NameKey"), numbers.GetValueOrDefault("ManaCost"), (SkillTarget)numbers.GetValueOrDefault("Target"), effects);
			return (skill, problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>
	/// The effects a file lists, as <paramref name="written"/> (an <c>Effects = …</c> value,
	/// or null when the file leaves the list out) names them among its sub-resources. Each
	/// reason one is not an effect goes into <paramref name="problems"/>.
	/// </summary>
	internal static List<EffectValues> ReadEffects(List<ResourceSection> sections, string written, List<string> problems)
	{
		const string Script = "res://Skills/EffectData.cs";

		var effects = new List<EffectValues>();
		string[] entries = ResourceText.ListEntries(sections, written, Script, "its effects are", problems);

		for (int i = 0; i < entries.Length; i++)
		{
			string name = $"its effect {i + 1}";
			ResourceSection effect = ResourceText.SubResource(sections, entries[i]);

			if (effect == null)
			{
				problems.Add($"{name}, '{entries[i]}', is not one of the file's sub-resources.");
				continue;
			}

			if (effect.Values.GetValueOrDefault("script") != $"ExtResource(\"{ResourceText.ScriptId(sections, Script)}\")")
			{
				problems.Add($"{name} is not an EffectData.");
				continue;
			}

			int before = problems.Count;
			var numbers = new Dictionary<string, int>();

			foreach ((string property, string value) in effect.Properties)
			{
				if (!EffectProperties.Contains(property))
					problems.Add($"{name} writes '{property}', which EffectData does not have.");
				else if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
					problems.Add($"{name}'s {property} is '{value}', not a whole number.");
				else
					numbers.Add(property, number);
			}

			if (problems.Count > before)
				continue;

			try
			{
				effects.Add(new EffectValues(
					(EffectKind)numbers.GetValueOrDefault("Kind"),
					numbers.GetValueOrDefault("Amount"),
					numbers.GetValueOrDefault("PerLevelPercent"),
					numbers.GetValueOrDefault("DrainPercent")));
			}
			catch (ArgumentException exception)
			{
				problems.Add($"{name}: {exception.Message}");
			}
		}

		return effects;
	}

	/// <summary>
	/// The skill a reference such as <c>ExtResource("4_spark")</c> names, read from its file
	/// among <paramref name="skillFiles"/>. Each reason it is not one goes into
	/// <paramref name="problems"/>, starting with <paramref name="what"/>.
	/// </summary>
	internal static SkillValues ReadReference(List<ResourceSection> sections, string reference, IReadOnlyDictionary<string, string> skillFiles, string what, List<string> problems)
	{
		if (ResourceText.ReferencedFile(sections, reference, skillFiles, what, "a skill file", problems) is not (string file, string text))
			return null;

		(SkillValues skill, List<string> found) = Read(text);

		if (skill == null)
			problems.Add($"{what}, {file}, is not a skill: {string.Join(" ", found)}");

		return skill;
	}

	/// <summary>
	/// The skills a list such as <c>Array[ExtResource("3_skill")]([ExtResource("4_spark")])</c>
	/// names, each through <see cref="ReadReference"/>. A list the file leaves out
	/// (<paramref name="written"/> is null) is empty.
	/// </summary>
	internal static List<SkillValues> ReadList(List<ResourceSection> sections, string written, IReadOnlyDictionary<string, string> skillFiles, string what, List<string> problems)
	{
		var skills = new List<SkillValues>();
		string[] entries = ResourceText.ListEntries(sections, written, "res://Skills/SkillData.cs", $"{what} is", problems);

		for (int i = 0; i < entries.Length; i++)
		{
			SkillValues skill = ReadReference(sections, entries[i], skillFiles, $"{what}' entry {i + 1}", problems);

			if (skill != null)
				skills.Add(skill);
		}

		return skills;
	}
}
