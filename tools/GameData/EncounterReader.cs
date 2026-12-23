using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads a group's <c>.tres</c> as the <see cref="EncounterValues"/> it stands for, from the
/// enemies' files it names.
/// </summary>
public static class EncounterReader
{
	/// <summary>The folder that holds every group, inside <c>Game/</c>. A group's file is named after its id.</summary>
	public const string Folder = "Enemy/Encounters/";

	/// <summary>What <c>EncounterData</c> exports.</summary>
	public static IReadOnlyList<string> Properties { get; } = new[] { "Id", "Enemies", "CannotFlee" };

	/// <summary>Every group's file of the game, by its path inside <c>Game/</c>.</summary>
	public static Dictionary<string, string> Files() => GameFiles.Resources("EncounterData");

	/// <summary>The group a file stands for, or the reasons it is not one.</summary>
	/// <param name="enemyFiles">The enemy files it may name, by their path inside <c>Game/</c>.</param>
	/// <param name="skillFiles">The skill files those enemies may name, by the same.</param>
	public static (EncounterValues Encounter, List<string> Problems) Read(string text, IReadOnlyDictionary<string, string> enemyFiles, IReadOnlyDictionary<string, string> skillFiles)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections);

		if (resource == null)
			return (null, new List<string> { "no [resource] section." });

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !Properties.Contains(name)))
			problems.Add($"it writes '{name}', which EncounterData does not have.");

		Match list = Regex.Match(resource.Values.GetValueOrDefault("Enemies", ""), @"^Array\[ExtResource\(""[^""]+""\)\]\(\[(.*)\]\)$");
		var group = new List<EnemyValues>();

		if (!list.Success)
			problems.Add("it has no list of enemies.");

		foreach (string entry in ResourceText.SplitEntries(list.Groups[1].Value))
		{
			string file = ResourceText.PathInsideGame(ResourceText.ExtResource(sections, entry));

			if (!enemyFiles.TryGetValue(file, out string enemyText))
			{
				problems.Add($"its entry '{entry}' is not an enemy file of the game.");
				continue;
			}

			(EnemyValues enemy, List<string> found) = EnemyReader.Read(enemyText, skillFiles);

			if (enemy == null)
				problems.Add($"its enemy {file} is not one: {string.Join(" ", found)}");
			else
				group.Add(enemy);
		}

		// Godot writes a bool as true or false, and leaves it out at its default, false.
		bool cannotFlee = false;

		if (resource.Values.TryGetValue("CannotFlee", out string flee))
		{
			if (flee is "true" or "false")
				cannotFlee = flee == "true";
			else
				problems.Add($"it writes CannotFlee as {flee}, which is neither true nor false.");
		}

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new EncounterValues(resource.Text("Id"), group, cannotFlee), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}
}
