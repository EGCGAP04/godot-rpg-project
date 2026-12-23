using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>
/// Reads the items' files as the plain values they stand for: an item's <c>.tres</c>, the
/// catalogue that lists them, and the inventory a game starts with.
/// </summary>
/// <remarks>
/// An item's effects are the skills' sub-resource, read by <see cref="SkillReader"/>, and a
/// reference to an item's file is checked as a reference to a skill's is, uid included.
/// </remarks>
public static class ItemReader
{
	/// <summary>What <c>ItemData</c> exports.</summary>
	public static IReadOnlyList<string> Properties { get; } = new[] { "Id", "NameKey", "Target", "Effects" };

	/// <summary>What <c>ItemCatalogue</c> exports.</summary>
	public static IReadOnlyList<string> CatalogueProperties { get; } = new[] { "Items" };

	/// <summary>What <c>ItemStack</c> exports.</summary>
	public static IReadOnlyList<string> StackProperties { get; } = new[] { "Item", "Count" };

	/// <summary>What <c>StartingInventory</c> exports.</summary>
	public static IReadOnlyList<string> StartingProperties { get; } = new[] { "RealItems", "FantasyItems", "NightmareItems" };

	/// <summary>Every item file of the game, by its path inside <c>Game/</c>.</summary>
	public static Dictionary<string, string> Files() => GameFiles.Resources("ItemData");

	/// <summary>The item a file stands for, or the reasons it is not one.</summary>
	public static (ItemValues Item, List<string> Problems) Read(string text)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		int target = 0;

		foreach ((string name, string written) in resource.Properties)
		{
			if (!Properties.Contains(name))
				problems.Add($"it writes '{name}', which ItemData does not have.");
			else if (name == "Target" && !int.TryParse(written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out target))
				problems.Add($"Target is '{written}', not a whole number.");
		}

		List<EffectValues> effects = SkillReader.ReadEffects(sections, resource.Values.GetValueOrDefault("Effects"), problems);

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new ItemValues(resource.Text("Id"), resource.Text("NameKey"), (SkillTarget)target, effects), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>The catalogue a file stands for, or the reasons it is not one.</summary>
	/// <param name="itemFiles">The item files it may name, by their path inside <c>Game/</c>.</param>
	public static (ItemCatalogueValues Catalogue, List<string> Problems) ReadCatalogue(string text, IReadOnlyDictionary<string, string> itemFiles)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !CatalogueProperties.Contains(name)))
			problems.Add($"it writes '{name}', which ItemCatalogue does not have.");

		var items = new List<ItemValues>();
		string[] entries = ResourceText.ListEntries(sections, resource.Values.GetValueOrDefault("Items"), "res://Items/ItemData.cs", "Items is", problems);

		for (int i = 0; i < entries.Length; i++)
		{
			ItemValues item = ReadReference(sections, entries[i], itemFiles, $"Items' entry {i + 1}", problems);

			if (item != null)
				items.Add(item);
		}

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new ItemCatalogueValues(items), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>The starting inventory a file stands for, as a snapshot, or the reasons it is not one.</summary>
	/// <param name="itemFiles">The item files it may name, by their path inside <c>Game/</c>.</param>
	public static (InventorySnapshot Starting, List<string> Problems) ReadStarting(string text, IReadOnlyDictionary<string, string> itemFiles)
	{
		const string StackScript = "res://Items/ItemStack.cs";

		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return (null, new List<string> { missing });

		foreach (string name in resource.Properties.Select(pair => pair.Key).Where(name => !StartingProperties.Contains(name)))
			problems.Add($"it writes '{name}', which StartingInventory does not have.");

		var worlds = new List<WorldInventory>();

		foreach (World world in Enum.GetValues<World>())
		{
			string property = $"{world}Items";
			string[] entries = ResourceText.ListEntries(sections, resource.Values.GetValueOrDefault(property), StackScript, $"{property} is", problems);
			var counts = new List<ItemCount>();

			for (int i = 0; i < entries.Length; i++)
			{
				string what = $"{property}' entry {i + 1}";
				ResourceSection stack = ResourceText.SubResource(sections, entries[i]);

				if (stack == null || stack.Values.GetValueOrDefault("script") != $"ExtResource(\"{ResourceText.ScriptId(sections, StackScript)}\")")
				{
					problems.Add($"{what}, '{entries[i]}', is not an ItemStack of the file.");
					continue;
				}

				int before = problems.Count;
				int count = 0;

				foreach ((string name, string value) in stack.Properties)
				{
					if (!StackProperties.Contains(name))
						problems.Add($"{what} writes '{name}', which ItemStack does not have.");
					else if (name == "Count" && !int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out count))
						problems.Add($"{what}'s Count is '{value}', not a whole number.");
				}

				ItemValues item = ReadReference(sections, stack.Values.GetValueOrDefault("Item"), itemFiles, $"{what}'s item", problems);

				if (problems.Count == before)
					counts.Add(new ItemCount(item.Id, count));
			}

			worlds.Add(new WorldInventory(world, counts));
		}

		return problems.Count > 0 ? (null, problems) : (new InventorySnapshot(worlds), problems);
	}

	/// <summary>
	/// The item a reference such as <c>ExtResource("3_potion")</c> names, read from its file
	/// among <paramref name="itemFiles"/>. Each reason it is not one goes into
	/// <paramref name="problems"/>, starting with <paramref name="what"/>.
	/// </summary>
	private static ItemValues ReadReference(List<ResourceSection> sections, string reference, IReadOnlyDictionary<string, string> itemFiles, string what, List<string> problems)
	{
		if (ResourceText.ReferencedFile(sections, reference, itemFiles, what, "an item file", problems) is not (string file, string text))
			return null;

		(ItemValues item, List<string> found) = Read(text);

		if (item == null)
			problems.Add($"{what}, {file}, is not an item: {string.Join(" ", found)}");

		return item;
	}
}
