using System;
using System.Collections.Generic;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="ItemValues"/>: what an item is, and what it cannot be.</summary>
public class ItemValuesTests
{
	private static readonly EffectValues Heal = new(EffectKind.FixedHealth, 15, perLevelPercent: 0, drainPercent: 0);

	private static readonly EffectValues Damage = new(EffectKind.FixedDamage, 10, perLevelPercent: 0, drainPercent: 0);

	[Fact]
	public void AnItem_KeepsWhatItIsGiven()
	{
		var item = new ItemValues("demo_potion", "item.demo_potion", SkillTarget.OneAlly, new[] { Heal });

		Assert.Equal(("demo_potion", "item.demo_potion", SkillTarget.OneAlly), (item.Id, item.NameKey, item.Target));
		Assert.Equal(new[] { Heal }, item.Effects);
		Assert.Equal("item.demo_potion", ItemValues.NameKeyOf("demo_potion"));
	}

	[Fact]
	public void AnItem_KeepsItsOwnCopyOfItsEffects()
	{
		var effects = new List<EffectValues> { Heal };
		var item = new ItemValues("potion", "item.potion", SkillTarget.OneAlly, effects);

		effects.Add(Heal);

		Assert.Single(item.Effects);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("Potion")]
	[InlineData("2potion")]
	[InlineData("demo-potion")]
	[InlineData("potion\n")]
	public void AnItem_HasAnIdOfLowercaseLettersDigitsAndUnderscores(string id)
	{
		Assert.Equal("id", Assert.Throws<ArgumentException>(() => new ItemValues(id, $"item.{id}", SkillTarget.OneAlly, new[] { Heal })).ParamName);
	}

	[Theory]
	[InlineData("")]
	[InlineData("skill.potion")]
	[InlineData("item.ether")]
	public void AnItem_IsNamedByTheKeyItsIdGives(string nameKey)
	{
		Assert.Equal("nameKey", Assert.Throws<ArgumentException>(() => new ItemValues("potion", nameKey, SkillTarget.OneAlly, new[] { Heal })).ParamName);
	}

	[Fact]
	public void AnItem_DoesNotGrowWithTheLevel()
	{
		var growing = new EffectValues(EffectKind.FixedHealth, 15, perLevelPercent: 10, drainPercent: 0);

		ArgumentException refused = Assert.Throws<ArgumentException>(() => new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { Heal, growing }));

		Assert.Equal("effects", refused.ParamName);
		Assert.Contains("effect 2", refused.Message);
	}

	[Fact]
	public void AnItem_FollowsTheSkillsRuleOnTargets()
	{
		Assert.Throws<ArgumentException>(() => new ItemValues("potion", "item.potion", SkillTarget.OneFoe, new[] { Heal }));
		Assert.Throws<ArgumentException>(() => new ItemValues("bomb", "item.bomb", SkillTarget.OneAlly, new[] { Damage }));
		Assert.Throws<ArgumentException>(() => new ItemValues("potion", "item.potion", SkillTarget.None, new[] { Heal }));
		Assert.Throws<ArgumentException>(() => new ItemValues("potion", "item.potion", SkillTarget.OneAlly, Array.Empty<EffectValues>()));
		Assert.Throws<ArgumentNullException>(() => new ItemValues("potion", "item.potion", SkillTarget.OneAlly, null));
	}

	[Fact]
	public void AnItem_CanDoDamage_AndStealLife()
	{
		var leech = new EffectValues(EffectKind.AttackDamage, 100, perLevelPercent: 0, drainPercent: 50);

		var bomb = new ItemValues("bomb", "item.bomb", SkillTarget.AllFoes, new[] { Damage });
		var vampire = new ItemValues("vampire", "item.vampire", SkillTarget.OneFoe, new[] { leech });

		Assert.False(bomb.Heals);
		Assert.True(vampire.Heals);
		Assert.True(new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { Heal }).Heals);
	}

	[Fact]
	public void TwoItems_WithTheSameValues_AreEqual_EffectsIncluded()
	{
		var potion = new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { Heal });

		Assert.Equal(potion, new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.FixedHealth, 15, 0, 0) }));
		Assert.Equal(potion.GetHashCode(), new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { Heal }).GetHashCode());
		Assert.NotEqual(potion, new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { Heal, Heal }));
		Assert.NotEqual(potion, new ItemValues("potion", "item.potion", SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.FixedHealth, 16, 0, 0) }));
	}
}
