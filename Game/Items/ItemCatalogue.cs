using System;
using System.Linq;
using Godot;

/// <summary>
/// Every item the game has, authored as one <c>.tres</c> resource. It is how the inventory
/// finds the items.
/// </summary>
/// <remarks>
/// A list in a file, and not a search of the folder, as the roster is for the characters:
/// the game says which items exist and in which order. The cost is a second place to touch
/// when an item is added, and a test requires every item's file to be listed here once.
/// The game never reads the items from here: <see cref="ToValues"/> builds the plain
/// <see cref="ItemCatalogueValues"/>, which is where the catalogue is checked.
/// </remarks>
[GlobalClass]
public partial class ItemCatalogue : Resource
{
	/// <summary>Every item, in the order the debug tooling and the snapshots list them.</summary>
	[Export]
	public Godot.Collections.Array<ItemData> Items { get; set; } = new();

	/// <summary>The plain values the inventory reads. Throws when an entry is missing, when an item is wrong, or when two share an id.</summary>
	public ItemCatalogueValues ToValues()
	{
		if (Items.Any(item => item == null))
			throw new ArgumentException("The catalogue has an empty entry among its items.");

		return new ItemCatalogueValues(Items.Select(item => item.ToValues()));
	}
}
