using System;

/// <summary>
/// One skill an enemy can use, with its weight: how often the enemy chooses it, against its
/// attack's weight and its other skills'. Plain values, built from an <c>EnemySkill</c>.
/// </summary>
/// <remarks>
/// A weight is a share, not a percentage: an enemy with an attack weight of 2 and one skill
/// of weight 1 chooses the skill once in three turns it can pay for it. Every weight is 1
/// or more, so nothing an enemy carries is there to be never chosen.
/// </remarks>
public sealed record EnemySkillValues
{
	public EnemySkillValues(SkillValues skill, int weight)
	{
		ArgumentNullException.ThrowIfNull(skill);

		if (weight < 1)
			throw new ArgumentOutOfRangeException(nameof(weight), weight, $"The skill '{skill.Id}' has a weight of {weight}: an enemy's skill weighs 1 or more.");

		Skill = skill;
		Weight = weight;
	}

	public SkillValues Skill { get; }

	/// <summary>How often the enemy chooses the skill, as a share of the sum of its weights. 1 or more.</summary>
	public int Weight { get; }
}
