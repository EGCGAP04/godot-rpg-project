using Godot;

/// <summary>
/// An item and how many of it, inside a <see cref="StartingInventory"/>'s file. The count is
/// checked by the inventory it starts, from 0 to <see cref="InventoryState.MaximumCount"/>.
/// </summary>
[GlobalClass]
public partial class ItemStack : Resource
{
	[Export]
	public ItemData Item { get; set; }

	[Export]
	public int Count { get; set; }
}
