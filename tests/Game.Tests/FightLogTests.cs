using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="FightLog"/>: one fight, told with the game's own lines.</summary>
public class FightLogTests
{
	private static readonly CombatantId Hero = CombatantId.Party(0);
	private static readonly CombatantId Abe = CombatantId.Party(1);
	private static readonly CombatantId Foe = CombatantId.Enemy(0);

	private static readonly GameText Text = GameText.Load("en");

	/// <summary>The game's lines, with the names of the tests' characters, which have none.</summary>
	private static string Translate(string key) => key switch
	{
		"speaker.hero" => "Hero",
		"speaker.abe" => "Abe",
		"speaker.bea" => "Bea",
		"enemy.foe" => "Foe",
		"skill.spark" => "Spark",
		_ => Text.Of(key)
	};

	private static string Log(SimulatedFight fight) => FightLog.Of(fight, "sensible", Translate);

	[Fact]
	public void AFight_IsToldRoundByRound_WithHowEveryoneStands()
	{
		SimulatedFight fight = WrittenFights.ALoss(77, 2,
			new RoundStarted(1, new[] { Hero, Foe }),
			new SkillUsed(Hero, "spark", ManaAfter: 7),
			new AttackResolved(Hero, Foe, AttackResult.Hit(3, isCritical: true), 3, HealthAfter: 1),
			new Drained(Hero, 0, HealthAfter: 20),
			new AttackResolved(Foe, Hero, AttackResult.Hit(8, isCritical: false), 8, HealthAfter: 12),
			new AttackResolved(Foe, Abe, AttackResult.Hit(25, isCritical: false), 25, HealthAfter: 0),
			new CombatantDowned(Abe),
			new RoundStarted(2, new[] { Hero, Foe }),
			new Healed(Hero, Hero, 5, HealthAfter: 17),
			new Meditated(Hero, 2, ManaAfter: 9),
			new Drained(Hero, 1, HealthAfter: 18),
			new RoundStarted(3, new[] { Hero, Foe }),
			new FightEnded(CombatResult.Lost));

		Assert.Equal("""
			Seed 77: test_foe, Fantasy, level 1, sensible
			Round 1
			  [Hero 20/20 HP 10/10 MP, Abe 20/20 HP 10/10 MP, Bea 20/20 HP 10/10 MP]
			  [Foe 4/4 HP]
			  Hero uses Spark.
			  Critical hit! Hero hits Foe for 3.
			  Foe hits Hero for 8.
			  Foe hits Abe for 25.
			  Abe is knocked out.
			Round 2
			  [Hero 12/20 HP 7/10 MP, Abe knocked out, Bea 20/20 HP 10/10 MP]
			  [Foe 1/4 HP]
			  Hero recovers 5 HP.
			  Hero meditates and recovers 2 MP.
			  Hero recovers 1 HP.
			Round 3
			  [Hero 18/20 HP 9/10 MP, Abe knocked out, Bea 20/20 HP 10/10 MP]
			  [Foe 1/4 HP]
			Lost in 2 rounds.

			""".Replace("\r\n", "\n"), Log(fight));
	}

	[Fact]
	public void TheEnd_SaysHow_AndAfterHowManyRounds()
	{
		Assert.EndsWith("\nWon in 1 round.\n", Log(WrittenFights.AnEasyWin(1, 1)));
		Assert.EndsWith("\nLost in 12 rounds.\n", Log(WrittenFights.ALoss(1, 12)));
		Assert.EndsWith("\nCut short after 200 rounds, neither won nor lost.\n", Log(WrittenFights.ATimeout(1, 200)));
	}

	[Fact]
	public void InTheRealWorld_ThereIsNoLevelToTell()
	{
		FightCase real = FightCase.For(WrittenFights.Game, "test_foe", World.Real, new[] { TestRoster.Hero }, null);

		Assert.StartsWith("Seed 5: test_foe, Real, sensible\n", Log(new SimulatedFight(real, 5, FightEnding.Lost, 1, Array.Empty<CombatEvent>(), Aftermath: null)));
	}

	/// <summary>Plays as another strategy, and writes down how everyone stands each time it is asked.</summary>
	private sealed class Watching(IPartyStrategy player) : IPartyStrategy
	{
		public List<string> Seen { get; } = new();

		public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight)
		{
			Seen.Add($"  [{string.Join(", ", fight.Party.Select(Describe))}]");
			Seen.Add($"  [{string.Join(", ", fight.Enemies.Select(Describe))}]");
			return player.OrdersFor(fight);
		}

		private static string Describe(Combatant each)
		{
			string mana = each.Stats.ManaPoints == 0 ? "" : $" {each.ManaPoints}/{each.Stats.ManaPoints} MP";
			return each.IsDown ? $"{each.NameKey} knocked out" : $"{each.NameKey} {each.HealthPoints}/{each.Stats.HealthPoints} HP{mana}";
		}
	}

	[Theory]
	[InlineData(PartyStrategies.Sensible)]
	[InlineData(PartyStrategies.Random)]
	public void HowEveryoneStands_IsHowTheFightHadThem(string strategy)
	{
		// Over the real game, whose skills, items and enemies leave every kind of mark.
		LoadedGame game = LoadedGame.Load();
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();
		var simulator = new FightSimulator(game, 200);

		foreach (string group in game.Encounters.Keys)
		{
			FightCase fightCase = FightCase.For(game, group, World.Fantasy, everyone, 1);

			foreach (int seed in FightSeeds.Of(1, 10))
			{
				var watching = new Watching(PartyStrategies.For(strategy, game, seed));
				SimulatedFight fight = simulator.Run(fightCase, watching, seed);

				// With the keys as names, and no letters: the order says who is who.
				string log = FightLog.Of(fight, strategy, key => key == CombatantNames.NameWithLetter ? "{name}" : key);

				Assert.Equal(watching.Seen, log.Split('\n').Where(line => line.StartsWith("  [", StringComparison.Ordinal)));
			}
		}
	}
}
