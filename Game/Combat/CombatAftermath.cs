using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

/// <summary>
/// What one member takes out of a fight: the health and mana they leave with, and whether
/// they went down.
/// </summary>
/// <param name="Id">The character's id.</param>
/// <param name="HealthPoints">What they leave with: what they had left, or 1 if they went down.</param>
/// <param name="ManaPoints">What they leave with: what they had left, or 1 if they went down, 0 where their most is 0.</param>
/// <param name="WentDown">Whether they were down when the fight ended. Such a member gets no experience from it.</param>
public sealed record MemberAftermath(string Id, int HealthPoints, int ManaPoints, bool WentDown);

/// <summary>
/// What a finished fight leaves behind, for the party: each member's health and mana, who
/// is still standing, how it ended, the experience it gives, and the items it spent.
/// </summary>
/// <remarks>
/// <para>
/// Engine-free, built from a <see cref="CombatLineup"/> and the <see cref="CombatRunner"/>
/// that fought it out, so the rules of what a fight leaves are tested without the screen.
/// </para>
/// <para>
/// <b>A member who went down leaves with 1 health point and 1 mana point,</b> or 0 mana
/// where their most is 0, whatever they had before: going down drains the mana too. They
/// get none of the experience. In a loss the whole party is down, so everyone leaves that
/// way, and there is no experience at all. A member who went down before the party fled
/// leaves the same way: never with 0 health.
/// </para>
/// <para>
/// <b>Only a win gives experience.</b> A flight gives none, not even for the enemies
/// already down: otherwise the way to play a group would be to down its weakest and flee
/// from the rest.
/// </para>
/// <para>
/// What each ending means outside the fight is answered here, engine-free, so a test can
/// put every <see cref="CombatResult"/> through it: <see cref="Outcome"/> for the history,
/// and <see cref="DefeatsTheEnemy"/> and <see cref="IsTotalDefeat"/> for the map.
/// </para>
/// <para>
/// The party is written in one place, <see cref="ApplyTo(PartyState)"/>, once the fight is
/// over, and the inventory in another, <see cref="ApplyTo(InventoryState)"/>; what the
/// screen shows of them in the meantime comes from the runner.
/// </para>
/// <para>
/// <b>An item spent is spent, however the fight ended:</b> a loss or a flight takes it out
/// of the inventory as a win does.
/// </para>
/// </remarks>
public sealed class CombatAftermath
{
	private CombatAftermath(CombatLineup lineup, CombatResult result, IReadOnlyList<MemberAftermath> members, IReadOnlyList<ItemCount> itemsSpent)
	{
		Lineup = lineup;
		Result = result;
		Members = members;
		ItemsSpent = itemsSpent;
		Standing = Array.AsReadOnly(members.Where(member => !member.WentDown).Select(member => member.Id).ToArray());
	}

	/// <summary>Who went into the fight, and against which group.</summary>
	public CombatLineup Lineup { get; }

	/// <summary>The world the fight was in.</summary>
	public World World => Lineup.World;

	/// <summary>How the fight ended: won, lost or fled, never <see cref="CombatResult.Ongoing"/>.</summary>
	public CombatResult Result { get; }

	/// <summary>How the fight ended, as the decision registry's history records it.</summary>
	public FightOutcome Outcome => Result switch
	{
		CombatResult.Won => FightOutcome.Won,
		CombatResult.Lost => FightOutcome.Lost,
		CombatResult.Fled => FightOutcome.Fled,
		_ => throw Unknown()
	};

	/// <summary>Whether the enemy on the map is gone: after a win. After a flight it stays.</summary>
	public bool DefeatsTheEnemy => Result switch
	{
		CombatResult.Won => true,
		CombatResult.Lost or CombatResult.Fled => false,
		_ => throw Unknown()
	};

	/// <summary>
	/// Whether the whole party went down: after a loss, which reloads the world from its
	/// start (#107, <see cref="DefeatRules"/>). After a flight the player stays where they are.
	/// </summary>
	public bool IsTotalDefeat => Result switch
	{
		CombatResult.Lost => true,
		CombatResult.Won or CombatResult.Fled => false,
		_ => throw Unknown()
	};

	/// <summary>One entry per member, in the party's order.</summary>
	public IReadOnlyList<MemberAftermath> Members { get; }

	/// <summary>The ids of the members who did not go down, in the party's order. Empty after a loss.</summary>
	public IReadOnlyList<string> Standing { get; }

	/// <summary>How many of each item the fight spent, in the order it carried them, for those it spent any of.</summary>
	public IReadOnlyList<ItemCount> ItemsSpent { get; }

	/// <summary>
	/// The experience the fight gives each member standing: the group's after a win, and
	/// none after a loss or a flight.
	/// </summary>
	public long Experience => Result switch
	{
		CombatResult.Won => Lineup.Encounter.Experience,
		CombatResult.Lost or CombatResult.Fled => 0,
		_ => throw Unknown()
	};

	/// <summary>Reads what a finished fight left.</summary>
	/// <exception cref="InvalidOperationException">The fight is not over.</exception>
	/// <exception cref="ArgumentException">The runner is not fighting this lineup: its sides, or the items it carries, are not the lineup's.</exception>
	public static CombatAftermath Of(CombatLineup lineup, CombatRunner runner)
	{
		ArgumentNullException.ThrowIfNull(lineup);
		ArgumentNullException.ThrowIfNull(runner);

		if (runner.Step != CombatStep.Finished)
			throw new InvalidOperationException($"A fight leaves something behind once it is over, and this one is at {runner.Step}.");

		CheckSide(runner.Party, lineup.Party, "party");
		CheckSide(runner.Enemies, lineup.Enemies, "enemies");

		if (!runner.Items.Select(carried => carried.Item.Id).SequenceEqual(lineup.Items.Select(carried => carried.Item.Id)))
			throw new ArgumentException("The runner's items are not the lineup's.", nameof(runner));

		var members = new List<MemberAftermath>();

		for (int position = 0; position < runner.Party.Count; position++)
		{
			Combatant member = runner.Party[position];
			string id = lineup.MemberIds[position];

			members.Add(member.IsDown
				? new MemberAftermath(id, 1, Math.Min(1, member.Stats.ManaPoints), WentDown: true)
				: new MemberAftermath(id, member.HealthPoints, member.ManaPoints, WentDown: false));
		}

		return new CombatAftermath(lineup, runner.Result, members.AsReadOnly(), runner.ItemsSpent);
	}

	/// <summary>
	/// What <see cref="ApplyTo(PartyState)"/> will award, without changing anything: for the screen to
	/// announce before the party receives it.
	/// </summary>
	public ExperienceAward PreviewAward(PartyState party)
	{
		ArgumentNullException.ThrowIfNull(party);
		return party.PreviewAward(World, Experience, Recipients(party));
	}

	/// <summary>
	/// Writes the fight into the party: each member's health and mana first, then the
	/// experience for those standing, and says what the award did.
	/// </summary>
	/// <remarks>
	/// The health and mana go first because a level reached does not heal. The party should
	/// not change while a fight is on (and since #107 the debug overlay locks it during one),
	/// but defensively a member no longer in the party still has their health written, and is
	/// left out of the award instead of making it fail.
	/// </remarks>
	public ExperienceAward ApplyTo(PartyState party)
	{
		ArgumentNullException.ThrowIfNull(party);

		foreach (MemberAftermath member in Members)
		{
			party.SetHealthPoints(member.Id, World, member.HealthPoints);
			party.SetManaPoints(member.Id, World, member.ManaPoints);
		}

		return party.Award(World, Experience, Recipients(party));
	}

	/// <summary>Takes the items the fight spent out of its world's inventory.</summary>
	/// <remarks>
	/// The inventory should not change while a fight is on (and since #107 the debug overlay
	/// locks it during one), but defensively an item with fewer left than were spent goes to 0
	/// instead of making it fail.
	/// </remarks>
	public void ApplyTo(InventoryState inventory)
	{
		ArgumentNullException.ThrowIfNull(inventory);

		foreach (ItemCount spent in ItemsSpent)
			inventory.Spend(World, spent.Id, Math.Min(spent.Count, inventory.CountOf(World, spent.Id)));
	}

	private IEnumerable<string> Recipients(PartyState party) => Standing.Where(party.IsMember).ToArray();

	// Of only reads a finished fight, so Result is never Ongoing, and a new result reaches
	// here only if nobody taught this class what it means.
	private UnreachableException Unknown() => new($"A fight ended as {Result}, which the aftermath does not know.");

	private static void CheckSide(IReadOnlyList<Combatant> fought, IReadOnlyList<CombatantSetup> lined, string side)
	{
		if (fought.Count != lined.Count || fought.Where((combatant, position) => combatant.NameKey != lined[position].NameKey).Any())
			throw new ArgumentException($"The runner's {side} are not the lineup's.", "runner");
	}
}
