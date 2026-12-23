using System;
using System.Collections.Generic;
using System.Linq;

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
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !Properties.Contains(name)))
			problems.Add($"it writes '{name}', which EncounterData does not have.");

		string written = resource.Values.GetValueOrDefault("Enemies");
		var group = new List<EnemyValues>();

		if (written == null)
			problems.Add("it has no list of enemies.");

		foreach (string entry in ResourceText.ListEntries(sections, written, "res://Enemy/EnemyData.cs", "its enemies are", problems))
		{
			if (ResourceText.ReferencedFile(sections, entry, enemyFiles, "its enemy", "an enemy file", problems) is not (string file, string enemyText))
				continue;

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
