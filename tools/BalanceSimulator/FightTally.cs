using System;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>What one side's hits came to over some fights, its attacks and its skills together.</summary>
public sealed class SideTally
{
	/// <summary>The damage of every hit, added up: what it did past the target's last health point included.</summary>
	public long Damage { get; private set; }

	/// <summary>The hits whose accuracy failed.</summary>
	public long Missed { get; private set; }

	/// <summary>The hits that landed and were evaded.</summary>
	public long Evaded { get; private set; }

	/// <summary>The hits that did damage and were critical.</summary>
	public long Critical { get; private set; }

	/// <summary>The hits that did damage and were not critical.</summary>
	public long Plain { get; private set; }

	public long Hits => Missed + Evaded + Critical + Plain;

	internal void Add(AttackResolved hit)
	{
		Damage += hit.DamageTaken;

		switch (hit.Result.Outcome)
		{
			case AttackOutcome.Missed:
				Missed++;
				break;
			case AttackOutcome.Evaded:
				Evaded++;
				break;
			case AttackOutcome.Hit when hit.Result.IsCritical:
				Critical++;
				break;
			case AttackOutcome.Hit:
				Plain++;
				break;
			default:
				throw new ArgumentException($"A hit came out as {hit.Result.Outcome}, which the tally does not know.", nameof(hit));
		}
	}
}

/// <summary>
/// The numbers of one row of the report, added up one fight at a time: how many were won, how
/// long they took, what the winners left with, where the damage came from, and the fights
/// worth a look.
/// </summary>
/// <remarks>
/// <para>
/// <b>Each average says over what it is.</b> The share won is over every fight, those cut
/// short included. The rounds are over the fights that ended, because the length of one cut
/// short is the limit's. What is left and who was knocked out are over the fights won: after
/// a loss nothing is left, so a hard fight would pass for one that wears the party down.
/// </para>
/// <para>
/// An average over no fights is null, never 0.
/// </para>
/// </remarks>
public sealed class FightTally
{
	private long _rounds;
	private double _healthLeft;
	private long _itemsLeft;
	private long _knockedOut;

	public int Fights { get; private set; }

	public int Won { get; private set; }

	public int Lost { get; private set; }

	public int TimedOut { get; private set; }

	/// <summary>What the party's hits came to.</summary>
	public SideTally Party { get; } = new();

	/// <summary>What the enemies' hits came to.</summary>
	public SideTally Enemies { get; } = new();

	/// <summary>The share of all the fights that were won, as a percentage.</summary>
	public double? WonPercent => Over(100.0 * Won, Fights);

	/// <summary>The rounds a fight that ended took.</summary>
	public double? Rounds => Over(_rounds, Won + Lost);

	/// <summary>The health the party leaves a win with, as a percentage of its most: whoever was knocked out leaves with 1.</summary>
	public double? HealthLeftPercent => Over(_healthLeft, Won);

	/// <summary>The items left after a win, of all kinds together.</summary>
	public double? ItemsLeft => Over(_itemsLeft, Won);

	/// <summary>The members knocked out when a win ended.</summary>
	public double? KnockedOut => Over(_knockedOut, Won);

	/// <summary>The seed of the first win, if there was one.</summary>
	public int? FirstWon { get; private set; }

	/// <summary>The seed of the first loss, if there was one.</summary>
	public int? FirstLost { get; private set; }

	/// <summary>The seed of the first fight cut short, if there was one.</summary>
	public int? FirstTimedOut { get; private set; }

	/// <summary>The rounds and the seed of the longest fight that ended, the first of them on a tie.</summary>
	public (int Rounds, int Seed)? Longest { get; private set; }

	/// <summary>Adds one fight.</summary>
	public void Add(SimulatedFight fight)
	{
		ArgumentNullException.ThrowIfNull(fight);

		Fights++;

		foreach (AttackResolved hit in fight.Events.OfType<AttackResolved>())
			(hit.Attacker.Side == CombatSide.Party ? Party : Enemies).Add(hit);

		switch (fight.Ending)
		{
			case FightEnding.Won:
				Won++;
				FirstWon ??= fight.Seed;
				AddWhatIsLeft(fight);
				AddRounds(fight);
				break;
			case FightEnding.Lost:
				Lost++;
				FirstLost ??= fight.Seed;
				AddRounds(fight);
				break;
			case FightEnding.TimedOut:
				TimedOut++;
				FirstTimedOut ??= fight.Seed;
				break;
			default:
				throw new ArgumentException($"A fight ended as {fight.Ending}, which the tally does not know.", nameof(fight));
		}
	}

	private void AddRounds(SimulatedFight fight)
	{
		_rounds += fight.Rounds;

		if (Longest is not var (rounds, _) || fight.Rounds > rounds)
			Longest = (fight.Rounds, fight.Seed);
	}

	private void AddWhatIsLeft(SimulatedFight fight)
	{
		CombatLineup lineup = fight.Case.Lineup;

		_healthLeft += 100.0 * fight.Aftermath.Members.Sum(member => (long)member.HealthPoints) / lineup.Party.Sum(member => (long)member.Stats.HealthPoints);
		_itemsLeft += lineup.Items.Sum(carried => carried.Count) - fight.Aftermath.ItemsSpent.Sum(spent => spent.Count);
		_knockedOut += fight.Aftermath.Members.Count(member => member.WentDown);
	}

	private static double? Over(double total, int fights) => fights == 0 ? null : total / fights;
}
