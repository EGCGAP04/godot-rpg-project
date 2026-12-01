using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="DefeatRules"/>: which outcome a defeat has in each world, and what of
/// the party goes back to how it was on entering the world.
/// </summary>
/// <remarks>
/// The numbers are <see cref="TestRoster"/>'s. In the Fantasy world a character has 20
/// health points and 10 mana points at level 1, and 5 and 2 more per level; level 2 costs
/// 10. In the Nightmare world: 30 and 6, and 10 and 3 more per level; level 2 costs 100.
/// </remarks>
public class DefeatRulesTests
{
	private const string Hero = TestRoster.Hero;

	private static CharacterProgress Progress(int level, long experience, int healthPoints, int manaPoints) =>
		new(new LevelProgress(level, experience), healthPoints, manaPoints);

	public static IEnumerable<object[]> EveryWorld() => Enum.GetValues<World>().Select(world => new object[] { world });

	public static IEnumerable<object[]> EveryOutcome() => Enum.GetValues<DefeatOutcome>().Select(outcome => new object[] { outcome });

	/// <summary>
	/// The hero and Abe in the party, Bea out of it, entering a world with everyone full, and
	/// a visit afterwards: experience in the Fantasy and Nightmare worlds, wounds in both,
	/// and Bea recruited.
	/// </summary>
	private static (PartyState Party, PartySnapshot Entry) AVisit()
	{
		PartyState party = TestRoster.Party("abe", "bea");
		party.Recruit("abe");
		PartySnapshot entry = party.TakeSnapshot();

		party.Award(World.Fantasy, 13);
		party.SetHealthPoints(Hero, World.Fantasy, 4);
		party.SetManaPoints("abe", World.Fantasy, 1);
		party.SetHealthPoints("bea", World.Fantasy, 2);
		party.Award(World.Nightmare, 150);
		party.SetHealthPoints(Hero, World.Nightmare, 7);
		party.Recruit("bea");

		return (party, entry);
	}

	// --- Which outcome ---

	[Theory]
	[InlineData(World.Real, DefeatOutcome.GameOver)]
	[InlineData(World.Fantasy, DefeatOutcome.GameOver)]
	[InlineData(World.Nightmare, DefeatOutcome.RestartLevel)]
	public void EachWorld_HasItsOutcome(World world, DefeatOutcome expected)
	{
		Assert.Equal(expected, DefeatRules.For(world));
	}

	[Theory]
	[MemberData(nameof(EveryWorld))]
	public void EveryWorld_HasAnOutcome(World world)
	{
		Assert.True(Enum.IsDefined(DefeatRules.For(world)));
	}

	[Theory]
	[InlineData(DefeatOutcome.GameOver, false)]
	[InlineData(DefeatOutcome.RestartLevel, true)]
	public void OnlyRestartingTheLevel_KeepsTheExperience(DefeatOutcome outcome, bool expected)
	{
		Assert.Equal(expected, DefeatRules.KeepsTheExperience(outcome));
	}

	[Theory]
	[MemberData(nameof(EveryOutcome))]
	public void EveryOutcome_SaysWhetherItKeepsTheExperience(DefeatOutcome outcome)
	{
		// Throws for an outcome the switch does not know.
		DefeatRules.KeepsTheExperience(outcome);
	}

	[Fact]
	public void WhatIsNotInTheEnums_IsRefused()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => DefeatRules.For((World)99));
		Assert.Throws<ArgumentOutOfRangeException>(() => DefeatRules.KeepsTheExperience((DefeatOutcome)99));
	}

	// --- What goes back ---

	[Fact]
	public void AGameOver_GivesTheWorldBackAsItWasEntered_ExperienceIncluded()
	{
		(PartyState party, PartySnapshot entry) = AVisit();

		PartySnapshot restored = DefeatRules.Restoring(party, entry, World.Fantasy, DefeatOutcome.GameOver);
		party.Restore(restored);

		foreach (string id in new[] { Hero, "abe", "bea" })
			Assert.Equal(Progress(1, 0, 20, 10), party.ProgressOf(id, World.Fantasy));
	}

	[Fact]
	public void RestartingTheLevel_GivesBackTheHealthAndMana_AndKeepsTheExperience()
	{
		(PartyState party, PartySnapshot entry) = AVisit();

		party.Restore(DefeatRules.Restoring(party, entry, World.Nightmare, DefeatOutcome.RestartLevel));

		// Level 2 with 50 over, from the visit's 150; entered full, so full for level 2 (40 and 9).
		Assert.Equal(Progress(2, 50, 40, 9), party.ProgressOf(Hero, World.Nightmare));
		Assert.Equal(Progress(2, 50, 40, 9), party.ProgressOf("abe", World.Nightmare));
		Assert.Equal(Progress(1, 0, 30, 6), party.ProgressOf("bea", World.Nightmare));
	}

	[Fact]
	public void RestartingTheLevel_AfterEnteringHurtAndLevellingUp_KeepsWhatWasEnteredWith()
	{
		// Entered below full (e.g. a debug preset or a visit that starts hurt) and reached level 2:
		// the level is kept, and the reload does not heal past what was entered with.
		PartyState party = TestRoster.Party();
		party.SetHealthPoints(Hero, World.Nightmare, 10);
		party.SetManaPoints(Hero, World.Nightmare, 2);
		PartySnapshot entry = party.TakeSnapshot();

		party.Award(World.Nightmare, 150);
		party.SetHealthPoints(Hero, World.Nightmare, 1);
		party.SetManaPoints(Hero, World.Nightmare, 1);

		party.Restore(DefeatRules.Restoring(party, entry, World.Nightmare, DefeatOutcome.RestartLevel));

		Assert.Equal(Progress(2, 50, 10, 2), party.ProgressOf(Hero, World.Nightmare));
	}

	[Fact]
	public void RestartingTheLevel_HandlesHealthAndManaIndependently_WhenOnlyOneWasFullOnEntry()
	{
		// Entered with full health (30/30) and spent mana (2/6), then reached level 2 (40 and 9).
		PartyState party = TestRoster.Party();
		party.SetManaPoints(Hero, World.Nightmare, 2);
		PartySnapshot entry = party.TakeSnapshot();

		party.Award(World.Nightmare, 150);
		party.SetHealthPoints(Hero, World.Nightmare, 1);
		party.SetManaPoints(Hero, World.Nightmare, 1);

		party.Restore(DefeatRules.Restoring(party, entry, World.Nightmare, DefeatOutcome.RestartLevel));

		Assert.Equal(Progress(2, 50, 40, 2), party.ProgressOf(Hero, World.Nightmare));
	}

	[Theory]
	[MemberData(nameof(EveryOutcome))]
	public void TheMembers_AndTheOtherWorlds_StayAsTheyAreNow(DefeatOutcome outcome)
	{
		(PartyState party, PartySnapshot entry) = AVisit();
		PartySnapshot now = party.TakeSnapshot();

		PartySnapshot restored = DefeatRules.Restoring(party, entry, World.Fantasy, outcome);

		Assert.Equal(now.Members, restored.Members);
		Assert.Equal(
			now.Progress.Where(record => record.World != World.Fantasy),
			restored.Progress.Where(record => record.World != World.Fantasy));
	}

	[Theory]
	[MemberData(nameof(EveryOutcome))]
	public void WhatWasEnteredWith_ComesBack_EvenBelowTheMost(DefeatOutcome outcome)
	{
		// A preset that started the run hurt: the reload does not heal.
		PartyState party = TestRoster.Party();
		party.SetHealthPoints(Hero, World.Fantasy, 3);
		party.SetManaPoints(Hero, World.Fantasy, 0);
		PartySnapshot entry = party.TakeSnapshot();
		party.SetHealthPoints(Hero, World.Fantasy, 1);
		party.SetManaPoints(Hero, World.Fantasy, 1);

		party.Restore(DefeatRules.Restoring(party, entry, World.Fantasy, outcome));

		Assert.Equal(Progress(1, 0, 3, 0), party.ProgressOf(Hero, World.Fantasy));
	}

	[Fact]
	public void ALevelForcedLowerDuringTheVisit_CutsWhatWasEnteredWith_ToWhatItGives()
	{
		// Entered at level 2, full (25 and 12); the debug overlay forced level 1 afterwards.
		PartyState party = TestRoster.Party();
		party.Award(World.Fantasy, 10);
		party.HealEveryone(World.Fantasy);
		PartySnapshot entry = party.TakeSnapshot();
		party.Restore(PartyEdits.WithLevel(party.TakeSnapshot(), party.Roster, Hero, World.Fantasy, 1));

		PartySnapshot restored = DefeatRules.Restoring(party, entry, World.Fantasy, DefeatOutcome.RestartLevel);
		party.Restore(restored);

		Assert.Equal(Progress(1, 0, 20, 10), party.ProgressOf(Hero, World.Fantasy));
	}

	[Fact]
	public void ALevelForcedLowerDuringTheVisit_CutsHurtEntryAboveTheNewMost_ToWhatItGives()
	{
		// Entered at level 2, hurt (22/25 and 11/12), still above level 1's most (20 and 10).
		PartyState party = TestRoster.Party();
		party.Award(World.Fantasy, 10);
		party.SetHealthPoints(Hero, World.Fantasy, 22);
		party.SetManaPoints(Hero, World.Fantasy, 11);
		PartySnapshot entry = party.TakeSnapshot();
		party.Restore(PartyEdits.WithLevel(party.TakeSnapshot(), party.Roster, Hero, World.Fantasy, 1));

		PartySnapshot restored = DefeatRules.Restoring(party, entry, World.Fantasy, DefeatOutcome.RestartLevel);
		party.Restore(restored);

		Assert.Equal(Progress(1, 0, 20, 10), party.ProgressOf(Hero, World.Fantasy));
	}

	[Fact]
	public void Restoring_ChangesNothingInTheParty()
	{
		(PartyState party, PartySnapshot entry) = AVisit();
		PartySnapshot before = party.TakeSnapshot();
		var changes = new List<string>();
		party.ProgressChanged += (id, _) => changes.Add(id);
		party.MembersChanged += () => changes.Add("members");

		DefeatRules.Restoring(party, entry, World.Fantasy, DefeatOutcome.GameOver);

		Assert.Empty(changes);
		Assert.Equal(before.Progress, party.TakeSnapshot().Progress);
	}

	// --- What is refused ---

	[Fact]
	public void WhatIsMissing_IsRefused()
	{
		(PartyState party, PartySnapshot entry) = AVisit();

		Assert.Throws<ArgumentNullException>(() => DefeatRules.Restoring(null, entry, World.Fantasy, DefeatOutcome.GameOver));
		Assert.Throws<ArgumentNullException>(() => DefeatRules.Restoring(party, null, World.Fantasy, DefeatOutcome.GameOver));
		Assert.Throws<ArgumentException>(() => DefeatRules.Restoring(party, entry with { Progress = null }, World.Fantasy, DefeatOutcome.GameOver));
		Assert.Throws<ArgumentException>(() => DefeatRules.Restoring(party, entry with { Progress = new ProgressRecord[] { null } }, World.Fantasy, DefeatOutcome.GameOver));
	}

	[Fact]
	public void AnEntryWithoutACharacterInThatWorld_IsRefused()
	{
		(PartyState party, PartySnapshot entry) = AVisit();
		PartySnapshot withoutBea = entry with { Progress = entry.Progress.Where(record => !(record.Id == "bea" && record.World == World.Fantasy)).ToArray() };

		var exception = Assert.Throws<ArgumentException>(() => DefeatRules.Restoring(party, withoutBea, World.Fantasy, DefeatOutcome.GameOver));

		Assert.Contains("'bea'", exception.Message);

		// Another world's gap does not matter: only the world of the defeat goes back.
		DefeatRules.Restoring(party, withoutBea, World.Nightmare, DefeatOutcome.RestartLevel);
	}

	[Fact]
	public void AWorldOrAnOutcomeOutsideTheEnums_IsRefused()
	{
		(PartyState party, PartySnapshot entry) = AVisit();

		Assert.Throws<ArgumentOutOfRangeException>(() => DefeatRules.Restoring(party, entry, (World)99, DefeatOutcome.GameOver));
		Assert.Throws<ArgumentOutOfRangeException>(() => DefeatRules.Restoring(party, entry, World.Fantasy, (DefeatOutcome)99));
	}
}
