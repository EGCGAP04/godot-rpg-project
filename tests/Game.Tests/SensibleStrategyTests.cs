using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="SensibleStrategy"/> one rule at a time, over fights written by hand
/// that are waiting for their first orders. No dice are rolled.
/// </summary>
public class SensibleStrategyTests
{
	private static readonly CombatantId First = CombatantId.Party(0);
	private static readonly CombatantId Second = CombatantId.Party(1);
	private static readonly CombatantId Third = CombatantId.Party(2);

	/// <summary>Heals 30% of the target's most health, for 4.</summary>
	private static readonly SkillValues Mend = Skill("mend", 4, SkillTarget.OneAlly, Heal(EffectKind.HealthShare, 30));

	private static EffectValues Heal(EffectKind kind, int amount, int perLevelPercent = 0) => new(kind, amount, perLevelPercent, drainPercent: 0);

	private static EffectValues OfTheAttack(int percent) => new(EffectKind.AttackDamage, percent, perLevelPercent: 0, drainPercent: 0);

	private static EffectValues Fixed(int amount, int perLevelPercent = 0) => new(EffectKind.FixedDamage, amount, perLevelPercent, drainPercent: 0);

	private static SkillValues Skill(string id, int cost, SkillTarget target, params EffectValues[] effects) => new(id, SkillValues.NameKeyOf(id), cost, target, effects);

	/// <summary>Someone with 10 attack and 10 mana of 10, unless told otherwise.</summary>
	private static CombatantSetup Member(int health, int most = 20, int mana = 10, int attack = 10, int level = 1, params SkillValues[] skills) =>
		new("speaker.someone", TestTuning.Stats(healthPoints: most, attackDamage: attack, manaPoints: 10), health, mana, level, skills);

	private static CombatRunner Fight(CombatantSetup[] party, int[] enemies = null, CarriedItem[] items = null) => CombatRunner.Start(
		party,
		(enemies ?? new[] { 50 }).Select(health => new CombatantSetup("enemy.someone", TestTuning.Stats(healthPoints: 50), health, 0, level: 1, skills: Array.Empty<SkillValues>())).ToArray(),
		items ?? TestFights.NoItems,
		canFlee: true,
		TestTuning.Formulas(),
		TestTuning.Combat(),
		new ScriptedCombatRandom());

	private static IReadOnlyList<CombatOrder> Orders(CombatRunner fight) => new SensibleStrategy(TestTuning.Combat()).OrdersFor(fight);

	private static CombatOrder OnlyOrder(CombatRunner fight) => Assert.Single(Orders(fight));

	private static AttackOrder Attack(CombatantId member, int enemy = 0) => new(member, CombatantId.Enemy(enemy));

	private static CarriedItem[] Carrying(params (ItemValues Item, int Count)[] items) => items.Select(item => new CarriedItem(item.Item, item.Count)).ToArray();

	[Fact]
	public void ItHeals_BelowTheShare_AndNotAtIt()
	{
		Assert.Equal(45, SensibleStrategy.HurtPercent);
		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(45, most: 100, skills: Mend) })));
		Assert.Equal(new SkillOrder(First, "mend", First), OnlyOrder(Fight(new[] { Member(44, most: 100, skills: Mend) })));
	}

	[Fact]
	public void NobodyHurt_IsHealedTwiceInARound()
	{
		Assert.Equal(
			new CombatOrder[] { new SkillOrder(First, "mend", Third), Attack(Second), Attack(Third) },
			Orders(Fight(new[] { Member(20, skills: Mend), Member(20, skills: Mend), Member(2) })));

		// Nor by an item after a skill.
		Assert.Equal(
			new CombatOrder[] { new SkillOrder(First, "mend", Second), Attack(Second) },
			Orders(Fight(new[] { Member(20, skills: Mend), Member(2) }, items: Carrying((TestFights.Potion, 5)))));
	}

	[Fact]
	public void TheMostHurt_GoesFirst_ByPercentage_AndThenTheNext()
	{
		// 20 of 100 is worse than 3 of 10, though it is more health.
		Assert.Equal(
			new CombatOrder[] { new SkillOrder(First, "mend", Third), new SkillOrder(Second, "mend", Second), Attack(Third) },
			Orders(Fight(new[] { Member(20, skills: Mend), Member(3, most: 10, skills: Mend), Member(20, most: 100) })));
	}

	[Fact]
	public void BetweenTwoAsHurt_ItIsTheEarlier()
	{
		Assert.Equal(Second, ((SkillOrder)Orders(Fight(new[] { Member(20, skills: Mend), Member(1, most: 10), Member(10, most: 100) }))[0]).Target);
	}

	[Fact]
	public void SomeoneDown_IsNotHealed()
	{
		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(20, skills: Mend), Member(0) })));
	}

	[Fact]
	public void ASkill_GoesBeforeAnItem()
	{
		CarriedItem[] potions = Carrying((TestFights.Potion, 2));

		Assert.Equal(new SkillOrder(First, "mend", First), OnlyOrder(Fight(new[] { Member(2, skills: Mend) }, items: potions)));
		Assert.Equal(new ItemOrder(First, "potion", First), OnlyOrder(Fight(new[] { Member(2, mana: 3, skills: Mend) }, items: potions)));
		Assert.Equal(new ItemOrder(First, "potion", First), OnlyOrder(Fight(new[] { Member(2) }, items: potions)));
	}

	[Fact]
	public void TheItems_AreNotOrderedMoreTimesThanThereAre()
	{
		CombatantSetup[] everyoneHurt = { Member(2), Member(3), Member(4) };

		Assert.Equal(
			new CombatOrder[] { new ItemOrder(First, "potion", First), new ItemOrder(Second, "potion", Second), Attack(Third) },
			Orders(Fight(everyoneHurt, items: Carrying((TestFights.Potion, 2)))));
	}

	[Fact]
	public void AnItemThatHits_IsNoHeal_EvenOneThatStealsLife()
	{
		Assert.True(TestFights.Leech.Heals);
		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(2) }, items: Carrying((TestFights.Bomb, 3), (TestFights.Leech, 3)))));
	}

	[Fact]
	public void OfTheHeals_ItGivesTheOneThatHealsMost_AndTheCheapestOnATie()
	{
		SkillValues better = Skill("better", 6, SkillTarget.OneAlly, Heal(EffectKind.FixedHealth, 5), Heal(EffectKind.FixedHealth, 5));
		Assert.Equal("better", ((SkillOrder)OnlyOrder(Fight(new[] { Member(2, skills: new[] { Mend, better }) }))).SkillId);

		// At 12 of 30 only 18 are missing, so both heal the same, and the one for 5 will do.
		SkillValues full = Skill("full", 9, SkillTarget.OneAlly, Heal(EffectKind.HealthShare, 100));
		SkillValues enough = Skill("enough", 5, SkillTarget.OneAlly, Heal(EffectKind.FixedHealth, 18));
		Assert.Equal("enough", ((SkillOrder)OnlyOrder(Fight(new[] { Member(12, most: 30, skills: new[] { full, enough }) }))).SkillId);

		ItemValues bigPotion = new("big_potion", "item.big_potion", SkillTarget.OneAlly, new[] { Heal(EffectKind.FixedHealth, 18) });
		Assert.Equal(new ItemOrder(First, "big_potion", First), OnlyOrder(Fight(new[] { Member(2) }, items: Carrying((TestFights.Potion, 1), (bigPotion, 1)))));
	}

	[Fact]
	public void ItHitsWithWhatDoesMostDamageInAll_CountingTheHitsAndTheEnemiesStanding()
	{
		SkillValues spark = Skill("spark", 3, SkillTarget.OneFoe, OfTheAttack(150));
		SkillValues flurry = Skill("flurry", 4, SkillTarget.OneFoe, OfTheAttack(80), OfTheAttack(80));
		SkillValues wave = Skill("wave", 5, SkillTarget.AllFoes, Fixed(7));
		CombatantSetup[] party = { Member(20, skills: new[] { spark, flurry, wave }) };

		// 15, 16 and 7 for each enemy.
		Assert.Equal(new SkillOrder(First, "flurry", CombatantId.Enemy(0)), OnlyOrder(Fight(party, enemies: new[] { 50, 50 })));
		Assert.Equal(new SkillOrder(First, "wave", null), OnlyOrder(Fight(party, enemies: new[] { 50, 50, 50 })));

		// Two of the three are down.
		Assert.Equal(new SkillOrder(First, "flurry", CombatantId.Enemy(2)), OnlyOrder(Fight(party, enemies: new[] { 0, 0, 50 })));
	}

	[Fact]
	public void ATie_GoesToTheCheapest_AndTheAttackCostsNothing()
	{
		SkillValues dear = Skill("dear", 8, SkillTarget.OneFoe, Fixed(15));
		SkillValues cheap = Skill("cheap", 3, SkillTarget.OneFoe, OfTheAttack(150));
		Assert.Equal("cheap", ((SkillOrder)OnlyOrder(Fight(new[] { Member(20, skills: new[] { dear, cheap }) }))).SkillId);

		SkillValues same = Skill("same", 1, SkillTarget.OneFoe, OfTheAttack(100));
		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(20, skills: same) })));
	}

	[Fact]
	public void AShareOfTheAttack_SplitOverSeveralHits_TiesWithTheSameInOne()
	{
		Assert.True(0.4 + 0.8 > 1.2, "In doubles, one is a little more than the other.");
		SkillValues split = Skill("split", 2, SkillTarget.OneFoe, OfTheAttack(40), OfTheAttack(80));
		SkillValues whole = Skill("whole", 1, SkillTarget.OneFoe, OfTheAttack(120));

		Assert.Equal("whole", ((SkillOrder)OnlyOrder(Fight(new[] { Member(20, attack: 1, skills: new[] { split, whole }) }))).SkillId);
	}

	[Fact]
	public void ItOnlyUsesWhatItCanPayFor()
	{
		SkillValues spark = Skill("spark", 3, SkillTarget.OneFoe, OfTheAttack(150));
		SkillValues blast = Skill("blast", 9, SkillTarget.OneFoe, OfTheAttack(900));
		SkillValues[] both = { blast, spark };

		Assert.Equal("blast", ((SkillOrder)OnlyOrder(Fight(new[] { Member(20, mana: 9, skills: both) }))).SkillId);
		Assert.Equal("spark", ((SkillOrder)OnlyOrder(Fight(new[] { Member(20, mana: 8, skills: both) }))).SkillId);
		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(20, mana: 2, skills: both) })));
	}

	[Fact]
	public void AFixedDamage_CountsTheLevel()
	{
		// 8 and a tenth more per level after the first, against an attack of 10.
		SkillValues bolt = Skill("bolt", 3, SkillTarget.OneFoe, Fixed(8, perLevelPercent: 10));

		Assert.Equal(Attack(First), OnlyOrder(Fight(new[] { Member(20, level: 3, skills: bolt) })));
		Assert.Equal("bolt", ((SkillOrder)OnlyOrder(Fight(new[] { Member(20, level: 4, skills: bolt) }))).SkillId);
	}

	[Fact]
	public void AFixedHeal_CountsTheLevel()
	{
		// 5 and as much again per level after the first, against a heal of 8.
		SkillValues growing = Skill("growing", 3, SkillTarget.OneAlly, Heal(EffectKind.FixedHealth, 5, perLevelPercent: 100));
		SkillValues steady = Skill("steady", 3, SkillTarget.OneAlly, Heal(EffectKind.FixedHealth, 8));

		Assert.Equal(new SkillOrder(First, "steady", First), OnlyOrder(Fight(new[] { Member(10, most: 100, skills: new[] { growing, steady }) })));
		Assert.Equal(new SkillOrder(First, "growing", First), OnlyOrder(Fight(new[] { Member(10, most: 100, level: 2, skills: new[] { growing, steady }) })));
	}

	[Fact]
	public void ItAims_WhereAttackingWould()
	{
		SkillValues spark = Skill("spark", 3, SkillTarget.OneFoe, OfTheAttack(150));
		CombatRunner fight = Fight(new[] { Member(20, skills: spark), Member(20) }, enemies: new[] { 0, 50, 50 });

		CombatantId[] attacked = new AttackStrategy().OrdersFor(fight).Select(order => ((AttackOrder)order).Target).ToArray();

		Assert.Equal(new CombatOrder[] { new SkillOrder(First, "spark", attacked[0]), new AttackOrder(Second, attacked[1]) }, Orders(fight));
	}
}
