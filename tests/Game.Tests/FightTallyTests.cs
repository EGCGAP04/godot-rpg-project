using Xunit;
using static GodotRPGProject.Tests.WrittenFights;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="FightTally"/> over fights written by hand, whose averages can be worked out on paper.</summary>
public class FightTallyTests
{
	[Fact]
	public void TheShareWon_IsOfEveryFight_ThoseCutShortIncluded()
	{
		FightTally tally = Tally(AHardWin(1, 3), ALoss(2, 4), ALoss(3, 4), ATimeout(4, 200));

		Assert.Equal((4, 1, 2, 1), (tally.Fights, tally.Won, tally.Lost, tally.TimedOut));
		Assert.Equal(25, tally.WonPercent);
	}

	[Fact]
	public void TheRounds_AreOfTheFightsThatEnded()
	{
		Assert.Equal(5, Tally(AHardWin(1, 3), ALoss(2, 7), ATimeout(3, 200)).Rounds);
	}

	[Fact]
	public void WhatIsLeft_IsOfTheFightsWon()
	{
		FightTally tally = Tally(AHardWin(1, 3), AnEasyWin(2, 3), ALoss(3, 3), ATimeout(4, 200));

		// 41 of 60 and 60 of 60; 2 items of 3 and 3 of 3; one knocked out and none.
		Assert.Equal((100.0 * 41 / 60 + 100) / 2, tally.HealthLeftPercent.Value, precision: 9);
		Assert.Equal(2.5, tally.ItemsLeft);
		Assert.Equal(0.5, tally.KnockedOut);
	}

	[Fact]
	public void AnAverageOverNoFights_IsNothing_AndNotZero()
	{
		FightTally none = Tally();
		Assert.Null(none.WonPercent);
		Assert.Null(none.Rounds);

		FightTally lost = Tally(ALoss(1, 3));
		Assert.Equal((0, 3), (lost.WonPercent, lost.Rounds));
		Assert.Null(lost.HealthLeftPercent);
		Assert.Null(lost.ItemsLeft);
		Assert.Null(lost.KnockedOut);

		FightTally cut = Tally(ATimeout(1, 200));
		Assert.Equal(0, cut.WonPercent);
		Assert.Null(cut.Rounds);
		Assert.Null(cut.Longest);
	}

	[Fact]
	public void EachSidesHits_AreCountedByHowFarTheyGot()
	{
		FightTally tally = Tally(
			ALoss(1, 3,
				Hit(CombatSide.Party, AttackResult.Missed),
				Hit(CombatSide.Party, AttackResult.Hit(4, isCritical: false)),
				Hit(CombatSide.Enemy, AttackResult.Hit(7, isCritical: false)),
				new SkillUsed(CombatantId.Party(0), "spark", 3),
				Hit(CombatSide.Party, AttackResult.Hit(9, isCritical: true))),
			ATimeout(2, 200,
				Hit(CombatSide.Party, AttackResult.Hit(5, isCritical: false)),
				Hit(CombatSide.Enemy, AttackResult.Evaded),
				Hit(CombatSide.Enemy, AttackResult.Evaded)));

		Assert.Equal((18, 4), (tally.Party.Damage, tally.Party.Hits));
		Assert.Equal((1, 0, 1, 2), (tally.Party.Missed, tally.Party.Evaded, tally.Party.Critical, tally.Party.Plain));
		Assert.Equal((7, 3), (tally.Enemies.Damage, tally.Enemies.Hits));
		Assert.Equal((0, 2, 0, 1), (tally.Enemies.Missed, tally.Enemies.Evaded, tally.Enemies.Critical, tally.Enemies.Plain));
	}

	[Fact]
	public void TheDamage_IsWhatWasTaken()
	{
		// A hit of 9 answered with 2, as someone who dodged would take.
		var hit = new AttackResolved(CombatantId.Enemy(0), CombatantId.Party(0), AttackResult.Hit(9, isCritical: false), DamageTaken: 2, HealthAfter: 18);

		Assert.Equal(2, Tally(ALoss(1, 1, hit)).Enemies.Damage);
	}

	[Fact]
	public void TheFightsWorthALook_AreTheFirstOfEachEnding_AndTheLongestThatEnded()
	{
		FightTally tally = Tally(ALoss(10, 4), AHardWin(11, 6), ATimeout(12, 200), ALoss(13, 6), AHardWin(14, 2), ATimeout(15, 200));

		Assert.Equal((11, 10, 12), (tally.FirstWon, tally.FirstLost, tally.FirstTimedOut));
		Assert.Equal((6, 11), tally.Longest);
	}
}
