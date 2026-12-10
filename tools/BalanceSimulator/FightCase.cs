using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// One fight to run over and over: a group of enemies, a world, the party's members and the
/// level they are at. Every fight of a case starts from the same <see cref="Lineup"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>It is put together with the game's own classes,</b> in the order the game does it: a
/// <see cref="PartyState"/> that recruits its members, their level as the debug overlay
/// forces it, everyone healed as on entering a world, and the world's starting inventory. So
/// a rule that changes there changes here.
/// </para>
/// <para>
/// Every member is at the same level. Fights are not chained: none starts with what another
/// one left.
/// </para>
/// </remarks>
public sealed class FightCase
{
	private FightCase(CombatLineup lineup, int? level)
	{
		Lineup = lineup;
		Level = level;
	}

	/// <summary>Who goes into every fight of the case, and with what.</summary>
	public CombatLineup Lineup { get; }

	/// <summary>The members' level, or null in the Real world, where each one's level is their age.</summary>
	public int? Level { get; }

	/// <summary>Puts a case together.</summary>
	/// <param name="game">The game's numbers.</param>
	/// <param name="group">The id of the group of enemies.</param>
	/// <param name="world">The world the fight is in, whose stats, skills and items the party brings.</param>
	/// <param name="members">The members' ids in the party's order, so the protagonist first.</param>
	/// <param name="level">The level they are all at, or null in the Real world, and only there.</param>
	/// <exception cref="ArgumentException">
	/// The game has no such group or character, the party is not one the game allows, or the
	/// level is not one the world has. The message is written for whoever asked for the case.
	/// </exception>
	public static FightCase For(LoadedGame game, string group, World world, IReadOnlyList<string> members, int? level)
	{
		ArgumentNullException.ThrowIfNull(game);
		ArgumentNullException.ThrowIfNull(group);
		ArgumentNullException.ThrowIfNull(members);

		if (!game.Encounters.TryGetValue(group, out EncounterValues encounter))
			throw new ArgumentException($"There is no group called '{group}'. The game has: {string.Join(", ", game.Encounters.Keys)}.");

		PartyState party = PartyOf(game, members);
		CheckLevel(game, world, level);

		if (level is int reached)
		{
			foreach (string id in members)
				party.Restore(PartyEdits.WithLevel(party.TakeSnapshot(), party.Roster, id, world, reached));
		}

		// After the level, which does not heal.
		party.HealEveryone(world);

		return new FightCase(CombatLineup.For(party, new InventoryState(game.Items, game.StartingInventory), world, encounter), level);
	}

	private static PartyState PartyOf(LoadedGame game, IReadOnlyList<string> members)
	{
		var party = new PartyState(game.Roster, game.Curves);
		string protagonist = game.Roster.Protagonist.Id;

		if (members.Count == 0 || members[0] != protagonist)
			throw new ArgumentException($"A party starts with the protagonist, '{protagonist}'.");

		foreach (string id in members.Skip(1))
		{
			if (!game.Roster.Contains(id))
				throw new ArgumentException($"There is no character called '{id}'. The game has: {string.Join(", ", game.Roster.Characters.Select(character => character.Id))}.");

			if (!party.TryRecruit(id, out string refusal))
				throw new ArgumentException(refusal);
		}

		return party;
	}

	private static void CheckLevel(LoadedGame game, World world, int? level)
	{
		ExperienceCurve curve = game.Curves.For(world);

		if (curve is null)
		{
			if (level != null)
				throw new ArgumentException($"In the {world} world a character's level is their age, so it takes no other.");

			return;
		}

		if (level is not int asked)
			throw new ArgumentException($"A fight in the {world} world needs the party's level.");

		if (asked < 1 || asked > curve.HighestLevel)
			throw new ArgumentException($"Levels in the {world} world go from 1 to {curve.HighestLevel}, and {asked} is not one.");
	}
}
