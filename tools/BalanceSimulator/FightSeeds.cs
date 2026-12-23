using System;
using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>The seed of each fight of a run, drawn from the run's one seed, and what a strategy's own dice start from.</summary>
/// <remarks>
/// <para>
/// <b>Drawn, not counted up:</b> the first rolls of two neighbouring seeds come out related
/// (measured: a correlation of −0.50), so fights 1, 2, 3… would not be independent.
/// </para>
/// <para>
/// The sequence depends on nothing but the run's seed, so every case and every strategy of a
/// run is measured over the same fights, and a longer run starts with a shorter one's. Each
/// one is a seed the game's own <c>--seed</c> takes.
/// </para>
/// </remarks>
public static class FightSeeds
{
	/// <summary>The first <paramref name="count"/> seeds of a run.</summary>
	public static IReadOnlyList<int> Of(int runSeed, int count)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(count);

		var random = new Random(runSeed);
		var seeds = new int[count];

		for (int fight = 0; fight < count; fight++)
			seeds[fight] = random.Next();

		return seeds;
	}

	/// <summary>
	/// The seed for the dice of a strategy that rolls some, worked out from its fight's.
	/// </summary>
	/// <remarks>
	/// The same seed would give the strategy the very rolls the fight makes (measured: a
	/// correlation of 1.000), and then what it chooses would depend on how the round is going to
	/// go. So the bits are mixed first, with the last steps of MurmurHash3 (measured: 0.008). The
	/// mix is written here, and is not <see cref="HashCode"/>, because that one gives another
	/// answer each time the program runs.
	/// </remarks>
	public static int ForStrategy(int fightSeed)
	{
		unchecked
		{
			uint bits = (uint)fightSeed + 0x9E3779B9;
			bits = (bits ^ (bits >> 16)) * 0x85EBCA6B;
			bits = (bits ^ (bits >> 13)) * 0xC2B2AE35;
			bits ^= bits >> 16;
			return (int)(bits & int.MaxValue);
		}
	}
}
