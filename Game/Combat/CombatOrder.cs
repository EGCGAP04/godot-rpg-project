/// <summary>
/// What one party member is told to do in a round. Each kind of action is a record of its
/// own under this one, so a new action is a new type and changes no signature.
/// </summary>
/// <param name="Actor">The member the order is for.</param>
public abstract record CombatOrder(CombatantId Actor);

/// <summary>An attack on one enemy.</summary>
/// <param name="Actor">The member who attacks.</param>
/// <param name="Target">
/// The enemy attacked, standing when the order is given. If it goes down before the
/// member's turn, the attack moves to another standing enemy, picked by a roll.
/// </param>
public sealed record AttackOrder(CombatantId Actor, CombatantId Target) : CombatOrder(Actor);

/// <summary>
/// The member defends: for the whole round, from its start, every attack on them does
/// <see cref="CombatTuningValues.DefendReductionPercent"/> less after the armor. It takes
/// no turn of its own, since it acted when the round started.
/// </summary>
/// <param name="Actor">The member who defends.</param>
public sealed record DefendOrder(CombatantId Actor) : CombatOrder(Actor);

/// <summary>
/// The member focuses, on their turn: for the <see cref="CombatTuningValues.FocusRounds"/>
/// rounds after this one, their attack is raised by
/// <see cref="CombatTuningValues.FocusAttackPercent"/>. Focusing again while focused starts
/// the count again; it does not add to it.
/// </summary>
/// <param name="Actor">The member who focuses.</param>
public sealed record FocusOrder(CombatantId Actor) : CombatOrder(Actor);

/// <summary>
/// The member meditates, on their turn, and gets back
/// <see cref="CombatTuningValues.MeditatePercent"/> of their most mana, rounded down, but
/// never less than <see cref="CombatTuningValues.MeditateMinimum"/> nor past the most. Only
/// a member whose mana is below their most can be given it.
/// </summary>
/// <param name="Actor">The member who meditates.</param>
public sealed record MeditateOrder(CombatantId Actor) : CombatOrder(Actor);

/// <summary>
/// The member uses one of their skills, on their turn, paying its mana then. Its target is
/// named from the member's side: an enemy standing for <see cref="SkillTarget.OneFoe"/>, a
/// member standing, the user included, for <see cref="SkillTarget.OneAlly"/>, and none for
/// <see cref="SkillTarget.AllFoes"/>, which goes to every enemy standing.
/// </summary>
/// <param name="Actor">The member who uses the skill.</param>
/// <param name="SkillId">The skill, one the member has in this fight and has the mana for.</param>
/// <param name="Target">
/// The combatant the skill is used on, or null for <see cref="SkillTarget.AllFoes"/>. If it
/// goes down before the member's turn, a damage skill moves to another standing enemy,
/// picked by a roll, and a heal to the ally most hurt.
/// </param>
public sealed record SkillOrder(CombatantId Actor, string SkillId, CombatantId? Target) : CombatOrder(Actor);

/// <summary>
/// The member uses one of the items the fight carries, on their turn, spending it then. Its
/// target is named as a skill's is. Two orders of a round cannot ask for more of an item
/// than there are.
/// </summary>
/// <param name="Actor">The member who uses the item.</param>
/// <param name="ItemId">The item, one the fight carries.</param>
/// <param name="Target">
/// The combatant the item is used on, or null for <see cref="SkillTarget.AllFoes"/>. If it
/// goes down before the member's turn, the item is not used, and not spent: unlike a
/// skill, it does not move to anyone else.
/// </param>
public sealed record ItemOrder(CombatantId Actor, string ItemId, CombatantId? Target) : CombatOrder(Actor);

/// <summary>
/// The whole party tries to flee: the round's only order, worked out before anyone acts.
/// If it fails, the party loses the round, and only the enemies act.
/// </summary>
/// <param name="Actor">
/// The member whose menu it was chosen from. It is kept as the record of who asked, and
/// changes nothing: the flee is the party's.
/// </param>
public sealed record FleeOrder(CombatantId Actor) : CombatOrder(Actor);
