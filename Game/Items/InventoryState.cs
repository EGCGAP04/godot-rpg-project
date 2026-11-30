using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The inventories: how many of each item there are in each of the three worlds.
/// Deliberately a plain C# class with no Godot dependency, so its rules are unit-tested
/// without the engine; the <c>Inventory</c> autoload holds one and adds the signal.
/// </summary>
/// <remarks>
/// <para>
/// <b>Each world has an inventory of its own,</b> with the same rules in all three: what is
/// carried in one is not in the others. Every item of the catalogue has a count in every
/// world, from 0 to <see cref="MaximumCount"/>.
/// </para>
/// <para>
/// An item the catalogue does not have, or a world that does not exist, throws
/// <see cref="ArgumentException"/> everywhere. Adding stops at the most and says how many
/// went in; spending more than there are throws <see cref="InvalidOperationException"/>
/// and changes nothing. <see cref="ItemsChanged"/> is raised only on a real change.
/// </para>
/// <para>
/// <see cref="TakeSnapshot()"/> and <see cref="Restore"/> carry the counts by world, as a
/// save slot will in M9. A restore replaces only the worlds the snapshot carries, and in
/// those, an item it does not mention goes to 0. It is strict and atomic: a snapshot
/// holding anything this inventory could never hold is refused whole, and nothing changes.
/// The inventory a game starts with is such a snapshot, checked the same way.
/// </para>
/// </remarks>
public sealed class InventoryState
{
	/// <summary>The most of one item a world's inventory holds.</summary>
	public const int MaximumCount = 99;

	private readonly Dictionary<(World World, string Id), int> _counts = new();

	/// <param name="catalogue">Every item there is.</param>
	/// <param name="starting">What the inventories start with; a world or an item it leaves out starts at 0.</param>
	/// <exception cref="ArgumentException"><see cref="CheckSnapshot"/> refuses the starting inventory.</exception>
	public InventoryState(ItemCatalogueValues catalogue, InventorySnapshot starting)
	{
		Catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));

		foreach (World world in Enum.GetValues<World>())
		{
			foreach (ItemValues item in catalogue.Items)
				_counts[(world, item.Id)] = 0;
		}

		CheckSnapshot(starting);
		Apply(starting);
	}

	/// <summary>
	/// Raised with a world after its inventory changes. Only on a real change, and once
	/// everything the call changes has its value.
	/// </summary>
	public event Action<World> ItemsChanged;

	/// <summary>Every item there is.</summary>
	public ItemCatalogueValues Catalogue { get; }

	/// <summary>How many of this item there are in this world.</summary>
	/// <exception cref="ArgumentException">The world does not exist, or the catalogue has no such item.</exception>
	public int CountOf(World world, string id) => _counts[Key(world, id)];

	/// <summary>
	/// Puts <paramref name="count"/> of an item into a world's inventory, stopping at
	/// <see cref="MaximumCount"/>.
	/// </summary>
	/// <returns>How many went in: <paramref name="count"/>, or fewer when the most was reached.</returns>
	/// <exception cref="ArgumentException">The world does not exist, or the catalogue has no such item.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
	public int Add(World world, string id, int count)
	{
		(World, string) key = Key(world, id);

		if (count < 0)
			throw new ArgumentOutOfRangeException(nameof(count), count, "Adding takes a count of 0 or more; spending takes the rest.");

		int added = Math.Min(count, MaximumCount - _counts[key]);

		if (added == 0)
			return 0;

		_counts[key] += added;
		ItemsChanged?.Invoke(world);
		return added;
	}

	/// <summary>Takes <paramref name="count"/> of an item out of a world's inventory.</summary>
	/// <exception cref="ArgumentException">The world does not exist, or the catalogue has no such item.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
	/// <exception cref="InvalidOperationException">There are fewer than <paramref name="count"/>. Nothing changes then.</exception>
	public void Spend(World world, string id, int count)
	{
		(World, string) key = Key(world, id);

		if (count < 0)
			throw new ArgumentOutOfRangeException(nameof(count), count, "Spending takes a count of 0 or more; adding takes the rest.");

		if (count > _counts[key])
			throw new InvalidOperationException($"There are {_counts[key]} of '{id}' in the {world} world, so {count} cannot be spent.");

		if (count == 0)
			return;

		_counts[key] -= count;
		ItemsChanged?.Invoke(world);
	}

	/// <summary>All three worlds, each with every item of the catalogue in its order, those with none included.</summary>
	public InventorySnapshot TakeSnapshot() => new(Enum.GetValues<World>().Select(TakeWorld).ToArray());

	/// <summary>One world only, with every item of the catalogue in its order, those with none included.</summary>
	/// <exception cref="ArgumentException">The world does not exist.</exception>
	public InventorySnapshot TakeSnapshot(World world)
	{
		CheckWorld(world, nameof(world));
		return new InventorySnapshot(new[] { TakeWorld(world) });
	}

	/// <summary>
	/// Throws unless <see cref="Restore"/> would accept this snapshot, and changes nothing
	/// either way. It is public for whoever restores several snapshots as one step, and has
	/// to know that all of them are good before applying the first.
	/// </summary>
	/// <exception cref="ArgumentException">
	/// The snapshot holds something this inventory could never hold: a world that does not
	/// exist or comes twice, an item the catalogue does not have or that comes twice in a
	/// world, or a count outside 0 to <see cref="MaximumCount"/>.
	/// </exception>
	public void CheckSnapshot(InventorySnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (snapshot.Worlds is null)
			throw new ArgumentException("The snapshot has no list of worlds.", nameof(snapshot));

		var worlds = new HashSet<World>();

		foreach (WorldInventory world in snapshot.Worlds)
		{
			if (world is null)
				throw new ArgumentException("The snapshot holds an empty entry among its worlds.", nameof(snapshot));

			if (!Enum.IsDefined(world.World))
				throw new ArgumentException($"The snapshot holds the world {world.World}, which does not exist.", nameof(snapshot));

			if (!worlds.Add(world.World))
				throw new ArgumentException($"The snapshot holds the {world.World} world twice.", nameof(snapshot));

			if (world.Items is null)
				throw new ArgumentException($"The snapshot holds the {world.World} world with no list of items.", nameof(snapshot));

			var items = new HashSet<string>();

			foreach (ItemCount item in world.Items)
			{
				if (item is null)
					throw new ArgumentException($"The snapshot holds an empty entry among the items of the {world.World} world.", nameof(snapshot));

				if (!Catalogue.Contains(item.Id))
					throw new ArgumentException($"The snapshot holds '{item.Id}' in the {world.World} world, and the catalogue has no such item.", nameof(snapshot));

				if (!items.Add(item.Id))
					throw new ArgumentException($"The snapshot holds '{item.Id}' twice in the {world.World} world.", nameof(snapshot));

				if (item.Count < 0 || item.Count > MaximumCount)
					throw new ArgumentException($"The snapshot holds {item.Count} of '{item.Id}' in the {world.World} world; a count goes from 0 to {MaximumCount}.", nameof(snapshot));
			}
		}
	}

	/// <summary>
	/// Replaces the inventories of the worlds <paramref name="snapshot"/> carries with what it
	/// holds, an item it does not mention going to 0. The other worlds stay as they are. The
	/// event is raised once for each world that changed, in the worlds' order, once
	/// everything has its value.
	/// </summary>
	/// <exception cref="ArgumentException"><see cref="CheckSnapshot"/> refuses the snapshot. Nothing changes then.</exception>
	public void Restore(InventorySnapshot snapshot)
	{
		CheckSnapshot(snapshot);

		foreach (World world in Apply(snapshot))
			ItemsChanged?.Invoke(world);
	}

	/// <summary>Writes a checked snapshot's counts and answers the worlds that changed, in the worlds' order.</summary>
	private List<World> Apply(InventorySnapshot snapshot)
	{
		var changed = new List<World>();

		foreach (World world in Enum.GetValues<World>())
		{
			WorldInventory saved = snapshot.Worlds.FirstOrDefault(entry => entry.World == world);

			if (saved is null)
				continue;

			Dictionary<string, int> counts = saved.Items.ToDictionary(item => item.Id, item => item.Count);
			bool changes = false;

			foreach (ItemValues item in Catalogue.Items)
			{
				int next = counts.GetValueOrDefault(item.Id);

				if (_counts[(world, item.Id)] == next)
					continue;

				_counts[(world, item.Id)] = next;
				changes = true;
			}

			if (changes)
				changed.Add(world);
		}

		return changed;
	}

	private WorldInventory TakeWorld(World world) =>
		new(world, Catalogue.Items.Select(item => new ItemCount(item.Id, _counts[(world, item.Id)])).ToArray());

	private (World, string) Key(World world, string id)
	{
		CheckWorld(world, nameof(world));
		return (world, Catalogue.Get(id).Id);
	}

	private static void CheckWorld(World world, string parameter)
	{
		if (!Enum.IsDefined(world))
			throw new ArgumentException($"There is no world {world}.", parameter);
	}
}
