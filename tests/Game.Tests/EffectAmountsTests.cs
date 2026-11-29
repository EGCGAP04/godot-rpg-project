using System;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="EffectAmounts"/>: the base damage an effect hands the pipeline, the
/// health a heal gives, and the health a life steal gives back.
/// </summary>
public class EffectAmountsTests
{
	private readonly EffectAmounts _amounts = new(TestTuning.Combat(healMinimum: 3));

	private static EffectValues Effect(EffectKind kind, int amount, int perLevelPercent = 0, int drainPercent = 0) =>
		new(kind, amount, perLevelPercent, drainPercent);

	[Fact]
	public void Constructor_RefusesAMissingTuning()
	{
		Assert.Throws<ArgumentNullException>(() => new EffectAmounts(null));
	}

	// --- Damage ---

	[Theory]
	[InlineData(4, 150, 6.0)]
	[InlineData(4, 70, 2.8)]
	[InlineData(7, 100, 7.0)]
	[InlineData(0, 150, 0.0)]
	public void AttackDamage_IsAPercentageOfTheUsersAttack_Unrounded(int attack, int amount, double expected)
	{
		Assert.Equal(expected, _amounts.BaseDamage(Effect(EffectKind.AttackDamage, amount), TestTuning.Stats(attackDamage: attack), level: 1), precision: 12);
	}

	[Fact]
	public void AttackDamage_DoesNotGrowWithTheLevel()
	{
		Assert.Equal(6.0, _amounts.BaseDamage(Effect(EffectKind.AttackDamage, 150), TestTuning.Stats(attackDamage: 4), level: 40));
	}

	[Theory]
	[InlineData(1, 4.0)]
	[InlineData(2, 4.4)]
	[InlineData(3, 4.8)]
	[InlineData(11, 8.0)]
	public void FixedDamage_GrowsByItsPercentagePerLevel_AfterTheFirst(int level, double expected)
	{
		// 4 * (100 + 10 * (level - 1)) / 100.
		Assert.Equal(expected, _amounts.BaseDamage(Effect(EffectKind.FixedDamage, 4, perLevelPercent: 10), TestTuning.Stats(attackDamage: 99), level), precision: 12);
	}

	[Fact]
	public void FixedDamage_DoesNotReadTheUsersAttack()
	{
		Assert.Equal(4.0, _amounts.BaseDamage(Effect(EffectKind.FixedDamage, 4), TestTuning.Stats(attackDamage: 1000), level: 5));
	}

	[Fact]
	public void Damage_DoesNotOverflow_AtTheLargestNumbers()
	{
		double attack = _amounts.BaseDamage(Effect(EffectKind.AttackDamage, int.MaxValue), TestTuning.Stats(attackDamage: int.MaxValue), level: 1);
		double fixedAmount = _amounts.BaseDamage(Effect(EffectKind.FixedDamage, int.MaxValue, perLevelPercent: int.MaxValue), TestTuning.Stats(), level: int.MaxValue);

		Assert.True(attack > int.MaxValue);
		Assert.True(fixedAmount > attack);
	}

	[Theory]
	[InlineData(EffectKind.HealthShare)]
	[InlineData(EffectKind.FixedHealth)]
	public void AHeal_HasNoDamage(EffectKind kind)
	{
		Assert.Throws<ArgumentException>(() => _amounts.BaseDamage(Effect(kind, 10), TestTuning.Stats(attackDamage: 4), level: 1));
	}

	// --- Heals ---

	[Theory]
	[InlineData(100, 30, 30)]
	[InlineData(25, 30, 7)]
	[InlineData(9, 30, 3)]
	[InlineData(1, 30, 3)]
	[InlineData(0, 30, 3)]
	public void HealthShare_IsAShareOfTheTargetsMostHealth_RoundedDown_WithTheMinimum(int mostHealth, int amount, int expected)
	{
		// 25 * 30% is 7.5, rounded down to 7; 9 * 30% is 2.7, which the minimum of 3 raises.
		Assert.Equal(expected, _amounts.Heal(Effect(EffectKind.HealthShare, amount), mostHealth, level: 1));
	}

	[Fact]
	public void HealthShare_DoesNotGrowWithTheLevel()
	{
		Assert.Equal(30, _amounts.Heal(Effect(EffectKind.HealthShare, 30), 100, level: 50));
	}

	[Theory]
	[InlineData(1, 15)]
	[InlineData(2, 16)]
	[InlineData(3, 18)]
	public void FixedHealth_GrowsByItsPercentagePerLevel_RoundedDown(int level, int expected)
	{
		// 15 * (100 + 10 * (level - 1)) / 100: 15, 16.5 and 18.
		Assert.Equal(expected, _amounts.Heal(Effect(EffectKind.FixedHealth, 15, perLevelPercent: 10), targetMostHealth: 5, level));
	}

	[Fact]
	public void FixedHealth_HasNoMinimum_ButIsAlwaysOneOrMore()
	{
		// The amount is 1 at least, so the tuning's minimum of 3 is not a fixed heal's.
		Assert.Equal(1, _amounts.Heal(Effect(EffectKind.FixedHealth, 1), 100, level: 1));
	}

	[Fact]
	public void AHeal_StopsAtTheLargestHealth()
	{
		Assert.Equal(int.MaxValue, _amounts.Heal(Effect(EffectKind.HealthShare, int.MaxValue), int.MaxValue, level: 1));
		Assert.Equal(int.MaxValue, _amounts.Heal(Effect(EffectKind.FixedHealth, int.MaxValue, perLevelPercent: 1), 1, level: 3));
	}

	[Theory]
	[InlineData(EffectKind.AttackDamage)]
	[InlineData(EffectKind.FixedDamage)]
	public void Damage_HealsNothing(EffectKind kind)
	{
		Assert.Throws<ArgumentException>(() => _amounts.Heal(Effect(kind, 10), 100, level: 1));
	}

	[Fact]
	public void AHeal_RefusesANegativeMostHealth()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => _amounts.Heal(Effect(EffectKind.HealthShare, 30), -1, level: 1));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-2)]
	public void ALevel_IsOneOrMore(int level)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => _amounts.Heal(Effect(EffectKind.FixedHealth, 15), 100, level));
		Assert.Throws<ArgumentOutOfRangeException>(() => _amounts.BaseDamage(Effect(EffectKind.FixedDamage, 4), TestTuning.Stats(), level));
	}

	// --- Life steal ---

	[Theory]
	[InlineData(50, 10, 5)]
	[InlineData(50, 7, 3)]
	[InlineData(50, 1, 0)]
	[InlineData(0, 100, 0)]
	[InlineData(150, 10, 15)]
	[InlineData(50, 0, 0)]
	public void LifeSteal_IsAShareOfTheDamageDone_RoundedDown_WithNoMinimum(int drainPercent, int damageDone, int expected)
	{
		Assert.Equal(expected, EffectAmounts.Drain(Effect(EffectKind.AttackDamage, 100, drainPercent: drainPercent), damageDone));
	}

	[Fact]
	public void LifeSteal_StopsAtTheLargestHealth()
	{
		Assert.Equal(int.MaxValue, EffectAmounts.Drain(Effect(EffectKind.FixedDamage, 1, drainPercent: 300), int.MaxValue));
	}

	[Fact]
	public void LifeSteal_RefusesANegativeDamage()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => EffectAmounts.Drain(Effect(EffectKind.AttackDamage, 100, drainPercent: 50), -1));
	}
}
