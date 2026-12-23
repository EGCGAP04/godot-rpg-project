using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// The whole program but the console: reads what was asked for, runs the fights, and writes a
/// report, or the log of one fight.
/// </summary>
public static class BalanceCommand
{
	/// <summary>Runs the command over the game's own files.</summary>
	/// <param name="output">Takes the report or the log, and nothing else, so it can go to a file as it is.</param>
	/// <param name="errors">Takes what is wrong with the arguments or the game's files.</param>
	/// <returns>The exit code: 0, or 1 when something is wrong, and then <paramref name="output"/> gets nothing.</returns>
	public static int Run(IReadOnlyList<string> arguments, TextWriter output, TextWriter errors)
	{
		try
		{
			SimulatorArguments asked = SimulatorArguments.Parse(arguments);
			return Run(asked, LoadedGame.Load(), GameText.Load("en"), output, errors);
		}
		catch (Exception exception) when (exception is DataFileException or GameDataException)
		{
			errors.WriteLine(exception.Message);
			return 1;
		}
	}

	/// <summary>Runs what was asked for over a game.</summary>
	public static int Run(SimulatorArguments asked, LoadedGame game, GameText text, TextWriter output, TextWriter errors)
	{
		FightCase[] cases;

		// Every case before any fight, so a wrong one is told at once and not after the others.
		try
		{
			cases = CasesOf(asked, game).ToArray();
		}
		catch (ArgumentException exception)
		{
			errors.WriteLine(exception.Message);
			return 1;
		}

		var simulator = new FightSimulator(game, asked.MaxRounds);

		if (asked.Seed is int seed)
		{
			string strategy = asked.Strategies.Single();
			output.Write(FightLog.Of(simulator.Run(cases.Single(), PartyStrategies.For(strategy, game, seed), seed), strategy, text.Of));
			return 0;
		}

		IReadOnlyList<int> seeds = FightSeeds.Of(asked.RunSeed, asked.Fights);

		ReportRow[] rows = cases
			.SelectMany(fightCase => asked.Strategies.Select(strategy => new ReportRow(fightCase, strategy, Tally(simulator, game, fightCase, strategy, seeds))))
			.ToArray();

		output.Write(BalanceReport.Of(rows, asked));
		return 0;
	}

	/// <summary>The cases asked for: by group, then by party, then by level.</summary>
	private static IEnumerable<FightCase> CasesOf(SimulatorArguments asked, LoadedGame game) =>
		from fight in asked.Fight == null ? game.Encounters.Keys : new[] { asked.Fight }
		from party in asked.Party == null ? UsualParties(game) : new[] { asked.Party }
		from level in asked.Levels
		select FightCase.For(game, fight, asked.World, party, level);

	/// <summary>The protagonist alone, and as many as a party holds, in the roster's order.</summary>
	private static IEnumerable<IReadOnlyList<string>> UsualParties(LoadedGame game)
	{
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();

		yield return everyone[..1];

		if (everyone.Length > 1)
			yield return everyone;
	}

	private static FightTally Tally(FightSimulator simulator, LoadedGame game, FightCase fightCase, string strategy, IReadOnlyList<int> seeds)
	{
		var tally = new FightTally();

		foreach (int seed in seeds)
			tally.Add(simulator.Run(fightCase, PartyStrategies.For(strategy, game, seed), seed));

		return tally;
	}
}
