using System;
using System.Linq;
using Godot;

/// <summary>
/// What each world's inventory holds when a game starts, authored as one <c>.tres</c>
/// resource: one list of <see cref="ItemStack"/> per world. An item a list leaves out
/// starts at 0.
/// </summary>
/// <remarks>
/// The game never reads the stacks from here: <see cref="ToValues"/> builds the plain
/// <see cref="InventorySnapshot"/> the inventory starts from, and the inventory checks it
/// as it would any snapshot. The lists are empty by default, as in every resource.
/// </remarks>
[GlobalClass]
public partial class StartingInventory : Resource
{
	[Export]
	public Godot.Collections.Array<ItemStack> RealItems { get; set; } = new();

	[Export]
	public Godot.Collections.Array<ItemStack> FantasyItems { get; set; } = new();

	[Export]
	public Godot.Collections.Array<ItemStack> NightmareItems { get; set; } = new();

	/// <summary>The three worlds' lists as one snapshot. Throws when an entry, or an entry's item, is missing.</summary>
	public InventorySnapshot ToValues() =>
		new(new[]
		{
			World(global::World.Real, RealItems),
			World(global::World.Fantasy, FantasyItems),
			World(global::World.Nightmare, NightmareItems)
		});

	private static WorldInventory World(World world, Godot.Collections.Array<ItemStack> stacks)
	{
		if (stacks.Any(stack => stack == null || stack.Item == null))
			throw new ArgumentException($"The starting inventory has an empty entry, or one with no item, in the {world} world.");

		return new WorldInventory(world, stacks.Select(stack => new ItemCount(stack.Item.Id, stack.Count)).ToArray());
	}
}
