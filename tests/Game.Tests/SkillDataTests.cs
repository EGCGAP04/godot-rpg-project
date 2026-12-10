using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks every skill's <c>.tres</c> by reading it as text: an id of its own, which names
/// the file, the key of its name in both languages, and a cost, a target and effects that
/// make a skill the rules accept.
/// </summary>
/// <remarks>
/// <para>
/// <c>SkillData</c> and <c>EffectData</c> are Godot types and cannot be loaded here, so
/// <see cref="SkillReader"/> rebuilds each file as the <see cref="SkillValues"/> it stands
/// for, through the same checks the game applies.
/// </para>
/// <para>
/// A name Godot does not know is the mistake a file can hide: it ignores the line, and the
/// value is 0. So every name a file writes, in the skill or in an effect, must be one the
/// resource exports.
/// </para>
/// </remarks>
public class SkillDataTests
{
	private const string Folder = "Skills/";

	/// <summary>The placeholders there are today, which the search has to find, or it is broken.</summary>
	private static readonly string[] KnownSkills = { "demo_spark", "demo_flurry", "demo_wave", "demo_mend", "demo_leech" };

	/// <summary>Every skill of the game, by its path under <c>Game/</c>. Fails on a file that is not one.</summary>
	public static Dictionary<string, SkillValues> GameSkills() =>
		SkillReader.Files().ToDictionary(file => file.Key, file =>
		{
			(SkillValues skill, List<string> problems) = SkillReader.Read(file.Value);
			Assert.True(skill != null, $"{file.Key}: {string.Join(" ", problems)}");
			return skill;
		});

	private static string SkillFile(string resource, params string[] subResources) =>
		"[gd_resource type=\"Resource\" script_class=\"SkillData\" format=3]\n\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://abc\" path=\"res://Skills/SkillData.cs\" id=\"1_skill\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Skills/EffectData.cs\" id=\"2_effect\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://ghi\" path=\"res://Stats/StatGrowth.cs\" id=\"3_other\"]\n\n"
		+ string.Concat(subResources.Select((lines, i) => $"[sub_resource type=\"Resource\" id=\"Resource_e{i + 1}\"]\n{lines}\n\n"))
		+ "[resource]\nscript = ExtResource(\"1_skill\")\n"
		+ resource + "\n";

	private const string Spark = "Id = \"demo_spark\"\nNameKey = \"skill.demo_spark\"\nManaCost = 3\nTarget = 1\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e1\")])";

	private const string Damage = "script = ExtResource(\"2_effect\")\nKind = 1\nAmount = 150";

	[Fact]
	public void TheResources_ExportTheValuesThisTestKnows()
	{
		// When this fails, a property was added to or removed from SkillData or EffectData:
		// update the reader's lists and the resource's ToValues together.
		Assert.Equal(SkillReader.Properties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Skills", "SkillData.cs")));
		Assert.Equal(SkillReader.EffectProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Skills", "EffectData.cs")));
	}

	[Fact]
	public void EverySkill_IsOneTheRulesAccept_WithAnIdOfItsOwn_ThatNamesItsFile()
	{
		Dictionary<string, string> files = SkillReader.Files();
		var problems = new List<string>();
		var ids = new Dictionary<string, string>();

		foreach ((string file, string text) in files)
		{
			(SkillValues skill, List<string> found) = SkillReader.Read(text);
			problems.AddRange(found.Select(problem => $"{file}: {problem}"));

			if (skill == null)
				continue;

			if (!ids.TryAdd(skill.Id, file))
				problems.Add($"{file}: the id '{skill.Id}' is already {ids[skill.Id]}'s.");

			if (file != $"{Folder}{skill.Id}.tres")
				problems.Add($"{file}: a skill's file is named after its id, so this one is {Folder}{skill.Id}.tres.");
		}

		Assert.Subset(ids.Keys.ToHashSet(), KnownSkills.ToHashSet());
		Assert.Empty(problems);
	}

	[Fact]
	public void EverySkill_HasANameInBothLanguages()
	{
		// The combat screen asks for a skill's NameKey at run time. GameKeysTests sees the
		// key in the file, but only against the fallback language.
		var missing = new List<string>();
		Dictionary<string, SkillValues> skills = GameSkills();

		Assert.NotEmpty(skills);

		foreach (string locale in LocalizationNames.Locales)
		{
			HashSet<string> keys = ProjectFiles.TranslationFiles()
				.Where(file => file.Folder == LocalizationNames.SharedFolder && file.Locale == locale)
				.SelectMany(file => TranslationTableReader.Read(file).Entries)
				.Select(entry => entry.Key)
				.ToHashSet();

			missing.AddRange(skills.Where(skill => !keys.Contains(skill.Value.NameKey)).Select(skill => $"{skill.Key}: '{skill.Value.NameKey}' has no text in '{locale}'."));
		}

		Assert.Empty(missing);
	}

	[Fact]
	public void ThePlaceholders_AreWhatTheDraftSays()
	{
		// The numbers are provisional, but the combat tests and #108 lean on their shape:
		// one of each target, a skill with two effects, one that grows and one that drains.
		Dictionary<string, SkillValues> skills = GameSkills().Values.ToDictionary(skill => skill.Id);

		Assert.Equal((3, SkillTarget.OneFoe), (skills["demo_spark"].ManaCost, skills["demo_spark"].Target));
		Assert.Equal(new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) }, skills["demo_spark"].Effects);
		Assert.Equal(new[] { new EffectValues(EffectKind.AttackDamage, 70, 0, 0), new EffectValues(EffectKind.AttackDamage, 70, 0, 0) }, skills["demo_flurry"].Effects);
		Assert.Equal((5, SkillTarget.AllFoes), (skills["demo_wave"].ManaCost, skills["demo_wave"].Target));
		Assert.Equal(new[] { new EffectValues(EffectKind.FixedDamage, 4, 10, 0) }, skills["demo_wave"].Effects);
		Assert.Equal((4, SkillTarget.OneAlly), (skills["demo_mend"].ManaCost, skills["demo_mend"].Target));
		Assert.Equal(new[] { new EffectValues(EffectKind.HealthShare, 30, 0, 0) }, skills["demo_mend"].Effects);
		Assert.Equal(new[] { new EffectValues(EffectKind.AttackDamage, 100, 0, 50) }, skills["demo_leech"].Effects);
	}

	[Fact]
	public void Read_BuildsTheSkillAFileStandsFor()
	{
		(SkillValues skill, List<string> problems) = SkillReader.Read(SkillFile(
			"Id = \"demo_wave\"\nNameKey = \"skill.demo_wave\"\nManaCost = 5\nTarget = 3\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e2\"), SubResource(\"Resource_e1\")])",
			"script = ExtResource(\"2_effect\")\nKind = 1\nAmount = 70\nDrainPercent = 20",
			"script = ExtResource(\"2_effect\")\nKind = 2\nAmount = 4\nPerLevelPercent = 10\nmetadata/_custom_type_script = \"uid://def\""));

		Assert.Empty(problems);
		Assert.Equal(("demo_wave", "skill.demo_wave", 5, SkillTarget.AllFoes), (skill.Id, skill.NameKey, skill.ManaCost, skill.Target));
		Assert.Equal(new[] { new EffectValues(EffectKind.FixedDamage, 4, 10, 0), new EffectValues(EffectKind.AttackDamage, 70, 0, 20) }, skill.Effects);
	}

	[Fact]
	public void Read_TakesANumberTheFileLeavesOut_AsZero()
	{
		(SkillValues skill, List<string> problems) = SkillReader.Read(SkillFile(
			"Id = \"demo_spark\"\nNameKey = \"skill.demo_spark\"\nTarget = 1\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e1\")])",
			Damage));

		Assert.Empty(problems);
		Assert.Equal(0, skill.ManaCost);
		Assert.Equal(new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) }, skill.Effects);
	}

	public static TheoryData<string, string, string[]> FilesThatAreNotASkill() => new()
	{
		{ "a misspelt property", Spark + "\nManaCots = 3", new[] { Damage } },
		{ "a cost with a fraction", Spark.Replace("ManaCost = 3", "ManaCost = 3.5"), new[] { Damage } },
		{ "a negative cost", Spark.Replace("ManaCost = 3", "ManaCost = -1"), new[] { Damage } },
		{ "no target", Spark.Replace("Target = 1\n", ""), new[] { Damage } },
		{ "a target that does not exist", Spark.Replace("Target = 1", "Target = 9"), new[] { Damage } },
		{ "no effects", Spark.Replace("\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e1\")])", ""), new[] { Damage } },
		{ "an empty list of effects", Spark.Replace("[SubResource(\"Resource_e1\")]", "[]"), new[] { Damage } },
		{ "a list of something else", Spark.Replace("Array[ExtResource(\"2_effect\")]", "Array[ExtResource(\"3_other\")]"), new[] { Damage } },
		{ "an effect that is not in the file", Spark.Replace("Resource_e1", "Resource_e9"), new[] { Damage } },
		{ "an effect of another type", Spark, new[] { Damage.Replace("2_effect", "3_other") } },
		{ "a misspelt effect property", Spark, new[] { Damage + "\nAmuont = 3" } },
		{ "an effect with no kind", Spark, new[] { "script = ExtResource(\"2_effect\")\nAmount = 150" } },
		{ "an effect of a kind that does not exist", Spark, new[] { Damage.Replace("Kind = 1", "Kind = 9") } },
		{ "an effect with no amount", Spark, new[] { "script = ExtResource(\"2_effect\")\nKind = 1" } },
		{ "an amount with a fraction", Spark, new[] { Damage.Replace("Amount = 150", "Amount = 1.5") } },
		{ "a percentage that grows with the level", Spark, new[] { Damage + "\nPerLevelPercent = 10" } },
		{ "a heal on the other side", Spark, new[] { Damage.Replace("Kind = 1", "Kind = 3") } },
		{ "damage on an ally", Spark.Replace("Target = 1", "Target = 2"), new[] { Damage } },
		{ "a heal that steals life", Spark.Replace("Target = 1", "Target = 2"), new[] { Damage.Replace("Kind = 1", "Kind = 4") + "\nDrainPercent = 50" } },
		{ "no id", Spark.Replace("Id = \"demo_spark\"\n", ""), new[] { Damage } },
		{ "another skill's name key", Spark.Replace("skill.demo_spark", "skill.demo_wave"), new[] { Damage } },
		{ "an enemy's name key", Spark.Replace("skill.demo_spark", "enemy.demo_spark"), new[] { Damage } }
	};

	[Theory]
	[MemberData(nameof(FilesThatAreNotASkill))]
	public void Read_RefusesAFileThatIsNotASkill(string what, string resource, string[] subResources)
	{
		(SkillValues skill, List<string> problems) = SkillReader.Read(SkillFile(resource, subResources));

		Assert.NotNull(what);
		Assert.Null(skill);
		Assert.Single(problems);
	}

	[Fact]
	public void Read_RefusesAFileWithNoResource()
	{
		(SkillValues skill, List<string> problems) = SkillReader.Read("[gd_resource type=\"Resource\"]\n");

		Assert.Null(skill);
		Assert.Single(problems);
	}
}
