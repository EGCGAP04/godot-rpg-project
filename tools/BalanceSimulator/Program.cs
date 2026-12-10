using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Runs every group of the game against the protagonist alone and against everyone, in the
/// Fantasy world, at levels 1 to 3, and says how many of the fights an attack-only party
/// wins.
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
		var strategy = new AttackStrategy();
		IReadOnlyList<int> seeds = FightSeeds.Of(RunSeed, Fights);
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();

		foreach (string group in game.Encounters.Keys)
		{
			foreach (string[] members in new[] { everyone[..1], everyone })
			{
				for (int level = 1; level <= 3; level++)
				{
					FightCase fightCase = FightCase.For(game, group, World.Fantasy, members, level);
					int won = seeds.Count(seed => simulator.Run(fightCase, strategy, seed).Ending == FightEnding.Won);
					Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{group}, level {level}, {string.Join(", ", members)}: {100.0 * won / Fights:F1}% won"));
				}
			}
		}

		return 0;
	}
}
