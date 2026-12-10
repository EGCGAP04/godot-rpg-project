using System;
using System.Linq;
using Xunit;
using static GodotRPGProject.Tests.TestRoster;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="FightCase"/>: the party the simulator fights with is one the game
/// itself could bring, at the level asked for, healed, and with the world's items.
/// </summary>
public class FightCaseTests
{
	private const string Wall = "wall";

	private static LoadedGame Game() => TestGame.With(
		TestGame.Group(Wall, cannotFlee: true, ("brick", TestTuning.Stats(healthPoints: 40, attackDamage: 3)), ("brick", TestTuning.Stats(healthPoints: 40, attackDamage: 3))),
		TestGame.Group("mouse", cannotFlee: false, ("mouse", TestTuning.Stats(healthPoints: 1))));

	private static string Refusal(World world, int? level, params string[] members) =>
		Assert.Throws<ArgumentException>(() => FightCase.For(Game(), Wall, world, members, level)).Message;

	[Fact]
	public void TheMembers_AreAllAtTheLevel_AndAtFull_InTheOrderGiven()
	{
		FightCase fightCase = FightCase.For(Game(), Wall, World.Fantasy, new[] { Hero, "bea", "abe" }, 3);

		Assert.Equal(3, fightCase.Level);
		Assert.Equal(new[] { Hero, "bea", "abe" }, fightCase.Lineup.MemberIds);

		// 20 health points and 5 more per level, 10 mana points and 2 more.
		Assert.All(fightCase.Lineup.Party, member =>
		{
			Assert.Equal(3, member.Level);
			Assert.Equal((30, 14), (member.Stats.HealthPoints, member.Stats.ManaPoints));
			Assert.Equal((30, 14), (member.HealthPoints, member.ManaPoints));
		});
	}

	[Fact]
	public void TheMembers_BringTheStatsOfTheirWorld()
	{
		FightCase fightCase = FightCase.For(Game(), Wall, World.Nightmare, new[] { Hero }, 2);

		Assert.Equal(World.Nightmare, fightCase.Lineup.World);
		Assert.Equal((40, 9), (Assert.Single(fightCase.Lineup.Party).HealthPoints, fightCase.Lineup.Party[0].ManaPoints));
	}

	[Fact]
	public void TheGroup_IsTheOneNamed()
	{
		FightCase fightCase = FightCase.For(Game(), Wall, World.Fantasy, new[] { Hero }, 1);

		Assert.Equal(Wall, fightCase.Lineup.Encounter.Id);
		Assert.Equal(new[] { 40, 40 }, fightCase.Lineup.Enemies.Select(enemy => enemy.HealthPoints));
	}

	[Fact]
	public void TheItems_AreTheWorldsStartingInventory()
	{
		Assert.Equal(new[] { ("potion", 2), ("bomb", 1) }, Items(World.Fantasy, 1));
		Assert.Empty(Items(World.Nightmare, 1));

		// Five potions in the inventory, and nothing heals the party in the Real world.
		Assert.Equal(new[] { ("bomb", 2) }, Items(World.Real, null));

		(string, int)[] Items(World world, int? level) =>
			FightCase.For(Game(), Wall, world, new[] { Hero }, level).Lineup.Items.Select(carried => (carried.Item.Id, carried.Count)).ToArray();
	}

	[Fact]
	public void InTheRealWorld_TheLevelIsTheAge()
	{
		FightCase fightCase = FightCase.For(Game(), Wall, World.Real, new[] { Hero, "abe" }, null);

		Assert.Null(fightCase.Level);
		Assert.All(fightCase.Lineup.Party, member => Assert.Equal((12, 51), (member.Level, member.HealthPoints)));
		Assert.Contains("their age", Refusal(World.Real, 12, Hero));
	}

	[Fact]
	public void AnywhereElse_ItNeedsALevelTheWorldHas()
	{
		Assert.Contains("needs the party's level", Refusal(World.Fantasy, null, Hero));
		Assert.Contains("go from 1 to 5, and 0 is not one", Refusal(World.Fantasy, 0, Hero));
		Assert.Contains("go from 1 to 5, and 6 is not one", Refusal(World.Fantasy, 6, Hero));
		Assert.Contains("go from 1 to 3, and 4 is not one", Refusal(World.Nightmare, 4, Hero));

		Assert.Equal(40, FightCase.For(Game(), Wall, World.Fantasy, new[] { Hero }, 5).Lineup.Party[0].HealthPoints);
	}

	[Fact]
	public void TheParty_IsOneTheGameAllows()
	{
		Assert.Contains("starts with the protagonist, 'hero'", Refusal(World.Fantasy, 1));
		Assert.Contains("starts with the protagonist, 'hero'", Refusal(World.Fantasy, 1, "abe", Hero));
		Assert.Contains("'abe' is already in the party", Refusal(World.Fantasy, 1, Hero, "abe", "abe"));
		Assert.Contains("'hero' is already in the party", Refusal(World.Fantasy, 1, Hero, Hero));
		Assert.Contains("'dan' cannot join: the party already holds 4", Refusal(World.Fantasy, 1, Hero, "abe", "bea", "cid", "dan"));
		Assert.Equal("There is no character called 'zoe'. The game has: hero, abe, bea, cid, dan.", Refusal(World.Fantasy, 1, Hero, "zoe"));
	}

	[Fact]
	public void AGroupTheGameDoesNotHave_IsRefused_NamingTheOnesItHas()
	{
		string refusal = Assert.Throws<ArgumentException>(() => FightCase.For(Game(), "wal", World.Fantasy, new[] { Hero }, 1)).Message;

		Assert.Equal("There is no group called 'wal'. The game has: wall, mouse.", refusal);
	}

	[Fact]
	public void EveryGroupOfTheRealGame_MakesACase_InEveryWorld()
	{
		LoadedGame game = LoadedGame.Load();
		string[] everyone = game.Roster.Characters.Take(PartyState.MaximumSize).Select(character => character.Id).ToArray();

		Assert.All(game.Encounters.Keys, group => Assert.All(Enum.GetValues<World>(), world =>
			Assert.Equal(everyone, FightCase.For(game, group, world, everyone, world == World.Real ? null : 1).Lineup.MemberIds)));
	}
}
