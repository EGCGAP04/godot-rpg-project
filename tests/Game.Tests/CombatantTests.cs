using System;
using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises what a fight is made of: <see cref="CombatantId"/>,
/// <see cref="CombatantSetup"/> and <see cref="Combatant"/>.
/// </summary>
public class CombatantTests
{
	private static readonly BaseStats Stats = TestTuning.Stats(healthPoints: 30, manaPoints: 10, agility: 5);

	// --- CombatantId ---

	[Fact]
	public void AnId_IsItsSideAndItsPosition()
	{
		Assert.Equal(new CombatantId(CombatSide.Party, 2), CombatantId.Party(2));
		Assert.Equal(new CombatantId(CombatSide.Enemy, 0), CombatantId.Enemy(0));
		Assert.NotEqual(CombatantId.Party(1), CombatantId.Enemy(1));
		Assert.NotEqual(CombatantId.Party(1), CombatantId.Party(2));
		Assert.Equal(CombatSide.Enemy, CombatantId.Enemy(3).Side);
		Assert.Equal(3, CombatantId.Enemy(3).Position);
	}

	[Fact]
	public void AnId_ReadsAsItsSideAndPosition()
	{
		Assert.Equal("Enemy 1", CombatantId.Enemy(1).ToString());
	}

	[Fact]
	public void AnId_RefusesANegativePosition_AndASideThatIsNotOne()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => CombatantId.Party(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => new CombatantId((CombatSide)2, 0));
	}

	// --- CombatantSetup ---

	[Fact]
	public void ASetup_KeepsEachValueInItsOwnProperty()
	{
		var setup = new CombatantSetup("speaker.someone", Stats, healthPoints: 12, manaPoints: 3, level: 1, skills: TestRoster.NoSkills);

		Assert.Equal("speaker.someone", setup.NameKey);
		Assert.Equal(Stats, setup.Stats);
		Assert.Equal(12, setup.HealthPoints);
		Assert.Equal(3, setup.ManaPoints);
	}

	[Fact]
	public void AtFull_TakesHealthAndManaFromTheStats()
	{
		Assert.Equal(new CombatantSetup("enemy.weak", Stats, 30, 10, level: 1, skills: TestRoster.NoSkills), CombatantSetup.AtFull("enemy.weak", Stats));
	}

	[Theory]
	[InlineData(0, 0)]
	[InlineData(30, 10)]
	public void ASetup_AcceptsTheEndsOfHealthAndMana(int healthPoints, int manaPoints)
	{
		var setup = new CombatantSetup("enemy.weak", Stats, healthPoints, manaPoints, level: 1, skills: TestRoster.NoSkills);

		Assert.Equal(healthPoints, setup.HealthPoints);
		Assert.Equal(manaPoints, setup.ManaPoints);
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(31)]
	public void ASetup_RefusesHealthOutsideWhatTheStatsAllow(int healthPoints)
	{
		var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new CombatantSetup("enemy.weak", Stats, healthPoints, 0, level: 1, skills: TestRoster.NoSkills));

		Assert.Equal("healthPoints", thrown.ParamName);
	}

	[Theory]
	[InlineData(-1)]
	[InlineData(11)]
	public void ASetup_RefusesManaOutsideWhatTheStatsAllow(int manaPoints)
	{
		var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new CombatantSetup("enemy.weak", Stats, 30, manaPoints, level: 1, skills: TestRoster.NoSkills));

		Assert.Equal("manaPoints", thrown.ParamName);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("  ")]
	public void ASetup_RefusesAMissingName(string nameKey)
	{
		Assert.Throws<ArgumentException>(() => new CombatantSetup(nameKey, Stats, 30, 10, level: 1, skills: TestRoster.NoSkills));
	}

	// --- Combatant ---

	[Fact]
	public void ACombatant_StartsFromItsSetup()
	{
		var combatant = new Combatant(CombatantId.Enemy(1), new CombatantSetup("enemy.weak", Stats, 12, 3, level: 1, skills: TestRoster.NoSkills));

		Assert.Equal(CombatantId.Enemy(1), combatant.Id);
		Assert.Equal("enemy.weak", combatant.NameKey);
		Assert.Equal(Stats, combatant.Stats);
		Assert.Equal(12, combatant.HealthPoints);
		Assert.Equal(3, combatant.ManaPoints);
		Assert.False(combatant.IsDown);
	}

	[Fact]
	public void ACombatant_RefusesAMissingSetup()
	{
		Assert.Throws<ArgumentNullException>(() => new Combatant(CombatantId.Party(0), null));
	}

	[Fact]
	public void TakeDamage_TakesItOutOfTheHealth_AndLeavesTheRestAlone()
	{
		var combatant = new Combatant(CombatantId.Party(0), CombatantSetup.AtFull("speaker.someone", Stats));

		combatant.TakeDamage(12);

		Assert.Equal(18, combatant.HealthPoints);
		Assert.Equal(10, combatant.ManaPoints);
		Assert.Equal(30, combatant.Stats.HealthPoints);
		Assert.False(combatant.IsDown);
	}

	[Theory]
	[InlineData(30)]
	[InlineData(31)]
	[InlineData(int.MaxValue)]
	public void TakeDamage_StopsAtZero_AndTheCombatantIsDown(int damage)
	{
		var combatant = new Combatant(CombatantId.Party(0), CombatantSetup.AtFull("speaker.someone", Stats));

		combatant.TakeDamage(damage);

		Assert.Equal(0, combatant.HealthPoints);
		Assert.True(combatant.IsDown);
	}

	[Fact]
	public void ACombatant_WithOneHealthLeft_IsStillStanding()
	{
		var combatant = new Combatant(CombatantId.Party(0), CombatantSetup.AtFull("speaker.someone", Stats));

		combatant.TakeDamage(29);

		Assert.Equal(1, combatant.HealthPoints);
		Assert.False(combatant.IsDown);
	}

	[Fact]
	public void TakeDamage_OfZero_ChangesNothing()
	{
		var combatant = new Combatant(CombatantId.Party(0), CombatantSetup.AtFull("speaker.someone", Stats));

		combatant.TakeDamage(0);

		Assert.Equal(30, combatant.HealthPoints);
	}

	[Fact]
	public void TakeDamage_RefusesANegativeNumber_AndChangesNothing()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 12, 3, level: 1, skills: TestRoster.NoSkills));

		Assert.Throws<ArgumentOutOfRangeException>(() => combatant.TakeDamage(-1));

		Assert.Equal(12, combatant.HealthPoints);
	}

	[Fact]
	public void ACombatant_ThatComesInWithNoHealth_IsDown()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 0, 0, level: 1, skills: TestRoster.NoSkills));

		Assert.True(combatant.IsDown);
	}

	[Fact]
	public void RecoverMana_AddsIt_UpToTheMost()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 30, 4, level: 1, skills: TestRoster.NoSkills));

		combatant.RecoverMana(3);
		Assert.Equal(7, combatant.ManaPoints);

		combatant.RecoverMana(5);
		Assert.Equal(10, combatant.ManaPoints);

		combatant.RecoverMana(int.MaxValue);
		Assert.Equal(10, combatant.ManaPoints);
		Assert.Equal(30, combatant.HealthPoints);
	}

	[Fact]
	public void RecoverMana_RefusesANegativeNumber_AndChangesNothing()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 30, 4, level: 1, skills: TestRoster.NoSkills));

		Assert.Throws<ArgumentOutOfRangeException>(() => combatant.RecoverMana(-1));
		Assert.Equal(4, combatant.ManaPoints);
	}

	[Fact]
	public void AFocus_LastsThroughItsRound_UntilTheCombatantGoesDown()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 30, 0, level: 1, skills: TestRoster.NoSkills));
		Assert.Equal(0, combatant.FocusedThrough);

		combatant.FocusThrough(4);
		combatant.TakeDamage(29);
		Assert.Equal(4, combatant.FocusedThrough);

		combatant.TakeDamage(1);
		Assert.Equal(0, combatant.FocusedThrough);
	}

	// --- Levels and skills (#106) ---

	private static readonly SkillValues Spark = new("spark", "skill.spark", 3, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });

	private static readonly SkillValues Mend = new("mend", "skill.mend", 4, SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.HealthShare, 30, 0, 0) });

	[Fact]
	public void ASetup_KeepsItsLevelAndSkills_AndSoDoesItsCombatant()
	{
		var setup = new CombatantSetup("speaker.someone", Stats, 30, 10, level: 7, skills: new[] { Spark, Mend });
		var combatant = new Combatant(CombatantId.Party(0), setup);

		Assert.Equal(7, setup.Level);
		Assert.Equal(new[] { Spark, Mend }, setup.Skills);
		Assert.Equal(7, combatant.Level);
		Assert.Equal(new[] { Spark, Mend }, combatant.Skills);
		Assert.Same(Mend, combatant.SkillNamed("mend"));
		Assert.Null(combatant.SkillNamed("fire"));
	}

	[Fact]
	public void AtFull_IsLevelOne_WithNoSkills()
	{
		CombatantSetup setup = CombatantSetup.AtFull("enemy.weak", Stats);

		Assert.Equal(1, setup.Level);
		Assert.Empty(setup.Skills);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void ASetup_NeedsALevelOfOneOrMore(int level)
	{
		Assert.Equal("level", Assert.Throws<ArgumentOutOfRangeException>(() => new CombatantSetup("speaker.someone", Stats, 30, 10, level, TestRoster.NoSkills)).ParamName);
	}

	[Fact]
	public void ASetup_HasAListOfSkills_WithNoEmptyEntryAndNoneTwice()
	{
		Assert.Throws<ArgumentNullException>(() => new CombatantSetup("speaker.someone", Stats, 30, 10, 1, null));
		Assert.Equal("skills", Assert.Throws<ArgumentException>(() => new CombatantSetup("speaker.someone", Stats, 30, 10, 1, new[] { Spark, null })).ParamName);
		Assert.Equal("skills", Assert.Throws<ArgumentException>(() => new CombatantSetup("speaker.someone", Stats, 30, 10, 1, new[] { Spark, Mend, Spark })).ParamName);
	}

	[Fact]
	public void TwoSetups_WithTheSameValues_AreEqual_SkillsIncluded()
	{
		var spark = new SkillValues("spark", "skill.spark", 3, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });

		Assert.Equal(new CombatantSetup("speaker.someone", Stats, 30, 10, 2, new[] { Spark }), new CombatantSetup("speaker.someone", Stats, 30, 10, 2, new[] { spark }));
		Assert.NotEqual(new CombatantSetup("speaker.someone", Stats, 30, 10, 2, new[] { Spark }), new CombatantSetup("speaker.someone", Stats, 30, 10, 3, new[] { Spark }));
		Assert.NotEqual(new CombatantSetup("speaker.someone", Stats, 30, 10, 2, new[] { Spark }), new CombatantSetup("speaker.someone", Stats, 30, 10, 2, new[] { Mend }));
	}

	[Fact]
	public void ASetup_KeepsItsOwnCopyOfItsSkills()
	{
		var skills = new List<SkillValues> { Spark };
		var setup = new CombatantSetup("speaker.someone", Stats, 30, 10, 1, skills);

		skills.Add(Mend);

		Assert.Equal(new[] { Spark }, setup.Skills);
	}

	[Fact]
	public void SpendMana_TakesItOut_UpToWhatIsLeft()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 30, 6, 1, TestRoster.NoSkills));

		combatant.SpendMana(4);
		Assert.Equal(2, combatant.ManaPoints);

		combatant.SpendMana(0);
		Assert.Throws<ArgumentOutOfRangeException>(() => combatant.SpendMana(3));
		Assert.Throws<ArgumentOutOfRangeException>(() => combatant.SpendMana(-1));
		Assert.Equal(2, combatant.ManaPoints);
	}

	[Fact]
	public void RecoverHealth_StopsAtTheMost_AndSaysHowMuchItAdded()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 20, 0, 1, TestRoster.NoSkills));

		Assert.Equal(6, combatant.RecoverHealth(6));
		Assert.Equal(26, combatant.HealthPoints);
		Assert.Equal(4, combatant.RecoverHealth(int.MaxValue));
		Assert.Equal(30, combatant.HealthPoints);
		Assert.Equal(0, combatant.RecoverHealth(5));
		Assert.Throws<ArgumentOutOfRangeException>(() => combatant.RecoverHealth(-1));
	}

	[Fact]
	public void SomeoneDown_CannotBeHealed_UntilTheFightEnds()
	{
		var combatant = new Combatant(CombatantId.Party(0), new CombatantSetup("speaker.someone", Stats, 0, 0, 1, TestRoster.NoSkills));

		Assert.Throws<InvalidOperationException>(() => combatant.RecoverHealth(5));
		Assert.Equal(0, combatant.HealthPoints);
	}

	[Fact]
	public void AnEnemysSetup_IsAtFull_AtLevelOne_WithItsSkillsAndWeights()
	{
		var caster = new EnemyValues("caster", "enemy.caster", Stats, 5, attackWeight: 2, new[] { new EnemySkillValues(Spark, 1), new EnemySkillValues(Mend, 4) });

		CombatantSetup setup = CombatantSetup.ForEnemy(caster);
		var combatant = new Combatant(CombatantId.Enemy(0), setup);

		Assert.Equal((30, 10, 1), (setup.HealthPoints, setup.ManaPoints, setup.Level));
		Assert.Equal(new[] { Spark, Mend }, setup.Skills);
		Assert.Equal(2, combatant.AttackWeight);
		Assert.Equal(caster.Skills, combatant.Choices);
		Assert.Throws<ArgumentNullException>(() => CombatantSetup.ForEnemy(null));
	}

	[Fact]
	public void AMembersSetup_ChoosesNothing()
	{
		var setup = new CombatantSetup("speaker.someone", Stats, 30, 10, 1, new[] { Spark });

		Assert.Equal(0, setup.AttackWeight);
		Assert.Empty(setup.Choices);
	}

	[Fact]
	public void TwoEnemiesSetups_DifferByTheirWeights()
	{
		var often = new EnemyValues("caster", "enemy.caster", Stats, 5, attackWeight: 1, new[] { new EnemySkillValues(Spark, 9) });
		var seldom = new EnemyValues("caster", "enemy.caster", Stats, 5, attackWeight: 1, new[] { new EnemySkillValues(Spark, 1) });

		Assert.NotEqual(CombatantSetup.ForEnemy(often), CombatantSetup.ForEnemy(seldom));
		Assert.Equal(CombatantSetup.ForEnemy(often), CombatantSetup.ForEnemy(often));
	}
}
