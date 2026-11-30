using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// What one combatant brings into a fight: the key of its name, its stats, the health and
/// mana it has left, which need not be the most its stats allow, its level and the skills
/// it can use.
/// </summary>
/// <remarks>
/// <para>
/// Checked here, once, when it is built: health and mana go from 0 to the stats' own
/// <see cref="BaseStats.HealthPoints"/> and <see cref="BaseStats.ManaPoints"/>. Someone
/// with 0 health comes into the fight already down.
/// </para>
/// <para>
/// The level is what a fixed amount grows with (<see cref="EffectAmounts"/>): a member's in
/// the world of the fight, an age in the Real one, and 1 for an enemy. The skills are a
/// member's in that world, none twice. Two setups with the same values are equal, skills
/// included.
/// </para>
/// <para>
/// An enemy built with <see cref="ForEnemy"/> also carries how often it chooses each thing
/// it can do: <see cref="AttackWeight"/> and <see cref="Choices"/>, as its
/// <see cref="EnemyValues"/> checked them. Anyone else chooses nothing, so has an attack
/// weight of 0 and no choices, and an enemy set up that way only attacks.
/// </para>
/// </remarks>
public sealed record CombatantSetup
{
	public CombatantSetup(string nameKey, BaseStats stats, int healthPoints, int manaPoints, int level, IEnumerable<SkillValues> skills)
		: this(nameKey, stats, healthPoints, manaPoints, level, skills, attackWeight: 0, choices: Array.Empty<EnemySkillValues>())
	{
	}

	private CombatantSetup(string nameKey, BaseStats stats, int healthPoints, int manaPoints, int level, IEnumerable<SkillValues> skills, int attackWeight, IReadOnlyList<EnemySkillValues> choices)
	{
		if (string.IsNullOrWhiteSpace(nameKey))
			throw new ArgumentException("A combatant needs the key of its name.", nameof(nameKey));

		if (healthPoints < 0 || healthPoints > stats.HealthPoints)
			throw new ArgumentOutOfRangeException(nameof(healthPoints), healthPoints, $"Health goes from 0 to the stats' maximum, {stats.HealthPoints}.");

		if (manaPoints < 0 || manaPoints > stats.ManaPoints)
			throw new ArgumentOutOfRangeException(nameof(manaPoints), manaPoints, $"Mana goes from 0 to the stats' maximum, {stats.ManaPoints}.");

		if (level < 1)
			throw new ArgumentOutOfRangeException(nameof(level), level, "A combatant's level is 1 or more.");

		ArgumentNullException.ThrowIfNull(skills);
		List<SkillValues> list = skills.ToList();

		if (list.Contains(null))
			throw new ArgumentException("A combatant has an empty entry among its skills.", nameof(skills));

		if (list.Select(skill => skill.Id).Distinct().Count() < list.Count)
			throw new ArgumentException("A combatant has a skill twice.", nameof(skills));

		NameKey = nameKey;
		Stats = stats;
		HealthPoints = healthPoints;
		ManaPoints = manaPoints;
		Level = level;
		Skills = list.AsReadOnly();
		AttackWeight = attackWeight;
		Choices = choices;
	}

	public string NameKey { get; }

	public BaseStats Stats { get; }

	public int HealthPoints { get; }

	public int ManaPoints { get; }

	/// <summary>The level a fixed amount grows with: 1 or more.</summary>
	public int Level { get; }

	/// <summary>The skills it can use in this fight, in order. Focusing and meditating are not among them.</summary>
	public IReadOnlyList<SkillValues> Skills { get; }

	/// <summary>How often an enemy chooses to attack, against its <see cref="Choices"/>. 0 for anyone who chooses nothing.</summary>
	public int AttackWeight { get; }

	/// <summary>An enemy's skills with how often it chooses each, in its order: the same skills as <see cref="Skills"/>. Empty for anyone else.</summary>
	public IReadOnlyList<EnemySkillValues> Choices { get; }

	/// <summary>A combatant with all the health and mana its stats allow, at level 1 and with no skills: an enemy that only attacks.</summary>
	public static CombatantSetup AtFull(string nameKey, BaseStats stats) =>
		new(nameKey, stats, stats.HealthPoints, stats.ManaPoints, level: 1, skills: Array.Empty<SkillValues>());

	/// <summary>An enemy as it goes into a fight: at full, at level 1, with its skills and how often it chooses each.</summary>
	public static CombatantSetup ForEnemy(EnemyValues enemy)
	{
		ArgumentNullException.ThrowIfNull(enemy);

		return new CombatantSetup(
			enemy.NameKey,
			enemy.Stats,
			enemy.Stats.HealthPoints,
			enemy.Stats.ManaPoints,
			level: 1,
			enemy.Skills.Select(entry => entry.Skill),
			enemy.AttackWeight,
			enemy.Skills);
	}

	public bool Equals(CombatantSetup other) =>
		other is not null
		&& NameKey == other.NameKey
		&& Stats == other.Stats
		&& HealthPoints == other.HealthPoints
		&& ManaPoints == other.ManaPoints
		&& Level == other.Level
		&& Skills.SequenceEqual(other.Skills)
		&& AttackWeight == other.AttackWeight
		&& Choices.SequenceEqual(other.Choices);

	public override int GetHashCode()
	{
		var hash = new HashCode();
		hash.Add(NameKey);
		hash.Add(Stats);
		hash.Add(HealthPoints);
		hash.Add(ManaPoints);
		hash.Add(Level);

		foreach (SkillValues skill in Skills)
			hash.Add(skill);

		hash.Add(AttackWeight);

		foreach (EnemySkillValues choice in Choices)
			hash.Add(choice);

		return hash.ToHashCode();
	}
}
