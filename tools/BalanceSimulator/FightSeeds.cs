using System;
using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>The seed of each fight of a run, drawn from the run's one seed.</summary>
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
}
