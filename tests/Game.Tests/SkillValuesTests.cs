using System;
using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

public class SkillValuesTests
{
	private static readonly EffectValues Spark = new(EffectKind.AttackDamage, 150, perLevelPercent: 0, drainPercent: 0);

	private static SkillValues Skill(string id = "demo_spark", string nameKey = "skill.demo_spark", int manaCost = 3, SkillTarget target = SkillTarget.OneFoe, params EffectValues[] effects) =>
		new(id, nameKey, manaCost, target, effects.Length == 0 ? new[] { Spark } : effects);

	[Fact]
	public void ASkill_KeepsWhatItIs()
	{
		var second = new EffectValues(EffectKind.FixedDamage, 4, perLevelPercent: 10, drainPercent: 0);
		SkillValues skill = Skill(manaCost: 5, target: SkillTarget.AllFoes, effects: new[] { Spark, second });

		Assert.Equal("demo_spark", skill.Id);
		Assert.Equal("skill.demo_spark", skill.NameKey);
		Assert.Equal(5, skill.ManaCost);
		Assert.Equal(SkillTarget.AllFoes, skill.Target);
		Assert.Equal(new[] { Spark, second }, skill.Effects);
	}

	[Fact]
	public void ASkill_MayCostNothing()
	{
		Assert.Equal(0, Skill(manaCost: 0).ManaCost);
	}

	[Fact]
	public void ASkill_NeverCostsLessThanNothing()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => Skill(manaCost: -1));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Spark")]
	[InlineData("1spark")]
	[InlineData("demo-spark")]
	[InlineData("demo spark")]
	public void ASkill_NeedsAnIdOfLowercaseLettersDigitsAndUnderscores(string id)
	{
		Assert.Throws<ArgumentException>(() => Skill(id: id, nameKey: $"skill.{id}"));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("demo_spark")]
	[InlineData("enemy.demo_spark")]
	[InlineData("skill.demo_flurry")]
	public void ASkill_HasTheNameKeyOfItsId(string nameKey)
	{
		Assert.Throws<ArgumentException>(() => Skill(nameKey: nameKey));
	}

	[Fact]
	public void NameKeyOf_IsTheSkillTablesKey()
	{
		Assert.Equal("skill.demo_mend", SkillValues.NameKeyOf("demo_mend"));
	}

	[Fact]
	public void ASkill_ChecksItsEffectsAgainstItsTarget_NamingItself()
	{
		var heal = new EffectValues(EffectKind.HealthShare, 30, perLevelPercent: 0, drainPercent: 0);

		var thrown = Assert.Throws<ArgumentException>(() => Skill(target: SkillTarget.OneFoe, effects: new[] { heal }));

		Assert.StartsWith("The skill 'demo_spark'", thrown.Message);
		Assert.Throws<ArgumentException>(() => Skill(target: SkillTarget.None));
	}

	[Fact]
	public void ASkill_KeepsItsOwnCopyOfItsEffects()
	{
		var effects = new List<EffectValues> { Spark };
		var skill = new SkillValues("demo_spark", "skill.demo_spark", 3, SkillTarget.OneFoe, effects);

		effects.Clear();

		Assert.Equal(new[] { Spark }, skill.Effects);
	}
}
