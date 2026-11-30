using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static GodotRPGProject.Tests.TestRoster;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="CombatLineup"/>: the party goes into a fight as it stands in the
/// world, the group at full, and each position remembers its character.
/// </summary>
public class CombatLineupTests
{
	private static EnemyValues Enemy(string id, int healthPoints) =>
		new(id, EnemyValues.NameKeyOf(id), TestTuning.Stats(healthPoints: healthPoints, attackDamage: 3, agility: 2), experience: 5, attackWeight: 0, skills: TestFights.NoSkills);

	private static EncounterValues Group(params EnemyValues[] enemies) => new("test_group", enemies, cannotFlee: false);

	private static PartyState PartyOfThree()
	{
		PartyState party = Party("abe", "bea");
		party.Recruit("bea");
		party.Recruit("abe");
		return party;
	}

	[Fact]
	public void TheMembers_GoInInThePartysOrder_WithTheirNamesAndTheirStatsInTheWorld()
	{
		PartyState party = PartyOfThree();
		party.Award(World.Fantasy, 10, new[] { "bea" }); // level 2: 25 health points at most

		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Equal(new[] { Hero, "bea", "abe" }, lineup.MemberIds);
		Assert.Equal(new[] { 20, 25, 20 }, lineup.Party.Select(member => member.Stats.HealthPoints));
		Assert.Equal(new[] { "speaker.hero", "speaker.bea", "speaker.abe" }, lineup.Party.Select(member => member.NameKey));
		Assert.Equal(lineup.MemberIds.Select(id => party.StatsOf(id, World.Fantasy)), lineup.Party.Select(member => member.Stats));
	}

	[Fact]
	public void TheMembers_BringTheStatsOfTheWorldTheFightIsIn()
	{
		PartyState party = PartyOfThree();

		CombatLineup fantasy = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));
		CombatLineup nightmare = CombatLineup.For(party, TestFights.NoInventory(), World.Nightmare, Group(Enemy("weak", 10)));

		Assert.Equal(World.Fantasy, fantasy.World);
		Assert.Equal(20, fantasy.Party[0].Stats.HealthPoints);
		Assert.Equal(World.Nightmare, nightmare.World);
		Assert.Equal(30, nightmare.Party[0].Stats.HealthPoints);
	}

	[Fact]
	public void TheMembers_BringTheHealthAndManaTheyHaveLeft()
	{
		PartyState party = PartyOfThree();
		party.SetHealthPoints("bea", World.Fantasy, 7);
		party.SetManaPoints("abe", World.Fantasy, 3);

		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Equal(new[] { 20, 7, 20 }, lineup.Party.Select(member => member.HealthPoints));
		Assert.Equal(new[] { 10, 10, 3 }, lineup.Party.Select(member => member.ManaPoints));
	}

	[Fact]
	public void AMemberWithNoHealthLeft_ComesInDown()
	{
		PartyState party = PartyOfThree();
		party.SetHealthPoints("abe", World.Fantasy, 0);

		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Equal(0, lineup.Party[2].HealthPoints);
	}

	[Fact]
	public void TheEnemies_GoInAtFull_InTheGroupsOrder_RepeatsIncluded()
	{
		EnemyValues weak = Enemy("weak", 10);

		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, Group(Enemy("strong", 40), weak, weak));

		Assert.Equal(new[] { "enemy.strong", "enemy.weak", "enemy.weak" }, lineup.Enemies.Select(enemy => enemy.NameKey));
		Assert.Equal(new[] { 40, 10, 10 }, lineup.Enemies.Select(enemy => enemy.HealthPoints));
		Assert.All(lineup.Enemies, enemy => Assert.Equal(enemy.Stats.HealthPoints, enemy.HealthPoints));
		Assert.Equal(weak.Stats, lineup.Enemies[1].Stats);
	}

	[Fact]
	public void TheLineup_KeepsTheGroupItWasMadeFor()
	{
		EncounterValues group = Group(Enemy("weak", 10));

		Assert.Same(group, CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, group).Encounter);
	}

	[Fact]
	public void MakingALineup_ChangesNothingInTheParty()
	{
		PartyState party = PartyOfThree();
		party.SetHealthPoints("bea", World.Fantasy, 7);
		PartySnapshot before = party.TakeSnapshot();
		var changes = new List<string>();
		party.ProgressChanged += (id, _) => changes.Add(id);
		party.MembersChanged += () => changes.Add("members");

		CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Empty(changes);
		Assert.Equal(before.Members, party.TakeSnapshot().Members);
		Assert.Equal(before.Progress, party.TakeSnapshot().Progress);
	}

	[Fact]
	public void TheLineup_IsAPicture_ThatALaterChangeToThePartyDoesNotMove()
	{
		PartyState party = PartyOfThree();
		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		party.SetHealthPoints(Hero, World.Fantasy, 1);
		party.Dismiss("abe");

		Assert.Equal(20, lineup.Party[0].HealthPoints);
		Assert.Equal(new[] { Hero, "bea", "abe" }, lineup.MemberIds);
	}

	[Fact]
	public void MemberAt_GivesTheCharacterInAPosition()
	{
		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Equal(Hero, lineup.MemberAt(CombatantId.Party(0)));
		Assert.Equal("abe", lineup.MemberAt(CombatantId.Party(2)));
	}

	[Fact]
	public void MemberAt_RefusesAnEnemy_AndAPositionTheLineupDoesNotHave()
	{
		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));

		Assert.Throws<ArgumentException>(() => lineup.MemberAt(CombatantId.Enemy(0)));
		Assert.Throws<ArgumentException>(() => lineup.MemberAt(CombatantId.Party(3)));
	}

	[Fact]
	public void For_RefusesWhatIsMissing_AndAWorldThatDoesNotExist()
	{
		EncounterValues group = Group(Enemy("weak", 10));

		Assert.Throws<ArgumentNullException>(() => CombatLineup.For(null, TestFights.NoInventory(), World.Fantasy, group));
		Assert.Throws<ArgumentNullException>(() => CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, null));
		Assert.Throws<ArgumentOutOfRangeException>(() => CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), (World)7, group));
	}

	[Fact]
	public void TheLineup_StartsAFight()
	{
		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10), Enemy("weak", 10)));

		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), new ScriptedCombatRandom());

		Assert.Equal(3, runner.Party.Count);
		Assert.Equal(2, runner.Enemies.Count);
		Assert.Equal(CombatStep.AwaitingOrders, runner.Step);
	}

	// --- Levels and skills (#106) ---

	[Fact]
	public void EachMember_BringsTheirLevelAndTheirSkills_InTheWorldOfTheFight()
	{
		var spark = new SkillValues("spark", "skill.spark", 3, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });
		var wave = new SkillValues("wave", "skill.wave", 5, SkillTarget.AllFoes, new[] { new EffectValues(EffectKind.FixedDamage, 4, 10, 0) });
		var hero = new CharacterValues(Hero, "speaker.hero", 12, Growth(40, 1), Growth(20, 5, 10, 2), Growth(30, 10, 6, 3), NoSkills, new[] { spark, wave }, new[] { spark });
		var party = new PartyState(new CharacterRosterValues(hero, new[] { Character("abe") }), Curves());
		party.Recruit("abe");
		party.Award(World.Fantasy, 30, new[] { Hero }); // levels 2 and 3 cost 10 and 20

		CombatLineup fantasy = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Group(Enemy("weak", 10)));
		CombatLineup real = CombatLineup.For(party, TestFights.NoInventory(), World.Real, Group(Enemy("weak", 10)));
		CombatLineup nightmare = CombatLineup.For(party, TestFights.NoInventory(), World.Nightmare, Group(Enemy("weak", 10)));

		Assert.Equal(new[] { 3, 1 }, fantasy.Party.Select(member => member.Level));
		Assert.Equal(new[] { spark, wave }, fantasy.Party[0].Skills);
		Assert.Empty(fantasy.Party[1].Skills);
		Assert.Equal(new[] { 12, 12 }, real.Party.Select(member => member.Level));
		Assert.Empty(real.Party[0].Skills);
		Assert.Equal(new[] { spark }, nightmare.Party[0].Skills);
		Assert.Equal(1, nightmare.Party[0].Level);
	}

	[Fact]
	public void TheEnemies_GoInAtLevelOne_WithTheirSkillsAndWeights()
	{
		var spark = new SkillValues("spark", "skill.spark", 3, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });
		var caster = new EnemyValues("caster", "enemy.caster", TestTuning.Stats(healthPoints: 10, manaPoints: 6), 5, attackWeight: 2, new[] { new EnemySkillValues(spark, 3) });

		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Fantasy, Group(caster, Enemy("weak", 10)));

		Assert.Equal(new[] { 1, 1 }, lineup.Enemies.Select(enemy => enemy.Level));
		Assert.Equal(CombatantSetup.ForEnemy(caster), lineup.Enemies[0]);
		Assert.Equal(new[] { spark }, lineup.Enemies[0].Skills);
		Assert.Equal(2, lineup.Enemies[0].AttackWeight);
		Assert.Empty(lineup.Enemies[1].Choices);
		Assert.Equal(0, lineup.Enemies[1].AttackWeight);
	}

	[Fact]
	public void InTheRealWorld_AnEnemyKeepsTheSkillsThatHeal()
	{
		// The rule that nothing heals in the Real world binds the party, not the enemies: an
		// enemy of the last cycles may break it on purpose (decided 2026-11-29).
		var mend = new SkillValues("mend", "skill.mend", 4, SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.HealthShare, 30, 0, 0) });
		var leech = new SkillValues("leech", "skill.leech", 4, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 100, 0, 50) });
		var healer = new EnemyValues("healer", "enemy.healer", TestTuning.Stats(healthPoints: 10, manaPoints: 8), 5, attackWeight: 1, new[] { new EnemySkillValues(mend, 2), new EnemySkillValues(leech, 3) });

		CombatLineup lineup = CombatLineup.For(PartyOfThree(), TestFights.NoInventory(), World.Real, Group(healer));

		Assert.Equal(new[] { mend, leech }, lineup.Enemies[0].Skills);
		Assert.Equal(CombatantSetup.ForEnemy(healer), lineup.Enemies[0]);
	}

	// --- Items ---

	[Fact]
	public void TheLineup_CarriesTheWorldsItems_InTheCataloguesOrder_LeavingOutThoseWithNone()
	{
		InventoryState inventory = TestFights.Inventory(
			TestFights.In(World.Fantasy, ("bomb", 2), ("potion", 3)),
			TestFights.In(World.Nightmare, ("potion", 1), ("leech", 4)));

		CombatLineup fantasy = CombatLineup.For(PartyOfThree(), inventory, World.Fantasy, Group(Enemy("weak", 10)));
		CombatLineup nightmare = CombatLineup.For(PartyOfThree(), inventory, World.Nightmare, Group(Enemy("weak", 10)));

		Assert.Equal(new[] { new CarriedItem(TestFights.Potion, 3), new CarriedItem(TestFights.Bomb, 2) }, fantasy.Items);
		Assert.Equal(new[] { new CarriedItem(TestFights.Potion, 1), new CarriedItem(TestFights.Leech, 4) }, nightmare.Items);
	}

	[Fact]
	public void InTheRealWorld_TheLineupCarriesNoItemThatHeals_LifeStealIncluded()
	{
		InventoryState inventory = TestFights.Inventory(TestFights.In(World.Real, ("potion", 2), ("bomb", 1), ("leech", 1)));

		CombatLineup lineup = CombatLineup.For(PartyOfThree(), inventory, World.Real, Group(Enemy("weak", 10)));

		Assert.Equal(new[] { new CarriedItem(TestFights.Bomb, 1) }, lineup.Items);
	}

	[Fact]
	public void TheLineup_ChangesNothingInTheInventory_AndItsItemsStartTheFight()
	{
		InventoryState inventory = TestFights.Inventory(TestFights.In(World.Fantasy, ("potion", 3)));
		InventorySnapshot before = inventory.TakeSnapshot();

		CombatLineup lineup = CombatLineup.For(PartyOfThree(), inventory, World.Fantasy, Group(Enemy("weak", 10)));
		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), new ScriptedCombatRandom());

		Assert.Equal(before, inventory.TakeSnapshot());
		Assert.Equal(lineup.Items, runner.Items);
	}

	[Fact]
	public void For_RefusesAMissingInventory()
	{
		Assert.Throws<ArgumentNullException>(() => CombatLineup.For(PartyOfThree(), null, World.Fantasy, Group(Enemy("weak", 10))));
	}

	// --- Anyone standing (#107) ---

	[Fact]
	public void AnyoneStanding_WithOneMemberLeft_IsTrue()
	{
		PartyState party = PartyOfThree();
		party.SetHealthPoints(Hero, World.Fantasy, 0);
		party.SetHealthPoints("bea", World.Fantasy, 0);

		Assert.True(CombatLineup.AnyoneStanding(party, World.Fantasy));
	}

	[Fact]
	public void AnyoneStanding_WithEveryMemberAtZero_IsFalse_InThatWorldOnly()
	{
		PartyState party = PartyOfThree();

		foreach (string id in party.Members)
			party.SetHealthPoints(id, World.Fantasy, 0);

		Assert.False(CombatLineup.AnyoneStanding(party, World.Fantasy));
		Assert.True(CombatLineup.AnyoneStanding(party, World.Nightmare));
	}

	[Fact]
	public void AnyoneStanding_AsksTheMembersOnly()
	{
		// Bea has health left, and is not in the party.
		PartyState party = Party("bea");
		party.SetHealthPoints(Hero, World.Fantasy, 0);

		Assert.False(CombatLineup.AnyoneStanding(party, World.Fantasy));
	}

	[Fact]
	public void AnyoneStanding_RefusesWhatIsMissing()
	{
		Assert.Throws<ArgumentNullException>(() => CombatLineup.AnyoneStanding(null, World.Fantasy));
		Assert.Throws<ArgumentOutOfRangeException>(() => CombatLineup.AnyoneStanding(PartyOfThree(), (World)99));
	}
}
