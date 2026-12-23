using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks every enemy's <c>.tres</c> by reading it as text: an id of its own, the key of
/// its name, and stats and experience that make an enemy the rules accept.
/// </summary>
/// <remarks>
/// <para>
/// <c>EnemyData</c> is a Godot type and cannot be loaded here, so <see cref="EnemyReader"/>
/// rebuilds each file as the <see cref="EnemyValues"/> it stands for, through the same checks
/// the game applies. A stat missing from a file is 0, as in the game: the editor leaves out
/// every value equal to its default. Health and experience cannot be 0, so those two a file
/// must write.
/// </para>
/// <para>
/// A name Godot does not know is the mistake a file can hide: it ignores the line, and
/// the stat is 0. So every name a file writes must be one <c>EnemyData</c> exports. That
/// <c>ToValues</c> hands each number to the right stat is not covered here and was
/// checked with a headless run.
/// </para>
/// </remarks>
public class EnemyDataTests
{
	/// <summary>The exported properties of a resource, of any type, read from its source.</summary>
	public static string[] ExportedProperties(string source) =>
		Regex.Matches(source, @"\[Export\]\s+public\s+[\w.<>]+\s+(\w+)\s*\{")
			.Select(match => match.Groups[1].Value)
			.ToArray();

	/// <summary>The enemy a file stands for, with the game's skill files, or the reasons it is not one.</summary>
	private static (EnemyValues Enemy, List<string> Problems) Read(string text) => EnemyReader.Read(text, SkillReader.Files());

	private static string EnemyFile(params string[] lines) =>
		"[gd_resource type=\"Resource\" script_class=\"EnemyData\" format=3 uid=\"uid://abc\"]\n\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Enemy/EnemyData.cs\" id=\"1_x\"]\n\n"
		+ "[resource]\nscript = ExtResource(\"1_x\")\n"
		+ string.Join("\n", lines)
		+ "\nmetadata/_custom_type_script = \"uid://def\"\n";

	[Fact]
	public void TheResource_ExportsTheValuesThisTestKnows()
	{
		// When this fails, a property was added to or removed from EnemyData or EnemySkill:
		// update the reader's lists and the resource's ToValues together.
		Assert.Equal(EnemyReader.Properties, ExportedProperties(ProjectFiles.ReadText("Enemy", "EnemyData.cs")));
		Assert.Equal(EnemyReader.EntryProperties, ExportedProperties(ProjectFiles.ReadText("Enemy", "EnemySkill.cs")));
	}

	[Fact]
	public void EveryEnemy_IsOneTheRulesAccept_WithAnIdOfItsOwn()
	{
		Dictionary<string, string> files = EnemyReader.Files();
		var problems = new List<string>();
		var ids = new Dictionary<string, string>();

		foreach ((string file, string text) in files)
		{
			(EnemyValues enemy, List<string> found) = Read(text);
			problems.AddRange(found.Select(problem => $"{file}: {problem}"));

			if (enemy != null && !ids.TryAdd(enemy.Id, file))
				problems.Add($"{file}: the id '{enemy.Id}' is already {ids[enemy.Id]}'s.");
		}

		// The two first placeholders, so a broken search cannot pass as a game with no enemies.
		Assert.Contains("Enemy/weak_enemy.tres", files.Keys);
		Assert.Contains("Enemy/strong_enemy.tres", files.Keys);
		Assert.Empty(problems);
	}

	[Fact]
	public void Read_BuildsTheEnemyAFileStandsFor()
	{
		(EnemyValues enemy, List<string> problems) = Read(EnemyFile(
			"Id = \"demo_slime\"",
			"NameKey = \"enemy.demo_slime\"",
			"HealthPoints = 12",
			"AttackDamage = 3",
			"Armor = 4",
			"ManaPoints = 5",
			"Agility = 6",
			"Luck = 7",
			"HitRate = 80",
			"Experience = 9"));

		Assert.Empty(problems);
		Assert.Equal(new EnemyValues("demo_slime", "enemy.demo_slime", new BaseStats(12, 3, 4, 5, 6, 7, 80), 9, attackWeight: 0, skills: TestFights.NoSkills), enemy);
	}

	[Fact]
	public void Read_TakesAStatTheFileLeavesOut_AsZero()
	{
		(EnemyValues enemy, List<string> problems) = Read(EnemyFile("Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10", "Experience = 5"));

		Assert.Empty(problems);
		Assert.Equal(new BaseStats(10, 0, 0, 0, 0, 0, 0), enemy.Stats);
	}

	public static TheoryData<string, string[]> FilesThatAreNotAnEnemy() => new()
	{
		{ "a misspelt stat", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10", "Agilty = 5", "Experience = 5" } },
		{ "a stat of the old enemy", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "MaxHp = 10", "Experience = 5" } },
		{ "no health", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "AttackDamage = 3", "Experience = 5" } },
		{ "no experience", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10" } },
		{ "no id", new[] { "NameKey = \"enemy.weak\"", "HealthPoints = 10", "Experience = 5" } },
		{ "no name key", new[] { "Id = \"weak\"", "HealthPoints = 10", "Experience = 5" } },
		{ "another enemy's name key", new[] { "Id = \"weak\"", "NameKey = \"enemy.strong\"", "HealthPoints = 10", "Experience = 5" } },
		{ "a negative stat", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10", "Armor = -1", "Experience = 5" } },
		{ "a stat with a fraction", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10.5", "Experience = 5" } },
		{ "a stat too large", new[] { "Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 4294967306", "Experience = 5" } }
	};

	[Theory]
	[MemberData(nameof(FilesThatAreNotAnEnemy))]
	public void Read_RefusesAFileThatIsNotAnEnemy(string what, string[] lines)
	{
		(EnemyValues enemy, List<string> problems) = Read(EnemyFile(lines));

		Assert.NotNull(what);
		Assert.Null(enemy);
		Assert.Single(problems);
	}

	[Fact]
	public void Read_RefusesAFileWithNoResource()
	{
		(EnemyValues enemy, List<string> problems) = Read("[gd_resource type=\"Resource\"]\n");

		Assert.Null(enemy);
		Assert.Single(problems);
	}

	[Fact]
	public void ExportedProperties_FindsEveryType()
	{
		// The search is by pattern, and a pattern that matches nothing passes for a
		// resource with nothing exported. This sample pins what it finds.
		string source = "\t[Export]\n\tpublic string First { get; set; } = \"\";\n\n\t/// <summary>x</summary>\n\t[Export]\n\tpublic long Second { get; set; }\n\tpublic int NotExported { get; set; }\n";

		Assert.Equal(new[] { "First", "Second" }, ExportedProperties(source));
	}

	// --- Skills and weights (#106) ---

	[Fact]
	public void ThePlaceholders_HaveTheSkillsTheDraftSays()
	{
		// demo_showcase's nimble enemy casts sparks and its armored one heals its group;
		// every other enemy only attacks, so its fights roll what they rolled before #106.
		Dictionary<string, EnemyValues> enemies = EnemyReader.Files().Values.Select(text => Read(text).Enemy).ToDictionary(enemy => enemy.Id);

		Assert.Equal((2, "demo_spark", 1), (enemies["demo_nimble"].AttackWeight, enemies["demo_nimble"].Skills.Single().Skill.Id, enemies["demo_nimble"].Skills.Single().Weight));
		Assert.Equal((2, "demo_mend", 1), (enemies["demo_armored"].AttackWeight, enemies["demo_armored"].Skills.Single().Skill.Id, enemies["demo_armored"].Skills.Single().Weight));
		Assert.All(enemies.Values.Where(enemy => enemy.Id is not ("demo_nimble" or "demo_armored")), enemy => Assert.Empty(enemy.Skills));
	}

	private static readonly Dictionary<string, string> SampleSkills = new()
	{
		["Skills/sample_hit.tres"] = SkillFile("sample_hit", manaCost: 3),
		["Skills/sample_big.tres"] = SkillFile("sample_big", manaCost: 9)
	};

	private static string SkillFile(string id, int manaCost) =>
		"[gd_resource type=\"Resource\" script_class=\"SkillData\" format=3]\n\n"
		+ "[ext_resource type=\"Script\" path=\"res://Skills/SkillData.cs\" id=\"1_s\"]\n"
		+ "[ext_resource type=\"Script\" path=\"res://Skills/EffectData.cs\" id=\"2_e\"]\n\n"
		+ "[sub_resource type=\"Resource\" id=\"Resource_e\"]\nscript = ExtResource(\"2_e\")\nKind = 1\nAmount = 100\n\n"
		+ $"[resource]\nscript = ExtResource(\"1_s\")\nId = \"{id}\"\nNameKey = \"skill.{id}\"\nManaCost = {manaCost}\nTarget = 1\n"
		+ "Effects = Array[ExtResource(\"2_e\")]([SubResource(\"Resource_e\")])\n";

	private const string Caster =
		"[gd_resource type=\"Resource\" script_class=\"EnemyData\" format=3 uid=\"uid://abc\"]\n\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Enemy/EnemyData.cs\" id=\"1_x\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://ghi\" path=\"res://Enemy/EnemySkill.cs\" id=\"2_entry\"]\n"
		+ "[ext_resource type=\"Resource\" path=\"res://Skills/sample_hit.tres\" id=\"3_hit\"]\n\n"
		+ "[sub_resource type=\"Resource\" id=\"Resource_a\"]\nscript = ExtResource(\"2_entry\")\nSkill = ExtResource(\"3_hit\")\nWeight = 3\n\n"
		+ "[resource]\nscript = ExtResource(\"1_x\")\nId = \"caster\"\nNameKey = \"enemy.caster\"\nHealthPoints = 10\nManaPoints = 6\nExperience = 5\nAttackWeight = 2\n"
		+ "Skills = Array[ExtResource(\"2_entry\")]([SubResource(\"Resource_a\")])\n"
		+ "metadata/_custom_type_script = \"uid://def\"\n";

	[Fact]
	public void Read_FindsTheSkillsOfASample_WithTheirWeights()
	{
		(EnemyValues enemy, List<string> problems) = EnemyReader.Read(Caster, SampleSkills);

		Assert.Empty(problems);
		Assert.Equal(2, enemy.AttackWeight);
		Assert.Equal(("sample_hit", 3), (enemy.Skills.Single().Skill.Id, enemy.Skills.Single().Weight));
	}

	[Theory]
	[InlineData("Weight = 3", "Wieght = 3", "'Wieght'")]
	[InlineData("Weight = 3", "Weight = 0", "weighs 1 or more")]
	[InlineData("Weight = 3", "Weight = 1.5", "not a whole number")]
	[InlineData("Skill = ExtResource(\"3_hit\")\n", "", "names no skill")]
	[InlineData("Skill = ExtResource(\"3_hit\")", "Skill = ExtResource(\"9_none\")", "not a skill file")]
	[InlineData("path=\"res://Skills/sample_hit.tres\"", "path=\"res://Skills/sample_big.tres\"", "could never use it")]
	[InlineData("script = ExtResource(\"2_entry\")\nSkill", "script = ExtResource(\"1_x\")\nSkill", "not an EnemySkill")]
	[InlineData("[SubResource(\"Resource_a\")]", "[SubResource(\"Resource_b\")]", "not an EnemySkill")]
	[InlineData("Skills = Array[ExtResource(\"2_entry\")]", "Skills = Array[ExtResource(\"1_x\")]", "not a list of EnemySkill")]
	[InlineData("AttackWeight = 2\n", "", "attack weighs 1 or more")]
	[InlineData("ManaPoints = 6\n", "", "could never use it")]
	public void Read_ReportsABrokenSampleOfSkills(string from, string to, string expectedProblem)
	{
		Assert.Contains(from, Caster);

		(EnemyValues enemy, List<string> problems) = EnemyReader.Read(Caster.Replace(from, to), SampleSkills);

		Assert.Null(enemy);
		Assert.Contains(problems, problem => problem.Contains(expectedProblem, StringComparison.Ordinal));
	}

	[Fact]
	public void Read_RefusesAnAttackWeight_OnAnEnemyWithNoSkills()
	{
		(EnemyValues enemy, List<string> problems) = Read(EnemyFile("Id = \"weak\"", "NameKey = \"enemy.weak\"", "HealthPoints = 10", "Experience = 5", "AttackWeight = 2"));

		Assert.Null(enemy);
		Assert.Single(problems);
	}
}
