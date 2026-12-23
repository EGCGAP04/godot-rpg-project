using System.Collections.Generic;

/// <summary>
/// Something that happened in a fight, for whoever shows it or logs it.
/// <see cref="CombatRunner.TakeEvents"/> hands them over in the order they happened.
/// </summary>
public abstract record CombatEvent;

/// <summary>A round started, with everyone standing in the order they will act.</summary>
public sealed record RoundStarted(int Round, IReadOnlyList<CombatantId> TurnOrder) : CombatEvent;

/// <summary>
/// A member defends this round. It comes right after <see cref="RoundStarted"/>, before
/// any turn, because the defence holds from the round's start.
/// </summary>
public sealed record Defended(CombatantId Member) : CombatEvent;

/// <summary>A member focused, on their turn: their attack is raised for the next <paramref name="Rounds"/> rounds.</summary>
public sealed record Focused(CombatantId Member, int Rounds) : CombatEvent;

/// <summary>
/// The party tried to flee, right after <see cref="RoundStarted"/>. When it got away, a
/// <see cref="FightEnded"/> with <see cref="CombatResult.Fled"/> follows.
/// </summary>
public sealed record EscapeAttempted(bool Escaped) : CombatEvent;

/// <summary>A member meditated, on their turn.</summary>
/// <param name="Recovered">The mana they got back.</param>
/// <param name="ManaAfter">The mana they have now. Whoever shows the fight copies it.</param>
public sealed record Meditated(CombatantId Member, int Recovered, int ManaAfter) : CombatEvent;

/// <summary>An attack was worked out and its damage taken.</summary>
/// <param name="Attacker">Who attacked.</param>
/// <param name="Target">
/// Who was attacked in the end, which is not the ordered target when that one had gone
/// down.
/// </param>
/// <param name="Result">What the damage pipeline worked out.</param>
/// <param name="DamageTaken">
/// The damage taken out of the target's health. For a member's attack it is the result's.
/// For an enemy's it is what was answered, which is another number once the player can
/// dodge.
/// </param>
/// <param name="HealthAfter">
/// The target's health once the damage is taken, 0 at the least. Whoever shows the fight
/// copies it, so it never works the health out a second time.
/// </param>
public sealed record AttackResolved(CombatantId Attacker, CombatantId Target, AttackResult Result, int DamageTaken, int HealthAfter) : CombatEvent;

/// <summary>
/// A combatant used a skill and paid for it, on their turn. What it did follows: an
/// <see cref="AttackResolved"/> for each hit, a <see cref="Healed"/> for each heal.
/// </summary>
/// <param name="ManaAfter">The mana the user has now. Whoever shows the fight copies it.</param>
public sealed record SkillUsed(CombatantId User, string SkillId, int ManaAfter) : CombatEvent;

/// <summary>
/// A member used an item and spent it, on their turn. What it did follows, as a skill's
/// does: an <see cref="AttackResolved"/> for each hit, a <see cref="Healed"/> for each heal.
/// </summary>
/// <param name="Left">How many of the item the fight still carries.</param>
public sealed record ItemUsed(CombatantId User, string ItemId, int Left) : CombatEvent;

/// <summary>
/// A member's item was not used, on their turn, because its target went down before it: the
/// item is not spent, and goes back to the fight's.
/// </summary>
public sealed record ItemUnused(CombatantId User, string ItemId, CombatantId Target) : CombatEvent;

/// <summary>A heal reached its target, from a skill or an item.</summary>
/// <param name="Amount">The health the target got back: 0 for a target already at their most.</param>
/// <param name="HealthAfter">The target's health now. Whoever shows the fight copies it.</param>
public sealed record Healed(CombatantId User, CombatantId Target, int Amount, int HealthAfter) : CombatEvent;

/// <summary>
/// A hit's life steal, right after its <see cref="AttackResolved"/> and before its target
/// goes down, so the hit that ends a fight steals too. Every hit of an effect that steals
/// life has one, even when it steals nothing.
/// </summary>
/// <param name="Amount">The health the user got back: 0 for a hit that did nothing or took too little for its share to reach 1, or a user at their most.</param>
/// <param name="HealthAfter">The user's health now. Whoever shows the fight copies it.</param>
public sealed record Drained(CombatantId User, int Amount, int HealthAfter) : CombatEvent;

/// <summary>A combatant's health reached 0.</summary>
public sealed record CombatantDowned(CombatantId Combatant) : CombatEvent;

/// <summary>The fight is over: a whole side is down, or the party fled.</summary>
public sealed record FightEnded(CombatResult Result) : CombatEvent;
