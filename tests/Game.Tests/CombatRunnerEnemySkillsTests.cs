using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises an enemy's skills in <see cref="CombatRunner"/> (#106), with scripted rolls:
/// the one roll that chooses by weight, what it leaves out, and each damage it does to a
/// member as a step of its own. Members have no luck, no armor and a hit rate of 90, and
/// here they only focus or defend, so the rolls are the enemies'.
/// </summary>
public class CombatRunnerEnemySkillsTests
{
	private static CombatantId P(int position) => CombatantId.Party(position);

	private static CombatantId E(int position) => CombatantId.Enemy(position);

	private static SkillValues Skill(string id, int cost, SkillTarget target, params EffectValues[] effects) =>
		new(id, SkillValues.NameKeyOf(id), cost, target, effects);

	private static EffectValues Damage(int percent, int drain = 0) => new(EffectKind.AttackDamage, percent, perLevelPercent: 0, drainPercent: drain);

	private static EffectValues Fixed(int amount) => new(EffectKind.FixedDamage, amount, perLevelPercent: 0, drainPercent: 0);

	private static readonly SkillValues Spark = Skill("spark", 3, SkillTarget.OneFoe, Damage(150));

	private static readonly SkillValues Mend = Skill("mend", 4, SkillTarget.OneAlly, new EffectValues(EffectKind.HealthShare, 30, 0, 0));

	private static readonly SkillValues Wave = Skill("wave", 5, SkillTarget.AllFoes, Fixed(10));

	private static CombatantSetup Member(int health, int attack, int agility, int? healthLeft = null) =>
		new("speaker.someone", TestTuning.Stats(healthPoints: health, attackDamage: attack, agility: agility, hitRate: 90), healthLeft ?? health, 0, level: 1, skills: TestRoster.NoSkills);

	private static CombatantSetup Enemy(int health, int attack, int agility, int mana = 0, int attackWeight = 0, params (SkillValues Skill, int Weight)[] skills) =>
		CombatantSetup.ForEnemy(new EnemyValues(
			"caster",
			"enemy.caster",
			TestTuning.Stats(healthPoints: health, attackDamage: attack, manaPoints: mana, agility: agility, hitRate: 90),
			experience: 5,
			attackWeight,
			skills.Select(entry => new EnemySkillValues(entry.Skill, entry.Weight))));

	private static CombatRunner Start(ScriptedCombatRandom random, CombatantSetup[] party, params CombatantSetup[] enemies) =>
		CombatRunner.Start(party, enemies, TestFights.NoItems, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);

	private static AttackResult Hit(int damage) => AttackResult.Hit(damage, isCritical: false);

	private static FocusOrder Focus(int member) => new(P(member));

	/// <summary>Answers every hit as worked out and hands over the events after the round's start.</summary>
	private static CombatEvent[] Finish(CombatRunner runner)
	{
		while (runner.Step == CombatStep.EnemyAttackPending)
			runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);

		IReadOnlyList<CombatEvent> events = runner.TakeEvents();
		Assert.IsType<RoundStarted>(events[0]);
		return events.Skip(1).ToArray();
	}

	// --- Choosing ---

	[Fact]
	public void AnEnemyWithNoSkills_RollsNothingToChoose()
	{
		var random = new ScriptedCombatRandom().Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20));

		runner.SubmitOrders(new[] { Focus(0) });

		Assert.Equal(new PendingEnemyAttack(E(0), P(0), Hit(7), SkillId: null), runner.PendingAttack);
		Finish(runner);
		random.RequireUsedUp();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	public void AnEnemyWithSkills_AttacksOnTheRollsOfItsAttacksWeight(int roll)
	{
		var random = new ScriptedCombatRandom().Index(roll, among: 3).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20, mana: 6, attackWeight: 2, (Spark, 1)));

		runner.SubmitOrders(new[] { Focus(0) });

		Assert.Equal(new PendingEnemyAttack(E(0), P(0), Hit(7), SkillId: null), runner.PendingAttack);
		Finish(runner);
		random.RequireUsedUp();
	}

	[Fact]
	public void AnEnemyWithSkills_UsesOne_OnTheRollsOfItsWeight()
	{
		// 150% of an attack of 7 is 10.5.
		var random = new ScriptedCombatRandom().Index(2, among: 3).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20, mana: 6, attackWeight: 2, (Spark, 1)));

		runner.SubmitOrders(new[] { Focus(0) });

		Assert.Equal(new PendingEnemyAttack(E(0), P(0), Hit(10), SkillId: "spark"), runner.PendingAttack);

		CombatEvent[] events = Finish(runner);

		Assert.Equal(new CombatEvent[] { new SkillUsed(E(0), "spark", 3), new AttackResolved(E(0), P(0), Hit(10), 10, 90) }, events.Take(2));
		Assert.Equal(3, runner.Enemies[0].ManaPoints);
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillTheEnemyCannotPayFor_IsLeftOut_AndTheRollIsStillMade()
	{
		SkillValues big = Skill("big", 4, SkillTarget.OneFoe, Damage(100));
		var random = new ScriptedCombatRandom()
			.Index(1, among: 2).Target(0, among: 1).Hit()
			.Index(0, among: 1).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20, mana: 4, attackWeight: 1, (big, 1)));

		runner.SubmitOrders(new[] { Focus(0) });
		Assert.Equal("big", runner.PendingAttack.SkillId);
		Finish(runner);

		runner.SubmitOrders(new[] { Focus(0) });
		Assert.Null(runner.PendingAttack.SkillId);
		Finish(runner);

		random.RequireUsedUp();
	}

	[Fact]
	public void AHeal_IsLeftOut_WhenEveryoneStandingOnItsSideIsAtTheirMost()
	{
		var random = new ScriptedCombatRandom()
			.Index(0, among: 1).Target(0, among: 1).Hit()
			.Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Enemy(100, 7, 20, mana: 8, attackWeight: 1, (Mend, 5)), Enemy(100, 7, 10));

		runner.SubmitOrders(new[] { Focus(0) });
		CombatEvent[] events = Finish(runner);

		Assert.DoesNotContain(events, happened => happened is SkillUsed);
		random.RequireUsedUp();
	}

	[Fact]
	public void AHeal_IsChosen_WhenSomeoneOnItsSideIsHurt_AndGoesToTheMostHurt_WithoutStopping()
	{
		var random = new ScriptedCombatRandom()
			.Hit()
			.Index(1, among: 6)
			.Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Enemy(100, 7, 20, mana: 8, attackWeight: 1, (Mend, 5)), Enemy(100, 7, 10));

		runner.SubmitOrders(new[] { new AttackOrder(P(0), E(1)) });

		// The heal did not stop the turn: the pending hit is the second enemy's attack.
		Assert.Equal(new PendingEnemyAttack(E(1), P(0), Hit(7), SkillId: null), runner.PendingAttack);

		CombatEvent[] events = Finish(runner);

		Assert.Equal(
			new CombatEvent[]
			{
				new AttackResolved(P(0), E(1), Hit(10), 10, 90),
				new SkillUsed(E(0), "mend", 4),
				new Healed(E(0), E(1), 10, 100),
				new AttackResolved(E(1), P(0), Hit(7), 7, 93)
			},
			events);
		random.RequireUsedUp();
	}

	// --- Each damage is a step ---

	[Fact]
	public void ASkillOnTheWholeParty_IsAStepForEachMember_InThePartysOrder_WithNoTargetRoll()
	{
		var random = new ScriptedCombatRandom().Index(1, among: 2).Hit().Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5), Member(100, 10, 4) }, Enemy(100, 7, 20, mana: 5, attackWeight: 1, (Wave, 1)));

		runner.SubmitOrders(new[] { Focus(0), Focus(1) });
		Assert.Equal(new PendingEnemyAttack(E(0), P(0), Hit(10), SkillId: "wave"), runner.PendingAttack);

		runner.AnswerEnemyAttack(10);
		Assert.Equal(new PendingEnemyAttack(E(0), P(1), Hit(10), SkillId: "wave"), runner.PendingAttack);

		runner.AnswerEnemyAttack(4);
		Assert.Equal(CombatStep.AwaitingOrders, runner.Step);

		CombatEvent[] events = runner.TakeEvents().Skip(1).ToArray();

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(E(0), "wave", 0),
				new AttackResolved(E(0), P(0), Hit(10), 10, 90),
				new AttackResolved(E(0), P(1), Hit(10), 4, 96),
				new Focused(P(0), 3),
				new Focused(P(1), 3)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void ASkillWithTwoHits_IsAStepForEach()
	{
		SkillValues flurry = Skill("flurry", 4, SkillTarget.OneFoe, Damage(100), Damage(100));
		var random = new ScriptedCombatRandom().Index(1, among: 2).Target(0, among: 1).Hit().Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20, mana: 4, attackWeight: 1, (flurry, 1)));

		runner.SubmitOrders(new[] { Focus(0) });
		Assert.Equal("flurry", runner.PendingAttack.SkillId);
		runner.AnswerEnemyAttack(7);
		Assert.Equal("flurry", runner.PendingAttack.SkillId);
		runner.AnswerEnemyAttack(7);

		Assert.Equal(86, runner.Party[0].HealthPoints);
		Assert.Equal(CombatStep.AwaitingOrders, runner.Step);
		random.RequireUsedUp();
	}

	[Fact]
	public void AMemberWhoDefends_TakesTheDefenceOffAnEnemysSkill()
	{
		// 10.5, halved: 5.25.
		var random = new ScriptedCombatRandom().Index(2, among: 3).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 5) }, Enemy(100, 7, 20, mana: 6, attackWeight: 2, (Spark, 1)));

		runner.SubmitOrders(new[] { new DefendOrder(P(0)) });

		Assert.Equal(Hit(5), runner.PendingAttack.Result);
		Finish(runner);
		random.RequireUsedUp();
	}

	[Fact]
	public void AMemberWhoGoesDown_TakesNoneOfTheSkillsHitsLeft_AndTheNextMemberTakesThem()
	{
		SkillValues twice = Skill("twice", 5, SkillTarget.AllFoes, Fixed(10), Fixed(10));
		var random = new ScriptedCombatRandom().Index(1, among: 2).Hit().Hit().Hit();
		CombatRunner runner = Start(random, new[] { Member(10, 10, 5), Member(100, 10, 4) }, Enemy(100, 7, 20, mana: 5, attackWeight: 1, (twice, 1)));

		runner.SubmitOrders(new[] { Focus(0), Focus(1) });
		CombatEvent[] events = Finish(runner);

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(E(0), "twice", 0),
				new AttackResolved(E(0), P(0), Hit(10), 10, 0),
				new CombatantDowned(P(0)),
				new AttackResolved(E(0), P(1), Hit(10), 10, 90),
				new AttackResolved(E(0), P(1), Hit(10), 10, 80),
				new Focused(P(1), 3)
			},
			events);
		random.RequireUsedUp();
	}

	[Fact]
	public void TheWholePartyDown_HalfWayThroughAnEnemysSkill_EndsTheFightThere()
	{
		SkillValues twice = Skill("twice", 5, SkillTarget.AllFoes, Fixed(10), Fixed(10));
		var random = new ScriptedCombatRandom().Index(1, among: 2).Hit().Hit();
		CombatRunner runner = Start(random, new[] { Member(10, 10, 5), Member(10, 10, 4) }, Enemy(100, 7, 20, mana: 5, attackWeight: 1, (twice, 1)));

		runner.SubmitOrders(new[] { Focus(0), Focus(1) });
		CombatEvent[] events = Finish(runner);

		Assert.Equal(
			new CombatEvent[]
			{
				new SkillUsed(E(0), "twice", 0),
				new AttackResolved(E(0), P(0), Hit(10), 10, 0),
				new CombatantDowned(P(0)),
				new AttackResolved(E(0), P(1), Hit(10), 10, 0),
				new CombatantDowned(P(1)),
				new FightEnded(CombatResult.Lost)
			},
			events);
		Assert.Equal(CombatStep.Finished, runner.Step);
		random.RequireUsedUp();
	}

	// --- Life steal, from the damage answered ---

	[Theory]
	[InlineData(7, 3, 93)]
	[InlineData(0, 0, 90)]
	public void AnEnemysLifeSteal_ComesFromTheDamageAnswered(int answered, int drained, int healthAfter)
	{
		SkillValues leech = Skill("leech", 4, SkillTarget.OneFoe, Damage(100, drain: 50));
		var random = new ScriptedCombatRandom().Hit().Index(1, among: 2).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30) }, Enemy(100, 7, 20, mana: 4, attackWeight: 1, (leech, 1)));

		runner.SubmitOrders(new[] { new AttackOrder(P(0), E(0)) });
		Assert.Equal(Hit(7), runner.PendingAttack.Result);
		runner.AnswerEnemyAttack(answered);

		CombatEvent[] events = runner.TakeEvents().Skip(1).ToArray();

		Assert.Equal(
			new CombatEvent[]
			{
				new AttackResolved(P(0), E(0), Hit(10), 10, 90),
				new SkillUsed(E(0), "leech", 0),
				new AttackResolved(E(0), P(0), Hit(7), answered, 100 - answered),
				new Drained(E(0), drained, healthAfter)
			},
			events);
		random.RequireUsedUp();
	}

	[Theory]
	[InlineData(3, 1, 91)]
	[InlineData(1, 0, 90)]
	public void AnEnemysLifeSteal_CountsTheHealthTheMemberHadLeft_HoweverLargeTheAnswer(int healthLeft, int drained, int healthAfter)
	{
		SkillValues leech = Skill("leech", 4, SkillTarget.OneFoe, Damage(100, drain: 50));
		var random = new ScriptedCombatRandom().Hit().Index(1, among: 2).Target(0, among: 1).Hit();
		CombatRunner runner = Start(random, new[] { Member(100, 10, 30, healthLeft: healthLeft) }, Enemy(100, 7, 20, mana: 4, attackWeight: 1, (leech, 1)));

		runner.SubmitOrders(new[] { new AttackOrder(P(0), E(0)) });
		runner.AnswerEnemyAttack(7);

		Assert.Equal(new Drained(E(0), drained, healthAfter), Assert.Single(runner.TakeEvents().OfType<Drained>()));
		Assert.Equal(CombatResult.Lost, runner.Result);
		random.RequireUsedUp();
	}
}
