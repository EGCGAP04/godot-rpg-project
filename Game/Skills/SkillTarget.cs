/// <summary>
/// Whom a skill or an item is used on, named from the side of whoever uses it, so the same
/// file serves a party member and an enemy.
/// </summary>
/// <remarks>
/// A file stores the number, not the name, so each member keeps the number it has.
/// <see cref="None"/> is the default, which the editor leaves out of a file, so a skill
/// nobody gave a target is refused.
/// </remarks>
public enum SkillTarget
{
	/// <summary>No target chosen. Refused wherever a skill or an item is built.</summary>
	None = 0,

	/// <summary>One combatant on the other side.</summary>
	OneFoe = 1,

	/// <summary>One combatant on the user's own side, the user included.</summary>
	OneAlly = 2,

	/// <summary>Every combatant standing on the other side.</summary>
	AllFoes = 3
}
