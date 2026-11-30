using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="DebugPreset"/>: reading a preset file, checking its effects
/// against the catalogue and its names against the roster, the items and the groups,
/// putting one preset on top of another, and applying it. Also holds the test that applies
/// every preset in the project.
/// </summary>
/// <remarks>
/// The numbers are <see cref="TestRoster"/>'s: at level 1 a character has 20 health points
/// and 10 mana points in the Fantasy world, 30 and 6 in the Nightmare one, and 51 and none in
/// the Real one, where they are 12.
/// </remarks>
public class DebugPresetTests
{
	private static readonly FlagCatalogue Catalogue = FlagCatalogue.Read(@"{
		'format': 1,
		'flags': {
			'combat.wins': { 'type': 'counter', 'lifetime': 'run' },
			'combat.losses': { 'type': 'counter', 'lifetime': 'run' },
			'combat.escapes': { 'type': 'counter', 'lifetime': 'run' },
			'test.tonight': { 'type': 'bool', 'lifetime': 'cycle' },
			'test.visits': { 'type': 'counter', 'lifetime': 'run' },
			'test.ever': { 'type': 'bool', 'lifetime': 'persistent' }
		}
	}".Replace('\'', '"'));

	/// <summary>The characters there are: a protagonist and two others.</summary>
	private static readonly CharacterRosterValues Roster = TestRoster.With("abe", "bea");

	/// <summary>The items there are: a potion and a bomb.</summary>
	private static readonly ItemCatalogueValues Items = new(new[] { TestFights.Potion, TestFights.Bomb });

	/// <summary>The groups there are.</summary>
	private static readonly string[] Groups = { "test_group" };

	private static DebugPreset Read(string json) => DebugPreset.Read("test.json", json.Replace('\'', '"'));

	private static IReadOnlyList<string> Validate(DebugPreset preset, CharacterRosterValues roster = null) =>
		preset.Validate(Catalogue, roster ?? Roster, Items, Groups.Contains);

	/// <summary>2 potions in the Fantasy world and 1 in the Nightmare, as the game starts with.</summary>
	private static InventoryState AnInventory() =>
		new(Items, new InventorySnapshot(new[] { TestFights.In(World.Fantasy, ("potion", 2)), TestFights.In(World.Nightmare, ("potion", 1)) }));

	// --- Every preset in the project ---

	/// <summary>
	/// Every preset of the project, read, checked and applied as the game does, over the
	/// game's own flags, characters, items and groups, and with every value it sets in range.
	/// </summary>
	private static List<string> ProblemsApplying(string name, string json, World? world = null)
	{
		var problems = new List<string>();
		FlagCatalogue catalogue = FlagCatalogue.Read(ProjectFiles.ReadText("Decisions", "flags.json"));
		var party = new PartyState(CharacterRosterTests.GameRosterValues(), TestRoster.Curves());
		var inventory = new InventoryState(ItemDataTests.GameCatalogue(), ItemDataTests.GameStarting());
		HashSet<string> groups = EncounterDataTests.EncounterFiles().Keys.ToHashSet();

		DebugPreset preset = DebugPreset.Read(name, json);

		if (world != null)
			preset = preset.Then(new DebugPreset(world, null, Array.Empty<PresetEffect>()));

		problems.AddRange(preset.Validate(catalogue, party.Roster, inventory.Catalogue, id => groups.Contains($"{EncounterDataTests.Folder}{id}.tres")));

		if (problems.Count > 0)
			return problems;

		problems.AddRange(preset.Apply(new DialogueContext(new DecisionState(catalogue), party)));
		problems.AddRange(preset.ApplyPartyAndItems(party, inventory));
		return problems;
	}

	[Fact]
	public void EveryPresetInTheProject_Applies_OverTheGamesFiles()
	{
		// Refuses to pass by finding nothing, so a wrong folder cannot look like valid presets.
		(string Name, string Json)[] files = ProjectFiles.PresetFiles();

		Assert.NotEmpty(files);
		Assert.Contains(files, file => file.Name == "lose_to_the_wall.json");
		Assert.Contains(files, file => file.Name == "fight_patrol.json");
		Assert.Empty(files.SelectMany(file => ProblemsApplying(file.Name, file.Json)));
	}

	[Theory]
	[InlineData(World.Real)]
	[InlineData(World.Fantasy)]
	[InlineData(World.Nightmare)]
	public void TheWallsPreset_Applies_WhicheverWorldTheCommandLineGives(World world)
	{
		// Its description says the world is chosen with --world, so its health and mana fit all three.
		(string name, string json) = ProjectFiles.PresetFiles().Single(file => file.Name == "lose_to_the_wall.json");

		Assert.Empty(ProblemsApplying(name, json, world));
	}

	[Fact]
	public void TheProjectsCheck_FindsAPresetThatDoesNotApply()
	{
		// The test above can fail: a group nobody has, and health past the most, are both found.
		Assert.Equal(
			new[] { "'fight' asks for the group 'demo_wal', and there is no such group." },
			ProblemsApplying("bad.json", "{ 'format': 1, 'description': 'd', 'fight': 'demo_wal' }".Replace('\'', '"')));
		Assert.Equal(
			new[] { "bad.json: party demo_hero: 'hp' is 21, but 'demo_hero' has from 0 to 20 in the Fantasy world, at level 1." },
			ProblemsApplying("bad.json", "{ 'format': 1, 'description': 'd', 'world': 'fantasy', 'party': { 'demo_hero': { 'hp': 21 } } }".Replace('\'', '"')));
	}

	// --- Reading ---

	[Fact]
	public void Read_TakesTheWorldTheCycleAndTheEffects_InOrder()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'world': 'nightmare', 'cycle': 3, 'do': ['set test.tonight', 'add test.visits 2', 'clear test.ever'] }");

		Assert.Equal(World.Nightmare, preset.World);
		Assert.Equal(3, preset.Cycle);
		Assert.Equal(new CyclePosition(World.Nightmare, 3), preset.Start);
		Assert.Equal(
			new FlagEffect[] { new FlagEffect.Set("test.tonight", true), new FlagEffect.Add("test.visits", 2), new FlagEffect.Set("test.ever", false) },
			preset.Effects.Select(effect => effect.Effect));
		Assert.Equal(new[] { "test.json: do 1", "test.json: do 2", "test.json: do 3" }, preset.Effects.Select(effect => effect.Source));
	}

	[Fact]
	public void Read_WithoutWorldCycleOrEffects_StartsAtTheFirstWorldAndCycle()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd' }");

		Assert.Null(preset.World);
		Assert.Null(preset.Cycle);
		Assert.Empty(preset.Effects);
		Assert.Equal(new CyclePosition(World.Real, CycleProgression.FirstCycle), preset.Start);
	}

	[Theory]
	[InlineData("{ 'description': 'd' }", "test.json: missing 'format'.")]
	[InlineData("{ 'format': 1 }", "test.json: missing 'description'.")]
	[InlineData("{ 'format': 2, 'description': 'd' }", "test.json: format 2 is not supported; this game reads format 1.")]
	[InlineData("{ 'format': 1, 'description': ' ' }", "test.json: 'description' is empty; say what state the preset starts in.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'flags': [] }", "test.json: unknown property 'flags'; the ones allowed here are 'format', 'description', 'world', 'cycle', 'do', 'fight', 'seed', 'party', 'items'.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'cycle': 1, 'cycle': 2 }", "test.json: 'cycle' appears twice.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'world': 'Real' }", "test.json: 'Real' is not a world; the worlds are 'real', 'fantasy', 'nightmare'.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'world': '1' }", "test.json: '1' is not a world; the worlds are 'real', 'fantasy', 'nightmare'.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'cycle': 0 }", "test.json: 'cycle' is 0, but cycles are numbered from 1.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'cycle': '2' }", "test.json: 'cycle' should be a whole number, but it is text.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'do': 'set test.tonight' }", "test.json: 'do' should be a list, but it is text.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'do': ['set test.tonight', 3] }", "test.json: do 2: 'do' should be text, but it is a number.")]
	[InlineData("{ 'format': 1, 'description': 'd', 'do': ['set test.tonight', 'toggle test.tonight'] }", "test.json: do 2: Column 1: an effect starts with 'set', 'clear', 'add', 'recruit' or 'dismiss', not 'toggle'.")]
	public void Read_RejectsAMalformedFile_SayingWhere(string json, string expected)
	{
		DataFileException error = Assert.Throws<DataFileException>(() => Read(json));

		Assert.Equal(expected, error.Message);
	}

	[Fact]
	public void Validate_AcceptsEffectsOnEveryLifetime()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['set test.tonight', 'add test.visits 1', 'set test.ever'] }");

		Assert.Empty(Validate(preset));
	}

	[Fact]
	public void Validate_ReportsEveryMisusedFlag_SayingWhereItWasWritten()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['set test.missing', 'set test.tonight', 'add test.ever 1', 'set test.visits'] }");

		Assert.Equal(
			new[]
			{
				"test.json: do 1: 'test.missing' is not declared in flags.json.",
				"test.json: do 3: 'test.ever' is a boolean flag, so it changes with 'set' or 'clear', not with 'add'.",
				"test.json: do 4: 'test.visits' is a counter, so it changes with 'add', not with 'set' or 'clear'."
			},
			Validate(preset));
	}

	[Fact]
	public void Then_TakesTheLaterWorldAndCycle_WhereItGivesThem_AndAppliesItsEffectsAfter()
	{
		DebugPreset file = Read("{ 'format': 1, 'description': 'd', 'world': 'fantasy', 'cycle': 2, 'do': ['add test.visits 1'] }");
		var later = new DebugPreset(null, 4, new[] { DebugPreset.ParseEffect("add test.visits 2", "command line", "--do 1") });

		DebugPreset both = file.Then(later);

		Assert.Equal(new CyclePosition(World.Fantasy, 4), both.Start);
		Assert.Equal(new[] { "test.json: do 1", "command line: --do 1" }, both.Effects.Select(effect => effect.Source));
	}

	[Fact]
	public void Apply_AppliesTheEffectsInOrder_SoAnAddSetsACounterToItsAmount()
	{
		var state = new DecisionState(Catalogue);
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['set test.tonight', 'add test.visits 3', 'clear test.tonight', 'set test.ever'] }");

		preset.Apply(DialogueContext.FlagsOnly(state));

		Assert.False(state.GetFlag("test.tonight"));
		Assert.Equal(3, state.GetCounter("test.visits"));
		Assert.True(state.GetFlag("test.ever"));
	}

	[Fact]
	public void New_RejectsACycleBeforeTheFirst_AndAnUndeclaredWorld()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new DebugPreset(null, 0, Array.Empty<PresetEffect>()));
		Assert.Throws<ArgumentOutOfRangeException>(() => new DebugPreset((World)7, null, Array.Empty<PresetEffect>()));
	}

	[Fact]
	public void Apply_WithNothingRefused_ReturnsNoRefusals()
	{
		var state = new DecisionState(Catalogue);
		var party = new InMemoryPartyStore(TestRoster.Hero, "abe");
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['recruit abe', 'set test.ever'] }");

		Assert.Empty(preset.Apply(new DialogueContext(state, party)));

		Assert.Equal(new[] { TestRoster.Hero, "abe" }, party.Members);
		Assert.True(state.GetFlag("test.ever"));
	}

	[Fact]
	public void Apply_ReturnsEveryRefusal_WithWhereItWasWritten_AndAppliesTheRest()
	{
		var state = new DecisionState(Catalogue);
		var party = new InMemoryPartyStore(2, TestRoster.Hero, "abe", "bea");
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['dismiss abe', 'recruit abe', 'recruit bea', 'set test.ever'] }");

		var refusals = preset.Apply(new DialogueContext(state, party));

		Assert.Equal(
			new[]
			{
				"test.json: do 1: 'dismiss abe' was refused: 'abe' is not in the party.",
				"test.json: do 3: 'recruit bea' was refused: 'bea' cannot join: the party already holds 2."
			},
			refusals);
		Assert.Equal(new[] { TestRoster.Hero, "abe" }, party.Members);
		Assert.True(state.GetFlag("test.ever"));
	}

	[Fact]
	public void Validate_AcceptsEffectsOnThePartysCharacters()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['recruit abe', 'recruit bea', 'dismiss abe'] }");

		Assert.Empty(Validate(preset));
	}

	[Fact]
	public void Validate_ReportsEveryMisusedCharacter_InTheWordsOfTheDialogueValidator()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['recruit zed', 'recruit abe', 'dismiss hero', 'set test.missing', 'recruit hero'] }");

		Assert.Equal(
			new[]
			{
				"test.json: do 1: 'zed' is not a character of the roster, which has: hero, abe, bea.",
				"test.json: do 3: 'hero' is the protagonist, who never leaves the party, so 'dismiss' is always refused.",
				"test.json: do 4: 'test.missing' is not declared in flags.json.",
				"test.json: do 5: 'hero' is the protagonist, who is always in the party, so 'recruit' is always refused."
			},
			Validate(preset));
	}

	[Fact]
	public void Validate_ChecksAnEffectFromTheCommandLineToo()
	{
		var preset = new DebugPreset(null, null, new[] { DebugPreset.ParseEffect("recruit zed", "command line", "--do 1") });

		Assert.Equal(
			new[] { "command line: --do 1: 'zed' is not a character of the roster, which has: hero, abe, bea." },
			Validate(preset));
	}

	[Fact]
	public void Validate_WithoutACatalogueARosterItemsOrGroups_IsRefused()
	{
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.Validate(null, Roster, Items, Groups.Contains));
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.Validate(Catalogue, null, Items, Groups.Contains));
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.Validate(Catalogue, Roster, null, Groups.Contains));
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.Validate(Catalogue, Roster, Items, null));
	}

	[Fact]
	public void AValidPresetOverTheRealParty_AppliesWithNoRefusal()
	{
		// The whole path a preset takes in the game, with PartyState instead of the stand-in.
		PartyState party = TestRoster.Party("abe", "bea");
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'do': ['recruit abe', 'recruit bea', 'dismiss abe'] }");

		Assert.Empty(Validate(preset, party.Roster));
		Assert.Empty(preset.Apply(new DialogueContext(new DecisionState(Catalogue), party)));

		Assert.Equal(new[] { TestRoster.Hero, "bea" }, party.Members);
	}

	// --- The fight, the seed, the health, the mana and the items (#107) ---

	[Fact]
	public void Read_TakesTheFightTheSeedThePartyAndTheItems_InOrder()
	{
		DebugPreset preset = Read(@"{ 'format': 1, 'description': 'd', 'fight': 'test_group', 'seed': 1234,
			'party': { 'hero': { 'hp': 3, 'mp': 0 }, 'abe': { 'mp': 2 } },
			'items': { 'potion': 0, 'bomb': 5 } }");

		Assert.Equal("test_group", preset.Fight);
		Assert.Equal(1234, preset.Seed);
		Assert.Equal(
			new[] { new PresetStats("test.json: party hero", "hero", 3, 0), new PresetStats("test.json: party abe", "abe", null, 2) },
			preset.Party);
		Assert.Equal(
			new[] { new PresetItem("test.json: items potion", "potion", 0), new PresetItem("test.json: items bomb", "bomb", 5) },
			preset.Items);
	}

	[Fact]
	public void Read_WithoutThem_HasNoFightNoSeedAndSetsNothing()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd' }");

		Assert.Null(preset.Fight);
		Assert.Null(preset.Seed);
		Assert.Empty(preset.Party);
		Assert.Empty(preset.Items);
	}

	[Theory]
	[InlineData("0", 0)]
	[InlineData("2147483647", int.MaxValue)]
	public void Read_TakesASeed_FromZeroToTheLargestTheGamePrints(string seed, int expected)
	{
		Assert.Equal(expected, Read($"{{ 'format': 1, 'description': 'd', 'seed': {seed} }}").Seed);
	}

	[Theory]
	[InlineData("'fight': 'Demo Wall'", "test.json: 'fight' is 'Demo Wall', which is not a group's id: lowercase letters, digits and underscores, starting with a letter, such as 'demo_patrol'.")]
	[InlineData("'fight': '../Characters/demo_hero'", "test.json: 'fight' is '../Characters/demo_hero', which is not a group's id: lowercase letters, digits and underscores, starting with a letter, such as 'demo_patrol'.")]
	[InlineData("'fight': 3", "test.json: 'fight' should be text, but it is a number.")]
	[InlineData("'seed': -1", "test.json: 'seed' is -1, but seeds are whole numbers from 0 to 2147483647.")]
	[InlineData("'seed': 2147483648", "test.json: 'seed' should be a whole number, but it is 2147483648.")]
	[InlineData("'seed': '7'", "test.json: 'seed' should be a whole number, but it is text.")]
	[InlineData("'party': ['hero']", "test.json: party: expected an object, but found a list.")]
	[InlineData("'party': { 'hero': 3 }", "test.json: party hero: expected an object, but found a number.")]
	[InlineData("'party': { 'hero': { } }", "test.json: party hero: sets neither 'hp' nor 'mp'; leave the character out instead.")]
	[InlineData("'party': { 'hero': { 'hp': 3, 'xp': 2 } }", "test.json: party hero: unknown property 'xp'; the ones allowed here are 'hp', 'mp'.")]
	[InlineData("'party': { 'hero': { 'hp': 3, 'hp': 4 } }", "test.json: party hero: 'hp' appears twice.")]
	[InlineData("'party': { 'hero': { 'mp': 1.5 } }", "test.json: party hero: 'mp' should be a whole number, but it is 1.5.")]
	[InlineData("'party': { 'hero': { 'hp': 1 }, 'hero': { 'mp': 1 } }", "test.json: party: 'hero' appears twice.")]
	[InlineData("'items': 3", "test.json: items: expected an object, but found a number.")]
	[InlineData("'items': { 'potion': 'two' }", "test.json: items potion: 'potion' should be a whole number, but it is text.")]
	[InlineData("'items': { 'potion': 1, 'potion': 2 }", "test.json: items: 'potion' appears twice.")]
	public void Read_RejectsAMalformedFightSeedPartyOrItems_SayingWhere(string property, string expected)
	{
		DataFileException error = Assert.Throws<DataFileException>(() => Read($"{{ 'format': 1, 'description': 'd', {property} }}"));

		Assert.Equal(expected, error.Message);
	}

	[Fact]
	public void Then_TakesTheLaterFightAndSeed_WhereItGivesThem_AndSetsItsValuesAfter()
	{
		DebugPreset file = Read("{ 'format': 1, 'description': 'd', 'fight': 'test_group', 'seed': 1, 'party': { 'hero': { 'hp': 3 } }, 'items': { 'potion': 1 } }");
		var later = new DebugPreset(null, null, Array.Empty<PresetEffect>(), seed: 2, party: new[] { new PresetStats("later", "hero", 4, null) }, items: new[] { new PresetItem("later", "potion", 0) });

		DebugPreset both = file.Then(later);

		Assert.Equal("test_group", both.Fight);
		Assert.Equal(2, both.Seed);
		Assert.Equal(new[] { "test.json: party hero", "later" }, both.Party.Select(stats => stats.Source));
		Assert.Equal(new[] { "test.json: items potion", "later" }, both.Items.Select(item => item.Source));
		Assert.Equal("other", file.Then(new DebugPreset(null, null, Array.Empty<PresetEffect>(), fight: "other")).Fight);
	}

	[Fact]
	public void Validate_AcceptsTheRostersCharacters_TheCataloguesItems_AndAGroupThatExists()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'fight': 'test_group', 'party': { 'hero': { 'hp': 1 }, 'bea': { 'mp': 0 } }, 'items': { 'bomb': 2 } }");

		Assert.Empty(Validate(preset));
	}

	[Fact]
	public void Validate_ReportsEveryUnknownCharacterItemAndGroup()
	{
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'fight': 'test_wall', 'party': { 'zed': { 'hp': 1 }, 'hero': { 'hp': 1 } }, 'items': { 'potion': 1, 'elixir': 1 } }");

		Assert.Equal(
			new[]
			{
				"test.json: party zed: 'zed' is not a character of the roster, which has: hero, abe, bea.",
				"test.json: items elixir: 'elixir' is not an item of the catalogue, which has: potion, bomb.",
				"'fight' asks for the group 'test_wall', and there is no such group."
			},
			Validate(preset));
	}

	[Fact]
	public void ApplyPartyAndItems_SetsThemInTheStartingWorld_AndLeavesTheRest()
	{
		PartyState party = TestRoster.Party("abe", "bea");
		InventoryState inventory = AnInventory();
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'world': 'fantasy', 'party': { 'hero': { 'hp': 3, 'mp': 0 }, 'bea': { 'mp': 4 } }, 'items': { 'potion': 0, 'bomb': 5 } }");

		Assert.Empty(preset.ApplyPartyAndItems(party, inventory));

		Assert.Equal((3, 0), (party.ProgressOf(TestRoster.Hero, World.Fantasy).HealthPoints, party.ProgressOf(TestRoster.Hero, World.Fantasy).ManaPoints));
		Assert.Equal((20, 4), (party.ProgressOf("bea", World.Fantasy).HealthPoints, party.ProgressOf("bea", World.Fantasy).ManaPoints));
		Assert.Equal((30, 6), (party.ProgressOf(TestRoster.Hero, World.Nightmare).HealthPoints, party.ProgressOf(TestRoster.Hero, World.Nightmare).ManaPoints));
		Assert.Equal((0, 5), (inventory.CountOf(World.Fantasy, "potion"), inventory.CountOf(World.Fantasy, "bomb")));
		Assert.Equal(1, inventory.CountOf(World.Nightmare, "potion"));
	}

	[Fact]
	public void ApplyPartyAndItems_TakesTheEdges_NoHealthIncluded()
	{
		// No health at all starts the character knocked out: how a fight with nobody standing is tried.
		PartyState party = TestRoster.Party();
		InventoryState inventory = AnInventory();
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'world': 'nightmare', 'party': { 'hero': { 'hp': 0, 'mp': 6 } }, 'items': { 'potion': 99 } }");

		Assert.Empty(preset.ApplyPartyAndItems(party, inventory));

		Assert.Equal((0, 6), (party.ProgressOf(TestRoster.Hero, World.Nightmare).HealthPoints, party.ProgressOf(TestRoster.Hero, World.Nightmare).ManaPoints));
		Assert.Equal(99, inventory.CountOf(World.Nightmare, "potion"));
	}

	[Fact]
	public void ApplyPartyAndItems_ReportsEveryValueOutOfRange_AndChangesNothing()
	{
		PartyState party = TestRoster.Party("abe");
		InventoryState inventory = AnInventory();
		PartySnapshot before = party.TakeSnapshot();
		DebugPreset preset = Read(@"{ 'format': 1, 'description': 'd', 'world': 'fantasy',
			'party': { 'hero': { 'hp': 21, 'mp': 10 }, 'abe': { 'hp': -1, 'mp': 11 } },
			'items': { 'potion': 100, 'bomb': -1 } }");

		Assert.Equal(
			new[]
			{
				"test.json: party hero: 'hp' is 21, but 'hero' has from 0 to 20 in the Fantasy world, at level 1.",
				"test.json: party abe: 'hp' is -1, but 'abe' has from 0 to 20 in the Fantasy world, at level 1.",
				"test.json: party abe: 'mp' is 11, but 'abe' has from 0 to 10 in the Fantasy world, at level 1.",
				"test.json: items potion: 100 is not a count; a world holds from 0 to 99 of an item.",
				"test.json: items bomb: -1 is not a count; a world holds from 0 to 99 of an item."
			},
			preset.ApplyPartyAndItems(party, inventory));

		// The hero's mana and nothing else was in range, and it was not set either.
		Assert.Equal(before.Progress, party.TakeSnapshot().Progress);
		Assert.Equal(2, inventory.CountOf(World.Fantasy, "potion"));
	}

	[Fact]
	public void ApplyPartyAndItems_ChecksAgainstTheMostOfTheStartingWorld()
	{
		// 25 fits the Nightmare world's 30, not the Fantasy world's 20; the Real world has no mana.
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'party': { 'hero': { 'hp': 25, 'mp': 1 } } }");

		Assert.Empty(preset.Then(new DebugPreset(World.Nightmare, null, Array.Empty<PresetEffect>())).ApplyPartyAndItems(TestRoster.Party(), AnInventory()));
		Assert.Equal(
			new[] { "test.json: party hero: 'hp' is 25, but 'hero' has from 0 to 20 in the Fantasy world, at level 1." },
			preset.Then(new DebugPreset(World.Fantasy, null, Array.Empty<PresetEffect>())).ApplyPartyAndItems(TestRoster.Party(), AnInventory()));
		Assert.Equal(
			new[] { "test.json: party hero: 'mp' is 1, but 'hero' has from 0 to 0 in the Real world, at level 12." },
			preset.ApplyPartyAndItems(TestRoster.Party(), AnInventory()));
	}

	[Fact]
	public void ApplyPartyAndItems_ChecksAgainstTheLevelThePartyHasThen()
	{
		// At level 2 the Fantasy world gives 25 health points.
		PartyState party = TestRoster.Party();
		party.Award(World.Fantasy, 10);
		DebugPreset preset = Read("{ 'format': 1, 'description': 'd', 'world': 'fantasy', 'party': { 'hero': { 'hp': 25 } } }");

		Assert.Empty(preset.ApplyPartyAndItems(party, AnInventory()));
		Assert.Equal(25, party.ProgressOf(TestRoster.Hero, World.Fantasy).HealthPoints);
	}

	[Fact]
	public void ApplyPartyAndItems_WithoutAPartyOrAnInventory_IsRefused()
	{
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.ApplyPartyAndItems(null, AnInventory()));
		Assert.Throws<ArgumentNullException>(() => DebugPreset.None.ApplyPartyAndItems(TestRoster.Party(), null));
	}

	[Fact]
	public void New_RejectsANegativeSeed_AGroupThatIsNotAnId_AndEmptyEntries()
	{
		PresetEffect[] none = Array.Empty<PresetEffect>();

		Assert.Throws<ArgumentOutOfRangeException>(() => new DebugPreset(null, null, none, seed: -1));
		Assert.Throws<ArgumentException>(() => new DebugPreset(null, null, none, fight: "Demo Wall"));
		Assert.Throws<ArgumentException>(() => new DebugPreset(null, null, new PresetEffect[] { null }));
		Assert.Throws<ArgumentException>(() => new DebugPreset(null, null, none, party: new PresetStats[] { null }));
		Assert.Throws<ArgumentException>(() => new DebugPreset(null, null, none, items: new PresetItem[] { null }));
	}
}
