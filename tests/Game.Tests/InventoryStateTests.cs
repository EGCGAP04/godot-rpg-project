using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="ItemCatalogueValues"/>, <see cref="InventorySnapshot"/> and
/// <see cref="InventoryState"/>: the counts of each world, their edges, and a snapshot
/// that replaces only the worlds it carries.
/// </summary>
public class InventoryStateTests
{
	private static readonly ItemValues Potion = new("potion", "item.potion", SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.FixedHealth, 15, 0, 0) });

	private static readonly ItemValues Bomb = new("bomb", "item.bomb", SkillTarget.AllFoes, new[] { new EffectValues(EffectKind.FixedDamage, 10, 0, 0) });

	private static readonly ItemCatalogueValues Catalogue = new(new[] { Potion, Bomb });

	private static WorldInventory In(World world, params (string Id, int Count)[] items) =>
		new(world, items.Select(item => new ItemCount(item.Id, item.Count)).ToArray());

	private static InventorySnapshot Snapshot(params WorldInventory[] worlds) => new(worlds);

	private static readonly InventorySnapshot Nothing = Snapshot();

	/// <summary>2 potions in the Fantasy world, 1 bomb in the Nightmare.</summary>
	private static InventoryState Inventory() =>
		new(Catalogue, Snapshot(In(World.Fantasy, ("potion", 2)), In(World.Nightmare, ("bomb", 1))));

	private static List<World> Watch(InventoryState inventory)
	{
		var changed = new List<World>();
		inventory.ItemsChanged += changed.Add;
		return changed;
	}

	private static Dictionary<(World, string), int> Counts(InventoryState inventory) =>
		Enum.GetValues<World>().SelectMany(world => Catalogue.Items.Select(item => (world, item.Id))).ToDictionary(key => key, key => inventory.CountOf(key.world, key.Id));

	// --- The catalogue ---

	[Fact]
	public void ACatalogue_KeepsItsItemsInOrder_AndFindsThemById()
	{
		Assert.Equal(new[] { Potion, Bomb }, Catalogue.Items);
		Assert.True(Catalogue.Contains("bomb"));
		Assert.False(Catalogue.Contains("ether"));
		Assert.False(Catalogue.Contains(null));
		Assert.Same(Bomb, Catalogue.Get("bomb"));
		Assert.Contains("potion, bomb", Assert.Throws<ArgumentException>(() => Catalogue.Get("ether")).Message);
		Assert.Empty(new ItemCatalogueValues(Array.Empty<ItemValues>()).Items);
	}

	[Fact]
	public void ACatalogue_HoldsNoEmptyEntry_AndNoItemTwice()
	{
		Assert.Throws<ArgumentNullException>(() => new ItemCatalogueValues(null));
		Assert.Throws<ArgumentException>(() => new ItemCatalogueValues(new[] { Potion, null }));
		Assert.Contains("'potion' twice", Assert.Throws<ArgumentException>(() => new ItemCatalogueValues(new[] { Potion, Bomb, Potion })).Message);
	}

	// --- Counts ---

	[Fact]
	public void AnInventory_StartsWithWhatItIsGiven_AndNothingElse_InEachWorld()
	{
		InventoryState inventory = Inventory();

		Assert.Equal(2, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Equal(0, inventory.CountOf(World.Fantasy, "bomb"));
		Assert.Equal(1, inventory.CountOf(World.Nightmare, "bomb"));
		Assert.Equal(0, inventory.CountOf(World.Nightmare, "potion"));
		Assert.Equal(0, inventory.CountOf(World.Real, "potion"));
		Assert.Same(Catalogue, inventory.Catalogue);
	}

	[Fact]
	public void AnUnknownItem_OrAWorldThatDoesNotExist_Throws()
	{
		InventoryState inventory = Inventory();

		Assert.Throws<ArgumentException>(() => inventory.CountOf(World.Fantasy, "ether"));
		Assert.Throws<ArgumentException>(() => inventory.CountOf(World.Fantasy, null));
		Assert.Throws<ArgumentException>(() => inventory.CountOf((World)9, "potion"));
		Assert.Throws<ArgumentException>(() => inventory.Add(World.Fantasy, "ether", 1));
		Assert.Throws<ArgumentException>(() => inventory.Add((World)9, "potion", 1));
		Assert.Throws<ArgumentException>(() => inventory.Spend(World.Fantasy, "ether", 0));
		Assert.Throws<ArgumentException>(() => inventory.Spend((World)9, "potion", 0));
		Assert.Throws<ArgumentException>(() => inventory.TakeSnapshot((World)9));
	}

	[Fact]
	public void Add_PutsItemsIntoOneWorld_AndSaysHowMany()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		Assert.Equal(5, inventory.Add(World.Real, "bomb", 5));

		Assert.Equal(5, inventory.CountOf(World.Real, "bomb"));
		Assert.Equal(0, inventory.CountOf(World.Fantasy, "bomb"));
		Assert.Equal(new[] { World.Real }, changed);
	}

	[Fact]
	public void Add_StopsAtTheMost_AndSaysHowManyWentIn()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		Assert.Equal(InventoryState.MaximumCount - 2, inventory.Add(World.Fantasy, "potion", int.MaxValue));
		Assert.Equal(InventoryState.MaximumCount, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Equal(0, inventory.Add(World.Fantasy, "potion", 1));
		Assert.Equal(99, InventoryState.MaximumCount);
		Assert.Equal(new[] { World.Fantasy }, changed);
	}

	[Fact]
	public void Add_TakesNothingBelowZero_AndNothingChangesOnNothingAdded()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		Assert.Throws<ArgumentOutOfRangeException>(() => inventory.Add(World.Fantasy, "potion", -1));
		Assert.Equal(0, inventory.Add(World.Fantasy, "potion", 0));

		Assert.Equal(2, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Empty(changed);
	}

	[Fact]
	public void Spend_TakesItemsOutOfOneWorld()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		inventory.Spend(World.Fantasy, "potion", 2);

		Assert.Equal(0, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Equal(new[] { World.Fantasy }, changed);
	}

	[Fact]
	public void Spend_RefusesMoreThanThereAre_AndChangesNothing()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		Assert.Throws<InvalidOperationException>(() => inventory.Spend(World.Fantasy, "potion", 3));
		Assert.Throws<InvalidOperationException>(() => inventory.Spend(World.Real, "potion", 1));
		Assert.Throws<ArgumentOutOfRangeException>(() => inventory.Spend(World.Fantasy, "potion", -1));
		inventory.Spend(World.Real, "potion", 0);

		Assert.Equal(2, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Empty(changed);
	}

	// --- Snapshots ---

	[Fact]
	public void TakeSnapshot_HasEveryWorld_WithEveryItemOfTheCatalogue_InItsOrder()
	{
		Assert.Equal(
			Snapshot(
				In(World.Real, ("potion", 0), ("bomb", 0)),
				In(World.Fantasy, ("potion", 2), ("bomb", 0)),
				In(World.Nightmare, ("potion", 0), ("bomb", 1))),
			Inventory().TakeSnapshot());
	}

	[Fact]
	public void TakeSnapshot_OfOneWorld_HasThatWorldAlone()
	{
		Assert.Equal(Snapshot(In(World.Nightmare, ("potion", 0), ("bomb", 1))), Inventory().TakeSnapshot(World.Nightmare));
	}

	[Fact]
	public void ASnapshot_IsItsOwnCopy()
	{
		InventoryState inventory = Inventory();
		InventorySnapshot before = inventory.TakeSnapshot();

		inventory.Add(World.Fantasy, "potion", 1);

		Assert.Equal(2, before.Worlds[1].Items[0].Count);
	}

	[Fact]
	public void Restore_GivesBackWhatASnapshotTook()
	{
		InventoryState inventory = Inventory();
		InventorySnapshot saved = inventory.TakeSnapshot();
		inventory.Add(World.Real, "bomb", 4);
		inventory.Spend(World.Fantasy, "potion", 1);
		List<World> changed = Watch(inventory);

		inventory.Restore(saved);

		Assert.Equal(saved, inventory.TakeSnapshot());
		Assert.Equal(new[] { World.Real, World.Fantasy }, changed);
	}

	[Fact]
	public void Restore_ReplacesOnlyTheWorldsItCarries_AndInThoseAnItemLeftOutGoesToZero()
	{
		InventoryState inventory = Inventory();
		inventory.Add(World.Fantasy, "bomb", 3);
		inventory.Add(World.Real, "potion", 1);
		List<World> changed = Watch(inventory);

		inventory.Restore(Snapshot(In(World.Fantasy, ("bomb", 7))));

		Assert.Equal(0, inventory.CountOf(World.Fantasy, "potion"));
		Assert.Equal(7, inventory.CountOf(World.Fantasy, "bomb"));
		Assert.Equal(1, inventory.CountOf(World.Real, "potion"));
		Assert.Equal(1, inventory.CountOf(World.Nightmare, "bomb"));
		Assert.Equal(new[] { World.Fantasy }, changed);
	}

	[Fact]
	public void Restore_RaisesNothing_WhenNothingChanges_AndOncePerWorldInTheWorldsOrder()
	{
		InventoryState inventory = Inventory();
		List<World> changed = Watch(inventory);

		inventory.Restore(inventory.TakeSnapshot());
		Assert.Empty(changed);

		inventory.Restore(Snapshot(In(World.Nightmare, ("potion", 1), ("bomb", 2)), In(World.Real, ("bomb", 1))));
		Assert.Equal(new[] { World.Real, World.Nightmare }, changed);
	}

	[Fact]
	public void Restore_RaisesItsEvents_OnceEveryWorldHasItsCounts()
	{
		InventoryState inventory = Inventory();
		var seen = new List<int>();
		inventory.ItemsChanged += _ => seen.Add(inventory.CountOf(World.Nightmare, "potion"));

		inventory.Restore(Snapshot(In(World.Real, ("bomb", 1)), In(World.Nightmare, ("potion", 5))));

		Assert.Equal(new[] { 5, 5 }, seen);
	}

	public static TheoryData<string, InventorySnapshot> SnapshotsThisInventoryCouldNeverHold() => new()
	{
		{ "no list of worlds", new InventorySnapshot(null) },
		{ "an empty entry among the worlds", Snapshot(In(World.Real), null) },
		{ "a world that does not exist", Snapshot(In((World)9, ("potion", 1))) },
		{ "a world twice", Snapshot(In(World.Fantasy, ("potion", 1)), In(World.Fantasy)) },
		{ "a world with no list of items", Snapshot(new WorldInventory(World.Fantasy, null)) },
		{ "an empty entry among the items", Snapshot(new WorldInventory(World.Fantasy, new ItemCount[] { null })) },
		{ "an item the catalogue does not have", Snapshot(In(World.Fantasy, ("ether", 1))) },
		{ "an item twice in a world", Snapshot(In(World.Fantasy, ("potion", 1), ("potion", 2))) },
		{ "a count below zero", Snapshot(In(World.Fantasy, ("potion", -1))) },
		{ "a count above the most", Snapshot(In(World.Fantasy, ("potion", InventoryState.MaximumCount + 1))) }
	};

	[Theory]
	[MemberData(nameof(SnapshotsThisInventoryCouldNeverHold))]
	public void Restore_RefusesASnapshotThisInventoryCouldNeverHold_AndChangesNothing(string what, InventorySnapshot snapshot)
	{
		InventoryState inventory = Inventory();
		Dictionary<(World, string), int> before = Counts(inventory);
		List<World> changed = Watch(inventory);

		// The world before the bad entry would have changed, if a restore were not atomic.
		var mixed = new InventorySnapshot(snapshot.Worlds is null ? null : new[] { In(World.Real, ("bomb", 9)) }.Concat(snapshot.Worlds).ToArray());

		Assert.NotNull(what);
		Assert.Throws<ArgumentException>(() => inventory.CheckSnapshot(snapshot));
		Assert.Throws<ArgumentException>(() => inventory.Restore(snapshot));
		Assert.Throws<ArgumentException>(() => inventory.Restore(mixed));
		Assert.Equal(before, Counts(inventory));
		Assert.Empty(changed);
	}

	[Fact]
	public void Restore_RefusesNoSnapshot()
	{
		Assert.Throws<ArgumentNullException>(() => Inventory().Restore(null));
	}

	[Theory]
	[MemberData(nameof(SnapshotsThisInventoryCouldNeverHold))]
	public void AnInventory_RefusesToStartFromWhatASnapshotCouldNotHold(string what, InventorySnapshot starting)
	{
		Assert.NotNull(what);
		Assert.Throws<ArgumentException>(() => new InventoryState(Catalogue, starting));
	}

	[Fact]
	public void AnInventory_NeedsACatalogueAndAStart_ThatMayBeEmpty()
	{
		Assert.Throws<ArgumentNullException>(() => new InventoryState(null, Nothing));
		Assert.Throws<ArgumentNullException>(() => new InventoryState(Catalogue, null));
		Assert.All(new InventoryState(Catalogue, Nothing).TakeSnapshot().Worlds.SelectMany(world => world.Items), item => Assert.Equal(0, item.Count));
		Assert.All(new InventoryState(new ItemCatalogueValues(Array.Empty<ItemValues>()), Nothing).TakeSnapshot().Worlds, world => Assert.Empty(world.Items));
	}

	[Fact]
	public void TwoSnapshots_WithTheSameCounts_AreEqual()
	{
		Assert.Equal(Snapshot(In(World.Real, ("potion", 1))), Snapshot(In(World.Real, ("potion", 1))));
		Assert.Equal(Snapshot(In(World.Real, ("potion", 1))).GetHashCode(), Snapshot(In(World.Real, ("potion", 1))).GetHashCode());
		Assert.NotEqual(Snapshot(In(World.Real, ("potion", 1))), Snapshot(In(World.Real, ("potion", 2))));
		Assert.NotEqual(Snapshot(In(World.Real, ("potion", 1))), Snapshot(In(World.Fantasy, ("potion", 1))));
		Assert.NotEqual(Snapshot(In(World.Real)), new InventorySnapshot(null));
	}
}
