using Godot;

/// <summary>
/// One skill an enemy can use, with how often it chooses it, as a resource. An enemy holds
/// these inside its own file, as sub-resources, each pointing at a skill's file.
/// </summary>
/// <remarks>
/// The defaults are empty and zero, so an entry nobody filled in is refused by
/// <see cref="ToValues"/>: a weight of 0 would be a skill never chosen.
/// </remarks>
[GlobalClass]
public partial class EnemySkill : Resource
{
	[Export]
	public SkillData Skill { get; set; }

	/// <summary>How often the enemy chooses the skill, as a share against its attack's weight and its other skills'. 1 or more.</summary>
	[Export]
	public int Weight { get; set; }

	/// <summary>This entry as the plain values the rules read.</summary>
	public EnemySkillValues ToValues() =>
		new(Skill?.ToValues() ?? throw new System.ArgumentException("An enemy's skill entry names no skill."), Weight);
}
