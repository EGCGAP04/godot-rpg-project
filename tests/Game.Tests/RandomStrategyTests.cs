using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="RandomStrategy"/> with its dice scripted, each roll with how many it
/// has to pick among: so every choice open to the player is as likely, and fleeing is none of
/// them.
/// </summary>
public class RandomStrategyTests
{
	private const int AttackCommand = 0;
	private const int SkillsCommand = 1;
	private const int ItemsCommand = 2;

	private static readonly SkillValues Spark = new("spark", "skill.spark", 3, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });
	private static readonly SkillValues Mend = new("mend", "skill.mend", 4, SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.HealthShare, 30, 0, 0) });
	private static readonly SkillValues Wave = new("wave", "skill.wave", 9, SkillTarget.AllFoes, new[] { new EffectValues(EffectKind.FixedDamage, 4, 0, 0) });

	private static CombatantSetup Member(int mana, params SkillValues[] skills) =>
		new("speaker.someone", TestTuning.Stats(healthPoints: 20, attackDamage: 4, manaPoints: 10), 20, mana, level: 1, skills);

	/// <summary>A fight with two enemies that can be fled, waiting for its first orders.</summary>
	private static CombatRunner Fight(CombatantSetup[] party, params CarriedItem[] items) => CombatRunner.Start(
		party,
		Enumerable.Repeat(CombatantSetup.AtFull("enemy.someone", TestTuning.Stats(healthPoints: 50)), 2).ToArray(),
		items,
		canFlee: true,
		TestTuning.Formulas(),
		TestTuning.Combat(),
		new ScriptedCombatRandom());

	private static IReadOnlyList<CombatOrder> Orders(CombatRunner fight, ScriptedCombatRandom dice)
	{
		IReadOnlyList<CombatOrder> orders = new RandomStrategy(dice).OrdersFor(fight);
		dice.RequireUsedUp();
		return orders;
	}

	[Fact]
	public void AnAttack_IsOneCommandOfTheThree_AndAnyOfTheEnemies()
	{
		// Three and not five: there are no items, and the fight could be fled.
		ScriptedCombatRandom dice = new ScriptedCombatRandom().Index(AttackCommand, among: 3).Index(1, among: 2);

		Assert.Equal(new AttackOrder(CombatantId.Party(0), CombatantId.Enemy(1)), Assert.Single(Orders(Fight(new[] { Member(10) }), dice)));
	}

	[Fact]
	public void Defending_IsTheLastCommandItKnows()
	{
		Assert.IsType<DefendOrder>(Assert.Single(Orders(Fight(new[] { Member(10) }), new ScriptedCombatRandom().Index(2, among: 3))));
		Assert.IsType<DefendOrder>(Assert.Single(Orders(Fight(new[] { Member(10) }, new CarriedItem(TestFights.Potion, 1)), new ScriptedCombatRandom().Index(3, among: 4))));
	}

	[Fact]
	public void FromTheSkills_ItPicksAmongThoseItCanChoose()
	{
		SkillValues[] skills = { Wave, Spark, Mend };

		// At 8 of 10: focus, meditate, spark and mend, and not the wave for 9.
		Assert.IsType<FocusOrder>(Only(8, 0, among: 4));
		Assert.IsType<MeditateOrder>(Only(8, 1, among: 4));

		// At the most there is nothing to meditate for, and the wave can be paid.
		Assert.Equal(new SkillOrder(CombatantId.Party(0), "wave", null), Only(10, 1, among: 4));

		CombatOrder Only(int mana, int entry, int among) =>
			Assert.Single(Orders(Fight(new[] { Member(mana, skills) }), new ScriptedCombatRandom().Index(SkillsCommand, among: 3).Index(entry, among)));
	}

	[Fact]
	public void ASkill_GoesToAnyOfItsTargets()
	{
		CombatRunner fight = Fight(new[] { Member(8, Spark, Mend), Member(8, Spark, Mend) });

		var dice = new ScriptedCombatRandom();
		dice.Index(SkillsCommand, among: 3).Index(2, among: 4).Index(1, among: 2);
		dice.Index(SkillsCommand, among: 3).Index(3, among: 4).Index(0, among: 2);

		Assert.Equal(
			new CombatOrder[] { new SkillOrder(CombatantId.Party(0), "spark", CombatantId.Enemy(1)), new SkillOrder(CombatantId.Party(1), "mend", CombatantId.Party(0)) },
			Orders(fight, dice));
	}

	[Fact]
	public void TheLastOfAnItem_IsNotThereForTheNextMember()
	{
		CombatRunner fight = Fight(new[] { Member(10), Member(10), Member(10) }, new CarriedItem(TestFights.Potion, 1), new CarriedItem(TestFights.Bomb, 1));

		var dice = new ScriptedCombatRandom();
		dice.Index(ItemsCommand, among: 4).Index(0, among: 2).Index(2, among: 3);
		dice.Index(ItemsCommand, among: 4).Index(0, among: 1);
		dice.Index(AttackCommand, among: 3).Index(0, among: 2);

		Assert.Equal(
			new CombatOrder[] { new ItemOrder(CombatantId.Party(0), "potion", CombatantId.Party(2)), new ItemOrder(CombatantId.Party(1), "bomb", null), new AttackOrder(CombatantId.Party(2), CombatantId.Enemy(0)) },
			Orders(fight, dice));
	}

	/// <summary>
	/// With the fight's own seed the strategy would get the very rolls the fight makes, and
	/// what it chooses would depend on how the round is going to go.
	/// </summary>
	[Fact]
	public void InARun_ItsDiceAreItsOwn_AndNotTheFights()
	{
		LoadedGame game = TestGame.With(TestFights.Foe());
		int[] seeds = Enumerable.Range(1, 20).ToArray();

		CombatOrder[] inARun = seeds.SelectMany(seed => PartyStrategies.For(PartyStrategies.Random, game, seed).OrdersFor(AFight())).ToArray();

		Assert.Equal(seeds.SelectMany(seed => With(FightSeeds.ForStrategy(seed))), inARun);
		Assert.NotEqual(seeds.SelectMany(seed => With(seed)), inARun);

		CombatRunner AFight() => Fight(new[] { Member(8, Spark, Mend), Member(8, Spark, Mend) });

		IReadOnlyList<CombatOrder> With(int seed) => new RandomStrategy(new SeededCombatRandom(seed)).OrdersFor(AFight());
	}
}
