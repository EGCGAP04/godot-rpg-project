using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Every item the game has, as plain values, in order. In the game it comes from an
/// <c>ItemCatalogue</c> resource; a test builds it directly.
/// </summary>
/// <remarks>
/// It is how the inventory knows which ids exist, as the roster is for the party. Ids are
/// unique across it: the inventory, a fight and a save all name an item by id. A
/// catalogue may be empty.
/// </remarks>
public sealed class ItemCatalogueValues
{
	private readonly Dictionary<string, ItemValues> _byId = new();

	public ItemCatalogueValues(IEnumerable<ItemValues> items)
	{
		ArgumentNullException.ThrowIfNull(items);
		var list = new List<ItemValues>();

		foreach (ItemValues item in items)
		{
			if (item is null)
				throw new ArgumentException("A catalogue cannot hold an empty entry.", nameof(items));

			if (!_byId.TryAdd(item.Id, item))
				throw new ArgumentException($"The catalogue holds the item '{item.Id}' twice.", nameof(items));

			list.Add(item);
		}

		Items = list.AsReadOnly();
	}

	/// <summary>Every item, in the order given.</summary>
	public IReadOnlyList<ItemValues> Items { get; }

	/// <summary>Whether the catalogue has an item with this id.</summary>
	public bool Contains(string id) => id is not null && _byId.ContainsKey(id);

	/// <summary>The item with this id.</summary>
	/// <exception cref="ArgumentException">The catalogue has no item with this id.</exception>
	public ItemValues Get(string id)
	{
		if (id is null || !_byId.TryGetValue(id, out ItemValues item))
			throw new ArgumentException($"There is no item called '{id}'. The catalogue has: {string.Join(", ", Items.Select(each => each.Id))}.", nameof(id));

		return item;
	}
}
