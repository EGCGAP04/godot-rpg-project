using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a defeat does in a world, until M9 builds the screens and the saves (#107).</summary>
public enum DefeatOutcome
{
	/// <summary>
	/// The Real and Fantasy worlds: a Game Over, and back to the last save. Until there is a
	/// save the world's start stands in for it, so the world goes back to how it was entered,
	/// its experience and levels included, as loading a save would.
	/// </summary>
	GameOver,

	/// <summary>
	/// The Nightmare world: its level restarts, back to how it was entered, and the experience
	/// is kept, since the Nightmare saves constantly.
	/// </summary>
	RestartLevel
}

/// <summary>
/// The rules of a defeat: which outcome a world has, and what of the party goes back to how
/// it was on entering that world. Deliberately a plain C# class with no Godot dependency,
/// so the rules are unit-tested without the engine; <c>Main</c> applies them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Losing is going back to the last save point,</b> and until M9 the world's start stands
/// in for it: <c>Main</c> takes a snapshot of the party and of that world's inventory on
/// entering a world, and a defeat reloads the world with them. The health and mana go back to
/// what they were then — in full for the kept level when the character entered full, which is
/// the usual case since entering heals; when a character entered below their most (as from a
/// debug preset, or a visit that starts below full), that value comes back instead: the
/// reload itself does not heal.
/// </para>
/// <para>
/// The outcomes differ only in the experience. Neither touches who is in the party, nor any
/// other world, nor the flags: the game is to remember decisions and defeats.
/// </para>
/// <para>
/// Both answers are <c>switch</c> expressions ending in a throw, and the tests put every
/// world and every outcome through them.
/// </para>
/// </remarks>
public static class DefeatRules
{
	/// <summary>What a defeat does in a world.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The world is not one of the three.</exception>
	public static DefeatOutcome For(World world) => world switch
	{
		World.Real or World.Fantasy => DefeatOutcome.GameOver,
		World.Nightmare => DefeatOutcome.RestartLevel,
		_ => throw new ArgumentOutOfRangeException(nameof(world), world, "There is no such world.")
	};

	/// <summary>Whether the experience and levels earned in the world since entering it stay after this outcome.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The outcome is not one of the enum's.</exception>
	public static bool KeepsTheExperience(DefeatOutcome outcome) => outcome switch
	{
		DefeatOutcome.GameOver => false,
		DefeatOutcome.RestartLevel => true,
		_ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "There is no such outcome of a defeat.")
	};

	/// <summary>
	/// The party to restore after a defeat in a world: as it is now, with everyone's health
	/// and mana in that world as they were on entering it, and with a Game Over their levels
	/// and experience there too. The members and the other worlds stay as they are now.
	/// </summary>
	/// <remarks>
	/// The whole roster goes back, members or not, as entering healed the whole roster. A
	/// character who entered at full health (or full mana) and kept a higher level comes back
	/// at the new level's full health (or mana); one who entered below their most comes back
	/// at what they entered with. A level forced lower from the debug overlay during the visit
	/// can leave less room than there was on entering; with the level kept, the health and
	/// mana are then cut to what it gives, so the snapshot is always one
	/// <see cref="PartyState.Restore"/> accepts.
	/// </remarks>
	/// <param name="party">The party as it is now.</param>
	/// <param name="entry">The party's snapshot taken on entering the world.</param>
	/// <param name="world">The world the defeat happened in.</param>
	/// <param name="outcome">What the defeat does there.</param>
	/// <exception cref="ArgumentOutOfRangeException">The world or the outcome is not one of the enum's.</exception>
	/// <exception cref="ArgumentException">The entry snapshot has no progress, or none for a character in that world.</exception>
	public static PartySnapshot Restoring(PartyState party, PartySnapshot entry, World world, DefeatOutcome outcome)
	{
		ArgumentNullException.ThrowIfNull(party);
		ArgumentNullException.ThrowIfNull(entry);

		if (!Enum.IsDefined(world))
			throw new ArgumentOutOfRangeException(nameof(world), world, "There is no such world.");

		bool keepsTheExperience = KeepsTheExperience(outcome);

		if (entry.Progress is null || entry.Progress.Any(record => record is null))
			throw new ArgumentException("The snapshot taken on entering the world has no progress, or an empty entry.", nameof(entry));

		Dictionary<string, CharacterProgress> entered = entry.Progress
			.Where(record => record.World == world)
			.ToDictionary(record => record.Id, record => record.Progress);

		PartySnapshot now = party.TakeSnapshot();

		ProgressRecord[] progress = now.Progress
			.Select(record => record.World == world ? record with { Progress = Entered(party, record, entered, keepsTheExperience) } : record)
			.ToArray();

		return new PartySnapshot(now.Members, Array.AsReadOnly(progress));
	}

	private static CharacterProgress Entered(PartyState party, ProgressRecord now, Dictionary<string, CharacterProgress> entered, bool keepsTheExperience)
	{
		if (!entered.TryGetValue(now.Id, out CharacterProgress then))
			throw new ArgumentException($"The snapshot taken on entering the {now.World} world has no progress for '{now.Id}' there.", "entry");

		CharacterValues character = party.Roster.Get(now.Id);
		LevelProgress level = keepsTheExperience ? now.Progress.Level : then.Level;
		BaseStats atEntry = character.StatsAt(now.World, then.Level.Level);
		BaseStats most = character.StatsAt(now.World, level.Level);

		int health = RestoredPool(then.HealthPoints, atEntry.HealthPoints, most.HealthPoints);
		int mana = RestoredPool(then.ManaPoints, atEntry.ManaPoints, most.ManaPoints);

		return new CharacterProgress(level, health, mana);
	}

	private static int RestoredPool(int atEntryValue, int atEntryMost, int nowMost) =>
		atEntryValue >= atEntryMost ? nowMost : Math.Min(atEntryValue, nowMost);
}
