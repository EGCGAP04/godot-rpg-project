using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How many there are of one item, as an <see cref="InventorySnapshot"/> holds it.</summary>
/// <param name="Id">The item's id.</param>
/// <param name="Count">How many, from 0 to <see cref="InventoryState.MaximumCount"/>.</param>
public sealed record ItemCount(string Id, int Count);

/// <summary>What one world's inventory holds, as an <see cref="InventorySnapshot"/> carries it.</summary>
/// <param name="World">The world.</param>
/// <param name="Items">How many of each item, each once. An item it leaves out has none.</param>
public sealed record WorldInventory(World World, IReadOnlyList<ItemCount> Items)
{
	public bool Equals(WorldInventory other) =>
		other is not null
		&& World == other.World
		&& (Items is null ? other.Items is null : other.Items is not null && Items.SequenceEqual(other.Items));

	public override int GetHashCode()
	{
		var hash = new HashCode();
		hash.Add(World);

		foreach (ItemCount item in Items ?? Array.Empty<ItemCount>())
			hash.Add(item);

		return hash.ToHashCode();
	}
}

/// <summary>
/// What a save slot keeps of the inventories: a list of worlds, each with how many of each
/// item it holds. It holds ids and numbers only.
/// </summary>
/// <remarks>
/// By world, because a defeat gives back one: <c>Main</c> keeps a world's inventory as it was
/// on entering it, and M9 will save the Nightmare's apart from the others. So a snapshot may
/// carry one world, two or all three, and restoring it replaces only those.
/// </remarks>
/// <param name="Worlds">Each world once, in any order.</param>
public sealed record InventorySnapshot(IReadOnlyList<WorldInventory> Worlds)
{
	public bool Equals(InventorySnapshot other) =>
		other is not null
		&& (Worlds is null ? other.Worlds is null : other.Worlds is not null && Worlds.SequenceEqual(other.Worlds));

	public override int GetHashCode()
	{
		var hash = new HashCode();

		foreach (WorldInventory world in Worlds ?? Array.Empty<WorldInventory>())
			hash.Add(world);

		return hash.ToHashCode();
	}
}
