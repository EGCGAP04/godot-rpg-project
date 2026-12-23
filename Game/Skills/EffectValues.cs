using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// One effect of a skill or an item as plain values: what it does and how much. It is what
/// the rules read, never the <c>EffectData</c> resource it is built from.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Amount"/> means something different for each kind: a percentage of the
/// user's attack for <see cref="EffectKind.AttackDamage"/> (150 is one and a half times
/// it), a percentage of the target's most health for <see cref="EffectKind.HealthShare"/>,
/// and the amount at level 1 for <see cref="EffectKind.FixedDamage"/> and
/// <see cref="EffectKind.FixedHealth"/>. Only those two fixed kinds grow with the level,
/// by <see cref="PerLevelPercent"/>, and only damage steals life, by
/// <see cref="DrainPercent"/>. A number that would mean nothing for its kind has to be 0,
/// so a file cannot carry one that is silently ignored.
/// </para>
/// <para>
/// Checked here, once, when it is built, like every other value a file becomes. How much
/// an effect does in a fight is worked out elsewhere: this only holds the numbers.
/// </para>
/// </remarks>
public sealed record EffectValues
{
	public EffectValues(EffectKind kind, int amount, int perLevelPercent, int drainPercent)
	{
		if (kind == EffectKind.None || !Enum.IsDefined(kind))
			throw new ArgumentException($"An effect needs a kind, and {kind} is none.", nameof(kind));

		if (amount < 1)
			throw new ArgumentOutOfRangeException(nameof(amount), amount, $"An effect of the kind {kind} needs an amount of 1 or more.");

		if (perLevelPercent < 0)
			throw new ArgumentOutOfRangeException(nameof(perLevelPercent), perLevelPercent, "An effect cannot shrink as the level rises: its growth per level is 0 or more.");

		if (perLevelPercent > 0 && !Grows(kind))
			throw new ArgumentException($"An effect of the kind {kind} does not grow with the level, so its growth per level has to be 0, not {perLevelPercent}.", nameof(perLevelPercent));

		if (drainPercent < 0)
			throw new ArgumentOutOfRangeException(nameof(drainPercent), drainPercent, "An effect's life steal is 0 or more.");

		if (drainPercent > 0 && !Damages(kind))
			throw new ArgumentException($"An effect of the kind {kind} does no damage, so it steals no life: its life steal has to be 0, not {drainPercent}.", nameof(drainPercent));

		Kind = kind;
		Amount = amount;
		PerLevelPercent = perLevelPercent;
		DrainPercent = drainPercent;
	}

	public EffectKind Kind { get; }

	/// <summary>A percentage or an amount at level 1, depending on <see cref="Kind"/>. Always 1 or more.</summary>
	public int Amount { get; }

	/// <summary>How much a fixed amount grows with each level after the first, as a percentage of itself. 0 for the other kinds.</summary>
	public int PerLevelPercent { get; }

	/// <summary>The share of the health its target lost that heals whoever did it, as a percentage. 0 for a heal.</summary>
	public int DrainPercent { get; }

	/// <summary>Whether the effect does damage, so it goes through the damage pipeline; otherwise it heals.</summary>
	public bool IsDamage => Damages(Kind);

	/// <summary>
	/// Checks the effects of a skill or an item against its target, and hands them back as a
	/// list that cannot change. Damage goes to the other side and heals to one's own, so a
	/// skill aimed at the other side carries only damage, and one aimed at an ally only heals.
	/// </summary>
	/// <param name="owner">Who the effects belong to, as the start of a sentence: <c>The skill 'demo_spark'</c>.</param>
	public static IReadOnlyList<EffectValues> CheckList(string owner, SkillTarget target, IEnumerable<EffectValues> effects)
	{
		bool damages = target switch
		{
			SkillTarget.OneFoe or SkillTarget.AllFoes => true,
			SkillTarget.OneAlly => false,
			SkillTarget.None => throw new ArgumentException($"{owner} has no target.", nameof(target)),
			_ => throw new ArgumentException($"{owner} has the target {target}, which does not exist.", nameof(target))
		};

		ArgumentNullException.ThrowIfNull(effects);
		List<EffectValues> list = effects.ToList();

		if (list.Count == 0)
			throw new ArgumentException($"{owner} has no effects: it needs one at least.", nameof(effects));

		if (list.Contains(null))
			throw new ArgumentException($"{owner} has an empty entry among its effects.", nameof(effects));

		EffectValues wrong = list.FirstOrDefault(effect => effect.IsDamage != damages);

		if (wrong != null)
			throw new ArgumentException(damages
				? $"{owner} is aimed at {target}, and its effect {wrong.Kind} heals: an effect aimed at the other side does damage."
				: $"{owner} is aimed at {target}, and its effect {wrong.Kind} does damage: an effect aimed at an ally heals.", nameof(effects));

		return list.AsReadOnly();
	}

	private static bool Damages(EffectKind kind) => kind switch
	{
		EffectKind.AttackDamage or EffectKind.FixedDamage => true,
		EffectKind.HealthShare or EffectKind.FixedHealth => false,
		_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "There is no such kind of effect.")
	};

	private static bool Grows(EffectKind kind) => kind is EffectKind.FixedDamage or EffectKind.FixedHealth;
}
