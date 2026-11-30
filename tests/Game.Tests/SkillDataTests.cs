using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks every skill's <c>.tres</c> by reading it as text: an id of its own, which names
/// the file, the key of its name in both languages, and a cost, a target and effects that
/// make a skill the rules accept.
/// </summary>
/// <remarks>
/// <para>
/// <c>SkillData</c> and <c>EffectData</c> are Godot types and cannot be loaded here, so each
/// file is rebuilt as the <see cref="SkillValues"/> it stands for, through the same checks
/// the game applies. A number missing from a file is 0, as in the game: the editor leaves
/// out every value equal to its default. Godot writes an enum as its number.
/// </para>
/// <para>
/// A name Godot does not know is the mistake a file can hide: it ignores the line, and the
/// value is 0. So every name a file writes, in the skill or in an effect, must be one the
/// resource exports. <see cref="ReadEffects"/> is shared with the items, whose effects are
/// the same sub-resource.
/// </para>
/// </remarks>
public class SkillDataTests
{
	private const string Folder = "Skills/";

	private static readonly string[] ExpectedSkillProperties = { "Id", "NameKey", "ManaCost", "Target", "Effects" };

	private static readonly string[] ExpectedEffectProperties = { "Kind", "Amount", "PerLevelPercent", "DrainPercent" };

	/// <summary>The placeholders there are today, which the search has to find, or it is broken.</summary>
	private static readonly string[] KnownSkills = { "demo_spark", "demo_flurry", "demo_wave", "demo_mend", "demo_leech" };

	private static bool IsValue(KeyValuePair<string, string> pair) =>
		pair.Key != "script" && !pair.Key.StartsWith("metadata/", StringComparison.Ordinal);

	private static string Text(CharacterDataTests.Section section, string name) =>
		Regex.Match(section.Values.GetValueOrDefault(name, ""), "^\"(.*)\"$").Groups[1].Value;

	/// <summary>
	/// The effects a file lists, as <paramref name="written"/> (an <c>Effects = …</c> value,
	/// or null when the file leaves the list out) names them among its sub-resources. Each
	/// reason one is not an effect goes into <paramref name="problems"/>.
	/// </summary>
	public static List<EffectValues> ReadEffects(List<CharacterDataTests.Section> sections, string written, List<string> problems)
	{
		var effects = new List<EffectValues>();

		// Left out, the list is empty: the editor does not write a value at its default.
		if (written == null)
			return effects;

		string script = sections
			.Where(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("path") == "res://Skills/EffectData.cs")
			.Select(section => section.Attributes.GetValueOrDefault("id"))
			.FirstOrDefault();

		Match list = Regex.Match(written, @"^Array\[ExtResource\(""([^""]+)""\)\]\(\[(.*)\]\)$");

		if (!list.Success || script == null || list.Groups[1].Value != script)
		{
			problems.Add($"its effects are '{written}', not a list of EffectData.");
			return effects;
		}

		string[] entries = list.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

		for (int i = 0; i < entries.Length; i++)
		{
			string name = $"its effect {i + 1}";
			Match reference = Regex.Match(entries[i], @"^SubResource\(""([^""]+)""\)$");
			CharacterDataTests.Section effect = reference.Success
				? sections.FirstOrDefault(section => section.Kind == "sub_resource" && section.Attributes.GetValueOrDefault("id") == reference.Groups[1].Value)
				: null;

			if (effect == null)
			{
				problems.Add($"{name}, '{entries[i]}', is not one of the file's sub-resources.");
				continue;
			}

			if (effect.Values.GetValueOrDefault("script") != $"ExtResource(\"{script}\")")
			{
				problems.Add($"{name} is not an EffectData.");
				continue;
			}

			int before = problems.Count;
			var numbers = new Dictionary<string, int>();

			foreach ((string property, string value) in effect.Values.Where(IsValue))
			{
				if (!ExpectedEffectProperties.Contains(property))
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
	/// <remarks>
	/// A reference carries a uid exactly when the file it names has one, and then that same
	/// uid. One that is another file's would load that file, whatever the path says; one
	/// missing where the file has a uid was written by hand, since the editor writes it on
	/// every reference it saves. A skill file written by hand has no uid until the editor
	/// saves it, and then the references to it are named by their path alone.
	/// </remarks>
	public static SkillValues ReadSkillReference(List<CharacterDataTests.Section> sections, string reference, IReadOnlyDictionary<string, string> skillFiles, string what, List<string> problems)
	{
		Match match = Regex.Match(reference ?? "", @"^ExtResource\(""([^""]+)""\)$");
		CharacterDataTests.Section target = match.Success
			? sections.FirstOrDefault(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("id") == match.Groups[1].Value)
			: null;

		string path = target?.Attributes.GetValueOrDefault("path") ?? "";
		string file = path.StartsWith("res://", StringComparison.Ordinal) ? path["res://".Length..] : "";

		if (target == null || !skillFiles.TryGetValue(file, out string text))
		{
			problems.Add($"{what}, '{reference}', is not a skill file of the game.");
			return null;
		}

		string own = CharacterDataTests.Sections(text).FirstOrDefault(section => section.Kind == "gd_resource")?.Attributes.GetValueOrDefault("uid");
		string given = target.Attributes.GetValueOrDefault("uid");

		if (given != own)
		{
			problems.Add(own == null
				? $"{what} names {file} as {given}, and that file has no uid yet."
				: $"{what} names {file} {(given == null ? "with no uid" : $"as {given}")}, and that file's uid is {own}.");
			return null;
		}

		(SkillValues skill, List<string> found) = Read(text);

		if (skill == null)
			problems.Add($"{what}, {file}, is not a skill: {string.Join(" ", found)}");

		return skill;
	}

	/// <summary>
	/// The skills a list such as <c>Array[ExtResource("3_skill")]([ExtResource("4_spark")])</c>
	/// names, each through <see cref="ReadSkillReference"/>. A list the file leaves out
	/// (<paramref name="written"/> is null) is empty.
	/// </summary>
	public static List<SkillValues> ReadSkillList(List<CharacterDataTests.Section> sections, string written, IReadOnlyDictionary<string, string> skillFiles, string what, List<string> problems)
	{
		var skills = new List<SkillValues>();

		if (written == null)
			return skills;

		string script = sections
			.Where(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("path") == "res://Skills/SkillData.cs")
			.Select(section => section.Attributes.GetValueOrDefault("id"))
			.FirstOrDefault();

		Match list = Regex.Match(written, @"^Array\[ExtResource\(""([^""]+)""\)\]\(\[(.*)\]\)$");

		if (!list.Success || script == null || list.Groups[1].Value != script)
		{
			problems.Add($"{what} is '{written}', not a list of SkillData.");
			return skills;
		}

		string[] entries = list.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

		for (int i = 0; i < entries.Length; i++)
		{
			SkillValues skill = ReadSkillReference(sections, entries[i], skillFiles, $"{what}' entry {i + 1}", problems);

			if (skill != null)
				skills.Add(skill);
		}

		return skills;
	}

	/// <summary>The skill a file stands for, or the reasons it is not one.</summary>
	public static (SkillValues Skill, List<string> Problems) Read(string text)
	{
		var problems = new List<string>();
		List<CharacterDataTests.Section> sections = CharacterDataTests.Sections(text);
		CharacterDataTests.Section resource = sections.SingleOrDefault(section => section.Kind == "resource");

		if (resource == null)
			return (null, new List<string> { "no [resource] section." });

		var numbers = new Dictionary<string, int>();

		foreach ((string name, string written) in resource.Values.Where(IsValue))
		{
			if (!ExpectedSkillProperties.Contains(name))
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
			var skill = new SkillValues(Text(resource, "Id"), Text(resource, "NameKey"), numbers.GetValueOrDefault("ManaCost"), (SkillTarget)numbers.GetValueOrDefault("Target"), effects);
			return (skill, problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>Every skill file of the game, by its path under <c>Game/</c>.</summary>
	public static Dictionary<string, string> SkillFiles() =>
		Directory.EnumerateFiles(ProjectFiles.GameDirectory, "*.tres", SearchOption.AllDirectories)
			.Where(path => !Path.GetRelativePath(ProjectFiles.GameDirectory, path).StartsWith(".godot"))
			.OrderBy(path => path, StringComparer.Ordinal)
			.Select(path => (File: Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/'), Text: File.ReadAllText(path)))
			.Where(file => file.Text.Contains("script_class=\"SkillData\""))
			.ToDictionary(file => file.File, file => file.Text);

	/// <summary>Every skill of the game, by its path under <c>Game/</c>. Fails on a file that is not one.</summary>
	public static Dictionary<string, SkillValues> GameSkills() =>
		SkillFiles().ToDictionary(file => file.Key, file =>
		{
			(SkillValues skill, List<string> problems) = Read(file.Value);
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
		// update the lists above and the resource's ToValues together.
		Assert.Equal(ExpectedSkillProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Skills", "SkillData.cs")));
		Assert.Equal(ExpectedEffectProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Skills", "EffectData.cs")));
	}

	[Fact]
	public void EverySkill_IsOneTheRulesAccept_WithAnIdOfItsOwn_ThatNamesItsFile()
	{
		Dictionary<string, string> files = SkillFiles();
		var problems = new List<string>();
		var ids = new Dictionary<string, string>();

		foreach ((string file, string text) in files)
		{
			(SkillValues skill, List<string> found) = Read(text);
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
		(SkillValues skill, List<string> problems) = Read(SkillFile(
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
		(SkillValues skill, List<string> problems) = Read(SkillFile(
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
		(SkillValues skill, List<string> problems) = Read(SkillFile(resource, subResources));

		Assert.NotNull(what);
		Assert.Null(skill);
		Assert.Single(problems);
	}

	[Fact]
	public void Read_RefusesAFileWithNoResource()
	{
		(SkillValues skill, List<string> problems) = Read("[gd_resource type=\"Resource\"]\n");

		Assert.Null(skill);
		Assert.Single(problems);
	}
}
