using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// One item as plain values: its id, the key of its name, whom it is used on and its
/// effects, in the order they apply. It is what the rules read, never the <c>ItemData</c>
/// resource it is built from.
/// </summary>
/// <remarks>
/// <para>
/// An item takes the same targets and the same effects as a skill, under the same rule
/// (<see cref="EffectValues.CheckList"/>): a heal goes to an ally and damage to the other
/// side. What it costs is itself, so it has no mana cost.
/// </para>
/// <para>
/// <b>An item does not grow with the level</b> of whoever uses it: a potion heals the same
/// whoever drinks it. So the growth per level of every effect has to be 0. Its damage, if
/// it does any, goes through the pipeline as a skill's.
/// </para>
/// <para>
/// Checked here, once, when it is built. The name key is always <c>item.&lt;id&gt;</c>, so
/// an id is enough to find the name. Two items with the same values are equal, effects
/// included.
/// </para>
/// </remarks>
public sealed record ItemValues
{
	private static readonly Regex IdShape = new(@"^[a-z][a-z0-9_]*\z");

	public ItemValues(string id, string nameKey, SkillTarget target, IEnumerable<EffectValues> effects)
	{
		if (id is null || !IdShape.IsMatch(id))
			throw new ArgumentException($"An item's id is lowercase letters, digits and underscores, starting with a letter; '{id}' is not.", nameof(id));

		if (nameKey != NameKeyOf(id))
			throw new ArgumentException($"The item '{id}' has the name key '{nameKey}', not '{NameKeyOf(id)}'.", nameof(nameKey));

		IReadOnlyList<EffectValues> checkedEffects = EffectValues.CheckList($"The item '{id}'", target, effects);

		for (int i = 0; i < checkedEffects.Count; i++)
		{
			if (checkedEffects[i].PerLevelPercent != 0)
				throw new ArgumentException($"The item '{id}', effect {i + 1}, grows by {checkedEffects[i].PerLevelPercent}% per level, and an item does not grow with the level: its growth has to be 0.", nameof(effects));
		}

		Id = id;
		NameKey = nameKey;
		Target = target;
		Effects = checkedEffects;
	}

	/// <summary>What the game calls the item. It never changes with the text.</summary>
	public string Id { get; }

	/// <summary>The key of its name in <c>Localization/item.*.po</c>.</summary>
	public string NameKey { get; }

	public SkillTarget Target { get; }

	/// <summary>One at least, each applied to every target in this order.</summary>
	public IReadOnlyList<EffectValues> Effects { get; }

	/// <summary>
	/// Whether using the item heals anyone: an effect that heals, or damage that steals life.
	/// Nothing heals in the Real world, so no inventory starts with one there.
	/// </summary>
	public bool Heals => Effects.Any(effect => !effect.IsDamage || effect.DrainPercent > 0);

	/// <summary>The name key an item with this id has.</summary>
	public static string NameKeyOf(string id) => $"item.{id}";

	public bool Equals(ItemValues other) =>
		other is not null
		&& Id == other.Id
		&& NameKey == other.NameKey
		&& Target == other.Target
		&& Effects.SequenceEqual(other.Effects);

	public override int GetHashCode()
	{
		var hash = new HashCode();
		hash.Add(Id);
		hash.Add(NameKey);
		hash.Add(Target);

		foreach (EffectValues effect in Effects)
			hash.Add(effect);

		return hash.ToHashCode();
	}
}
