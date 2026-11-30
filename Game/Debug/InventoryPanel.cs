using System;
using System.Collections.Generic;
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
/// The rows are built once, and a change only rewrites the counts and which buttons are
/// disabled, so the focus stays on the button pressed. Rebuilt on every change, the panel
/// freed that button, and the first press with the keyboard or a gamepad lost the focus
/// (found in review).
/// </para>
/// <para>
/// It listens to <c>ItemsChanged</c>, so a fight's spending and a snapshot's restore show
/// too. It can add an item that heals to the Real world's inventory, which no starting
/// inventory does; a fight there leaves such an item out (<see cref="CombatLineup"/>).
/// </para>
/// <para>
/// While a fight is in progress every button is disabled (#107): the fight holds its own
/// copy of the items and writes back what it spent when it ends. The world can still be
/// chosen, so every inventory can be looked at.
/// </para>
/// </remarks>
public partial class InventoryPanel : VBoxContainer
{
	private InventoryState _inventory;
	private OptionButton _world;
	private readonly List<(string Id, Label Count, Button Less, Button More)> _rows = new();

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

		var items = new GridContainer { Columns = 4 };
		items.AddThemeConstantOverride("h_separation", 16);
		AddChild(items);
		BuildRows(items);

		_inventory.ItemsChanged += OnItemsChanged;
		DebugTools.Instance.FightChanged += Refresh;
		Refresh();
	}

	public override void _ExitTree()
	{
		_inventory.ItemsChanged -= OnItemsChanged;
		DebugTools.Instance.FightChanged -= Refresh;
	}

	private void OnItemsChanged(World world)
	{
		if (world == World)
			Refresh();
	}

	/// <summary>A row for every item of the catalogue: its id, its count and its two buttons, which act on the world chosen when pressed.</summary>
	private void BuildRows(GridContainer items)
	{
		foreach (ItemValues item in _inventory.Catalogue.Items)
		{
			string id = item.Id;
			var count = new Label { CustomMinimumSize = new Vector2(32, 0) };
			var less = new Button { Text = "-1" };
			var more = new Button { Text = "+1" };

			less.Pressed += () => _inventory.Spend(World, id, 1);
			more.Pressed += () => _inventory.Add(World, id, 1);

			items.AddChild(new Label { Text = id, CustomMinimumSize = new Vector2(160, 0) });
			items.AddChild(count);
			items.AddChild(less);
			items.AddChild(more);
			_rows.Add((id, count, less, more));
		}
	}

	/// <summary>
	/// Shows how many of each item the chosen world holds, and disables a button that would go
	/// past 0 or the most, and every button while a fight is in progress.
	/// </summary>
	private void Refresh()
	{
		World world = World;
		bool locked = DebugTools.Instance.FightInProgress;

		foreach ((string id, Label count, Button less, Button more) in _rows)
		{
			int held = _inventory.CountOf(world, id);
			count.Text = held.ToString(System.Globalization.CultureInfo.InvariantCulture);
			less.Disabled = locked || held == 0;
			more.Disabled = locked || held == InventoryState.MaximumCount;
		}
	}
}
