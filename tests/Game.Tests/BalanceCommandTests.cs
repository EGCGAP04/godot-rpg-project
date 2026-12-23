using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="BalanceCommand"/> from its arguments to its text, over the game's own
/// files: that a run repeats, that the fights it points at are there, and that what is wrong
/// stops it. Nothing here says how many fights have to be won.
/// </summary>
public class BalanceCommandTests
{
	private static (int ExitCode, string Output, string Errors) Run(string line)
	{
		var output = new StringWriter();
		var errors = new StringWriter();
		int exitCode = BalanceCommand.Run(line.Split(' ', StringSplitOptions.RemoveEmptyEntries), output, errors);
		return (exitCode, output.ToString(), errors.ToString());
	}

	private static string Output(string line)
	{
		(int exitCode, string output, string errors) = Run(line);
		Assert.Equal((0, ""), (exitCode, errors));
		return output;
	}

	private static string OverATestGame(string line, params EncounterValues[] groups)
	{
		var output = new StringWriter();
		var errors = new StringWriter();
		SimulatorArguments asked = SimulatorArguments.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
		Assert.Equal((0, ""), (BalanceCommand.Run(asked, TestGame.With(groups), GameText.Load("en"), output, errors), errors.ToString()));
		return output.ToString();
	}

	[Fact]
	public void TheSameRun_IsTheSameText()
	{
		string report = Output("--fights 20");

		Assert.Equal(report, Output("--fights 20"));
		Assert.NotEqual(report, Output("--fights 20 --run-seed 2"));
	}

	[Fact]
	public void EachFightToLookAt_EndsAsTheReportSays()
	{
		string report = Output("--fights 40");
		MatchCollection pointed = Regex.Matches(report, "^- level [0-9]+, [a-z]+, (first win|first loss|longest, ([0-9]+) rounds?): `([^`]+)`$", RegexOptions.Multiline);

		Assert.Equal(report.Split('\n').Count(line => line.StartsWith("- ", StringComparison.Ordinal)), pointed.Count);

		string[] kinds = { "first win", "first loss", "longest" };
		Assert.All(kinds, kind => Assert.Contains(pointed, fight => fight.Groups[1].Value.StartsWith(kind, StringComparison.Ordinal)));

		Assert.All(pointed, fight =>
		{
			string end = Output(fight.Groups[3].Value).TrimEnd('\n').Split('\n')[^1];

			switch (fight.Groups[1].Value)
			{
				case "first win":
					Assert.StartsWith("Won in ", end);
					break;
				case "first loss":
					Assert.StartsWith("Lost in ", end);
					break;
				default:
					Assert.Contains($" in {fight.Groups[2].Value} round", end);
					break;
			}
		});
	}

	[Fact]
	public void AFightCutShort_IsPointedAtWithItsLimit()
	{
		string report = OverATestGame("--fights 3 --max-rounds 4 --party hero --levels 5 --strategy attack", TestFights.Pursuer(), TestGame.Group("wall", cannotFlee: false, ("brick", TestTuning.Stats(healthPoints: 1000))));
		string arguments = Regex.Match(report, "first timeout: `([^`]+)`").Groups[1].Value;

		Assert.StartsWith("--fight wall ", arguments);
		Assert.EndsWith("\nCut short after 4 rounds, neither won nor lost.\n", OverATestGame(arguments, TestGame.Group("wall", cannotFlee: false, ("brick", TestTuning.Stats(healthPoints: 1000)))));
	}

	[Fact]
	public void TheShareWon_IsOverTheRunsSeeds()
	{
		LoadedGame game = LoadedGame.Load();
		string[] everyone = game.Roster.Characters.Select(character => character.Id).ToArray();
		FightCase fightCase = FightCase.For(game, "demo_wall", World.Fantasy, everyone, 2);
		var simulator = new FightSimulator(game, 200);
		int won = WonFrom(12);

		// The seeds beside it give other shares, or a report over one of those would pass.
		Assert.InRange(won, 1, 49);
		Assert.NotEqual(won, WonFrom(11));
		Assert.NotEqual(won, WonFrom(13));

		string report = Output($"--fight demo_wall --party {string.Join(",", everyone)} --levels 2 --strategy attack --fights 50 --run-seed 12");

		Assert.Contains(FormattableString.Invariant($"| {2.0 * won:F1}% |"), report);

		int WonFrom(int runSeed) => FightSeeds.Of(runSeed, 50).Count(seed => simulator.Run(fightCase, new AttackStrategy(), seed).Ending == FightEnding.Won);
	}

	[Fact]
	public void LeftOut_TheRowsAreEveryGroup_WithTheProtagonistAloneAndWithAFullParty()
	{
		// Five characters in the roster, and four in a party.
		string report = OverATestGame("--fights 1 --levels 1 --strategy attack", TestFights.Group("ant"), TestFights.Group("bee"));

		Assert.Equal(
			new[] { "## ant, Fantasy: hero", "## ant, Fantasy: hero, abe, bea, cid", "## bee, Fantasy: hero", "## bee, Fantasy: hero, abe, bea, cid" },
			report.Split('\n').Where(line => line.StartsWith("## ", StringComparison.Ordinal)));
	}

	[Fact]
	public void WithNobodyElseInTheRoster_ThereIsOneParty()
	{
		var output = new StringWriter();
		BalanceCommand.Run(SimulatorArguments.Parse(new[] { "--fights", "1" }), TestGame.With(TestRoster.With(), TestFights.Group("ant")), GameText.Load("en"), output, TextWriter.Null);

		// One row for each of the three levels.
		Assert.Equal(3, output.ToString().Split('\n').Count(line => line.StartsWith("| ant ", StringComparison.Ordinal)));
	}

	[Theory]
	[InlineData("--nonsense 1", "command line: unknown argument '--nonsense'")]
	[InlineData("--fight demo_wal", "There is no group called 'demo_wal'. The game has: demo_patrol, ")]
	[InlineData("--party demo_friend", "A party starts with the protagonist, 'demo_hero'.")]
	[InlineData("--party demo_hero,zoe", "There is no character called 'zoe'. The game has: demo_hero, ")]
	[InlineData("--levels 98-100 --fights 1", "Levels in the Fantasy world go from 1 to 99, and 100 is not one.")]
	[InlineData("--levels 1-2147483647 --fights 1", "Levels in the Fantasy world go from 1 to 99, and 100 is not one.")]
	[InlineData("--fights 2147483647", "command line: '--fights 2147483647' is not a whole number from 1 to 10000000.")]
	public void WhatIsWrong_StopsItWithExitCode1_BeforeAnyFight(string line, string problem)
	{
		(int exitCode, string output, string errors) = Run(line);

		Assert.Equal((1, ""), (exitCode, output));
		Assert.StartsWith(problem, errors);
		Assert.EndsWith($".{Environment.NewLine}", errors);
	}
}
