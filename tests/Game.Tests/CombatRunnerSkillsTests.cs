using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises a member's skills in <see cref="CombatRunner"/> (#106), with scripted rolls:
/// the cost, the targets and where they move, each effect, life steal, and the orders
/// refused. Fighters have no luck and no armor unless a test says so, a hit rate of 90 and
/// 20 mana, so a plain hit does its base damage. Every test requires its script used up.
/// </summary>
public class CombatRunnerSkillsTests
{
	private static CombatantId P(int position) => CombatantId.Party(position);

	private static CombatantId E(int position) => CombatantId.Enemy(position);

	private static EffectValues Damage(int percent, int drain = 0) => new(EffectKind.AttackDamage, percent, perLevelPercent: 0, drainPercent: drain);

	private static EffectValues Fixed(int amount, int perLevel = 0) => new(EffectKind.FixedDamage, amount, perLevel, drainPercent: 0);

	private static EffectValues Share(int percent) => new(EffectKind.HealthShare, percent, perLevelPercent: 0, drainPercent: 0);

	private static EffectValues FixedHeal(int amount, int perLevel = 0) => new(EffectKind.FixedHealth, amount, perLevel, drainPercent: 0);

	private static SkillValues Skill(string id, int cost, SkillTarget target, params EffectValues[] effects) =>
		new(id, SkillValues.NameKeyOf(id), cost, target, effects);

	private static readonly SkillValues Spark = Skill("spark", 3, SkillTarget.OneFoe, Damage(150));

	private static readonly SkillValues Mend = Skill("mend", 4, SkillTarget.OneAlly, Share(30));

	private static readonly SkillValues Wave = Skill("wave", 5, SkillTarget.AllFoes, Fixed(10));

	private static readonly SkillValues Leech = Skill("leech", 4, SkillTarget.OneFoe, Damage(100, drain: 50));

	private static CombatantSetup Member(int health, int attack, int agility, int? healthLeft = null, int mana = 20, int level = 1, SkillValues[] skills = null) =>
		new(
			"speaker.someone",
			TestTuning.Stats(healthPoints: health, attackDamage: attack, manaPoints: 20, agility: agility, hitRate: 90),
			healthLeft ?? health,
			mana,
			level,
			skills ?? new[] { Spark, Mend, Wave, Leech });

	private static CombatantSetup Foe(int health, int attack, int agility, int armor = 0, int? healthLeft = null) =>
		new(
			"enemy.foe",
			TestTuning.Stats(healthPoints: health, attackDamage: attack, armor: armor, agility: agility, hitRate: 90),
			healthLeft ?? health,
			0,
			level: 1,
			skills: TestRoster.NoSkills);

	private static CombatRunner Start(ScriptedCombatRandom random, CombatantSetup[] party, params CombatantSetup[] enemies) =>
		CombatRunner.Start(party, enemies, TestFights.NoItems, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);

	private static SkillOrder Use(int member, SkillValues skill, CombatantId? target) => new(P(member), skill.Id, target);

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

	// --- Paying, and one enemy ---

	[Fact]
	public void ASkillOnOneEnemy_IsPaidForOnItsTurn_AndHitsWithItsOwnBase()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Spark, E(0)));

		// 150% of an attack of 10.
		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "spark", 17),
				new AttackResolved(P(0), E(0), Hit(15), 15, 85),
				new AttackResolved(E(0), P(0), AttackResult.Missed, 0, 100)
			},
			events);
		Assert.Equal(17, runner.Party[0].ManaPoints);
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillsDamage_GoesThroughThePipeline_AsASkill()
	{
		// Against 50 armor a skill is reduced by its own curve, not an attack's.
		BaseStats member = TestTuning.Stats(healthPoints: 100, attackDamage: 10, manaPoints: 20, agility: 30, hitRate: 90);
		BaseStats foe = TestTuning.Stats(healthPoints: 100, attackDamage: 5, armor: 50, agility: 10, hitRate: 90);
		var pipeline = new DamagePipeline(TestTuning.Formulas(), TestTuning.Combat());
		int asSkill = pipeline.Resolve(member, foe, 15, ActionKind.Skill, new ScriptedCombatRandom().Hit(), defending: false).Damage;
		int asAttack = pipeline.Resolve(member, foe, 15, ActionKind.Attack, new ScriptedCombatRandom().Hit(), defending: false).Damage;

		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Foe(100, 5, 10, armor: 50));

		CombatEvent[] events = PlayRound(runner, Use(0, Spark, E(0)));

		Assert.NotEqual(asAttack, asSkill);
		Assert.Equal(asSkill, events.OfType<AttackResolved>().First().DamageTaken);
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillThatCostsNothing_LeavesTheManaAsItWas()
	{
		SkillValues free = Skill("free", 0, SkillTarget.OneFoe, Damage(100));
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, mana: 0, skills: new[] { free }) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, free, E(0)));

		Assert.Equal(new SkillUsed(P(0), "free", 0), events[0]);
		random.RequireUsedUp();
	}

	[Fact]
	public void AFocus_RaisesASkillFromTheAttack()
	{
		// Focused, the attack of 10 is 15, and 150% of it is 22.5.
		var random = new ScriptedCombatRandom().EnemyMisses().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Foe(100, 5, 10));

		PlayRound(runner, new FocusOrder(P(0)));
		CombatEvent[] events = PlayRound(runner, Use(0, Spark, E(0)));

		Assert.Equal(new AttackResolved(P(0), E(0), Hit(22), 22, 78), events[1]);
		random.RequireUsedUp();
	}

	[Fact]
	public void AFixedDamage_GrowsWithTheUsersLevel_AndNotWithAFocus()
	{
		// 10 * (100 + 50 * (3 - 1)) / 100 = 20, focused or not.
		SkillValues grows = Skill("grows", 1, SkillTarget.OneFoe, Fixed(10, perLevel: 50));
		var random = new ScriptedCombatRandom().EnemyMisses().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, level: 3, skills: new[] { grows }) }, Foe(100, 5, 10));

		PlayRound(runner, new FocusOrder(P(0)));
		CombatEvent[] events = PlayRound(runner, Use(0, grows, E(0)));

		Assert.Equal(new AttackResolved(P(0), E(0), Hit(20), 20, 80), events[1]);
		random.RequireUsedUp();
	}

	[Fact]
	public void AFocus_RaisesAFixedDamagesCritical_WhichReadsTheAttack()
	{
		// A focus leaves a fixed damage's base alone, but a critical's damage reads the
		// attack (150 + attack / 5 + luck / 5), and while the focus lasts everything that
		// reads it reads it raised (decided 2026-11-29). With an attack of 10 and a luck of
		// 50, the critical is 162%; focused, with the attack at 15, it is 163%.
		SkillValues blast = Skill("blast", 1, SkillTarget.OneFoe, Fixed(100));
		var lucky = new CombatantSetup(
			"speaker.someone",
			TestTuning.Stats(healthPoints: 100, attackDamage: 10, manaPoints: 20, agility: 30, luck: 50, hitRate: 90),
			100,
			20,
			1,
			new[] { blast });

		AttackResolved CriticalAfter(CombatOrder first)
		{
			// It lands, is not evaded, is critical, and does not vary.
			var random = new ScriptedCombatRandom().EnemyMisses();
			random.Percent(0).Percent(CombatRolls.Max).Percent(0).Percent(50);
			random.EnemyMisses();
			CombatRunner runner = Start(random, new[] { lucky }, Foe(500, 5, 10));

			PlayRound(runner, first);
			CombatEvent[] events = PlayRound(runner, Use(0, blast, E(0)));

			random.RequireUsedUp();
			return Assert.IsType<AttackResolved>(events[1]);
		}

		Assert.Equal(new AttackResolved(P(0), E(0), AttackResult.Hit(162, isCritical: true), 162, 338), CriticalAfter(new DefendOrder(P(0))));
		Assert.Equal(new AttackResolved(P(0), E(0), AttackResult.Hit(163, isCritical: true), 163, 337), CriticalAfter(new FocusOrder(P(0))));
	}

	[Fact]
	public void ASkillOnAnEnemyWhoWentDown_MovesToAnotherStandingOne_WithARoll()
	{
		var random = new ScriptedCombatRandom()
			.Hit()
			.Target(0, among: 1).Hit()
			.Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30), Member(100, 10, 20) }, Foe(5, 5, 5), Foe(100, 5, 4));

		CombatEvent[] events = PlayRound(runner, new AttackOrder(P(0), E(0)), Use(1, Spark, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new CombatantDowned(E(0)),
				new SkillUsed(P(1), "spark", 17),
				new AttackResolved(P(1), E(1), Hit(15), 15, 85),
				new AttackResolved(E(1), P(0), AttackResult.Missed, 0, 100)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void AMemberWhoGoesDownBeforeTheirTurn_PaysNothing()
	{
		var random = new ScriptedCombatRandom().Target(1, among: 2).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30), Member(10, 10, 5) }, Foe(100, 50, 20));

		CombatEvent[] events = PlayRound(runner, new DefendOrder(P(0)), Use(1, Spark, E(0)));

		Assert.DoesNotContain(events, happened => happened is SkillUsed);
		Assert.Equal(20, runner.Party[1].ManaPoints);
		Assert.True(runner.Party[1].IsDown);
		random.RequireUsedUp();
	}

	// --- Every enemy ---

	[Fact]
	public void ASkillOnEveryEnemy_HitsEachStandingOne_InTheGroupsOrder_WithNoTargetRoll()
	{
		var random = new ScriptedCombatRandom().Hit().Hit().EnemyMisses().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Foe(100, 5, 10), Foe(100, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, Wave, null));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "wave", 15),
				new AttackResolved(P(0), E(0), Hit(10), 10, 90),
				new AttackResolved(P(0), E(1), Hit(10), 10, 90)
			},
			events.Take(3));
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillOnEveryEnemy_LeavesOutOneThatWentDownBeforeTheTurn()
	{
		var random = new ScriptedCombatRandom().Hit().Hit().Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30), Member(100, 10, 20) }, Foe(5, 5, 5), Foe(100, 5, 4));

		CombatEvent[] events = PlayRound(runner, new AttackOrder(P(0), E(0)), Use(1, Wave, null));

		Assert.Equal(new AttackResolved(P(1), E(1), Hit(10), 10, 90), events[3]);
		Assert.Single(events.OfType<AttackResolved>(), attack => attack.Attacker == P(1));
		random.RequireUsedUp();
	}

	[Fact]
	public void ATargetThatGoesDown_TakesNoneOfTheEffectsLeft_AndTheNextTargetTakesThemAll()
	{
		SkillValues twice = Skill("twice", 5, SkillTarget.AllFoes, Fixed(10), Fixed(10));
		var random = new ScriptedCombatRandom().Hit().Hit().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, skills: new[] { twice }) }, Foe(10, 5, 10), Foe(100, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, twice, null));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "twice", 15),
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new CombatantDowned(E(0)),
				new AttackResolved(P(0), E(1), Hit(10), 10, 90),
				new AttackResolved(P(0), E(1), Hit(10), 10, 80),
				new AttackResolved(E(1), P(0), AttackResult.Missed, 0, 100)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void AFightThatEnds_HalfWayThroughASkill_EndsThere()
	{
		SkillValues twice = Skill("twice", 5, SkillTarget.AllFoes, Fixed(10), Fixed(10));
		var random = new ScriptedCombatRandom().Hit().Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, skills: new[] { twice }), Member(100, 10, 5) }, Foe(10, 5, 10), Foe(10, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, twice, null), Use(1, Spark, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "twice", 15),
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new CombatantDowned(E(0)),
				new AttackResolved(P(0), E(1), Hit(10), 10, 0),
				new CombatantDowned(E(1)),
				new FightEnded(CombatResult.Won)
			},
			events);
		Assert.Equal(20, runner.Party[1].ManaPoints);
		random.RequireUsedUp();
	}

	// --- Heals ---

	[Fact]
	public void AHeal_GivesAShareOfTheTargetsMostHealth_AndRollsNothing()
	{
		var random = new ScriptedCombatRandom().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Mend, P(0)));

		Assert.Equal(new CombatEvent[] { new SkillUsed(P(0), "mend", 16), new Healed(P(0), P(0), 30, 80) }, events.Take(2));
		Assert.Equal(80, runner.Party[0].HealthPoints);
		random.RequireUsedUp();
	}

	[Fact]
	public void AHeal_StopsAtTheMost_AndOnSomeoneAtTheirMostHealsNothing_ButIsSpent()
	{
		var random = new ScriptedCombatRandom().Target(0, among: 2).Miss();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30), Member(100, 10, 20, healthLeft: 90) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Mend, P(0)), Use(1, Mend, P(1)));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "mend", 16),
				new Healed(P(0), P(0), 0, 100),
				new SkillUsed(P(1), "mend", 16),
				new Healed(P(1), P(1), 10, 100)
			},
			events.Take(4));
		random.RequireUsedUp();
	}

	[Fact]
	public void AFixedHeal_GrowsWithTheUsersLevel()
	{
		// 15 * (100 + 10 * (4 - 1)) / 100 = 19.5, rounded down.
		SkillValues salve = Skill("salve", 2, SkillTarget.OneAlly, FixedHeal(15, perLevel: 10));
		var random = new ScriptedCombatRandom().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50, level: 4, skills: new[] { salve }) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, salve, P(0)));

		Assert.Equal(new Healed(P(0), P(0), 19, 69), events[1]);
		random.RequireUsedUp();
	}

	[Fact]
	public void AHealOnAnAllyWhoWentDown_MovesToTheAllyMostHurt_TheEarlierOnATie()
	{
		// The enemy downs P1 first. Then, of those standing, P0 has 90%, and P2 and P3 have
		// 50% each: P2, earlier in the party's order, takes 30% of 60.
		var random = new ScriptedCombatRandom().Target(1, among: 4).Hit();
		CombatRunner runner = Start(
			random,
			new[] { Member(100, 10, 30, healthLeft: 90), Member(10, 10, 20), Member(60, 10, 15, healthLeft: 30), Member(40, 10, 12, healthLeft: 20) },
			Foe(100, 50, 40));

		CombatEvent[] events = PlayRound(runner, Use(0, Mend, P(1)), new DefendOrder(P(1)), new DefendOrder(P(2)), new DefendOrder(P(3)));

		Assert.Equal(
			new CombatEvent[]
			{
				new Defended(P(1)),
				new Defended(P(2)),
				new Defended(P(3)),
				new AttackResolved(E(0), P(1), Hit(25), 25, 0),
				new CombatantDowned(P(1)),
				new SkillUsed(P(0), "mend", 16),
				new Healed(P(0), P(2), 18, 48)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void TheAllyMostHurt_IsFoundExactly_NotByARoundedPercentage()
	{
		// P2 has 1 of 3 (33.3…%) and P3 33 of 100 (33%): rounded to whole percentages they
		// would tie, and P2 would take it.
		var random = new ScriptedCombatRandom().Target(1, among: 4).Hit();
		CombatRunner runner = Start(
			random,
			new[] { Member(100, 10, 30), Member(10, 10, 20), Member(3, 10, 15, healthLeft: 1), Member(100, 10, 12, healthLeft: 33) },
			Foe(100, 50, 40));

		CombatEvent[] events = PlayRound(runner, Use(0, Mend, P(1)), new DefendOrder(P(1)), new DefendOrder(P(2)), new DefendOrder(P(3)));

		Assert.Equal(new Healed(P(0), P(3), 30, 63), events.Last());
		random.RequireUsedUp();
	}

	// --- Life steal ---

	[Fact]
	public void LifeSteal_FollowsTheHit_WithItsShareOfTheHealthLost()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "leech", 16),
				new AttackResolved(P(0), E(0), Hit(10), 10, 90),
				new Drained(P(0), 5, 55)
			},
			events.Take(3));
		Assert.Equal(55, runner.Party[0].HealthPoints);
		random.RequireUsedUp();
	}

	[Fact]
	public void AHitThatMisses_StealsNothing()
	{
		var random = new ScriptedCombatRandom().Miss().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(new CombatEvent[] { new AttackResolved(P(0), E(0), AttackResult.Missed, 0, 100), new Drained(P(0), 0, 50) }, events.Skip(1).Take(2));
		random.RequireUsedUp();
	}

	[Fact]
	public void LifeSteal_StopsAtTheUsersMost()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 98) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(new Drained(P(0), 2, 100), events[2]);
		random.RequireUsedUp();
	}

	[Fact]
	public void TheHitThatEndsTheFight_StealsToo_BeforeItsTargetGoesDown()
	{
		var random = new ScriptedCombatRandom().Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(10, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "leech", 16),
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new Drained(P(0), 5, 55),
				new CombatantDowned(E(0)),
				new FightEnded(CombatResult.Won)
			},
			events);
		random.RequireUsedUp();
	}

	[Theory]
	[InlineData(3, 1)]
	[InlineData(1, 0)]
	public void LifeSteal_CountsTheHealthTheTargetHadLeft_NotTheDamagePastIt(int healthLeft, int drained)
	{
		var random = new ScriptedCombatRandom().Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10, healthLeft: healthLeft));

		CombatEvent[] events = PlayRound(runner, Use(0, Leech, E(0)));

		// The hit is still told whole: only what is given back changes.
		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(P(0), "leech", 16),
				new AttackResolved(P(0), E(0), Hit(10), 10, 0),
				new Drained(P(0), drained, 50 + drained),
				new CombatantDowned(E(0)),
				new FightEnded(CombatResult.Won)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void LifeSteal_OnEveryEnemy_CountsWhatEachOneLost()
	{
		SkillValues tide = Skill("tide", 4, SkillTarget.AllFoes, Damage(100, drain: 50));
		var random = new ScriptedCombatRandom().Hit().Hit().EnemyMisses();
		CombatRunner runner = Start(
			random,
			new[] { Member(100, 10, 30, healthLeft: 50, skills: new[] { tide }) },
			Foe(100, 5, 10, healthLeft: 3),
			Foe(100, 5, 9));

		CombatEvent[] events = PlayRound(runner, Use(0, tide, null));

		Assert.Equal(new[] { new Drained(P(0), 1, 51), new Drained(P(0), 5, 56) }, events.OfType<Drained>());
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillThatStealsNoLife_HasNoDrainedEvent()
	{
		var random = new ScriptedCombatRandom().Hit().EnemyMisses();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: 50) }, Foe(100, 5, 10));

		CombatEvent[] events = PlayRound(runner, Use(0, Spark, E(0)));

		Assert.DoesNotContain(events, happened => happened is Drained);
		random.RequireUsedUp();
	}

	// --- Orders refused, and what can be used ---

	[Fact]
	public void ASkillOrder_ThatCannotBeCarriedOut_IsRefused_BeforeAnythingChangesOrIsRolled()
	{
		var random = new ScriptedCombatRandom();
		CombatRunner runner = Start(
			random,
			new[] { Member(100, 10, 30), Member(100, 10, 20, mana: 2), Member(100, 10, 10, healthLeft: 0) },
			Foe(100, 5, 10),
			Foe(100, 5, 9, healthLeft: 0));

		CombatOrder[] refused =
		{
			new SkillOrder(P(0), "fire", E(0)),
			Use(0, Spark, P(1)),
			Use(0, Spark, E(1)),
			Use(0, Spark, E(5)),
			Use(0, Spark, null),
			Use(0, Mend, E(0)),
			Use(0, Mend, P(2)),
			Use(0, Mend, P(7)),
			Use(0, Mend, null),
			Use(0, Wave, E(0)),
		};

		foreach (CombatOrder order in refused)
			Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { order, new DefendOrder(P(1)) }));

		// The member with 2 mana cannot pay for a spark of 3.
		Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new CombatOrder[] { new DefendOrder(P(0)), Use(1, Spark, E(0)) }));

		Assert.Equal(CombatStep.AwaitingOrders, runner.Step);
		Assert.Empty(runner.TakeEvents());
		Assert.Equal(new[] { 20, 2 }, runner.Party.Take(2).Select(member => member.ManaPoints));
		random.RequireUsedUp();
	}

	[Fact]
	public void CanUseSkill_IsAMemberStanding_WithTheSkill_AndItsMana()
	{
		CombatRunner runner = Start(
			new ScriptedCombatRandom(),
			new[] { Member(100, 10, 30), Member(100, 10, 20, mana: 3), Member(100, 10, 10, healthLeft: 0) },
			Foe(100, 5, 10));

		Assert.True(runner.CanUseSkill(P(0), "spark"));
		Assert.True(runner.CanUseSkill(P(1), "spark"));
		Assert.False(runner.CanUseSkill(P(1), "mend"));
		Assert.False(runner.CanUseSkill(P(0), "fire"));
		Assert.False(runner.CanUseSkill(P(2), "spark"));
		Assert.Throws<ArgumentException>(() => runner.CanUseSkill(E(0), "spark"));
		Assert.Throws<ArgumentException>(() => runner.CanUseSkill(P(5), "spark"));
	}

	[Fact]
	public void AMember_UsesTheSkillsOfTheirSetup_AndNoOthers()
	{
		CombatRunner runner = Start(new ScriptedCombatRandom(), new[] { Member(100, 10, 30, skills: new[] { Mend }) }, Foe(100, 5, 10));

		Assert.Equal(new[] { Mend }, runner.Party[0].Skills);
		Assert.Throws<ArgumentException>(() => runner.SubmitOrders(new[] { Use(0, Spark, E(0)) }));
	}
}
