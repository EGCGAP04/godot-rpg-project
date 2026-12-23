using Godot;

/// <summary>
/// One effect of a skill or an item, as a resource: what it does and how much. A skill or an
/// item holds its effects inside its own file, as sub-resources.
/// </summary>
/// <remarks>
/// Every default is zero, and <see cref="EffectKind.None"/> is the kind's, so an effect
/// nobody filled in is refused by <see cref="ToValues"/> instead of doing nothing. The rules
/// never read this resource: they read the <see cref="EffectValues"/> it builds, which is
/// also where the numbers are checked against the kind.
/// </remarks>
[GlobalClass]
public partial class EffectData : Resource
{
	[Export]
	public EffectKind Kind { get; set; }

	/// <summary>
	/// A percentage of the user's attack, a percentage of the target's most health, or an
	/// amount at level 1, depending on <see cref="Kind"/>. 1 or more.
	/// </summary>
	[Export]
	public int Amount { get; set; }

	/// <summary>Only for a fixed amount: how much it grows with each level after the first, as a percentage of itself.</summary>
	[Export]
	public int PerLevelPercent { get; set; }

	/// <summary>Only for damage: the share of the health its target lost that heals whoever did it, as a percentage.</summary>
	[Export]
	public int DrainPercent { get; set; }

	/// <summary>This effect as the plain values the rules read.</summary>
	public EffectValues ToValues() => new(Kind, Amount, PerLevelPercent, DrainPercent);
}
