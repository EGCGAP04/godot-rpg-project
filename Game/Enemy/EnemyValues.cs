using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// One kind of enemy as plain values: its id, the key of its name, its seven base stats,
/// the experience a win over it gives, and the skills it can use with how often it chooses
/// each. It is what the rules of a fight read, never the <c>EnemyData</c> resource it is
/// built from.
/// </summary>
/// <remarks>
/// <para>
/// An enemy's stats are fixed: it has no level and does not grow, unlike a character.
/// </para>
/// <para>
/// Checked here, once, when it is built. An enemy with no health would be down before
/// its fight starts, and one worth no experience would be a win that gives nothing, which
/// in a file means a value nobody wrote and not a choice. The name key is always
/// <c>enemy.&lt;id&gt;</c>, so an id is enough to find the name.
/// </para>
/// <para>
/// An enemy with no skills only attacks, as before #106, and chooses nothing: its attack
/// weight is 0. One with skills chooses among its attack and them by weight, so its attack
/// weighs 1 or more, and it enters a fight with its most mana points, so each skill costs
/// no more than that. A skill it carries twice, or one it could never pay for, is refused.
/// </para>
/// </remarks>
public sealed record EnemyValues
{
	private static readonly Regex IdShape = new(@"^[a-z][a-z0-9_]*\z");

	public EnemyValues(string id, string nameKey, BaseStats stats, long experience, int attackWeight, IEnumerable<EnemySkillValues> skills)
	{
		if (id is null || !IdShape.IsMatch(id))
			throw new ArgumentException($"An enemy's id is lowercase letters, digits and underscores, starting with a letter; '{id}' is not.", nameof(id));

		if (nameKey != NameKeyOf(id))
			throw new ArgumentException($"The enemy '{id}' has the name key '{nameKey}', not '{NameKeyOf(id)}'.", nameof(nameKey));

		if (stats.HealthPoints < 1)
			throw new ArgumentException($"The enemy '{id}' has no health points.", nameof(stats));

		if (experience < 1)
			throw new ArgumentOutOfRangeException(nameof(experience), experience, $"The enemy '{id}' gives no experience: every enemy gives 1 or more.");

		ArgumentNullException.ThrowIfNull(skills);
		List<EnemySkillValues> list = skills.ToList();

		if (list.Contains(null))
			throw new ArgumentException($"The enemy '{id}' has an empty entry among its skills.", nameof(skills));

		string repeated = list.GroupBy(entry => entry.Skill.Id).Where(group => group.Count() > 1).Select(group => group.Key).FirstOrDefault();

		if (repeated != null)
			throw new ArgumentException($"The enemy '{id}' has the skill '{repeated}' twice.", nameof(skills));

		EnemySkillValues unaffordable = list.FirstOrDefault(entry => entry.Skill.ManaCost > stats.ManaPoints);

		if (unaffordable != null)
			throw new ArgumentException($"The enemy '{id}' has {stats.ManaPoints} mana points, and its skill '{unaffordable.Skill.Id}' costs {unaffordable.Skill.ManaCost}: it could never use it.", nameof(skills));

		if (list.Count == 0 && attackWeight != 0)
			throw new ArgumentOutOfRangeException(nameof(attackWeight), attackWeight, $"The enemy '{id}' has no skills, so it chooses nothing: its attack weight has to be 0.");

		if (list.Count > 0 && attackWeight < 1)
			throw new ArgumentOutOfRangeException(nameof(attackWeight), attackWeight, $"The enemy '{id}' has skills, so it chooses by weight: its attack weighs 1 or more.");

		if (list.Aggregate((long)attackWeight, (sum, entry) => sum + entry.Weight) > int.MaxValue)
			throw new ArgumentException($"The enemy '{id}' has weights that add up to more than {int.MaxValue}.", nameof(skills));

		Id = id;
		NameKey = nameKey;
		Stats = stats;
		Experience = experience;
		AttackWeight = attackWeight;
		Skills = list.AsReadOnly();
	}

	/// <summary>The kind of enemy, as the history of fights records it. It never changes with the text.</summary>
	public string Id { get; }

	/// <summary>The key of its name in <c>Localization/enemy.*.po</c>.</summary>
	public string NameKey { get; }

	public BaseStats Stats { get; }

	/// <summary>The experience a win over it gives, in 64 bits like the experience it is added to.</summary>
	public long Experience { get; }

	/// <summary>How often the enemy chooses to attack, against its skills' weights. 0 when it has none, and chooses nothing.</summary>
	public int AttackWeight { get; }

	/// <summary>The skills the enemy can use, each with its weight, in the order its file lists them. Often none.</summary>
	public IReadOnlyList<EnemySkillValues> Skills { get; }

	/// <summary>The name key an enemy with this id has.</summary>
	public static string NameKeyOf(string id) => $"enemy.{id}";

	public bool Equals(EnemyValues other) =>
		other is not null
		&& Id == other.Id
		&& NameKey == other.NameKey
		&& Stats == other.Stats
		&& Experience == other.Experience
		&& AttackWeight == other.AttackWeight
		&& Skills.SequenceEqual(other.Skills);

	public override int GetHashCode()
	{
		var hash = new HashCode();
		hash.Add(Id);
		hash.Add(NameKey);
		hash.Add(Stats);
		hash.Add(Experience);
		hash.Add(AttackWeight);

		foreach (EnemySkillValues entry in Skills)
			hash.Add(entry);

		return hash.ToHashCode();
	}
}
