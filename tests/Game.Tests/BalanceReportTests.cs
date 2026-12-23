using System;
using System.Globalization;
using System.Linq;
using Xunit;
using static GodotRPGProject.Tests.WrittenFights;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="BalanceReport"/>: the text, over rows whose fights are written by hand.</summary>
public class BalanceReportTests
{
	private const string Repeat = "--fight test_foe --world fantasy --party hero,abe,bea --levels 1";

	private static SimulatorArguments Asked(string line) => SimulatorArguments.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

	private static ReportRow Row(string strategy, params SimulatedFight[] fights) => new(Case, strategy, Tally(fights));

	private static ReportRow[] TwoRows() => new[]
	{
		Row("attack",
			ALoss(1, 4, Hit(CombatSide.Party, AttackResult.Missed), Hit(CombatSide.Enemy, AttackResult.Hit(10, isCritical: false))),
			AHardWin(2, 6, Hit(CombatSide.Party, AttackResult.Hit(6, isCritical: true)), Hit(CombatSide.Party, AttackResult.Evaded)),
			ALoss(3, 2, Hit(CombatSide.Party, AttackResult.Hit(4, isCritical: false))),
			ATimeout(4, 200)),
		Row("random", AnEasyWin(1, 3), AnEasyWin(2, 3), AnEasyWin(3, 3), ALoss(4, 1))
	};

	private static readonly string Expected = $"""
		# Balance report

		Fantasy world, 4 fights per row, run seed 1, at most 200 rounds each. Win shares are within ±49.0 points, with 95% confidence, and closer the further they are from 50%. Rounds are over the fights that ended; what is left and who was knocked out, over those won.

		| Group    | Party          | Level | attack | random |
		| -------- | -------------- | ----: | -----: | -----: |
		| test_foe | hero, abe, bea |     1 |  25.0% |  75.0% |

		## test_foe, Fantasy: hero, abe, bea

		| Level | Strategy |   Won | Rounds | HP left | Items left | Knocked out | Timeouts |
		| ----- | -------- | ----: | -----: | ------: | ---------: | ----------: | -------: |
		| 1     | attack   | 25.0% |    4.0 |     68% |   2.0 of 3 |        1.00 |        1 |
		| 1     | random   | 75.0% |    2.5 |    100% |   3.0 of 3 |        0.00 |        0 |

		| Level | Strategy | Side    | Damage per fight | Missed | Evaded | Critical | Plain hit |
		| ----- | -------- | ------- | ---------------: | -----: | -----: | -------: | --------: |
		| 1     | attack   | party   |              2.5 |  25.0% |  25.0% |    25.0% |     25.0% |
		| 1     | attack   | enemies |              2.5 |   0.0% |   0.0% |     0.0% |    100.0% |
		| 1     | random   | party   |              0.0 |      — |      — |        — |         — |
		| 1     | random   | enemies |              0.0 |      — |      — |        — |         — |

		Fights to look at:
		- level 1, attack, first win: `{Repeat} --strategy attack --seed 2`
		- level 1, attack, longest, 6 rounds: `{Repeat} --strategy attack --seed 2`
		- level 1, attack, first timeout: `{Repeat} --strategy attack --seed 4`
		- level 1, random, first loss: `{Repeat} --strategy random --seed 4`
		- level 1, random, longest, 3 rounds: `{Repeat} --strategy random --seed 1`

		""".Replace("\r\n", "\n");

	[Fact]
	public void TheReport_IsThisText()
	{
		Assert.Equal(Expected, BalanceReport.Of(TwoRows(), Asked("--fights 4")));
	}

	[Fact]
	public void TheReport_IsWrittenTheSame_WhereNumbersHaveACommaForDecimals()
	{
		CultureInfo before = CultureInfo.CurrentCulture;

		try
		{
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-AR");
			Assert.Equal("2,5", 2.5.ToString());
			Assert.Equal(Expected, BalanceReport.Of(TwoRows(), Asked("--fights 4")));
		}
		finally
		{
			CultureInfo.CurrentCulture = before;
		}
	}

	[Fact]
	public void ARowWithNoWins_ShowsNothingLeft_InsteadOfZero()
	{
		string report = BalanceReport.Of(new[] { Row("attack", ALoss(1, 1), ALoss(2, 1)) }, Asked("--strategy attack --fights 2"));

		Assert.Contains("| 1     | attack   | 0.0% |    1.0 |       — |          — |           — |        0 |", report);
		Assert.DoesNotContain("first win", report);
		Assert.Contains("longest, 1 round:", report);
	}

	[Fact]
	public void AShareThatOnlyRoundsToAllOrNothing_SaysItIsNot()
	{
		// One of 3000 is 0.03%, and the rest 99.97%.
		SimulatedFight[] wins = Enumerable.Range(2, 2999).Select(seed => AnEasyWin(seed, 3)).ToArray();
		SimulatedFight[] losses = Enumerable.Range(2, 2999).Select(seed => ALoss(seed, 3)).ToArray();

		string report = BalanceReport.Of(new[] { Row("attack", wins.Prepend(ALoss(1, 3)).ToArray()), Row("random", losses.Prepend(AnEasyWin(1, 3)).ToArray()) }, Asked("--fights 3000"));

		Assert.Contains("|     1 | >99.9% |  <0.1% |", report);
		Assert.DoesNotContain("100.0%", report);
		Assert.DoesNotContain(" 0.0%", report);
	}

	[Fact]
	public void ARowOfNothingButTimeouts_DividesByNothing()
	{
		string report = BalanceReport.Of(new[] { Row("attack", ATimeout(8, 50), ATimeout(9, 50)) }, Asked("--strategy attack --fights 2 --max-rounds 50"));

		Assert.Contains("| 1     | attack   | 0.0% |      — |       — |          — |           — |        2 |", report);
		Assert.EndsWith($"Fights to look at:\n- level 1, attack, first timeout: `{Repeat} --strategy attack --max-rounds 50 --seed 8`\n", report);
	}

	[Fact]
	public void WhenAsManyAreWonAsNot_TheLossIsTheOddOne()
	{
		Assert.Contains("first loss", BalanceReport.Of(new[] { Row("attack", AnEasyWin(1, 1), ALoss(2, 1)) }, Asked("--strategy attack --fights 2")));
	}

	[Fact]
	public void EachGroupAndParty_HasASection_WithItsLevelsTogether()
	{
		LoadedGame game = TestGame.With(TestFights.Group("ant"), TestFights.Group("bee"));

		ReportRow[] rows =
		(
			from fight in new[] { "ant", "bee" }
			from party in new[] { new[] { "hero" }, new[] { "hero", "abe" } }
			from level in new int?[] { 1, 2 }
			select new ReportRow(FightCase.For(game, fight, World.Fantasy, party, level), "attack", new FightTally())
		).ToArray();

		string[] lines = BalanceReport.Of(rows, Asked("--strategy attack --fights 1")).Split('\n');

		Assert.Equal(
			new[] { "## ant, Fantasy: hero", "## ant, Fantasy: hero, abe", "## bee, Fantasy: hero", "## bee, Fantasy: hero, abe" },
			lines.Where(line => line.StartsWith("## ", StringComparison.Ordinal)));
		Assert.Equal(8, lines.Count(line => line.StartsWith("| ant ", StringComparison.Ordinal) || line.StartsWith("| bee ", StringComparison.Ordinal)));
	}

	[Fact]
	public void InTheRealWorld_TheLevelIsTheAge()
	{
		FightCase real = FightCase.For(Game, "test_foe", World.Real, new[] { "hero" }, null);
		string report = BalanceReport.Of(new[] { new ReportRow(real, "attack", Tally(ALoss(5, 2))) }, Asked("--world real --strategy attack --fights 1"));

		Assert.Contains("| test_foe | hero  |   age |   0.0% |", report);
		Assert.Contains("- attack, longest, 2 rounds: `--fight test_foe --world real --party hero --strategy attack --seed 5`", report);
	}
}
