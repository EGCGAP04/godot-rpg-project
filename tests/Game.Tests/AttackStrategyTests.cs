using System;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="AttackStrategy"/> and the rule it picks its target with.</summary>
public class AttackStrategyTests
{
	private static CombatantSetup Someone(string name, int healthPoints) =>
		new(name, TestTuning.Stats(healthPoints: 20, attackDamage: 4), healthPoints, 0, level: 1, skills: Array.Empty<SkillValues>());

	/// <summary>A fight waiting for its first orders. Whoever has no health left comes in down.</summary>
	private static CombatRunner Fight(int[] party, int[] enemies) => CombatRunner.Start(
		party.Select(health => Someone("speaker.someone", health)).ToArray(),
		enemies.Select(health => Someone("enemy.someone", health)).ToArray(),
		TestFights.NoItems,
		canFlee: true,
		TestTuning.Formulas(),
		TestTuning.Combat(),
		new ScriptedCombatRandom());

	[Fact]
	public void EveryMember_AttacksTheFirstEnemy()
	{
		CombatRunner fight = Fight(party: new[] { 20, 20 }, enemies: new[] { 20, 5 });

		Assert.Equal(
			new CombatOrder[] { new AttackOrder(CombatantId.Party(0), CombatantId.Enemy(0)), new AttackOrder(CombatantId.Party(1), CombatantId.Enemy(0)) },
			new AttackStrategy().OrdersFor(fight));
	}

	[Fact]
	public void TheFirstEnemy_IsTheFirstOneStanding()
	{
		CombatRunner fight = Fight(party: new[] { 20 }, enemies: new[] { 0, 0, 20, 20 });

		Assert.Equal(CombatantId.Enemy(2), TargetRule.FirstStanding(fight));
		Assert.Equal(new AttackOrder(CombatantId.Party(0), CombatantId.Enemy(2)), Assert.Single(new AttackStrategy().OrdersFor(fight)));
	}

	[Fact]
	public void AMemberWhoIsDown_GetsNoOrder()
	{
		CombatRunner fight = Fight(party: new[] { 20, 0, 1 }, enemies: new[] { 20 });

		Assert.Equal(new[] { CombatantId.Party(0), CombatantId.Party(2) }, new AttackStrategy().OrdersFor(fight).Select(order => order.Actor));
	}
}
