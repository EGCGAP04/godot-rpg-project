using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks <c>Characters/roster.tres</c> by reading it as text: it names a protagonist,
/// lists every character the game has exactly once, and together with the tuning's
/// experience curves makes a party the rules accept.
/// </summary>
/// <remarks>
/// <c>CharacterRoster</c> is a Godot type and cannot be loaded here, so
/// <see cref="RosterReader"/> rebuilds the file as the <see cref="CharacterRosterValues"/> it
/// stands for, from the characters' own files as <see cref="CharacterReader"/> reads them.
/// That <c>ToValues</c> and the <c>Party</c> autoload load the same thing was checked with a
/// headless run.
/// </remarks>
public class CharacterRosterTests
{
	private static RosterListing GameRoster() => RosterReader.ReadListing(ProjectFiles.ReadText("Characters", "roster.tres"));

	/// <summary>
	/// The game's roster, rebuilt from <c>roster.tres</c> and the characters' files as the
	/// value the rules read. Other tests use it to check what names a character.
	/// </summary>
	internal static CharacterRosterValues GameRosterValues()
	{
		(CharacterRosterValues roster, List<string> problems) = RosterReader.Read(ProjectFiles.ReadText("Characters", "roster.tres"), CharacterReader.Files(), SkillReader.Files());
		Assert.Empty(problems);
		return roster;
	}

	[Fact]
	public void TheRoster_ListsEveryCharacterOnce_AndNothingElse()
	{
		Dictionary<string, string> files = CharacterReader.Files();

		// So a broken search cannot pass as a roster with nothing to list.
		Assert.Contains("Characters/demo_hero.tres", files.Keys);
		Assert.Empty(RosterReader.Problems(GameRoster(), files.Keys));
	}

	[Fact]
	public void TheRoster_NamesThePlaceholderHeroAsTheProtagonist_AndTheOthersInOrder()
	{
		RosterListing roster = GameRoster();

		Assert.Equal("Characters/demo_hero.tres", roster.Protagonist);
		Assert.Equal(new[] { "Characters/demo_friend.tres", "Characters/demo_newcomer.tres" }, roster.Others);
	}

	[Fact]
	public void TheRoster_PointsAtEachCharacterByTheUidItsFileHas()
	{
		// A uid that is another file's would load that file instead, whatever the path says.
		Dictionary<string, string> files = CharacterReader.Files();
		var problems = new List<string>();
		var checkedFiles = new List<string>();

		foreach (ResourceSection reference in ResourceText.Sections(ProjectFiles.ReadText("Characters", "roster.tres")).Where(section => section.Kind == "ext_resource"))
		{
			string path = reference.Attributes.GetValueOrDefault("path", "").Replace("res://", "");

			// The roster's script is a reference too, and not a character's.
			if (!files.TryGetValue(path, out string text))
				continue;

			checkedFiles.Add(path);

			// The editor writes a uid on every reference it saves, so one without it was
			// written by hand, and would otherwise go unchecked.
			if (!reference.Attributes.TryGetValue("uid", out string uid))
			{
				problems.Add($"{path} is referenced with no uid.");
				continue;
			}

			string own = ResourceText.Sections(text).First(section => section.Kind == "gd_resource").Attributes.GetValueOrDefault("uid");

			if (uid != own)
				problems.Add($"{path} is referenced as {uid}, and its file says {own}.");
		}

		// Every character was looked at, so a search that found nothing cannot pass.
		Assert.Equal(files.Keys.Order(StringComparer.Ordinal), checkedFiles.Order(StringComparer.Ordinal));
		Assert.Empty(problems);
	}

	[Fact]
	public void TheRosterAndTheTuning_MakeAParty_ThatStartsWithTheProtagonistAlone()
	{
		// PartyState's constructor is the check: every character's stats must be computable
		// up to each world's highest level, with the curves the game ships.
		CharacterRosterValues roster = GameRosterValues();
		ExperienceCurves curves = TuningReader.ReadStats(ProjectFiles.ReadText("Stats", "stat_tuning.tres")).Curves;

		var party = new PartyState(roster, curves);

		Assert.Equal(new[] { "demo_hero" }, party.Members);
		Assert.Equal(3, roster.Characters.Count);
	}

	[Fact]
	public void EveryCharacterOfTheRoster_HasANameInBothLanguages()
	{
		// The combat screen and the status screen ask for a character's NameKey at run
		// time, so GameKeysTests' search of the source cannot see these keys.
		Dictionary<string, string> files = CharacterReader.Files();
		RosterListing listing = GameRoster();
		var missing = new List<string>();

		foreach (string locale in new[] { "en", "es" })
		{
			HashSet<string> keys = ProjectFiles.TranslationFiles()
				.Where(file => file.Folder == LocalizationNames.SharedFolder && file.Locale == locale)
				.SelectMany(file => TranslationTableReader.Read(file).Entries)
				.Select(entry => entry.Key)
				.ToHashSet();

			Assert.NotEmpty(keys);

			foreach (string path in listing.Others.Prepend(listing.Protagonist))
			{
				string nameKey = CharacterReader.Read(files[path], SkillReader.Files()).Character.NameKey;

				if (!keys.Contains(nameKey))
					missing.Add($"{path}: '{nameKey}' has no text in '{locale}'.");
			}
		}

		Assert.Empty(missing);
	}

	// --- The reader itself, on files written here ---

	private static string File_(string resource) => $@"[gd_resource type=""Resource"" script_class=""CharacterRoster"" format=3]

[ext_resource type=""Script"" path=""res://Characters/CharacterRoster.cs"" id=""1_roster""]
[ext_resource type=""Script"" path=""res://Characters/CharacterData.cs"" id=""9_data""]
[ext_resource type=""Resource"" path=""res://Characters/a.tres"" id=""2_a""]
[ext_resource type=""Resource"" path=""res://Characters/b.tres"" id=""3_b""]

[resource]
{resource}
";

	private static readonly string[] TwoFiles = { "Characters/a.tres", "Characters/b.tres" };

	[Theory]
	[InlineData("Array[Object]([ExtResource(\"3_b\")])")]
	[InlineData("Array[ExtResource(\"9_data\")]([ExtResource(\"3_b\")])")]
	public void Read_AGoodFile_HasNoProblems_HoweverTheArraysTypeIsWritten(string others)
	{
		RosterListing listing = RosterReader.ReadListing(File_($"script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = {others}"));

		Assert.Equal("Characters/a.tres", listing.Protagonist);
		Assert.Equal(new[] { "Characters/b.tres" }, listing.Others);
		Assert.Empty(RosterReader.Problems(listing, TwoFiles));
	}

	[Theory]
	[InlineData("script = ExtResource(\"1_roster\")\nOthers = Array[Object]([ExtResource(\"2_a\"), ExtResource(\"3_b\")])", "no protagonist.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")", "Characters/b.tres is a character's file, and the roster does not list it.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"3_b\"), ExtResource(\"3_b\")])", "Characters/b.tres is listed more than once.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"2_a\"), ExtResource(\"3_b\")])", "Characters/a.tres is listed more than once.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"3_b\"), ExtResource(\"9_data\")])", "Characters/CharacterData.cs is listed, and is not a character's file.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"3_b\"), ExtResource(\"7_gone\")])", "an entry of the others points at '7_gone', which the file does not declare.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"3_b\"), null])", "the others hold 'null', which is not a character's file.")]
	[InlineData("script = ExtResource(\"1_roster\")\nProtagonist = ExtResource(\"2_a\")\nOthers = [ExtResource(\"3_b\")]", "the others are '[ExtResource(\"3_b\")]', not a list.")]
	[InlineData("script = ExtResource(\"9_data\")\nProtagonist = ExtResource(\"2_a\")\nOthers = Array[Object]([ExtResource(\"3_b\")])", "the resource is not a CharacterRoster.")]
	public void Read_AFileThatIsNotTheRoster_SaysWhy(string resource, string expected)
	{
		Assert.Contains(expected, RosterReader.Problems(RosterReader.ReadListing(File_(resource)), TwoFiles));
	}

	[Fact]
	public void EveryCharacterOfTheGame_CanBeNamedInTheDialoguesLanguage()
	{
		// An id that is a reserved word, like a character called "recruit", could never be
		// written after in_party, recruit or dismiss.
		CharacterRosterValues roster = GameRosterValues();

		Assert.NotEmpty(roster.Characters);

		foreach (CharacterValues character in roster.Characters)
		{
			IReadOnlyList<FlagToken> tokens = FlagTokenizer.Tokenize(character.Id);

			Assert.Equal(new[] { FlagTokenKind.Name, FlagTokenKind.End }, tokens.Select(token => token.Kind));
			Assert.Equal(new FlagEffect.Recruit(character.Id), FlagEffectParser.Parse($"recruit {character.Id}"));
		}
	}
}
