using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Who goes into a fight, and as what: the party's members with the health and mana they
/// have left, a group's enemies at full, and the items the world's inventory has. It also remembers which character stands in
/// each of the party's positions, so what the fight did can be written back to them.
/// </summary>
/// <remarks>
/// <para>
/// Engine-free, so the combat screen only has to hand its setups to
/// <see cref="CombatRunner.Start"/>, and <see cref="CombatAftermath"/> reads it back when
/// the fight is over.
/// </para>
/// <para>
/// It is a picture of the party and the inventory when the fight starts, and it changes
/// nothing in either. Both are written once, at the end, through
/// <see cref="CombatAftermath.ApplyTo(PartyState)"/> and
/// <see cref="CombatAftermath.ApplyTo(InventoryState)"/>.
/// </para>
/// <para>
/// <b>Nothing heals in the Real world,</b> items included, so a fight there carries none
/// that heals (<see cref="ItemValues.Heals"/>), whatever the inventory holds: no starting
/// inventory has one there, but the debug overlay can add one.
/// </para>
/// <para>
/// <b>That rule is the party's, not the enemies':</b> an enemy goes in with every skill it
/// has, in any world, those that heal included, because an enemy of the last cycles may break
/// the rule on purpose.
/// </para>
/// </remarks>
public sealed class CombatLineup
{
	private CombatLineup(World world, EncounterValues encounter, IReadOnlyList<string> memberIds, IReadOnlyList<CombatantSetup> party, IReadOnlyList<CombatantSetup> enemies, IReadOnlyList<CarriedItem> items)
	{
		World = world;
		Encounter = encounter;
		MemberIds = memberIds;
		Party = party;
		Enemies = enemies;
		Items = items;
	}

	/// <summary>The world the fight is in, whose stats and progress the members bring.</summary>
	public World World { get; }

	/// <summary>The group being fought.</summary>
	public EncounterValues Encounter { get; }

	/// <summary>The id of the character in each of the party's positions, in the party's order.</summary>
	public IReadOnlyList<string> MemberIds { get; }

	/// <summary>
	/// The members, in the party's order, with their stats, level and skills in the world, and
	/// the health and mana they have left.
	/// </summary>
	public IReadOnlyList<CombatantSetup> Party { get; }

	/// <summary>The group's enemies, in its order, at full, with their skills and how often they choose each.</summary>
	public IReadOnlyList<CombatantSetup> Enemies { get; }

	/// <summary>
	/// The items the fight carries: every one the world's inventory has 1 or more of, in the
	/// catalogue's order, and in the Real world only those that do not heal.
	/// </summary>
	public IReadOnlyList<CarriedItem> Items { get; }

	/// <summary>Lines up the party and the inventory as they are now, in a world, against a group.</summary>
	/// <remarks>
	/// A member with no health left comes in already down. The runner refuses a fight
	/// where nobody in the party is standing, and <c>Main</c> asks
	/// <see cref="AnyoneStanding"/> before the screen is built; this does not check it a
	/// third time.
	/// </remarks>
	public static CombatLineup For(PartyState party, InventoryState inventory, World world, EncounterValues encounter)
	{
		ArgumentNullException.ThrowIfNull(party);
		ArgumentNullException.ThrowIfNull(inventory);
		ArgumentNullException.ThrowIfNull(encounter);

		if (!Enum.IsDefined(world))
			throw new ArgumentOutOfRangeException(nameof(world), world, "There is no such world.");

		string[] memberIds = party.Members.ToArray();

		CombatantSetup[] members = memberIds
			.Select(id =>
			{
				CharacterProgress progress = party.ProgressOf(id, world);
				CharacterValues character = party.Roster.Get(id);
				return new CombatantSetup(character.NameKey, party.StatsOf(id, world), progress.HealthPoints, progress.ManaPoints, progress.Level.Level, character.SkillsIn(world));
			})
			.ToArray();

		CombatantSetup[] enemies = encounter.Enemies
			.Select(CombatantSetup.ForEnemy)
			.ToArray();

		CarriedItem[] items = inventory.Catalogue.Items
			.Where(item => world != World.Real || !item.Heals)
			.Select(item => new CarriedItem(item, inventory.CountOf(world, item.Id)))
			.Where(carried => carried.Count > 0)
			.ToArray();

		return new CombatLineup(world, encounter, Array.AsReadOnly(memberIds), Array.AsReadOnly(members), Array.AsReadOnly(enemies), Array.AsReadOnly(items));
	}

	/// <summary>
	/// Whether anyone in the party has health left in a world, which a fight needs. Asked
	/// before the combat screen is built (#107): a fight with nobody standing threw inside
	/// the screen, behind a paused tree, and left the game on a black screen. Only a debug
	/// preset or the debug overlay can leave the whole party at 0, since whoever goes down
	/// leaves a fight with 1.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The world is not one of the three.</exception>
	public static bool AnyoneStanding(PartyState party, World world)
	{
		ArgumentNullException.ThrowIfNull(party);

		if (!Enum.IsDefined(world))
			throw new ArgumentOutOfRangeException(nameof(world), world, "There is no such world.");

		return party.Members.Any(id => party.ProgressOf(id, world).HealthPoints > 0);
	}

	/// <summary>The id of the character in a position of the party.</summary>
	/// <exception cref="ArgumentException">The combatant is an enemy, or its position is not in the lineup.</exception>
	public string MemberAt(CombatantId id)
	{
		if (id.Side != CombatSide.Party || id.Position >= MemberIds.Count)
			throw new ArgumentException($"{id} is not a member of this lineup, which has {MemberIds.Count}.", nameof(id));

		return MemberIds[id.Position];
	}
}
