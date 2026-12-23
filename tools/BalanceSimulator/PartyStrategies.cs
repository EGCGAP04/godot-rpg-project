using System;
using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>The strategies a report compares, by the names it gives them.</summary>
public static class PartyStrategies
{
	public const string Attack = "attack";
	public const string Sensible = "sensible";
	public const string Random = "random";

	/// <summary>Every name, in the order a report shows them.</summary>
	public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(new[] { Attack, Sensible, Random });

	/// <summary>
	/// A strategy for one fight. A new one for each, because one that rolls dice of its own
	/// starts them from that fight's seed: that is what makes the seed alone repeat the fight.
	/// </summary>
	/// <exception cref="ArgumentException">There is no strategy of this name.</exception>
	public static IPartyStrategy For(string name, LoadedGame game, int fightSeed)
	{
		ArgumentNullException.ThrowIfNull(game);

		return name switch
		{
			Attack => new AttackStrategy(),
			Sensible => new SensibleStrategy(game.CombatTuning),
			Random => new RandomStrategy(new SeededCombatRandom(FightSeeds.ForStrategy(fightSeed))),
			_ => throw new ArgumentException($"There is no strategy called '{name}'. There are: {string.Join(", ", Names)}.")
		};
	}
}
