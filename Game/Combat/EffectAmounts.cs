using System;

/// <summary>
/// Works out how much one effect of a skill or an item comes to before it meets its
/// target: the base damage a damage effect hands the pipeline, the health a heal gives, and
/// the health a hit's life steal gives back. It rolls nothing and changes nobody.
/// </summary>
/// <remarks>
/// <para>
/// <b>Damage is left unrounded,</b> because the pipeline rounds once, at the end, after the
/// variation, the critical hit, the armor and the defence. An effect of
/// <see cref="EffectKind.AttackDamage"/> takes a percentage of the user's attack, so a focus
/// raises it: whoever asks hands the stats with the focus already in them.
/// </para>
/// <para>
/// <b>A fixed amount grows by a percentage of itself per level after the first:</b>
/// <c>amount × (100 + perLevel × (level − 1)) / 100</c>. The level is the user's in the
/// world of the fight, an age in the Real one; an enemy's is 1. A heal is rounded down
/// here, once, and a share of the most health gives at least
/// <see cref="CombatTuningValues.HealMinimum"/>. Neither is capped by the target's most
/// health: that is whoever applies it.
/// </para>
/// <para>
/// The arithmetic is in whole numbers, 128 bits wide where a product can outgrow 64, and
/// a heal or a life steal stops at <see cref="int.MaxValue"/>, as damage does.
/// </para>
/// </remarks>
public sealed class EffectAmounts
{
	private readonly CombatTuningValues _tuning;

	public EffectAmounts(CombatTuningValues tuning)
	{
		_tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
	}

	/// <summary>The base damage of a damage effect, unrounded, for the pipeline.</summary>
	/// <param name="user">The stats of whoever uses the effect, a focus already in their attack.</param>
	/// <param name="level">The user's level in the world of the fight: 1 or more, and 1 for an enemy.</param>
	public double BaseDamage(EffectValues effect, BaseStats user, int level)
	{
		ArgumentNullException.ThrowIfNull(effect);
		CheckLevel(level);

		return effect.Kind switch
		{
			EffectKind.AttackDamage => (double)((long)user.AttackDamage * effect.Amount) / 100,
			EffectKind.FixedDamage => (double)Grown(effect, level) / 100,
			EffectKind.HealthShare or EffectKind.FixedHealth => throw new ArgumentException($"An effect of the kind {effect.Kind} heals: it has no damage.", nameof(effect)),
			_ => throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "There is no such kind of effect.")
		};
	}

	/// <summary>The health a heal effect gives its target, before the target's most health caps it.</summary>
	/// <param name="targetMostHealth">The most health the target has, which a share is taken of.</param>
	/// <param name="level">The user's level in the world of the fight: 1 or more, and 1 for an enemy.</param>
	public int Heal(EffectValues effect, int targetMostHealth, int level)
	{
		ArgumentNullException.ThrowIfNull(effect);
		CheckLevel(level);

		if (targetMostHealth < 0)
			throw new ArgumentOutOfRangeException(nameof(targetMostHealth), targetMostHealth, "A target's most health is 0 or more.");

		return effect.Kind switch
		{
			EffectKind.HealthShare => Math.Max(_tuning.HealMinimum, Capped((Int128)targetMostHealth * effect.Amount / 100)),
			EffectKind.FixedHealth => Capped(Grown(effect, level) / 100),
			EffectKind.AttackDamage or EffectKind.FixedDamage => throw new ArgumentException($"An effect of the kind {effect.Kind} does damage: it heals nothing.", nameof(effect)),
			_ => throw new ArgumentOutOfRangeException(nameof(effect), effect.Kind, "There is no such kind of effect.")
		};
	}

	/// <summary>
	/// The health a hit's life steal gives back to whoever did it: its share of the health
	/// its target lost, rounded down, with no minimum. A hit that took nothing steals nothing.
	/// </summary>
	/// <param name="healthLost">
	/// What the hit took from its target: 0 for a miss, and no more than the target had left,
	/// however large the hit.
	/// </param>
	public static int Drain(EffectValues effect, int healthLost)
	{
		ArgumentNullException.ThrowIfNull(effect);

		if (healthLost < 0)
			throw new ArgumentOutOfRangeException(nameof(healthLost), healthLost, "The health a hit took is 0 or more.");

		return Capped((Int128)healthLost * effect.DrainPercent / 100);
	}

	/// <summary>A fixed amount at a level, times 100, so the one division is the caller's.</summary>
	private static Int128 Grown(EffectValues effect, int level) =>
		(Int128)effect.Amount * (100 + (Int128)effect.PerLevelPercent * (level - 1));

	private static int Capped(Int128 amount) => amount >= int.MaxValue ? int.MaxValue : (int)amount;

	private static void CheckLevel(int level)
	{
		if (level < 1)
			throw new ArgumentOutOfRangeException(nameof(level), level, "A level is 1 or more.");
	}
}
