using Godot;

/// <summary>
/// The inventories: how many of each item there are in each world. The logic lives in
/// <see cref="InventoryState"/>, which has no Godot dependency and is covered by unit
/// tests; this node loads the catalogue and the starting inventory, and turns the state's
/// event into a Godot signal.
/// </summary>
/// <remarks>
/// <para>
/// Use <see cref="State"/> from outside, rather than methods repeated here, as with
/// <c>Party</c>. It is in memory only; saving it is M9's job.
/// </para>
/// <para>
/// Registered after <c>Party</c> and before <c>DebugTools</c> under <c>[autoload]</c>,
/// which will reach the inventory for its snapshots.
/// </para>
/// </remarks>
public partial class Inventory : Node
{
	public const string CataloguePath = "res://Items/items.tres";
	public const string StartingInventoryPath = "res://Items/starting_inventory.tres";

	public static Inventory Instance { get; private set; }

	/// <summary>Emitted with a world each time its inventory actually changes.</summary>
	[Signal]
	public delegate void ItemsChangedEventHandler(World world);

	/// <summary>How many of each item there are in each world.</summary>
	public InventoryState State { get; private set; }

	// In _EnterTree, not _Ready, for the reason GameState gives: Main reads the autoloads
	// from its own _EnterTree. The tests guarantee the catalogue and the starting inventory
	// make an inventory, so a failure here means one was broken without running them; it is
	// logged, and the inventory is left without state.
	public override void _EnterTree()
	{
		Instance = this;

		ItemCatalogueValues catalogue = GD.Load<ItemCatalogue>(CataloguePath).ToValues();
		InventorySnapshot starting = GD.Load<StartingInventory>(StartingInventoryPath).ToValues();

		State = new InventoryState(catalogue, starting);
		State.ItemsChanged += world => EmitSignal(SignalName.ItemsChanged, Variant.From(world));
	}
}
