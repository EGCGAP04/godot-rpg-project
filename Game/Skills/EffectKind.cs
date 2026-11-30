/// <summary>
/// What one effect of a skill or an item does: damage, from the user's attack or a fixed
/// amount, or a heal, of a share of the target's most health or a fixed amount.
/// </summary>
/// <remarks>
/// A file stores the number, not the name, so each member keeps the number it has: a new
/// kind takes the next one. <see cref="None"/> is the default, which the editor leaves out
/// of a file, so an effect nobody chose a kind for is refused instead of doing something.
/// </remarks>
public enum EffectKind
{
	/// <summary>No kind chosen. Refused wherever an effect is built.</summary>
	None = 0,

	/// <summary>Damage of a percentage of the user's attack, which focusing raises.</summary>
	AttackDamage = 1,

	/// <summary>Damage of a fixed amount, which grows with the user's level.</summary>
	FixedDamage = 2,

	/// <summary>A heal of a percentage of the target's most health, with a minimum.</summary>
	HealthShare = 3,

	/// <summary>A heal of a fixed amount, which grows with the user's level.</summary>
	FixedHealth = 4
}
