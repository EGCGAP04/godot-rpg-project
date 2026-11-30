using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One side's member while a fight lasts: who it is, its stats, its level and skills, and
/// the health and mana it has left. Everyone may read it; only the fight changes it, which is why what
/// changes it is <c>internal</c>.
/// </summary>
public sealed class Combatant
{
	public Combatant(CombatantId id, CombatantSetup setup)
	{
		ArgumentNullException.ThrowIfNull(setup);

		Id = id;
		NameKey = setup.NameKey;
		Stats = setup.Stats;
		HealthPoints = setup.HealthPoints;
		ManaPoints = setup.ManaPoints;
		Level = setup.Level;
		Skills = setup.Skills;
		AttackWeight = setup.AttackWeight;
		Choices = setup.Choices;
	}

	public CombatantId Id { get; }

	public string NameKey { get; }

	public BaseStats Stats { get; }

	public int HealthPoints { get; private set; }

	public int ManaPoints { get; private set; }

	/// <summary>The level a fixed amount grows with.</summary>
	public int Level { get; }

	/// <summary>The skills it can use, in order.</summary>
	public IReadOnlyList<SkillValues> Skills { get; }

	/// <summary>How often an enemy chooses to attack, against its <see cref="Choices"/>. 0 for anyone who chooses nothing.</summary>
	public int AttackWeight { get; }

	/// <summary>An enemy's skills with how often it chooses each. Empty for a member, and for an enemy that only attacks.</summary>
	public IReadOnlyList<EnemySkillValues> Choices { get; }

	/// <summary>Down at 0 health: it takes no turn and nobody targets it.</summary>
	public bool IsDown => HealthPoints == 0;

	/// <summary>
	/// The last round in which a focus raises this combatant's attack, or 0 when it is not
	/// focused. Only a member focuses, and going down loses the focus.
	/// </summary>
	public int FocusedThrough { get; private set; }

	/// <summary>
	/// Takes the damage out of the health, which stops at 0. The damage is final: armor
	/// was applied by whoever worked it out, and is not applied again here.
	/// </summary>
	internal void TakeDamage(int damage)
	{
		if (damage < 0)
			throw new ArgumentOutOfRangeException(nameof(damage), damage, "Damage cannot be negative.");

		HealthPoints = Math.Max(0, HealthPoints - damage);

		if (IsDown)
			FocusedThrough = 0;
	}

	/// <summary>Adds the mana, which stops at the most the stats allow.</summary>
	internal void RecoverMana(int mana)
	{
		if (mana < 0)
			throw new ArgumentOutOfRangeException(nameof(mana), mana, "Mana recovered cannot be negative.");

		ManaPoints = (int)Math.Min((long)ManaPoints + mana, Stats.ManaPoints);
	}

	/// <summary>Raises the attack up to <paramref name="round"/>, the last round included, whatever an earlier focus said.</summary>
	internal void FocusThrough(int round) => FocusedThrough = round;

	/// <summary>The skill of this id it has, or null.</summary>
	public SkillValues SkillNamed(string id) => Skills.FirstOrDefault(skill => skill.Id == id);

	/// <summary>Takes the mana out, which has to be there: the fight checked it when the order was given.</summary>
	internal void SpendMana(int mana)
	{
		if (mana < 0 || mana > ManaPoints)
			throw new ArgumentOutOfRangeException(nameof(mana), mana, $"Mana spent goes from 0 to what is left, {ManaPoints}.");

		ManaPoints -= mana;
	}

	/// <summary>
	/// Adds the health, which stops at the most the stats allow, and says how much it added.
	/// Someone down cannot be healed until the fight ends.
	/// </summary>
	internal int RecoverHealth(int health)
	{
		if (health < 0)
			throw new ArgumentOutOfRangeException(nameof(health), health, "Health recovered cannot be negative.");

		if (IsDown)
			throw new InvalidOperationException($"{Id} is down, and cannot be healed until the fight ends.");

		int before = HealthPoints;
		HealthPoints = (int)Math.Min((long)HealthPoints + health, Stats.HealthPoints);
		return HealthPoints - before;
	}
}
