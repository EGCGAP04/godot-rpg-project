using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="PartyStrategies"/>, and whole fights with each strategy: that the
/// game's rules take what it orders, and that the fight's seed alone repeats it.
/// </summary>
public class PartyStrategiesTests
{
	public static TheoryData<string> Names => new(PartyStrategies.Names);

	private static string[] Told(SimulatedFight fight) =>
		fight.Events.Select(each => each is RoundStarted round ? $"Round {round.Round}: {string.Join(", ", round.TurnOrder)}" : each.ToString()).ToArray();

	[Fact]
	public void EachName_IsItsStrategy()
	{
		LoadedGame game = TestGame.With(TestFights.Foe());

		Assert.Equal(
			new[] { typeof(AttackStrategy), typeof(SensibleStrategy), typeof(RandomStrategy) },
			PartyStrategies.Names.Select(name => PartyStrategies.For(name, game, fightSeed: 1).GetType()));
		Assert.Equal(new[] { "attack", "sensible", "random" }, PartyStrategies.Names);
	}

	[Fact]
	public void AnotherName_IsRefused_NamingTheOnesThereAre()
	{
		string refusal = Assert.Throws<ArgumentException>(() => PartyStrategies.For("wise", TestGame.With(TestFights.Foe()), 1)).Message;

		Assert.Equal("There is no strategy called 'wise'. There are: attack, sensible, random.", refusal);
	}

	[Theory]
	[MemberData(nameof(Names))]
	public void TheSeedOfAFight_RepeatsIt(string name)
	{
		LoadedGame game = LoadedGame.Load();
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();
		var simulator = new FightSimulator(game, 200);

		// Over every group of the game, so each strategy meets its skills and its items. A
		// strategy that ordered what the menu does not offer would throw here.
		foreach (string group in game.Encounters.Keys)
		{
			FightCase fightCase = FightCase.For(game, group, World.Fantasy, everyone, 1);

			foreach (int seed in FightSeeds.Of(1, 20))
				Assert.Equal(Told(Run(seed)), Told(Run(seed)));

			SimulatedFight Run(int seed) => simulator.Run(fightCase, PartyStrategies.For(name, game, seed), seed);
		}
	}

	[Fact]
	public void TwoFights_AreNotPlayedAlikeAtRandom()
	{
		LoadedGame game = TestGame.With(TestFights.Pursuer());
		FightCase fightCase = FightCase.For(game, "test_pursuer", World.Fantasy, new[] { TestRoster.Hero, "abe", "bea", "cid" }, 1);
		CombatRunner waiting = CombatRunner.Start(fightCase.Lineup.Party, fightCase.Lineup.Enemies, fightCase.Lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), new ScriptedCombatRandom());

		IEnumerable<string> rounds = Enumerable.Range(1, 10).Select(seed => string.Join(" ", PartyStrategies.For(PartyStrategies.Random, game, seed).OrdersFor(waiting)));

		Assert.Equal(10, rounds.Distinct().Count());
	}
}
