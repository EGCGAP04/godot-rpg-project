using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>
/// One skill as plain values: its id, the key of its name, what it costs, whom it is used
/// on and its effects, in the order they apply. It is what the rules read, never the
/// <c>SkillData</c> resource it is built from.
/// </summary>
/// <remarks>
/// <para>
/// The target is named from the side of whoever uses the skill, so one skill serves a party
/// member and an enemy alike. Every effect goes to the skill's targets, in order:
/// <see cref="EffectValues.CheckList"/> refuses a heal aimed at the other side and damage
/// aimed at an ally. Life steal is part of a damage effect, so it needs no effect of its own.
/// </para>
/// <para>
/// Checked here, once, when it is built. The name key is always <c>skill.&lt;id&gt;</c>,
/// so an id is enough to find the name. A skill may cost nothing.
/// </para>
/// </remarks>
public sealed class SkillValues
{
	private static readonly Regex IdShape = new(@"^[a-z][a-z0-9_]*\z");

	public SkillValues(string id, string nameKey, int manaCost, SkillTarget target, IEnumerable<EffectValues> effects)
	{
		if (id is null || !IdShape.IsMatch(id))
			throw new ArgumentException($"A skill's id is lowercase letters, digits and underscores, starting with a letter; '{id}' is not.", nameof(id));

		if (nameKey != NameKeyOf(id))
			throw new ArgumentException($"The skill '{id}' has the name key '{nameKey}', not '{NameKeyOf(id)}'.", nameof(nameKey));

		if (manaCost < 0)
			throw new ArgumentOutOfRangeException(nameof(manaCost), manaCost, $"The skill '{id}' costs less than nothing: its cost is 0 or more.");

		Effects = EffectValues.CheckList($"The skill '{id}'", target, effects);
		Id = id;
		NameKey = nameKey;
		ManaCost = manaCost;
		Target = target;
	}

	/// <summary>What the game calls the skill. It never changes with the text.</summary>
	public string Id { get; }

	/// <summary>The key of its name in <c>Localization/skill.*.po</c>.</summary>
	public string NameKey { get; }

	/// <summary>The mana points it takes, paid when its turn comes.</summary>
	public int ManaCost { get; }

	public SkillTarget Target { get; }

	/// <summary>One at least, each applied to every target in this order.</summary>
	public IReadOnlyList<EffectValues> Effects { get; }

	/// <summary>The name key a skill with this id has.</summary>
	public static string NameKeyOf(string id) => $"skill.{id}";
}
