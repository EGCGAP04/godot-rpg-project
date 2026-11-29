using System;
using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="EnemyValues"/>: the values are kept as given, and an enemy a
/// fight could not use is refused when it is built.
/// </summary>
public class EnemyValuesTests
{
	private static readonly BaseStats Stats = new(healthPoints: 12, attackDamage: 3, armor: 4, manaPoints: 5, agility: 6, luck: 7, hitRate: 80);

	/// <summary>An enemy that only attacks, as every enemy did before #106.</summary>
	private static EnemyValues Plain(string id, string nameKey, BaseStats stats, long experience) =>
		new(id, nameKey, stats, experience, attackWeight: 0, skills: TestFights.NoSkills);

	[Fact]
	public void Constructor_KeepsEachValueInItsOwnProperty()
	{
		var enemy = Plain("demo_slime", "enemy.demo_slime", Stats, experience: 9);

		Assert.Equal("demo_slime", enemy.Id);
		Assert.Equal("enemy.demo_slime", enemy.NameKey);
		Assert.Equal(Stats, enemy.Stats);
		Assert.Equal(9, enemy.Experience);
	}

	[Fact]
	public void NameKeyOf_IsTheIdInTheEnemyTable()
	{
		Assert.Equal("enemy.weak", EnemyValues.NameKeyOf("weak"));
	}

	[Fact]
	public void AnEnemy_MayHaveOnlyHealthAndExperience()
	{
		var enemy = Plain("weak", "enemy.weak", TestTuning.Stats(healthPoints: 1), experience: 1);

		Assert.Equal(0, enemy.Stats.AttackDamage);
		Assert.Equal(0, enemy.Stats.HitRate);
	}

	[Fact]
	public void Experience_IsIn64Bits()
	{
		var enemy = Plain("weak", "enemy.weak", Stats, long.MaxValue);

		Assert.Equal(long.MaxValue, enemy.Experience);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Weak")]
	[InlineData("1weak")]
	[InlineData("weak enemy")]
	[InlineData("weak-enemy")]
	[InlineData("weak\n")]
	public void AnId_ThatIsNotALowercaseWord_IsRefused(string id)
	{
		var thrown = Assert.Throws<ArgumentException>(() => Plain(id, $"enemy.{id}", Stats, 9));

		Assert.Equal("id", thrown.ParamName);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("weak")]
	[InlineData("enemy.strong")]
	[InlineData("speaker.weak")]
	public void ANameKey_ThatIsNotTheIdInTheEnemyTable_IsRefused(string nameKey)
	{
		var thrown = Assert.Throws<ArgumentException>(() => Plain("weak", nameKey, Stats, 9));

		Assert.Equal("nameKey", thrown.ParamName);
	}

	[Fact]
	public void AnEnemyWithNoHealth_IsRefused()
	{
		var thrown = Assert.Throws<ArgumentException>(() => Plain("weak", "enemy.weak", TestTuning.Stats(attackDamage: 5), 9));

		Assert.Equal("stats", thrown.ParamName);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void AnEnemyThatGivesNoExperience_IsRefused(long experience)
	{
		var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => Plain("weak", "enemy.weak", Stats, experience));

		Assert.Equal("experience", thrown.ParamName);
	}

	// --- Skills and weights (#106) ---

	private static SkillValues Skill(string id, int manaCost, SkillTarget target = SkillTarget.OneFoe, EffectKind kind = EffectKind.AttackDamage) =>
		new(id, SkillValues.NameKeyOf(id), manaCost, target, new[] { new EffectValues(kind, 100, perLevelPercent: 0, drainPercent: 0) });

	private static EnemyValues Caster(int attackWeight, params EnemySkillValues[] skills) =>
		new("caster", "enemy.caster", Stats, 9, attackWeight, skills);

	[Fact]
	public void AnEnemy_KeepsItsSkillsAndTheirWeights_InOrder()
	{
		var spark = new EnemySkillValues(Skill("spark", 3), 1);
		var mend = new EnemySkillValues(Skill("mend", 5, SkillTarget.OneAlly, EffectKind.HealthShare), 4);

		EnemyValues enemy = Caster(2, spark, mend);

		Assert.Equal(2, enemy.AttackWeight);
		Assert.Equal(new[] { spark, mend }, enemy.Skills);
	}

	[Fact]
	public void AnEnemyThatOnlyAttacks_HasNoSkills_AndAnAttackWeightOf0()
	{
		EnemyValues enemy = Plain("weak", "enemy.weak", Stats, 9);

		Assert.Empty(enemy.Skills);
		Assert.Equal(0, enemy.AttackWeight);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(-1)]
	public void AnEnemyWithNoSkills_ChoosesNothing_SoItsAttackWeighsNothing(int attackWeight)
	{
		Assert.Equal("attackWeight", Assert.Throws<ArgumentOutOfRangeException>(() => Caster(attackWeight)).ParamName);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-3)]
	public void AnEnemyWithSkills_HasAnAttackThatWeighsSomething(int attackWeight)
	{
		Assert.Equal("attackWeight", Assert.Throws<ArgumentOutOfRangeException>(() => Caster(attackWeight, new EnemySkillValues(Skill("spark", 3), 1))).ParamName);
	}

	[Fact]
	public void AnEnemy_CanPayForEverySkillItHas_WithItsMostMana()
	{
		// Stats has 5 mana points: a skill of 5 can be paid for, one of 6 never could.
		Assert.Single(Caster(1, new EnemySkillValues(Skill("spark", 5), 1)).Skills);
		Assert.Equal("skills", Assert.Throws<ArgumentException>(() => Caster(1, new EnemySkillValues(Skill("spark", 6), 1))).ParamName);
	}

	[Fact]
	public void AnEnemy_HasNoSkillTwice()
	{
		var thrown = Assert.Throws<ArgumentException>(() => Caster(1, new EnemySkillValues(Skill("spark", 3), 1), new EnemySkillValues(Skill("spark", 1), 2)));

		Assert.Contains("'spark' twice", thrown.Message);
	}

	[Fact]
	public void AnEnemy_HasNoEmptySkillEntry_AndAListOfThem()
	{
		Assert.Equal("skills", Assert.Throws<ArgumentException>(() => Caster(1, new EnemySkillValues(Skill("spark", 3), 1), null)).ParamName);
		Assert.Throws<ArgumentNullException>(() => new EnemyValues("caster", "enemy.caster", Stats, 9, 0, null));
	}

	[Fact]
	public void AnEnemysWeights_FitTheRollThatChoosesAmongThem()
	{
		// The choice is one Index roll over the sum of the weights, which is an int.
		Assert.Single(Caster(int.MaxValue - 1, new EnemySkillValues(Skill("spark", 3), 1)).Skills);
		Assert.Equal("skills", Assert.Throws<ArgumentException>(() => Caster(int.MaxValue, new EnemySkillValues(Skill("spark", 3), 1))).ParamName);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void ASkillsWeight_IsOneOrMore(int weight)
	{
		Assert.Equal("weight", Assert.Throws<ArgumentOutOfRangeException>(() => new EnemySkillValues(Skill("spark", 3), weight)).ParamName);
		Assert.Throws<ArgumentNullException>(() => new EnemySkillValues(null, 1));
	}

	[Fact]
	public void AnEnemy_KeepsItsOwnCopyOfItsSkills()
	{
		var skills = new List<EnemySkillValues> { new(Skill("spark", 3), 1) };
		var enemy = new EnemyValues("caster", "enemy.caster", Stats, 9, 1, skills);

		skills.Clear();

		Assert.Single(enemy.Skills);
	}

	[Fact]
	public void TwoEnemies_WithTheSameValues_AreEqual_SkillsIncluded()
	{
		Assert.Equal(Caster(2, new EnemySkillValues(Skill("spark", 3), 1)), Caster(2, new EnemySkillValues(Skill("spark", 3), 1)));
		Assert.Equal(Caster(2, new EnemySkillValues(Skill("spark", 3), 1)).GetHashCode(), Caster(2, new EnemySkillValues(Skill("spark", 3), 1)).GetHashCode());
		Assert.NotEqual(Caster(2, new EnemySkillValues(Skill("spark", 3), 1)), Caster(2, new EnemySkillValues(Skill("spark", 3), 2)));
		Assert.NotEqual(Caster(2, new EnemySkillValues(Skill("spark", 3), 1)), Caster(3, new EnemySkillValues(Skill("spark", 3), 1)));
		Assert.NotEqual(Caster(1, new EnemySkillValues(Skill("spark", 3), 1)), Plain("caster", "enemy.caster", Stats, 9));
	}
}
