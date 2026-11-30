using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="DialogueValidator"/>. The first test is the one that keeps the
/// project's own conversations valid; the rest check each rule on a small conversation.
/// </summary>
public class DialogueValidatorTests
{
	private const string Catalogue =
		"{ 'format': 1, 'flags': { 'a.flag': { 'type': 'bool', 'lifetime': 'run' }, 'a.count': { 'type': 'counter', 'lifetime': 'run' } } }";

	/// <summary>The characters there are: a protagonist and two others.</summary>
	private static readonly CharacterRosterValues Roster = TestRoster.With("abe", "bea");

	/// <summary>A valid conversation: one line, then the end. Each test changes one thing in it.</summary>
	private const string Valid = "{ 'format': 1, 'nodes': { 'start': { 'lines': [ { 'speaker': 'guide', 'line': 'hi' } ], 'next': 'END' } } }";

	/// <summary>A conversation file written with single quotes, as in <see cref="ConversationReaderTests"/>.</summary>
	private static ConversationFile Source(string id, string json) =>
		new($"Dialogue/Conversations/{id}.json", json.Replace('\'', '"'));

	private static IReadOnlyList<string> Validate(params ConversationFile[] files) =>
		DialogueValidator.Validate(Catalogue.Replace('\'', '"'), Roster, files);

	/// <summary>The valid conversation, with extra properties added to its only line.</summary>
	private static ConversationFile WithLine(string extraProperties) =>
		Source("test", Valid.Replace("'line': 'hi'", $"'line': 'hi', {extraProperties}"));

	[Fact]
	public void EveryConversationInTheProject_IsValid()
	{
		// The test that makes a broken conversation fail CI. It refuses to pass by finding
		// nothing, so a wrong folder cannot look like a valid project.
		ConversationFile[] files = ProjectFiles.ConversationFiles();

		Assert.NotEmpty(files);
		Assert.Empty(DialogueValidator.Validate(ProjectFiles.ReadText("Decisions", "flags.json"), CharacterRosterTests.GameRosterValues(), files));
	}

	[Fact]
	public void EveryConversationInTheProject_HasItsText()
	{
		ConversationFile[] files = ProjectFiles.ConversationFiles();
		TranslationFile[] tables = ProjectFiles.TranslationFiles();

		Assert.NotEmpty(files);
		Assert.NotEmpty(tables);
		Assert.Empty(DialogueValidator.ValidateText(files, tables));
	}

	[Fact]
	public void EveryConversationInTheProject_IsWhereTheGameLoadsItFrom()
	{
		// ConversationLoader reads Dialogue/Conversations/<id>.json and nothing under it,
		// while the two tests above check every file below that folder, so a conversation in
		// a subfolder would pass them and fail to load. Whether the game reads subfolders is
		// M11's to decide; until it does, none may hold one (found in review).
		ConversationFile[] files = ProjectFiles.ConversationFiles();

		Assert.NotEmpty(files);
		Assert.All(files, file => Assert.Equal("Dialogue/Conversations", file.Path[..file.Path.LastIndexOf('/')]));
	}

	[Fact]
	public void AValidConversation_HasNoProblems()
	{
		Assert.Empty(Validate(Source("test", Valid)));
	}

	// Flags

	[Theory]
	[InlineData("'if': 'a.flagg'", "test: node 'start', line 1 ('hi'), if: 'a.flagg' is not declared in flags.json.")]
	[InlineData("'if': 'a.count'", "'a.count' is a counter, so it is compared with a number")]
	[InlineData("'if': 'a.flag >= 1'", "'a.flag' is a boolean flag, so it is tested on its own")]
	[InlineData("'if': 'not (a.flag or a.count)'", "'a.count' is a counter")]
	[InlineData("'do': [ 'set a.count' ]", "line 1 ('hi'), do 1: 'a.count' is a counter, so it changes with 'add'")]
	[InlineData("'do': [ 'add a.flag 1' ]", "'a.flag' is a boolean flag, so it changes with 'set' or 'clear'")]
	[InlineData("'do': [ 'set a.flag', 'add a.counter 1' ]", "do 2: 'a.counter' is not declared")]
	public void AFlag_MustBeDeclaredAndUsedWithItsType(string extraProperties, string expected)
	{
		Assert.Contains(expected, Assert.Single(Validate(WithLine(extraProperties))));
	}

	// Characters

	[Theory]
	[InlineData("'if': 'in_party abe'")]
	[InlineData("'if': 'not in_party bea and not party_full'")]
	[InlineData("'if': 'in_party hero'")]
	[InlineData("'do': [ 'recruit abe' ]")]
	[InlineData("'do': [ 'dismiss abe', 'recruit bea' ]")]
	public void ACharacterOfTheRoster_CanBeAskedAboutAndChanged(string extraProperties)
	{
		Assert.Empty(Validate(WithLine(extraProperties)));
	}

	[Theory]
	[InlineData("'if': 'in_party abbe'", "test: node 'start', line 1 ('hi'), if: 'abbe' is not a character of the roster, which has: hero, abe, bea.")]
	[InlineData("'if': 'a.flag and not in_party zed'", "if: 'zed' is not a character of the roster")]
	[InlineData("'if': 'in_party a.flag'", "'a.flag' is not a character of the roster")]
	[InlineData("'do': [ 'recruit zed' ]", "test: node 'start', line 1 ('hi'), do 1: 'zed' is not a character of the roster, which has: hero, abe, bea.")]
	[InlineData("'do': [ 'set a.flag', 'dismiss zed' ]", "do 2: 'zed' is not a character of the roster")]
	[InlineData("'do': [ 'recruit hero' ]", "do 1: 'hero' is the protagonist, who is always in the party, so 'recruit' is always refused.")]
	[InlineData("'do': [ 'dismiss hero' ]", "do 1: 'hero' is the protagonist, who never leaves the party, so 'dismiss' is always refused.")]
	public void ACharacter_MustBeInTheRoster_AndTheProtagonistIsNeverRecruitedOrDismissed(string extraProperties, string expected)
	{
		Assert.Contains(expected, Assert.Single(Validate(WithLine(extraProperties))));
	}

	[Fact]
	public void AnOptionsCharacters_AreCheckedToo()
	{
		var conversation = Source("test", "{ 'format': 1, 'nodes': { 'start': { 'choices': [ { 'option': 'join', 'if': 'not in_party zed', 'do': [ 'recruit zoe' ], 'next': 'END' }, { 'option': 'bye', 'next': 'END' } ] } } }");

		Assert.Equal(
			new[]
			{
				"test: node 'start', option 1 ('join'), if: 'zed' is not a character of the roster, which has: hero, abe, bea.",
				"test: node 'start', option 1 ('join'), do 1: 'zoe' is not a character of the roster, which has: hero, abe, bea."
			},
			Validate(conversation));
	}

	[Fact]
	public void ACharactersProblems_AreReportedEvenWithoutACatalogue()
	{
		var problems = DialogueValidator.Validate("{ \"format\": 2, \"flags\": {} }", Roster, new[] { WithLine("'do': [ 'recruit zed' ]") });

		Assert.Equal(2, problems.Count);
		Assert.Contains("'zed' is not a character of the roster", problems[1]);
	}

	[Fact]
	public void Validate_WithoutARoster_IsRefused()
	{
		Assert.Throws<System.ArgumentNullException>(() => DialogueValidator.Validate(Catalogue.Replace('\'', '"'), null, new[] { Source("test", Valid) }));
	}

	[Fact]
	public void AnOptionsFlags_AreCheckedToo()
	{
		var problems = Validate(Source("test", """
			{ 'format': 1, 'nodes': { 'start': { 'choices': [
				{ 'option': 'go', 'if': 'a.nope', 'do': [ 'clear a.gone' ], 'next': 'END' },
				{ 'option': 'stay', 'next': 'END' } ] } } }
			"""));

		Assert.Equal(
			new[]
			{
				"test: node 'start', option 1 ('go'), if: 'a.nope' is not declared in flags.json.",
				"test: node 'start', option 1 ('go'), do 1: 'a.gone' is not declared in flags.json."
			},
			problems);
	}

	// Paths

	[Fact]
	public void ANodeNothingLeadsTo_IsReported()
	{
		var problems = Validate(Source("test", "{ 'format': 1, 'nodes': { 'start': { 'next': 'END' }, 'orphan': { 'next': 'END' } } }"));

		Assert.Equal("test: node 'orphan': no jump or option leads here from 'start'.", Assert.Single(problems));
	}

	[Fact]
	public void AChoiceWhoseOptionsAllHaveConditions_IsReported()
	{
		// Even when the conditions cover every case between them: the rule is kept strict.
		var problems = Validate(Source("test", """
			{ 'format': 1, 'nodes': { 'start': { 'choices': [
				{ 'option': 'yes', 'if': 'a.flag', 'next': 'END' },
				{ 'option': 'no', 'if': 'not a.flag', 'next': 'END' } ] } } }
			"""));

		Assert.Contains("node 'start': every option has a condition", Assert.Single(problems));
	}

	[Fact]
	public void ALoopWithNoWayOut_IsReported()
	{
		var problems = Validate(Source("test", """
			{ 'format': 1, 'nodes': {
				'start': { 'lines': [ { 'speaker': 'guide', 'line': 'hi' } ], 'next': 'again' },
				'again': { 'lines': [ { 'speaker': 'guide', 'line': 'hi' } ], 'next': 'start' } } }
			"""));

		Assert.Contains("from nodes 'again', 'start' there is no way to END", Assert.Single(problems));
	}

	[Fact]
	public void AWayOutThatOnlyAConditionOpens_IsReported()
	{
		var problems = Validate(Source("test", """
			{ 'format': 1, 'nodes': { 'start': { 'choices': [
				{ 'option': 'leave', 'if': 'a.flag', 'next': 'END' },
				{ 'option': 'wait', 'next': 'start' } ] } } }
			"""));

		Assert.Contains("from node 'start' there is no way to END that does not depend on a condition", Assert.Single(problems));
	}

	[Fact]
	public void AConditionalBranchBesideAWayOut_IsFine()
	{
		var problems = Validate(Source("test", """
			{ 'format': 1, 'nodes': {
				'start': { 'choices': [
					{ 'option': 'secret', 'if': 'a.flag', 'next': 'hidden' },
					{ 'option': 'leave', 'next': 'END' } ] },
				'hidden': { 'lines': [ { 'speaker': 'guide', 'line': 'psst' } ], 'next': 'start' } } }
			"""));

		Assert.Empty(problems);
	}

	// Ids

	[Fact]
	public void TwoFilesWithTheSameId_AreReported()
	{
		string json = Valid.Replace('\'', '"');

		var problems = Validate(
			new ConversationFile("Dialogue/Conversations/Real/test.json", json),
			new ConversationFile("Dialogue/Conversations/Fantasy/test.json", json));

		Assert.Equal(
			"test: 2 files have this id, which must be unique: 'Dialogue/Conversations/Real/test.json', 'Dialogue/Conversations/Fantasy/test.json'.",
			Assert.Single(problems));
	}

	// Text

	/// <summary>
	/// The tables <see cref="Valid"/> needs, in both languages: its text beside it, and its
	/// speaker's name.
	/// </summary>
	private static List<TranslationFile> TablesForValid() => new()
	{
		PoText.File("Dialogue/Conversations/test.en.po", ("test.start.hi", "Hi")),
		PoText.File("Dialogue/Conversations/test.es.po", ("test.start.hi", "Hola")),
		PoText.File("Localization/speaker.en.po", ("speaker.guide", "Guide")),
		PoText.File("Localization/speaker.es.po", ("speaker.guide", "Guía")),
	};

	private static IReadOnlyList<string> ValidateText(IEnumerable<TranslationFile> tables, params ConversationFile[] files) =>
		DialogueValidator.ValidateText(files, tables);

	[Fact]
	public void AConversationWithAllItsText_HasNoProblems()
	{
		Assert.Empty(ValidateText(TablesForValid(), Source("test", Valid)));
	}

	[Theory]
	[InlineData("speaker")]
	[InlineData("ui")]
	public void AConversationNamedLikeASharedTable_IsReported(string id)
	{
		List<TranslationFile> tables = TablesForValid();
		tables.Add(PoText.File("Localization/ui.en.po", ("ui.a", "A")));

		Assert.Equal(
			$"{id}: this id is the name of the tables in Localization/, which begin keys that are not a conversation's, so 'Dialogue/Conversations/{id}.json' needs another name.",
			ValidateText(tables, Source(id, Valid)).First());
	}

	[Fact]
	public void AConversationWithNoTableBesideIt_IsReported()
	{
		List<TranslationFile> tables = TablesForValid();
		tables.RemoveAll(table => table.Name == "test");
		tables.Add(PoText.File("Dialogue/Conversations/Real/test.en.po", ("test.start.hi", "Hi")));

		Assert.Equal(
			new[]
			{
				"test: there is no table beside 'Dialogue/Conversations/test.json'; its text goes in test.<locale>.po, in the same folder.",
				"Dialogue/Conversations/Real/test: a table outside Localization/ holds a conversation's text, and there is no conversation called 'test' beside it.",
			},
			ValidateText(tables, Source("test", Valid)));
	}

	[Fact]
	public void ALineOrOptionWithNoText_IsReported()
	{
		var problems = ValidateText(TablesForValid(), Source("test", """
			{ 'format': 1, 'nodes': { 'start': {
				'lines': [ { 'speaker': 'guide', 'line': 'hi' }, { 'speaker': 'guide', 'line': 'ask' } ],
				'choices': [ { 'option': 'leave', 'next': 'END' } ] } } }
			"""));

		Assert.Equal(
			new[]
			{
				"test: 'test.start.ask' has no text in Dialogue/Conversations/test.en.po.",
				"test: 'test.start.leave' has no text in Dialogue/Conversations/test.en.po.",
			},
			problems);
	}

	[Fact]
	public void ATextNoLineOrOptionUses_IsReported()
	{
		List<TranslationFile> tables = TablesForValid();
		tables[0] = PoText.File("Dialogue/Conversations/test.en.po", ("test.start.hi", "Hi"), ("test.old_node.hi", "Hi"));

		Assert.Equal(
			"Dialogue/Conversations/test.en.po: line 7: 'test.old_node.hi' is not the key of any line or option of test.",
			Assert.Single(ValidateText(tables, Source("test", Valid))));
	}

	[Fact]
	public void ASpeakerWithNoName_IsReported_ButNarrationNeedsNone()
	{
		List<TranslationFile> tables = TablesForValid();
		tables[0] = PoText.File("Dialogue/Conversations/test.en.po", ("test.start.hi", "Hi"), ("test.start.typo", "Hm"), ("test.start.told", "It ends."));

		var problems = ValidateText(tables, Source("test", """
			{ 'format': 1, 'nodes': { 'start': { 'lines': [
				{ 'speaker': 'guide', 'line': 'hi' },
				{ 'speaker': 'gide', 'line': 'typo' },
				{ 'speaker': 'narrator', 'line': 'told' } ],
				'next': 'END' } } }
			"""));

		Assert.Equal("test: the speaker 'gide' has no name: 'speaker.gide' is not in Localization/speaker.en.po.", Assert.Single(problems));
	}

	[Fact]
	public void WithNoSpeakerTableAtAll_EverySpeakerIsReported()
	{
		List<TranslationFile> tables = TablesForValid();
		tables.RemoveAll(table => table.Name == LocalizationNames.SpeakerTable);

		Assert.Equal(
			"test: the speaker 'guide' has no name: 'speaker.guide' is not in Localization/speaker.en.po.",
			Assert.Single(ValidateText(tables, Source("test", Valid))));
	}

	[Fact]
	public void AConversationThatCannotBeRead_IsLeftToValidate()
	{
		Assert.Empty(ValidateText(TablesForValid(), Source("test", "{ 'format': 2, 'nodes': {} }")));
	}

	// Reading

	[Fact]
	public void AFileThatCannotBeRead_IsReported_AndTheOthersAreStillChecked()
	{
		var problems = Validate(Source("broken", "{ 'format': 1 "), WithLine("'if': 'a.nope'"));

		Assert.Equal(2, problems.Count);
		Assert.StartsWith("broken: line 1", problems[0]);
		Assert.Contains("'a.nope' is not declared", problems[1]);
	}

	[Fact]
	public void AnInvalidCatalogue_IsReportedOnce_InsteadOfBlamingEveryFlag()
	{
		var problems = DialogueValidator.Validate("{ \"format\": 2, \"flags\": {} }", Roster, new[] { WithLine("'if': 'a.flag'") });

		Assert.Equal("flags.json: format 2 is not supported; this game reads format 1.", Assert.Single(problems));
	}

	[Fact]
	public void EveryProblem_IsReported_NotJustTheFirst()
	{
		var problems = Validate(
			Source("test", "{ 'format': 1, 'nodes': { 'start': { 'lines': [ { 'speaker': 'guide', 'line': 'hi', 'if': 'a.nope' } ], 'next': 'END' }, 'orphan': { 'next': 'END' } } }"),
			Source("broken", "{ 'format': 2, 'nodes': {} }"));

		Assert.Equal(3, problems.Count);
	}
}
