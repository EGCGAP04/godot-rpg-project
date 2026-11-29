using System;
using Godot;

/// <summary>
/// The items' section of the debug overlay (#106): for a world chosen here, how many of
/// each item of the catalogue its inventory holds, with a button to add one and one to take
/// one away.
/// </summary>
/// <remarks>
/// <para>
/// Built in code from the catalogue, so a new item shows without touching it. Every change
/// goes through the inventory's own rules, <c>Add</c> and <c>Spend</c>: a button that would
/// go past 0 or <see cref="InventoryState.MaximumCount"/> is disabled.
/// </para>
/// <para>
/// It listens to <c>ItemsChanged</c>, so a fight's spending and a snapshot's restore show
/// too. It can add an item that heals to the Real world's inventory, which no starting
/// inventory does; a fight there leaves such an item out (<see cref="CombatLineup"/>).
/// </para>
/// </remarks>
public partial class InventoryPanel : VBoxContainer
{
	private InventoryState _inventory;
	private OptionButton _world;
	private GridContainer _items;

	private World World => (World)_world.GetSelectedId();

	public override void _Ready()
	{
		_inventory = Inventory.Instance.State;

		var row = new HBoxContainer();
		row.AddChild(new Label { Text = "World" });
		_world = new OptionButton();
		foreach (World world in Enum.GetValues<World>())
			_world.AddItem(world.ToString(), (int)world);
		_world.Selected = (int)GameState.Instance.CurrentWorld;
		_world.ItemSelected += _ => Refresh();
		row.AddChild(_world);
		AddChild(row);

		_items = new GridContainer { Columns = 4 };
		_items.AddThemeConstantOverride("h_separation", 16);
		AddChild(_items);

		_inventory.ItemsChanged += OnItemsChanged;
		Refresh();
	}

	public override void _ExitTree() => _inventory.ItemsChanged -= OnItemsChanged;

	private void OnItemsChanged(World world)
	{
		if (world == World)
			Refresh();
	}

	/// <summary>Shows every item of the catalogue in the chosen world, with its count and its two buttons.</summary>
	private void Refresh()
	{
		foreach (Node cell in _items.GetChildren())
		{
			_items.RemoveChild(cell);
			cell.QueueFree();
		}

		World world = World;

		foreach (ItemValues item in _inventory.Catalogue.Items)
		{
			string id = item.Id;
			int count = _inventory.CountOf(world, id);

			_items.AddChild(new Label { Text = id, CustomMinimumSize = new Vector2(160, 0) });
			_items.AddChild(new Label { Text = count.ToString(System.Globalization.CultureInfo.InvariantCulture), CustomMinimumSize = new Vector2(32, 0) });

			var less = new Button { Text = "-1", Disabled = count == 0 };
			less.Pressed += () => _inventory.Spend(world, id, 1);
			_items.AddChild(less);

			var more = new Button { Text = "+1", Disabled = count == InventoryState.MaximumCount };
			more.Pressed += () => _inventory.Add(world, id, 1);
			_items.AddChild(more);
		}
	}
}
