using System;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="SimulatorArguments"/>: what each argument says, and everything the command line refuses.</summary>
public class SimulatorArgumentsTests
{
	private const string OneFight = "--fight wall --party hero,abe --levels 3 --strategy random --seed 7";

	private static SimulatorArguments Parse(string line) => SimulatorArguments.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

	private static string Refusal(string line) => Assert.Throws<DataFileException>(() => Parse(line)).Message;

	[Fact]
	public void WithNoArguments_ItIsTheWholeReport()
	{
		SimulatorArguments asked = Parse("");

		Assert.Null(asked.Fight);
		Assert.Equal(World.Fantasy, asked.World);
		Assert.Null(asked.Party);
		Assert.Equal(new int?[] { 1, 2, 3 }, asked.Levels);
		Assert.Equal(new[] { "attack", "sensible", "random" }, asked.Strategies);
		Assert.Equal((10_000, 200, 1), (asked.Fights, asked.MaxRounds, asked.RunSeed));
		Assert.Null(asked.Seed);
	}

	[Fact]
	public void EachArgument_SaysItsOwn_InAnyOrder()
	{
		SimulatorArguments asked = Parse("--run-seed 0 --max-rounds 50 --fights 20 --strategy sensible --levels 2-4 --party hero,abe --world nightmare --fight wall");

		Assert.Equal("wall", asked.Fight);
		Assert.Equal(World.Nightmare, asked.World);
		Assert.Equal(new[] { "hero", "abe" }, asked.Party);
		Assert.Equal(new int?[] { 2, 3, 4 }, asked.Levels);
		Assert.Equal(new[] { "sensible" }, asked.Strategies);
		Assert.Equal((20, 50, 0), (asked.Fights, asked.MaxRounds, asked.RunSeed));
	}

	[Theory]
	[InlineData("5", 5, 5)]
	[InlineData("1-1", 1, 1)]
	[InlineData("9-12", 9, 12)]
	public void TheLevels_AreOneOrARange(string levels, int first, int last)
	{
		Assert.Equal(Enumerable.Range(first, last - first + 1).Select(level => (int?)level), Parse($"--levels {levels}").Levels);
	}

	[Fact]
	public void TheMostFights_AreTaken()
	{
		Assert.Equal(SimulatorArguments.MostFights, Parse("--fights 10000000").Fights);
	}

	[Fact]
	public void InTheRealWorld_ThereIsOneRowPerParty_AndNoLevels()
	{
		Assert.Equal(new int?[] { null }, Parse("--world real").Levels);
		Assert.Contains("their age", Refusal("--world real --levels 3"));
	}

	[Theory]
	[InlineData("--nonsense 1", "unknown argument '--nonsense'; the ones the simulator reads are '--fight', '--world',")]
	[InlineData("wall", "unknown argument 'wall'")]
	[InlineData("--fight", "'--fight' needs a value after it")]
	[InlineData("--fights 5 --levels", "'--levels' needs a value after it")]
	[InlineData("--fight wall --fight wall", "'--fight' appears twice")]
	[InlineData("--fight Wall", "'Wall', in '--fight', is not an id")]
	[InlineData("--party hero,", "'', in '--party', is not an id")]
	[InlineData("--world moon", "'moon' is not a world; the worlds are 'real', 'fantasy' and 'nightmare'")]
	[InlineData("--world Fantasy", "'Fantasy' is not a world")]
	[InlineData("--world 1", "'1' is not a world")]
	[InlineData("--strategy wise", "'wise' is not a strategy; the strategies are 'attack', 'sensible' and 'random'")]
	[InlineData("--levels 0", "'--levels 0' is neither")]
	[InlineData("--levels 3-1", "'--levels 3-1' is neither")]
	[InlineData("--levels 1-2-3", "'--levels 1-2-3' is neither")]
	[InlineData("--levels -2", "'--levels -2' is neither")]
	[InlineData("--levels 2-", "'--levels 2-' is neither")]
	[InlineData("--levels many", "'--levels many' is neither")]
	[InlineData("--fights 0", "'--fights 0' is not a whole number from 1")]
	[InlineData("--fights 1.5", "'--fights 1.5' is not a whole number from 1")]
	[InlineData("--fights 10,000", "'--fights 10,000' is not a whole number from 1")]
	[InlineData("--fights 10000001", "'--fights 10000001' is not a whole number from 1 to 10000000")]
	[InlineData("--fight wall --party hero --levels 1-2147483647 --strategy attack --seed 1", "it needs one level, and '--levels 1-2147483647' is more")]
	[InlineData("--max-rounds 0", "'--max-rounds 0' is not a whole number from 1")]
	[InlineData("--run-seed -1", "'--run-seed -1' is not a whole number from 0")]
	[InlineData("--run-seed 2147483648", "'--run-seed 2147483648' is not a whole number from 0 to 2147483647")]
	[InlineData("--fight wall --party hero --levels 1 --strategy attack --seed -1", "'--seed -1' is not a whole number from 0")]
	public void WhatIsWrong_IsRefused_SayingWhat(string line, string problem)
	{
		string refusal = Refusal(line);

		Assert.StartsWith("command line: ", refusal);
		Assert.Contains(problem, refusal);
	}

	[Fact]
	public void ASeed_IsOneFight()
	{
		SimulatorArguments asked = Parse(OneFight);

		Assert.Equal((7, "wall", 3), (asked.Seed, asked.Fight, asked.Levels.Single()));
		Assert.Equal("random", asked.Strategies.Single());
		Assert.Equal(60, Parse($"{OneFight} --max-rounds 60").MaxRounds);
		Assert.Equal(0, Parse("--world real --fight wall --party hero --strategy attack --seed 0").Seed);
	}

	[Theory]
	[InlineData("--seed 7", "it also needs '--fight', '--party', '--levels' and '--strategy'")]
	[InlineData("--seed 7 --fight wall --levels 1", "it also needs '--party' and '--strategy'")]
	[InlineData("--seed 7 --fight wall --party hero --strategy attack", "it also needs '--levels'")]
	[InlineData("--seed 7 --fight wall --world real --strategy attack", "it also needs '--party'")]
	[InlineData("--seed 7 --fight wall --party hero --strategy attack --levels 1-2", "it needs one level, and '--levels 1-2' is more")]
	[InlineData(OneFight + " --fights 5", "so '--fights' does not go with it")]
	[InlineData(OneFight + " --run-seed 5 --fights 5", "so '--fights' and '--run-seed' do not go with it")]
	public void ASeed_WithoutAllOfAFight_OrWithWhatIsAReports_IsRefused(string line, string problem)
	{
		Assert.Contains(problem, Refusal(line));
	}

	[Fact]
	public void ForOneFight_IsReadBackAsThatFight()
	{
		string line = SimulatorArguments.ForOneFight(WrittenFights.Case, "random", 7, SimulatorArguments.DefaultMaxRounds);
		Assert.Equal("--fight test_foe --world fantasy --party hero,abe,bea --levels 1 --strategy random --seed 7", line);

		SimulatorArguments asked = Parse(line);
		Assert.Equal(("test_foe", World.Fantasy, 7), (asked.Fight, asked.World, asked.Seed));
		Assert.Equal(WrittenFights.Case.Lineup.MemberIds, asked.Party);

		// A fight cut at another limit ends elsewhere, so the limit goes too.
		Assert.Contains(" --max-rounds 50 ", SimulatorArguments.ForOneFight(WrittenFights.Case, "random", 7, 50));

		FightCase real = FightCase.For(WrittenFights.Game, "test_foe", World.Real, new[] { TestRoster.Hero }, null);
		Assert.Equal("--fight test_foe --world real --party hero --strategy attack --seed 7", SimulatorArguments.ForOneFight(real, "attack", 7, SimulatorArguments.DefaultMaxRounds));
	}
}
