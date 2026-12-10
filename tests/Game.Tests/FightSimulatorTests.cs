using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static GodotRPGProject.Tests.TestRoster;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="FightSimulator"/>: the fight it runs is the one the game plays from
/// the same seed, nothing that happens in it is lost, and one that goes on for ever is cut.
/// </summary>
/// <remarks>
/// The dice are real here, with seeds written down, so every fight is always the same one.
/// What is checked is never how often something happens.
/// </remarks>
public class FightSimulatorTests
{
	/// <summary>An enemy nobody downs in a few rounds, that does 1 health point at most a round.</summary>
	private static readonly EncounterValues Endless = TestGame.Group("endless", cannotFlee: false, ("wall", TestTuning.Stats(healthPoints: 1000)));

	/// <summary>Two enemies who hurt, and go down in some rounds.</summary>
	private static readonly EncounterValues Pair = TestGame.Group("pair", cannotFlee: true, ("fast", TestTuning.Stats(healthPoints: 12, attackDamage: 3, agility: 9, hitRate: 90)), ("slow", TestTuning.Stats(healthPoints: 12, attackDamage: 5, hitRate: 90)));

	/// <summary>An enemy who downs the protagonist with a hit, before they act.</summary>
	private static readonly EncounterValues Deadly = TestGame.Group("deadly", cannotFlee: false, ("giant", TestTuning.Stats(healthPoints: 1000, attackDamage: 900, agility: 9, hitRate: 100)));

	private static readonly LoadedGame Game = TestGame.With(Endless, Pair, Deadly);

	private static FightCase Case(EncounterValues group, params string[] others) =>
		FightCase.For(Game, group.Id, World.Fantasy, others.Prepend(Hero).ToArray(), 1);

	/// <summary>Attacks, and writes down what it saw each time it was asked.</summary>
	private sealed class WatchingStrategy : IPartyStrategy
	{
		public List<(int Round, bool CanFlee, string Items)> Asked { get; } = new();

		public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight)
		{
			Assert.Equal(CombatStep.AwaitingOrders, fight.Step);
			Asked.Add((fight.Round, fight.CanFlee, string.Join(" ", fight.Items.Select(carried => $"{carried.Item.Id}:{carried.Count}"))));
			return new AttackStrategy().OrdersFor(fight);
		}
	}

	private sealed class FleeingStrategy : IPartyStrategy
	{
		public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight) => new[] { new FleeOrder(fight.MembersToOrder[0]) };
	}

	// A record compares a list inside it by reference, and a round's turn order is one.
	private static string[] Told(IEnumerable<CombatEvent> events) =>
		events.Select(each => each is RoundStarted round ? $"Round {round.Round}: {string.Join(", ", round.TurnOrder)}" : each.ToString()).ToArray();

	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	[InlineData(3)]
	public void AFight_IsTheOneTheGamePlaysFromThatSeed(int seed)
	{
		FightCase fightCase = Case(Pair, "abe", "bea");
		SimulatedFight simulated = new FightSimulator(Game, 200).Run(fightCase, new AttackStrategy(), seed);

		// The same fight driven by hand, as the combat screen drives it: from the game's
		// dice, and with the events taken once it is over.
		CombatLineup lineup = fightCase.Lineup;
		CombatRunner byHand = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: false, new StatFormulas(Game.StatTuning), Game.CombatTuning, new SeededCombatRandom(seed));

		while (byHand.Step != CombatStep.Finished)
		{
			if (byHand.Step == CombatStep.EnemyAttackPending)
				byHand.AnswerEnemyAttack(byHand.PendingAttack.Result.Damage);
			else
				byHand.SubmitOrders(byHand.MembersToOrder.Select(member => new AttackOrder(member, byHand.Enemies.First(enemy => enemy.HealthPoints > 0).Id)));
		}

		Assert.Equal(Told(byHand.TakeEvents()), Told(simulated.Events));
		Assert.Equal(byHand.Round, simulated.Rounds);
		Assert.Equal(seed, simulated.Seed);
		Assert.Same(fightCase, simulated.Case);
		Assert.Equal(byHand.Party.Select(member => Math.Max(1, member.HealthPoints)), simulated.Aftermath.Members.Select(member => member.HealthPoints));
	}

	[Fact]
	public void AFight_IsWonWhenTheEnemiesGoDown()
	{
		SimulatedFight fight = new FightSimulator(Game, 200).Run(Case(Pair, "abe", "bea", "cid"), new AttackStrategy(), seed: 1);

		Assert.Equal(FightEnding.Won, fight.Ending);
		Assert.Equal(CombatResult.Won, fight.Aftermath.Result);
		Assert.Equal(new FightEnded(CombatResult.Won), fight.Events[^1]);
	}

	[Fact]
	public void AFight_IsLostWhenThePartyGoesDown_HitByTheWholeDamage()
	{
		SimulatedFight fight = new FightSimulator(Game, 200).Run(Case(Deadly), new AttackStrategy(), seed: 1);

		Assert.Equal((FightEnding.Lost, 1), (fight.Ending, fight.Rounds));
		Assert.True(fight.Aftermath.IsTotalDefeat);

		AttackResolved hit = Assert.Single(fight.Events.OfType<AttackResolved>());
		Assert.True(hit.Result.Damage > 800);
		Assert.Equal(hit.Result.Damage, hit.DamageTaken);
	}

	[Fact]
	public void AFightThatDoesNotEnd_IsCutAtItsLastRound_NeitherWonNorLost()
	{
		var strategy = new WatchingStrategy();
		SimulatedFight fight = new FightSimulator(Game, 5).Run(Case(Endless), strategy, seed: 1);

		Assert.Equal((FightEnding.TimedOut, 5), (fight.Ending, fight.Rounds));
		Assert.Null(fight.Aftermath);

		// The five rounds were fought whole, and no sixth one started.
		Assert.Equal(new[] { 1, 2, 3, 4, 5 }, strategy.Asked.Select(asked => asked.Round));
		Assert.Equal(new[] { 1, 2, 3, 4, 5 }, fight.Events.OfType<RoundStarted>().Select(round => round.Round));
		Assert.Equal(10, fight.Events.OfType<AttackResolved>().Count());
		Assert.DoesNotContain(fight.Events, each => each is FightEnded);
	}

	[Fact]
	public void AFightThatEndsInItsLastRound_IsNotCut()
	{
		FightCase fightCase = Case(Pair, "abe", "bea", "cid");
		SimulatedFight free = new FightSimulator(Game, 200).Run(fightCase, new AttackStrategy(), seed: 1);
		Assert.True(free.Rounds > 1);

		SimulatedFight justEnough = new FightSimulator(Game, free.Rounds).Run(fightCase, new AttackStrategy(), seed: 1);
		SimulatedFight oneShort = new FightSimulator(Game, free.Rounds - 1).Run(fightCase, new AttackStrategy(), seed: 1);

		Assert.Equal((FightEnding.Won, free.Rounds), (justEnough.Ending, justEnough.Rounds));
		Assert.Equal((FightEnding.TimedOut, free.Rounds - 1), (oneShort.Ending, oneShort.Rounds));
	}

	[Fact]
	public void TheStrategy_SeesTheItemsCarried_AndWhetherTheGroupCanBeFled()
	{
		var fromEndless = new WatchingStrategy();
		new FightSimulator(Game, 1).Run(Case(Endless), fromEndless, seed: 1);
		Assert.Equal((1, true, "potion:2 bomb:1"), Assert.Single(fromEndless.Asked));

		var fromPair = new WatchingStrategy();
		new FightSimulator(Game, 1).Run(Case(Pair), fromPair, seed: 1);
		Assert.False(Assert.Single(fromPair.Asked).CanFlee);
	}

	[Fact]
	public void ACase_IsTheSameAfterAFight()
	{
		FightCase fightCase = Case(Pair, "abe");
		var simulator = new FightSimulator(Game, 200);
		SimulatedFight first = simulator.Run(fightCase, new AttackStrategy(), seed: 4);
		simulator.Run(fightCase, new AttackStrategy(), seed: 5);

		Assert.Equal(Told(first.Events), Told(simulator.Run(fightCase, new AttackStrategy(), seed: 4).Events));
		Assert.All(fightCase.Lineup.Party, member => Assert.Equal(20, member.HealthPoints));
	}

	[Fact]
	public void AFlight_IsRefused_InsteadOfCountedAsAnotherEnding()
	{
		// The party gets away from this group half of the times it tries, and with this seed it does.
		Assert.Contains("Fled", Assert.Throws<InvalidOperationException>(() => new FightSimulator(Game, 200).Run(Case(Endless), new FleeingStrategy(), seed: 1)).Message);
	}

	[Fact]
	public void AFight_IsGivenARoundAtLeast()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new FightSimulator(Game, 0));
	}
}
