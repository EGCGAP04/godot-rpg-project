using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks every encounter's <c>.tres</c> by reading it as text: an id of its own, which
/// names the file, and from one to four enemies that are enemy files of the game. It
/// also checks that every enemy standing on a map carries an encounter.
/// </summary>
/// <remarks>
/// <c>EncounterData</c> is a Godot type and cannot be loaded here, so
/// <see cref="EncounterReader"/> rebuilds each file as the <see cref="EncounterValues"/> it
/// stands for, from the enemies <see cref="EnemyReader"/> reads.
/// </remarks>
public class EncounterDataTests
{
	private const string Folder = EncounterReader.Folder;

	/// <summary>The encounter a file stands for, with the game's skill files, or the reasons it is not one.</summary>
	private static (EncounterValues Encounter, List<string> Problems) Read(string text, IReadOnlyDictionary<string, string> enemies) =>
		EncounterReader.Read(text, enemies, SkillReader.Files());

	/// <summary>
	/// The nodes of a scene that are instances of the enemy scene, each with whether it
	/// sets an encounter that is a file of <paramref name="encounters"/>.
	/// </summary>
	public static List<(string Node, bool HasEncounter)> EnemiesOnAMap(string scene, IReadOnlyCollection<string> encounters)
	{
		List<ResourceSection> sections = ResourceText.Sections(scene);

		Dictionary<string, string> paths = sections
			.Where(section => section.Kind == "ext_resource" && section.Attributes.ContainsKey("id") && section.Attributes.ContainsKey("path"))
			.ToDictionary(section => section.Attributes["id"], section => section.Attributes["path"]);

		var found = new List<(string, bool)>();

		foreach (Match node in Regex.Matches(scene, @"^\[node name=""([^""]+)""[^\]]*instance=ExtResource\(""([^""]+)""\)\]\n((?:(?!\[).*\n?)*)", RegexOptions.Multiline))
		{
			if (paths.GetValueOrDefault(node.Groups[2].Value) != "res://Enemy/enemy.tscn")
				continue;

			Match encounter = Regex.Match(node.Groups[3].Value, @"^Encounter = ExtResource\(""([^""]+)""\)$", RegexOptions.Multiline);
			string path = encounter.Success ? paths.GetValueOrDefault(encounter.Groups[1].Value, "") : "";
			found.Add((node.Groups[1].Value, path.StartsWith("res://", StringComparison.Ordinal) && encounters.Contains(path["res://".Length..])));
		}

		return found;
	}

	/// <summary>
	/// Whether a scene connects a node's <c>CombatTriggered</c> to the scene's root, the
	/// world, which is what turns a touch into a fight. An enemy added in the editor has no
	/// connection until one is made by hand, and without it touching the enemy does nothing.
	/// </summary>
	public static bool StartsAFight(string scene, string node) =>
		Regex.IsMatch(scene, $@"^\[connection signal=""CombatTriggered"" from=""{Regex.Escape(node)}"" to=""\."" method=""OnCombatTriggered""\]$", RegexOptions.Multiline);

	[Fact]
	public void TheResource_ExportsTheValuesThisTestKnows()
	{
		Assert.Equal(EncounterReader.Properties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Enemy", "EncounterData.cs")));
	}

	[Fact]
	public void EveryEncounter_IsOneTheRulesAccept_NamedAfterItsId()
	{
		Dictionary<string, string> files = EncounterReader.Files();
		Dictionary<string, string> enemies = EnemyReader.Files();
		var problems = new List<string>();

		foreach ((string file, string text) in files)
		{
			(EncounterValues encounter, List<string> found) = Read(text, enemies);
			problems.AddRange(found.Select(problem => $"{file}: {problem}"));

			// The folder holds every encounter and a file is named after its id, so no two share one.
			if (encounter != null && file != $"{Folder}{encounter.Id}.tres")
				problems.Add($"{file}: the id is '{encounter.Id}', so the file should be {Folder}{encounter.Id}.tres.");
		}

		// The demo's groups, so a broken search cannot pass as a game with no encounters.
		Assert.Contains(Folder + "demo_patrol.tres", files.Keys);
		Assert.Contains(Folder + "demo_showcase.tres", files.Keys);
		Assert.Contains(Folder + "demo_wall.tres", files.Keys);
		Assert.Empty(problems);
	}

	[Fact]
	public void TheDemosGroups_HoldTheEnemiesTheyAreMeantToShow()
	{
		Dictionary<string, string> files = EncounterReader.Files();
		Dictionary<string, string> enemies = EnemyReader.Files();

		string[] Ids(string id) => Read(files[$"{Folder}{id}.tres"], enemies).Encounter.Enemies.Select(enemy => enemy.Id).ToArray();

		Assert.Equal(new[] { "weak", "demo_clumsy" }, Ids("demo_patrol"));
		Assert.Equal(new[] { "demo_armored", "demo_nimble", "demo_lucky" }, Ids("demo_showcase"));
		Assert.Equal(new[] { "strong", "strong" }, Ids("demo_wall"));
	}

	[Fact]
	public void OnlyTheDemosWall_CannotBeFled()
	{
		Dictionary<string, string> enemies = EnemyReader.Files();

		Dictionary<string, bool> cannotFlee = EncounterReader.Files().ToDictionary(file => file.Key, file => Read(file.Value, enemies).Encounter.CannotFlee);

		Assert.Equal(
			new Dictionary<string, bool>
			{
				[$"{Folder}demo_patrol.tres"] = false,
				[$"{Folder}demo_showcase.tres"] = false,
				[$"{Folder}demo_wall.tres"] = true
			},
			cannotFlee);
	}

	[Fact]
	public void EveryEnemyOnAMap_CarriesAnEncounter_AndStartsAFight()
	{
		Dictionary<string, string> encounters = EncounterReader.Files();
		var onMaps = new List<string>();
		var problems = new List<string>();

		foreach ((string file, string scene) in GameFiles.Find("*.tscn"))
		{
			foreach ((string node, bool hasEncounter) in EnemiesOnAMap(scene, encounters.Keys))
			{
				onMaps.Add($"{file}:{node}");

				if (!hasEncounter)
					problems.Add($"{file}: the enemy '{node}' carries no encounter of the game.");

				if (!StartsAFight(scene, node))
					problems.Add($"{file}: the enemy '{node}' has its CombatTriggered connected to nothing, so touching it starts no fight. Connect it to the world's OnCombatTriggered.");
			}
		}

		// The Fantasy placeholder's three, so a broken search cannot pass as maps with no enemies.
		Assert.Contains("World/fantasy_world.tscn:Enemy", onMaps);
		Assert.Contains("World/fantasy_world.tscn:StrongEnemy", onMaps);
		Assert.Contains("World/fantasy_world.tscn:ShowcaseEnemy", onMaps);
		Assert.Empty(problems);
	}

	private const string Weak = "[gd_resource type=\"Resource\" script_class=\"EnemyData\" format=3]\n\n[resource]\nId = \"weak\"\nNameKey = \"enemy.weak\"\nHealthPoints = 10\nExperience = 5\n";

	private static readonly Dictionary<string, string> OneEnemy = new() { ["Enemy/weak_enemy.tres"] = Weak };

	private static string EncounterFile(string id, string enemies, string extra = "") =>
		"[gd_resource type=\"Resource\" script_class=\"EncounterData\" format=3]\n\n"
		+ "[ext_resource type=\"Script\" path=\"res://Enemy/EncounterData.cs\" id=\"1_e\"]\n"
		+ "[ext_resource type=\"Script\" path=\"res://Enemy/EnemyData.cs\" id=\"2_d\"]\n"
		+ "[ext_resource type=\"Resource\" path=\"res://Enemy/weak_enemy.tres\" id=\"3_weak\"]\n"
		+ "[ext_resource type=\"Resource\" path=\"res://Enemy/missing_enemy.tres\" id=\"4_missing\"]\n\n"
		+ $"[resource]\nscript = ExtResource(\"1_e\")\nId = \"{id}\"\n{enemies}\n{extra}";

	[Fact]
	public void Read_BuildsTheEncounterAFileStandsFor()
	{
		string file = EncounterFile("demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\"), ExtResource(\"3_weak\")])");

		(EncounterValues encounter, List<string> problems) = Read(file, OneEnemy);

		Assert.Empty(problems);
		Assert.Equal("demo_pair", encounter.Id);
		Assert.Equal(new[] { "weak", "weak" }, encounter.Enemies.Select(enemy => enemy.Id));
		Assert.Equal(10, encounter.Experience);
		Assert.False(encounter.CannotFlee);
	}

	[Theory]
	[InlineData("CannotFlee = true\n", true)]
	[InlineData("CannotFlee = false\n", false)]
	public void Read_TakesWhetherTheGroupCanBeFled(string extra, bool cannotFlee)
	{
		string file = EncounterFile("demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\")])", extra);

		(EncounterValues encounter, List<string> problems) = Read(file, OneEnemy);

		Assert.Empty(problems);
		Assert.Equal(cannotFlee, encounter.CannotFlee);
	}

	public static TheoryData<string, string, string, string> FilesThatAreNotAnEncounter() => new()
	{
		{ "no enemies written", "demo_pair", "", "" },
		{ "a list of something else", "demo_pair", "Enemies = Array[ExtResource(\"1_e\")]([ExtResource(\"3_weak\")])", "" },
		{ "an empty list", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([])", "" },
		{ "an enemy that is not a file", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"4_missing\")])", "" },
		{ "an empty entry", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\"), null])", "" },
		{ "five enemies", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\"), ExtResource(\"3_weak\"), ExtResource(\"3_weak\"), ExtResource(\"3_weak\"), ExtResource(\"3_weak\")])", "" },
		{ "an id that is not a word", "Demo Pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\")])", "" },
		{ "a property the resource does not have", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\")])", "CanFlee = true\n" },
		{ "a flight that is not true or false", "demo_pair", "Enemies = Array[ExtResource(\"2_d\")]([ExtResource(\"3_weak\")])", "CannotFlee = 1\n" }
	};

	[Theory]
	[MemberData(nameof(FilesThatAreNotAnEncounter))]
	public void Read_RefusesAFileThatIsNotAnEncounter(string what, string id, string enemies, string extra)
	{
		(EncounterValues encounter, List<string> problems) = Read(EncounterFile(id, enemies, extra), OneEnemy);

		Assert.NotNull(what);
		Assert.Null(encounter);
		Assert.Single(problems);
	}

	[Fact]
	public void Read_AnEnemyNamedByAnotherOnesUid_IsRefused()
	{
		// Godot loads by the uid, so this group would fight the strong enemy.
		Dictionary<string, string> enemies = EnemyReader.Files();
		string weak = ResourceText.OwnUid(enemies["Enemy/weak_enemy.tres"]);
		string strong = ResourceText.OwnUid(enemies["Enemy/strong_enemy.tres"]);

		(EncounterValues encounter, List<string> problems) = Read(EncounterReader.Files()[$"{Folder}demo_patrol.tres"].Replace(weak, strong), enemies);

		Assert.Null(encounter);
		Assert.Equal($"its enemy names Enemy/weak_enemy.tres as {strong}, and that file's uid is {weak}.", Assert.Single(problems));
	}

	[Fact]
	public void EnemiesOnAMap_FindsEachEnemyNode_AndWhetherItCarriesAnEncounter()
	{
		// The search is by pattern, and a pattern that matches nothing passes for a map
		// with nothing wrong. This sample pins what it finds.
		string scene = "[gd_scene format=3]\n\n"
			+ "[ext_resource type=\"PackedScene\" path=\"res://Enemy/enemy.tscn\" id=\"1_enemy\"]\n"
			+ "[ext_resource type=\"PackedScene\" path=\"res://World/world_exit.tscn\" id=\"2_exit\"]\n"
			+ "[ext_resource type=\"Resource\" path=\"res://Enemy/Encounters/demo_pair.tres\" id=\"3_pair\"]\n"
			+ "[ext_resource type=\"Resource\" path=\"res://Enemy/weak_enemy.tres\" id=\"4_weak\"]\n\n"
			+ "[node name=\"World\" type=\"Node2D\"]\n\n"
			+ "[node name=\"With\" parent=\".\" instance=ExtResource(\"1_enemy\")]\nposition = Vector2(1, 2)\nEncounter = ExtResource(\"3_pair\")\n\n"
			+ "[node name=\"Without\" parent=\".\" instance=ExtResource(\"1_enemy\")]\nposition = Vector2(3, 4)\n\n"
			+ "[node name=\"WithAnEnemy\" parent=\".\" instance=ExtResource(\"1_enemy\")]\nEncounter = ExtResource(\"4_weak\")\n\n"
			+ "[node name=\"Exit\" parent=\".\" instance=ExtResource(\"2_exit\")]\nEncounter = ExtResource(\"3_pair\")\n";

		List<(string Node, bool HasEncounter)> found = EnemiesOnAMap(scene, new[] { "Enemy/Encounters/demo_pair.tres" });

		Assert.Equal(new[] { ("With", true), ("Without", false), ("WithAnEnemy", false) }, found);
	}

	[Fact]
	public void StartsAFight_FindsTheConnectionOfThatNodeOnly()
	{
		string scene = "[node name=\"World\" type=\"Node2D\"]\n\n"
			+ "[connection signal=\"CombatTriggered\" from=\"Enemy\" to=\".\" method=\"OnCombatTriggered\"]\n"
			+ "[connection signal=\"ExitTriggered\" from=\"Exit\" to=\".\" method=\"OnExitTriggered\"]\n"
			+ "[connection signal=\"CombatTriggered\" from=\"Elsewhere\" to=\"Other\" method=\"OnCombatTriggered\"]\n";

		Assert.True(StartsAFight(scene, "Enemy"));
		Assert.False(StartsAFight(scene, "Exit"));
		Assert.False(StartsAFight(scene, "Elsewhere"));
		Assert.False(StartsAFight(scene, "Enem"));
		Assert.False(StartsAFight(scene, "Missing"));
	}
}
