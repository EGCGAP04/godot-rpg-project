using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

public class EffectValuesTests
{
	private static EffectValues Damage(int amount = 100) => new(EffectKind.AttackDamage, amount, perLevelPercent: 0, drainPercent: 0);

	private static EffectValues Heal(int amount = 30) => new(EffectKind.HealthShare, amount, perLevelPercent: 0, drainPercent: 0);

	[Fact]
	public void AnEffect_KeepsItsNumbers()
	{
		var effect = new EffectValues(EffectKind.FixedDamage, amount: 4, perLevelPercent: 10, drainPercent: 50);

		Assert.Equal(EffectKind.FixedDamage, effect.Kind);
		Assert.Equal(4, effect.Amount);
		Assert.Equal(10, effect.PerLevelPercent);
		Assert.Equal(50, effect.DrainPercent);
	}

	[Theory]
	[InlineData(EffectKind.AttackDamage, true)]
	[InlineData(EffectKind.FixedDamage, true)]
	[InlineData(EffectKind.HealthShare, false)]
	[InlineData(EffectKind.FixedHealth, false)]
	public void EveryKind_EitherDamagesOrHeals(EffectKind kind, bool damages)
	{
		Assert.Equal(damages, new EffectValues(kind, 1, perLevelPercent: 0, drainPercent: 0).IsDamage);
	}

	[Fact]
	public void EveryKindButNone_IsOneTheTestAbove_Covers()
	{
		// When this fails, a kind was added: say above whether it damages, and give it its
		// place in EffectValues and in the effects' arithmetic.
		Assert.Equal(
			new[] { EffectKind.None, EffectKind.AttackDamage, EffectKind.FixedDamage, EffectKind.HealthShare, EffectKind.FixedHealth },
			Enum.GetValues<EffectKind>());
	}

	[Theory]
	[InlineData(EffectKind.None)]
	[InlineData((EffectKind)9)]
	public void AnEffect_NeedsAKindThatExists(EffectKind kind)
	{
		Assert.Throws<ArgumentException>(() => new EffectValues(kind, 1, perLevelPercent: 0, drainPercent: 0));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-5)]
	public void AnEffect_NeedsAnAmountOfOneOrMore(int amount)
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new EffectValues(EffectKind.FixedHealth, amount, perLevelPercent: 0, drainPercent: 0));
	}

	[Theory]
	[InlineData(EffectKind.FixedDamage)]
	[InlineData(EffectKind.FixedHealth)]
	public void AFixedAmount_CanGrowWithTheLevel(EffectKind kind)
	{
		Assert.Equal(25, new EffectValues(kind, 4, perLevelPercent: 25, drainPercent: 0).PerLevelPercent);
	}

	[Theory]
	[InlineData(EffectKind.AttackDamage)]
	[InlineData(EffectKind.HealthShare)]
	public void APercentage_DoesNotGrowWithTheLevel(EffectKind kind)
	{
		Assert.Throws<ArgumentException>(() => new EffectValues(kind, 100, perLevelPercent: 10, drainPercent: 0));
	}

	[Fact]
	public void AnEffect_CannotShrinkAsTheLevelRises()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new EffectValues(EffectKind.FixedDamage, 4, perLevelPercent: -1, drainPercent: 0));
	}

	[Theory]
	[InlineData(EffectKind.AttackDamage, 50)]
	[InlineData(EffectKind.FixedDamage, 100)]
	[InlineData(EffectKind.AttackDamage, 250)]
	public void Damage_CanStealLife(EffectKind kind, int drainPercent)
	{
		Assert.Equal(drainPercent, new EffectValues(kind, 100, perLevelPercent: 0, drainPercent).DrainPercent);
	}

	[Theory]
	[InlineData(EffectKind.HealthShare)]
	[InlineData(EffectKind.FixedHealth)]
	public void AHeal_StealsNoLife(EffectKind kind)
	{
		Assert.Throws<ArgumentException>(() => new EffectValues(kind, 10, perLevelPercent: 0, drainPercent: 50));
	}

	[Fact]
	public void LifeSteal_IsNeverNegative()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => new EffectValues(EffectKind.AttackDamage, 100, perLevelPercent: 0, drainPercent: -1));
	}

	// --- CheckList ---

	[Theory]
	[InlineData(SkillTarget.OneFoe)]
	[InlineData(SkillTarget.AllFoes)]
	public void CheckList_TakesDamage_AimedAtTheOtherSide(SkillTarget target)
	{
		EffectValues[] effects = { Damage(70), Damage(80) };

		Assert.Equal(effects, EffectValues.CheckList("The skill 'x'", target, effects));
	}

	[Fact]
	public void CheckList_TakesHeals_AimedAtAnAlly()
	{
		EffectValues[] effects = { Heal(30), new(EffectKind.FixedHealth, 5, perLevelPercent: 0, drainPercent: 0) };

		Assert.Equal(effects, EffectValues.CheckList("The skill 'x'", SkillTarget.OneAlly, effects));
	}

	[Theory]
	[InlineData(SkillTarget.OneFoe)]
	[InlineData(SkillTarget.AllFoes)]
	public void CheckList_RefusesAHeal_AimedAtTheOtherSide(SkillTarget target)
	{
		var thrown = Assert.Throws<ArgumentException>(() => EffectValues.CheckList("The skill 'x'", target, new[] { Damage(), Heal() }));

		Assert.StartsWith("The skill 'x' is aimed at", thrown.Message);
	}

	[Fact]
	public void CheckList_RefusesDamage_AimedAtAnAlly()
	{
		Assert.Throws<ArgumentException>(() => EffectValues.CheckList("The skill 'x'", SkillTarget.OneAlly, new[] { Heal(), Damage() }));
	}

	[Theory]
	[InlineData(SkillTarget.None)]
	[InlineData((SkillTarget)7)]
	public void CheckList_NeedsATargetThatExists(SkillTarget target)
	{
		Assert.Throws<ArgumentException>(() => EffectValues.CheckList("The skill 'x'", target, new[] { Damage() }));
	}

	[Fact]
	public void CheckList_NeedsOneEffectAtLeast()
	{
		Assert.Throws<ArgumentException>(() => EffectValues.CheckList("The skill 'x'", SkillTarget.OneFoe, Array.Empty<EffectValues>()));
		Assert.Throws<ArgumentNullException>(() => EffectValues.CheckList("The skill 'x'", SkillTarget.OneFoe, null));
	}

	[Fact]
	public void CheckList_RefusesAnEmptyEntry()
	{
		Assert.Throws<ArgumentException>(() => EffectValues.CheckList("The skill 'x'", SkillTarget.OneFoe, new[] { Damage(), null }));
	}

	[Fact]
	public void CheckList_KeepsItsOwnCopy()
	{
		var effects = new List<EffectValues> { Damage(70) };
		IReadOnlyList<EffectValues> list = EffectValues.CheckList("The skill 'x'", SkillTarget.OneFoe, effects);

		effects.Add(Damage(80));

		Assert.Equal(new[] { Damage(70) }, list.ToArray());
	}
}
