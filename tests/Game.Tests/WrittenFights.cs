using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Simulated fights written by hand, for the tests of what the simulator says about them: the
/// sums can be worked out on paper.
/// </summary>
internal static class WrittenFights
{
	private static readonly CombatantId Hero = CombatantId.Party(0);
	private static readonly CombatantId Foe = CombatantId.Enemy(0);

	/// <summary>The game of <see cref="TestGame"/> with one group, <see cref="TestFights.Foe"/>.</summary>
	public static readonly LoadedGame Game = TestGame.With(TestFights.Foe());

	/// <summary>
	/// The hero, abe and bea at level 1 against the foe, in the Fantasy world: 20 health points
	/// each, 60 in all, and 3 items, 2 potions and a bomb.
	/// </summary>
	public static readonly FightCase Case = FightCase.For(Game, "test_foe", World.Fantasy, new[] { TestRoster.Hero, "abe", "bea" }, 1);

	/// <summary>A hit of the party on the foe, or of the foe on the hero.</summary>
	public static AttackResolved Hit(CombatSide by, AttackResult result) =>
		by == CombatSide.Party ? new(Hero, Foe, result, result.Damage, HealthAfter: 5) : new(Foe, Hero, result, result.Damage, HealthAfter: 5);

	/// <summary>
	/// A win the party leaves with bea knocked out and the bomb spent: 41 health points of 60,
	/// and 2 items of 3. The rounds, the seed and the events are whatever the test says.
	/// </summary>
	public static SimulatedFight AHardWin(int seed, int rounds, params CombatEvent[] events) =>
		AWin(seed, rounds, events, new ItemOrder(Hero, "bomb", null), dodged: false);

	/// <summary>A win with nobody hurt and nothing spent: 60 health points of 60, and 3 items of 3.</summary>
	public static SimulatedFight AnEasyWin(int seed, int rounds, params CombatEvent[] events) =>
		AWin(seed, rounds, events, new AttackOrder(Hero, Foe), dodged: true);

	public static SimulatedFight ALoss(int seed, int rounds, params CombatEvent[] events) => new(Case, seed, FightEnding.Lost, rounds, events, Aftermath: null);

	public static SimulatedFight ATimeout(int seed, int rounds, params CombatEvent[] events) => new(Case, seed, FightEnding.TimedOut, rounds, events, Aftermath: null);

	public static FightTally Tally(params SimulatedFight[] fights)
	{
		var tally = new FightTally();

		foreach (SimulatedFight fight in fights)
			tally.Add(fight);

		return tally;
	}

	/// <summary>The foe goes first, at bea, and the hero ends the fight right after.</summary>
	private static SimulatedFight AWin(int seed, int rounds, IReadOnlyList<CombatEvent> events, CombatOrder heros, bool dodged)
	{
		CombatLineup lineup = Case.Lineup;
		var dice = new ScriptedCombatRandom();
		dice.Index(0, among: 3).Index(0, among: 2); // The members tie, and stay in order.
		dice.Index(2, among: 3).Hit();
		dice.Hit();

		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), dice);
		runner.SubmitOrders(new[] { heros, new AttackOrder(CombatantId.Party(1), Foe), new AttackOrder(CombatantId.Party(2), Foe) });
		runner.AnswerEnemyAttack(dodged ? 0 : runner.PendingAttack.Result.Damage);

		Assert.Equal(CombatResult.Won, runner.Result);
		dice.RequireUsedUp();
		return new SimulatedFight(Case, seed, FightEnding.Won, rounds, events, CombatAftermath.Of(lineup, runner));
	}
}
