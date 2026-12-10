using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Runs every group of the game against the protagonist alone and against everyone, in the
/// Fantasy world, at levels 1 to 3, and says how many of the fights each strategy wins.
/// </summary>
public static class Program
{
	private const int Fights = 10_000;
	private const int MaxRounds = 200;
	private const int RunSeed = 1;

	public static int Main()
	{
		LoadedGame game;

		try
		{
			game = LoadedGame.Load();
		}
		catch (GameDataException exception)
		{
			Console.Error.WriteLine(exception.Message);
			return 1;
		}

		var simulator = new FightSimulator(game, MaxRounds);
		IReadOnlyList<int> seeds = FightSeeds.Of(RunSeed, Fights);
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();

		foreach (string group in game.Encounters.Keys)
		{
			foreach (string[] members in new[] { everyone[..1], everyone })
			{
				for (int level = 1; level <= 3; level++)
				{
					FightCase fightCase = FightCase.For(game, group, World.Fantasy, members, level);
					IEnumerable<string> won = PartyStrategies.Names.Select(name =>
					{
						int wins = seeds.Count(seed => simulator.Run(fightCase, PartyStrategies.For(name, game, seed), seed).Ending == FightEnding.Won);
						return string.Create(CultureInfo.InvariantCulture, $"{name} {100.0 * wins / Fights:F1}%");
					});

					Console.WriteLine($"{group}, level {level}, {string.Join(", ", members)}: {string.Join(", ", won)}");
				}
			}
		}

		return 0;
	}
}
