using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// One item, authored as a <c>.tres</c> resource: its id, the key of its name, whom it is
/// used on and its effects. A new item is a new file, not new code, named after the id, and
/// listed in the catalogue, <c>Items/items.tres</c>.
/// </summary>
/// <remarks>
/// <para>
/// The effects are the skills' own sub-resource, <see cref="EffectData"/>, inside the item's
/// file, in the order they apply.
/// </para>
/// <para>
/// Every default is empty or zero, never a real item's value, as in every resource. The
/// rules never read this resource: <see cref="ToValues"/> hands them an
/// <see cref="ItemValues"/>, which is where an item is checked.
/// </para>
/// </remarks>
[GlobalClass]
public partial class ItemData : Resource
{
	/// <summary>A lowercase word such as <c>demo_potion</c>, unique among the items. Empty by default, so an item missing one fails a test.</summary>
	[Export]
	public string Id { get; set; } = "";

	/// <summary>The key of the item's name in <c>Localization/item.*.po</c>: always <c>item.&lt;Id&gt;</c>.</summary>
	[Export]
	public string NameKey { get; set; } = "";

	[Export]
	public SkillTarget Target { get; set; }

	/// <summary>One at least, applied to every target in this order.</summary>
	[Export]
	public Godot.Collections.Array<EffectData> Effects { get; set; } = new();

	/// <summary>
	/// This item as the plain values the rules read. Throws when something is missing or
	/// wrong, naming the item, so a broken file stops whoever asks for it.
	/// </summary>
	public ItemValues ToValues()
	{
		var effects = new List<EffectValues>();

		for (int i = 0; i < Effects.Count; i++)
		{
			if (Effects[i] == null)
				throw new ArgumentException($"The item '{Id}' has an empty entry among its effects.");

			try
			{
				effects.Add(Effects[i].ToValues());
			}
			catch (ArgumentException exception)
			{
				throw new ArgumentException($"The item '{Id}', effect {i + 1}: {exception.Message}", exception);
			}
		}

		return new ItemValues(Id, NameKey, Target, effects);
	}
}
