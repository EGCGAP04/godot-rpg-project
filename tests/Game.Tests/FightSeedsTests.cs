using System;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="FightSeeds"/>: the seeds of a run's fights.</summary>
public class FightSeedsTests
{
	[Fact]
	public void ARun_AlwaysDrawsTheSameSeeds()
	{
		// Written down because two reports are compared on it: if these change, every
		// report changes with no number of the game behind it.
		Assert.Equal(new[] { 534011718, 237820880, 1002897798 }, FightSeeds.Of(1, 3));
	}

	[Fact]
	public void AnotherRunSeed_DrawsOthers()
	{
		Assert.Empty(FightSeeds.Of(1, 100).Intersect(FightSeeds.Of(2, 100)));
	}

	[Fact]
	public void ALongerRun_StartsWithTheShorterOnes()
	{
		Assert.Equal(FightSeeds.Of(7, 10), FightSeeds.Of(7, 1000).Take(10));
	}

	[Fact]
	public void TheSeeds_AreOnesTheGameTakes_AndNotNeighbours()
	{
		int[] seeds = FightSeeds.Of(1, 1000).ToArray();

		Assert.All(seeds, seed => Assert.InRange(seed, 0, int.MaxValue));
		Assert.DoesNotContain(seeds.Zip(seeds.Skip(1)), pair => Math.Abs((long)pair.First - pair.Second) < 100);
	}

	[Fact]
	public void ARun_CanBeEmpty_AndNeverLess()
	{
		Assert.Empty(FightSeeds.Of(1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => FightSeeds.Of(1, -1));
	}
}
