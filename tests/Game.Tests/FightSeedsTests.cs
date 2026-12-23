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

	[Fact]
	public void AStrategysSeed_IsWorkedOutFromTheFights_TheSameEveryTime()
	{
		// Written down for the reason the others are: the fights of "random" are told apart by it.
		Assert.Equal(new[] { 379648363, 876747707, 849629901 }, new[] { 1, 2, int.MaxValue }.Select(FightSeeds.ForStrategy));
		Assert.All(FightSeeds.Of(1, 1000), seed => Assert.InRange(FightSeeds.ForStrategy(seed), 0, int.MaxValue));
	}

	[Fact]
	public void AStrategysRolls_AreNotItsFights()
	{
		Assert.All(FightSeeds.Of(1, 100), seed => Assert.NotEqual(Rolls(seed), Rolls(FightSeeds.ForStrategy(seed))));

		static double[] Rolls(int seed)
		{
			var dice = new SeededCombatRandom(seed);
			return Enumerable.Range(0, 5).Select(_ => dice.Percent()).ToArray();
		}
	}
}
