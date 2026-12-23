using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises a member's items in <see cref="CombatRunner"/> (#106), with scripted rolls:
/// spending, the targets and the item that is not used, each kind of effect, the orders
/// refused, and what the fight carries and spent. Fighters have no luck and no armor
/// unless a test says so, and a hit rate of 90, so a plain hit does its base damage. Every
/// test requires its script used up.
/// </summary>
public class CombatRunnerItemsTests
{
	private static CombatantId P(int position) => CombatantId.Party(position);

	private static CombatantId E(int position) => CombatantId.Enemy(position);

	private static ItemValues Item(string id, SkillTarget target, params EffectValues[] effects) =>
		new(id, ItemValues.NameKeyOf(id), target, effects);

	private static readonly ItemValues Potion = Item("potion", SkillTarget.OneAlly, new EffectValues(EffectKind.FixedHealth, 15, perLevelPercent: 0, drainPercent: 0));

	private static readonly ItemValues Bomb = Item("bomb", SkillTarget.AllFoes, new EffectValues(EffectKind.FixedDamage, 10, perLevelPercent: 0, drainPercent: 0));

	private static readonly ItemValues Dart = Item("dart", SkillTarget.OneFoe, new EffectValues(EffectKind.FixedDamage, 15, perLevelPercent: 0, drainPercent: 0));

	private static readonly ItemValues Leech = Item("leech", SkillTarget.OneFoe, new EffectValues(EffectKind.FixedDamage, 10, perLevelPercent: 0, drainPercent: 50));

	private static CarriedItem[] Carrying(params (ItemValues Item, int Count)[] items) =>
		items.Select(entry => new CarriedItem(entry.Item, entry.Count)).ToArray();

	private static readonly CarriedItem[] OneOfEach = Carrying((Potion, 1), (Bomb, 1), (Dart, 1), (Leech, 1));

	private static CombatantSetup Member(int health, int attack, int agility, int? healthLeft = null) =>
		new(
			"speaker.someone",
			TestTuning.Stats(healthPoints: health, attackDamage: attack, manaPoints: 20, agility: agility, hitRate: 90),
			healthLeft ?? health,
			20,
			level: 1,
			TestRoster.NoSkills);

	private static CombatantSetup Foe(int health, int attack, int agility, int armor = 0, int? healthLeft = null) =>
		new(
			"enemy.foe",
			TestTuning.Stats(healthPoints: health, attackDamage: attack, armor: armor, agility: agility, hitRate: 90),
			healthLeft ?? health,
			0,
			level: 1,
			skills: TestRoster.NoSkills);

	private static CombatRunner Start(ScriptedCombatRandom random, CarriedItem[] items, CombatantSetup[] party, params CombatantSetup[] enemies) =>
		CombatRunner.Start(party, enemies, items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);

	private static ItemOrder Use(int member, ItemValues item, CombatantId? target) => new(P(member), item.Id, target);

	/// <summary>Submits the orders, answers every enemy attack as worked out, and hands over the round's events after its start.</summary>
	private static CombatEvent[] PlayRound(CombatRunner runner, params CombatOrder[] orders)
	{
		runner.SubmitOrders(orders);

		while (runner.Step == CombatStep.EnemyAttackPending)
			runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);

		IReadOnlyList<CombatEvent> events = runner.TakeEvents();
		Assert.IsType<RoundStarted>(events[0]);
		return events.Skip(1).ToArray();
	}

	private static AttackResult Hit(int damage) => AttackResult.Hit(damage, isCritical: false);

	// --- Using one ---

	[Fact]
	public void AnItemOnAnAlly_IsSpentOnItsTurn_AndHealsWithNoRoll()
	{
		var random = new ScriptedCombatRandom().EnemyMisses();
		CombatRunner runner = Start(random, Carrying((Potion, 2)), new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Potion, P(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new ItemUsed(P(0), "potion", 1),
				new Healed(P(0), P(0), 15, 65),
				new AttackResolved(E(0), P(0), AttackResult.Missed, 0, 65)
			},
			events);
		Assert.Equal(new[] { new CarriedItem(Potion, 1) }, runner.Items);
		Assert.Equal(new[] { new ItemCount("potion", 1) }, runner.ItemsSpent);
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemOnEveryEnemy_HitsEachStandingOne_InTheGroupsOrder_WithNoTargetRoll()
	{
		var random = new ScriptedCombatRandom().Hit().Hit().EnemyMisses().EnemyMisses();
		CombatRunner runner = Start(random, OneOfEach, new[] { Member(100, 10, 30) }, Foe(100, 5, 10), Foe(100, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, Bomb, null));

		Assert.Equal(
			new CombatEvent[]
			{
				new ItemUsed(P(0), "bomb", 0),
				new AttackResolved(P(0), E(0), Hit(10), 10, 90),
				new AttackResolved(P(0), E(1), Hit(10), 10, 90)
			},
			events.Take(3));
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemsDamage_GoesThroughThePipeline_AsASkill()
	{
		// Against 50 armor an item is reduced by a skill's curve, not an attack's.
		BaseStats member = TestTuning.Stats(healthPoints: 100, attackDamage: 10, manaPoints: 20, agility: 30, hitRate: 90);
		BaseStats foe = TestTuning.Stats(healthPoints: 100, attackDamage: 5, armor: 50, agility: 10, hitRate: 90);
		var pipeline = new DamagePipeline(TestTuning.Formulas(), TestTuning.Combat());
		int asSkill = pipeline.Resolve(member, foe, 15, ActionKind.Skill, new ScriptedCombatRandom().Hit(), defending: false).Damage;
		int asAttack = pipeline.Resolve(member, foe, 15, ActionKind.Attack, new ScriptedCombatRandom().Hit(), defending: false).Damage;

		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, OneOfEach, new[] { Member(100, 10, 30) }, Foe(100, 5, 10, armor: 50));

		CombatEvent[] events = PlayRound(runner, Use(0, Dart, E(0)));

		Assert.NotEqual(asAttack, asSkill);
		Assert.Equal(asSkill, events.OfType<AttackResolved>().First().DamageTaken);
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemsLifeSteal_FollowsTheHit()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, OneOfEach, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new ItemUsed(P(0), "leech", 0),
				new AttackResolved(P(0), E(0), Hit(10), 10, 90),
				new Drained(P(0), 5, 55)
			},
			events.Take(3));
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemsLifeSteal_CountsTheHealthTheTargetHadLeft()
	{
		var random = new ScriptedCombatRandom().Hit();
		CombatRunner runner = Start(random, OneOfEach, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10, healthLeft: 3));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(new Drained(P(0), 1, 51), Assert.Single(events.OfType<Drained>()));
		random.RequireUsedUp();
	}

	[Fact]
	public void AFightThatEnds_HalfWayThroughAnItem_EndsThere()
	{
		var random = new ScriptedCombatRandom().Hit().Hit();
		CombatRunner runner = Start(random, Carrying((Bomb, 1), (Potion, 1)), new[] { Member(100, 10, 30), Member(100, 10, 5, healthLeft: 50) }, Foe(10, 5, 10), Foe(10, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, Bomb, null), Use(1, Potion, P(1)));

		Assert.Equal(
			new CombatEvent[]
			{
				new ItemUsed(P(0), "bomb", 0),
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new CombatantDowned(E(0)),
				new AttackResolved(P(0), E(1), Hit(10), 10, 0),
				new CombatantDowned(E(1)),
				new FightEnded(CombatResult.Won)
			},
			events);
		Assert.Equal(new[] { new ItemCount("bomb", 1) }, runner.ItemsSpent);
		random.RequireUsedUp();
	}

	// --- A target that went down ---

	[Fact]
	public void AnItemOnAnAllyWhoWentDown_IsNotUsed_NorSpent_AndDoesNotMove()
	{
		// The foe acts first and downs the second member, whom the first one meant to heal.
		var random = new ScriptedCombatRandom().Target(1, among: 2).Hit();
		CombatRunner runner = Start(random, Carrying((Potion, 1)), new[] { Member(100, 10, 5, healthLeft: 50), Member(10, 10, 20) }, Foe(100, 50, 30));

		CombatEvent[] events = PlayRound(runner, Use(0, Potion, P(1)), new AttackOrder(P(1), E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new AttackResolved(E(0), P(1), Hit(50), 50, 0),
				new CombatantDowned(P(1)),
				new ItemUnused(P(0), "potion", P(1))
			},
			events);
		Assert.Equal(50, runner.Party[0].HealthPoints);
		Assert.Equal(new[] { new CarriedItem(Potion, 1) }, runner.Items);
		Assert.Empty(runner.ItemsSpent);
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemOnAnEnemyWhoWentDown_IsNotUsed_AndRollsNothing()
	{
		var random = new ScriptedCombatRandom().Hit().Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, OneOfEach, new[] { Member(100, 10, 30), Member(100, 10, 20) }, Foe(5, 5, 5), Foe(100, 5, 4));

		CombatEvent[] events = PlayRound(runner, new AttackOrder(P(0), E(0)), Use(1, Dart, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new CombatantDowned(E(0)),
				new ItemUnused(P(1), "dart", E(0)),
				new AttackResolved(E(1), P(0), AttackResult.Missed, 0, 100)
			},
			events);
		Assert.Empty(runner.ItemsSpent);
		random.RequireUsedUp();
	}

	// --- How many there are ---

	[Fact]
	public void TheOrdersOfARound_CannotAskForMoreOfAnItemThanThereAre()
	{
		var random = new ScriptedCombatRandom().Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, Carrying((Potion, 1)), new[] { Member(100, 10, 30), Member(100, 10, 20) }, Foe(100, 5, 10));

		Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { Use(0, Potion, P(0)), Use(1, Potion, P(1)) }));
		Assert.Empty(runner.TakeEvents());

		runner.SubmitOrders(new CombatOrder[] { Use(0, Potion, P(0)), new DefendOrder(P(1)) });

		random.RequireUsedUp();
	}

	[Fact]
	public void TwoMembers_CanUseTheSameItem_WhenThereAreTwo()
	{
		var random = new ScriptedCombatRandom().Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, Carrying((Potion, 2)), new[] { Member(100, 10, 30, healthLeft: 50), Member(100, 10, 20, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Potion, P(0)), Use(1, Potion, P(1)));

		Assert.Equal(new[] { new ItemUsed(P(0), "potion", 1), new ItemUsed(P(1), "potion", 0) }, events.OfType<ItemUsed>());
		Assert.Equal(new[] { new CarriedItem(Potion, 0) }, runner.Items);
		Assert.Equal(new[] { new ItemCount("potion", 2) }, runner.ItemsSpent);
		random.RequireUsedUp();
	}

	[Fact]
	public void AnItemUsedUp_StaysAmongTheItems_AtNone_AndCannotBeOrderedAgain()
	{
		var random = new ScriptedCombatRandom().EnemyMisses();
		CombatRunner runner = Start(random, Carrying((Potion, 1), (Bomb, 1)), new[] { Member(100, 10, 30) }, Foe(100, 5, 10));

		PlayRound(runner, Use(0, Potion, P(0)));

		Assert.Equal(new[] { new CarriedItem(Potion, 0), new CarriedItem(Bomb, 1) }, runner.Items);
		Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { Use(0, Potion, P(0)) }));
		random.RequireUsedUp();
	}

	[Fact]
	public void TheItemsSpent_AddUpOverTheRounds_InTheOrderTheyWereGiven()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses().EnemyMisses();
		CombatRunner runner = Start(random, Carrying((Potion, 3), (Bomb, 2)), new[] { Member(100, 10, 30) }, Foe(100, 5, 10));

		PlayRound(runner, Use(0, Bomb, null));
		PlayRound(runner, Use(0, Potion, P(0)));

		Assert.Equal(new[] { new ItemCount("potion", 1), new ItemCount("bomb", 1) }, runner.ItemsSpent);
		random.RequireUsedUp();
	}

	// --- Refused ---

	[Fact]
	public void AnItemOrder_ThatCannotBeCarriedOut_IsRefused_BeforeAnythingChangesOrIsRolled()
	{
		var random = new ScriptedCombatRandom();
		CombatRunner runner = Start(
			random,
			OneOfEach,
			new[] { Member(100, 10, 30), Member(100, 10, 20), Member(100, 10, 10, healthLeft: 0) },
			Foe(100, 5, 10),
			Foe(100, 5, 9, healthLeft: 0));

		CombatOrder[] refused =
		{
			new ItemOrder(P(0), "elixir", P(0)),
			Use(0, Potion, E(0)),
			Use(0, Potion, P(2)),
			Use(0, Potion, P(7)),
			Use(0, Potion, null),
			Use(0, Dart, P(1)),
			Use(0, Dart, E(1)),
			Use(0, Dart, null),
			Use(0, Bomb, E(0)),
		};

		foreach (CombatOrder order in refused)
			Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { order, new DefendOrder(P(1)) }));

		Assert.Equal(CombatStep.AwaitingOrders, runner.Step);
		Assert.Empty(runner.TakeEvents());
		Assert.Equal(OneOfEach, runner.Items);
		random.RequireUsedUp();
	}

	[Fact]
	public void Start_RefusesItemsThatDoNotFit()
	{
		CombatantSetup[] party = { Member(100, 10, 30) };
		CombatantSetup[] enemies = { Foe(100, 5, 10) };

		CarriedItem[][] refused =
		{
			new CarriedItem[] { null },
			new[] { new CarriedItem(null, 1) },
			Carrying((Potion, 1), (Potion, 2)),
			Carrying((Potion, 0)),
			Carrying((Potion, -1)),
		};

		foreach (CarriedItem[] items in refused)
			Assert.Throws<ArgumentException>(() => Start(new ScriptedCombatRandom(), items, party, enemies));
	}

	[Fact]
	public void AFightWithNoItems_CarriesNone_AndSpendsNone()
	{
		CombatRunner runner = Start(new ScriptedCombatRandom(), TestFights.NoItems, new[] { Member(100, 10, 30) }, Foe(100, 5, 10));

		Assert.Empty(runner.Items);
		Assert.Empty(runner.ItemsSpent);
		Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { Use(0, Potion, P(0)) }));
	}
}
