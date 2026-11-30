using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks the items' files by reading them as text: every item's <c>.tres</c>, the
/// catalogue that lists them, and the inventory a game starts with.
/// </summary>
/// <remarks>
/// <para>
/// <c>ItemData</c>, <c>ItemCatalogue</c>, <c>ItemStack</c> and <c>StartingInventory</c> are
/// Godot types and cannot be loaded here, so each file is rebuilt as the plain values it
/// stands for, through the same checks the game applies, as <see cref="SkillDataTests"/>
/// does for the skills. An item's effects are the skills' sub-resource, read by
/// <see cref="SkillDataTests.ReadEffects"/>.
/// </para>
/// <para>
/// A reference to an item's file carries a uid exactly when that file has one, and then
/// that same uid, as a reference to a skill's file does (<see cref="SkillDataTests.ReadSkillReference"/>).
/// </para>
/// </remarks>
public class ItemDataTests
{
	private const string Folder = "Items/";

	private static readonly string[] ExpectedItemProperties = { "Id", "NameKey", "Target", "Effects" };

	private static readonly string[] ExpectedCatalogueProperties = { "Items" };

	private static readonly string[] ExpectedStackProperties = { "Item", "Count" };

	private static readonly string[] ExpectedStartingProperties = { "RealItems", "FantasyItems", "NightmareItems" };

	/// <summary>The placeholders there are today, which the search has to find, or it is broken.</summary>
	private static readonly string[] KnownItems = { "demo_potion" };

	private static bool IsValue(KeyValuePair<string, string> pair) =>
		pair.Key != "script" && !pair.Key.StartsWith("metadata/", StringComparison.Ordinal);

	private static string Text(CharacterDataTests.Section section, string name) =>
		Regex.Match(section.Values.GetValueOrDefault(name, ""), "^\"(.*)\"$").Groups[1].Value;

	private static string ScriptId(List<CharacterDataTests.Section> sections, string path) =>
		sections
			.Where(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("path") == path)
			.Select(section => section.Attributes.GetValueOrDefault("id"))
			.FirstOrDefault();

	/// <summary>
	/// The entries of a list such as <c>Array[ExtResource("2_item")]([…])</c> whose type is
	/// the script at <paramref name="scriptPath"/>, or null after saying why it is not one.
	/// </summary>
	private static string[] ListEntries(List<CharacterDataTests.Section> sections, string written, string scriptPath, string what, List<string> problems)
	{
		string script = ScriptId(sections, scriptPath);
		Match list = Regex.Match(written, @"^Array\[ExtResource\(""([^""]+)""\)\]\(\[(.*)\]\)$");

		if (!list.Success || script == null || list.Groups[1].Value != script)
		{
			problems.Add($"{what} is '{written}', not a list of {Path.GetFileNameWithoutExtension(scriptPath)}.");
			return null;
		}

		return list.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	/// <summary>The item a file stands for, or the reasons it is not one.</summary>
	public static (ItemValues Item, List<string> Problems) Read(string text)
	{
		var problems = new List<string>();
		List<CharacterDataTests.Section> sections = CharacterDataTests.Sections(text);
		CharacterDataTests.Section resource = sections.SingleOrDefault(section => section.Kind == "resource");

		if (resource == null)
			return (null, new List<string> { "no [resource] section." });

		int target = 0;

		foreach ((string name, string written) in resource.Values.Where(IsValue))
		{
			if (!ExpectedItemProperties.Contains(name))
				problems.Add($"it writes '{name}', which ItemData does not have.");
			else if (name == "Target" && !int.TryParse(written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out target))
				problems.Add($"Target is '{written}', not a whole number.");
		}

		List<EffectValues> effects = SkillDataTests.ReadEffects(sections, resource.Values.GetValueOrDefault("Effects"), problems);

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new ItemValues(Text(resource, "Id"), Text(resource, "NameKey"), (SkillTarget)target, effects), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}

	/// <summary>
	/// The item a reference such as <c>ExtResource("3_potion")</c> names, read from its file
	/// among <paramref name="itemFiles"/>. Each reason it is not one goes into
	/// <paramref name="problems"/>, starting with <paramref name="what"/>.
	/// </summary>
	public static ItemValues ReadItemReference(List<CharacterDataTests.Section> sections, string reference, IReadOnlyDictionary<string, string> itemFiles, string what, List<string> problems)
	{
		Match match = Regex.Match(reference ?? "", @"^ExtResource\(""([^""]+)""\)$");
		CharacterDataTests.Section target = match.Success
			? sections.FirstOrDefault(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("id") == match.Groups[1].Value)
			: null;

		string path = target?.Attributes.GetValueOrDefault("path") ?? "";
		string file = path.StartsWith("res://", StringComparison.Ordinal) ? path["res://".Length..] : "";

		if (target == null || !itemFiles.TryGetValue(file, out string text))
		{
			problems.Add($"{what}, '{reference}', is not an item file of the game.");
			return null;
		}

		string own = CharacterDataTests.Sections(text).FirstOrDefault(section => section.Kind == "gd_resource")?.Attributes.GetValueOrDefault("uid");
		string given = target.Attributes.GetValueOrDefault("uid");

		if (given != own)
		{
			problems.Add(own == null
				? $"{what} names {file} as {given}, and that file has no uid yet."
				: $"{what} names {file} {(given == null ? "with no uid" : $"as {given}")}, and that file's uid is {own}.");
			return null;
		}

		(ItemValues item, List<string> found) = Read(text);

		if (item == null)
			problems.Add($"{what}, {file}, is not an item: {string.Join(" ", found)}");

		return item;
	}

	/// <summary>The catalogue a file stands for, or the reasons it is not one.</summary>
	public static (ItemCatalogueValues Catalogue, List<string> Problems) ReadCatalogue(string text, IReadOnlyDictionary<string, string> itemFiles)
	{
		var problems = new List<string>();
		List<CharacterDataTests.Section> sections = CharacterDataTests.Sections(text);
		CharacterDataTests.Section resource = sections.SingleOrDefault(section => section.Kind == "resource");

		if (resource == null)
			return (null, new List<string> { "no [resource] section." });

		foreach (string name in resource.Values.Where(IsValue).Select(pair => pair.Key).Where(name => !ExpectedCatalogueProperties.Contains(name)))
			problems.Add($"it writes '{name}', which ItemCatalogue does not have.");

		var items = new List<ItemValues>();
		string written = resource.Values.GetValueOrDefault("Items");
		string[] entries = written == null ? Array.Empty<string>() : ListEntries(sections, written, "res://Items/ItemData.cs", "Items", problems);

		for (int i = 0; i < (entries?.Length ?? 0); i++)
		{
			ItemValues item = ReadItemReference(sections, entries[i], itemFiles, $"Items' entry {i + 1}", problems);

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
	public static (InventorySnapshot Starting, List<string> Problems) ReadStarting(string text, IReadOnlyDictionary<string, string> itemFiles)
	{
		var problems = new List<string>();
		List<CharacterDataTests.Section> sections = CharacterDataTests.Sections(text);
		CharacterDataTests.Section resource = sections.SingleOrDefault(section => section.Kind == "resource");

		if (resource == null)
			return (null, new List<string> { "no [resource] section." });

		foreach (string name in resource.Values.Where(IsValue).Select(pair => pair.Key).Where(name => !ExpectedStartingProperties.Contains(name)))
			problems.Add($"it writes '{name}', which StartingInventory does not have.");

		string stackScript = ScriptId(sections, "res://Items/ItemStack.cs");
		var worlds = new List<WorldInventory>();

		foreach (World world in Enum.GetValues<World>())
		{
			string property = $"{world}Items";
			string written = resource.Values.GetValueOrDefault(property);
			string[] entries = written == null ? Array.Empty<string>() : ListEntries(sections, written, "res://Items/ItemStack.cs", property, problems);
			var counts = new List<ItemCount>();

			for (int i = 0; i < (entries?.Length ?? 0); i++)
			{
				string what = $"{property}' entry {i + 1}";
				Match reference = Regex.Match(entries[i], @"^SubResource\(""([^""]+)""\)$");
				CharacterDataTests.Section stack = reference.Success
					? sections.FirstOrDefault(section => section.Kind == "sub_resource" && section.Attributes.GetValueOrDefault("id") == reference.Groups[1].Value)
					: null;

				if (stack == null || stack.Values.GetValueOrDefault("script") != $"ExtResource(\"{stackScript}\")")
				{
					problems.Add($"{what}, '{entries[i]}', is not an ItemStack of the file.");
					continue;
				}

				int before = problems.Count;
				int count = 0;

				foreach ((string name, string value) in stack.Values.Where(IsValue))
				{
					if (!ExpectedStackProperties.Contains(name))
						problems.Add($"{what} writes '{name}', which ItemStack does not have.");
					else if (name == "Count" && !int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out count))
						problems.Add($"{what}'s Count is '{value}', not a whole number.");
				}

				ItemValues item = ReadItemReference(sections, stack.Values.GetValueOrDefault("Item"), itemFiles, $"{what}'s item", problems);

				if (problems.Count == before)
					counts.Add(new ItemCount(item.Id, count));
			}

			worlds.Add(new WorldInventory(world, counts));
		}

		return problems.Count > 0 ? (null, problems) : (new InventorySnapshot(worlds), problems);
	}

	/// <summary>Every item file of the game, by its path under <c>Game/</c>.</summary>
	public static Dictionary<string, string> ItemFiles() =>
		Directory.EnumerateFiles(ProjectFiles.GameDirectory, "*.tres", SearchOption.AllDirectories)
			.Where(path => !Path.GetRelativePath(ProjectFiles.GameDirectory, path).StartsWith(".godot"))
			.OrderBy(path => path, StringComparer.Ordinal)
			.Select(path => (File: Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/'), Text: File.ReadAllText(path)))
			.Where(file => file.Text.Contains("script_class=\"ItemData\""))
			.ToDictionary(file => file.File, file => file.Text);

	internal static ItemCatalogueValues GameCatalogue()
	{
		(ItemCatalogueValues catalogue, List<string> problems) = ReadCatalogue(ProjectFiles.ReadText("Items", "items.tres"), ItemFiles());
		Assert.True(catalogue != null, string.Join(" ", problems));
		return catalogue;
	}

	internal static InventorySnapshot GameStarting()
	{
		(InventorySnapshot starting, List<string> problems) = ReadStarting(ProjectFiles.ReadText("Items", "starting_inventory.tres"), ItemFiles());
		Assert.True(starting != null, string.Join(" ", problems));
		return starting;
	}

	// --- Each item ---

	[Fact]
	public void TheResources_ExportTheValuesThisTestKnows()
	{
		// When this fails, a property was added to or removed from one of the resources:
		// update the lists above and the resource's ToValues together.
		Assert.Equal(ExpectedItemProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Items", "ItemData.cs")));
		Assert.Equal(ExpectedCatalogueProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Items", "ItemCatalogue.cs")));
		Assert.Equal(ExpectedStackProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Items", "ItemStack.cs")));
		Assert.Equal(ExpectedStartingProperties, EnemyDataTests.ExportedProperties(ProjectFiles.ReadText("Items", "StartingInventory.cs")));
	}

	[Fact]
	public void EveryItem_IsOneTheRulesAccept_WithAnIdOfItsOwn_ThatNamesItsFile()
	{
		var problems = new List<string>();
		var ids = new Dictionary<string, string>();

		foreach ((string file, string text) in ItemFiles())
		{
			(ItemValues item, List<string> found) = Read(text);
			problems.AddRange(found.Select(problem => $"{file}: {problem}"));

			if (item == null)
				continue;

			if (!ids.TryAdd(item.Id, file))
				problems.Add($"{file}: the id '{item.Id}' is already {ids[item.Id]}'s.");

			if (file != $"{Folder}{item.Id}.tres")
				problems.Add($"{file}: an item's file is named after its id, so this one is {Folder}{item.Id}.tres.");
		}

		Assert.Subset(ids.Keys.ToHashSet(), KnownItems.ToHashSet());
		Assert.Empty(problems);
	}

	[Fact]
	public void EveryItem_HasANameInBothLanguages()
	{
		var missing = new List<string>();
		IReadOnlyList<ItemValues> items = GameCatalogue().Items;

		Assert.NotEmpty(items);

		foreach (string locale in LocalizationNames.Locales)
		{
			HashSet<string> keys = ProjectFiles.TranslationFiles()
				.Where(file => file.Folder == LocalizationNames.SharedFolder && file.Locale == locale)
				.SelectMany(file => TranslationTableReader.Read(file).Entries)
				.Select(entry => entry.Key)
				.ToHashSet();

			missing.AddRange(items.Where(item => !keys.Contains(item.NameKey)).Select(item => $"'{item.NameKey}' has no text in '{locale}'."));
		}

		Assert.Empty(missing);
	}

	[Fact]
	public void ThePlaceholder_IsWhatTheDraftSays()
	{
		ItemValues potion = GameCatalogue().Get("demo_potion");

		Assert.Equal(SkillTarget.OneAlly, potion.Target);
		Assert.Equal(new[] { new EffectValues(EffectKind.FixedHealth, 15, 0, 0) }, potion.Effects);
	}

	// --- The catalogue and the starting inventory ---

	[Fact]
	public void TheCatalogue_ListsEveryItemFileOnce_AndNothingElse()
	{
		// ReadCatalogue already refuses an entry that is not an item file, and an id twice.
		Assert.Equal(
			ItemFiles().Keys.Select(file => Read(ItemFiles()[file]).Item.Id).OrderBy(id => id, StringComparer.Ordinal),
			GameCatalogue().Items.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal));
	}

	[Fact]
	public void TheStartingInventory_IsWhatTheDraftSays()
	{
		var inventory = new InventoryState(GameCatalogue(), GameStarting());

		Assert.Equal(0, inventory.CountOf(World.Real, "demo_potion"));
		Assert.Equal(3, inventory.CountOf(World.Fantasy, "demo_potion"));
		Assert.Equal(1, inventory.CountOf(World.Nightmare, "demo_potion"));
	}

	[Fact]
	public void TheStartingInventory_GivesNothingThatHeals_InTheRealWorld()
	{
		// Nothing heals in the Real world, as no skill of a character does there.
		ItemCatalogueValues catalogue = GameCatalogue();
		WorldInventory real = GameStarting().Worlds.Single(world => world.World == World.Real);

		Assert.DoesNotContain(real.Items, item => item.Count > 0 && catalogue.Get(item.Id).Heals);
	}

	[Fact]
	public void TheCatalogueAndTheStartingInventory_PointAtEachItemByTheUidItsFileHas()
	{
		// A reference carries the uid its file has. A file written by hand has none until the
		// editor saves it, so neither has a reference to it until then. ReadItemReference
		// checks it, and the other tests here fail when it refuses one.
		Dictionary<string, string> files = ItemFiles();

		Assert.Empty(ReadCatalogue(ProjectFiles.ReadText("Items", "items.tres"), files).Problems);
		Assert.Empty(ReadStarting(ProjectFiles.ReadText("Items", "starting_inventory.tres"), files).Problems);
	}

	// --- Reading a file ---

	private const string ItemHeader =
		"[gd_resource type=\"Resource\" script_class=\"ItemData\" format=3]\n\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://abc\" path=\"res://Items/ItemData.cs\" id=\"1_item\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Skills/EffectData.cs\" id=\"2_effect\"]\n\n"
		+ "[sub_resource type=\"Resource\" id=\"Resource_e1\"]\nscript = ExtResource(\"2_effect\")\nKind = 4\nAmount = 15\n\n"
		+ "[resource]\nscript = ExtResource(\"1_item\")\n";

	private const string Potion = "Id = \"demo_potion\"\nNameKey = \"item.demo_potion\"\nTarget = 2\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e1\")])";

	[Fact]
	public void Read_BuildsTheItemAFileStandsFor()
	{
		(ItemValues item, List<string> problems) = Read(ItemHeader + Potion + "\n");

		Assert.Empty(problems);
		Assert.Equal(new ItemValues("demo_potion", "item.demo_potion", SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.FixedHealth, 15, 0, 0) }), item);
	}

	public static TheoryData<string, string> FilesThatAreNotAnItem() => new()
	{
		{ "a misspelt property", Potion + "\nTraget = 2" },
		{ "a mana cost, which an item does not have", Potion + "\nManaCost = 3" },
		{ "a target with a fraction", Potion.Replace("Target = 2", "Target = 2.5") },
		{ "no target", Potion.Replace("Target = 2\n", "") },
		{ "a heal on the other side", Potion.Replace("Target = 2", "Target = 1") },
		{ "no effects", Potion.Replace("\nEffects = Array[ExtResource(\"2_effect\")]([SubResource(\"Resource_e1\")])", "") },
		{ "an effect that is not in the file", Potion.Replace("Resource_e1", "Resource_e9") },
		{ "a skill's name key", Potion.Replace("item.demo_potion", "skill.demo_potion") },
		{ "no id", Potion.Replace("Id = \"demo_potion\"\n", "") }
	};

	[Theory]
	[MemberData(nameof(FilesThatAreNotAnItem))]
	public void Read_RefusesAFileThatIsNotAnItem(string what, string resource)
	{
		(ItemValues item, List<string> problems) = Read(ItemHeader + resource + "\n");

		Assert.NotNull(what);
		Assert.Null(item);
		Assert.Single(problems);
	}

	[Fact]
	public void Read_RefusesAnItemThatGrowsWithTheLevel()
	{
		(ItemValues item, List<string> problems) = Read(ItemHeader.Replace("Amount = 15\n", "Amount = 15\nPerLevelPercent = 10\n") + Potion + "\n");

		Assert.Null(item);
		Assert.Contains("does not grow with the level", Assert.Single(problems));
	}

	private static readonly Dictionary<string, string> OneItem = new() { ["Items/demo_potion.tres"] = ItemHeader + Potion + "\n" };

	private const string StartingHeader =
		"[gd_resource type=\"Resource\" script_class=\"StartingInventory\" format=3]\n\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://abc\" path=\"res://Items/StartingInventory.cs\" id=\"1_starting\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Items/ItemStack.cs\" id=\"2_stack\"]\n"
		+ "[ext_resource type=\"Script\" uid=\"uid://ghi\" path=\"res://Items/ItemData.cs\" id=\"4_other\"]\n"
		+ "[ext_resource type=\"Resource\" path=\"res://Items/demo_potion.tres\" id=\"3_potion\"]\n\n";

	private static string Starting(string stack, string resource) =>
		StartingHeader
		+ $"[sub_resource type=\"Resource\" id=\"Resource_s1\"]\n{stack}\n\n"
		+ $"[resource]\nscript = ExtResource(\"1_starting\")\n{resource}\n";

	private const string Stack = "script = ExtResource(\"2_stack\")\nItem = ExtResource(\"3_potion\")\nCount = 3";

	private const string InFantasy = "FantasyItems = Array[ExtResource(\"2_stack\")]([SubResource(\"Resource_s1\")])";

	[Fact]
	public void ReadStarting_BuildsTheSnapshotAFileStandsFor_WithAnEmptyListForAWorldLeftOut()
	{
		(InventorySnapshot starting, List<string> problems) = ReadStarting(Starting(Stack, InFantasy), OneItem);

		Assert.Empty(problems);
		Assert.Equal(
			new InventorySnapshot(new[]
			{
				new WorldInventory(World.Real, Array.Empty<ItemCount>()),
				new WorldInventory(World.Fantasy, new[] { new ItemCount("demo_potion", 3) }),
				new WorldInventory(World.Nightmare, Array.Empty<ItemCount>())
			}),
			starting);
	}

	public static TheoryData<string, string, string> FilesThatAreNotAStartingInventory() => new()
	{
		{ "a misspelt world", Stack, InFantasy.Replace("FantasyItems", "FantasyItem") },
		{ "a list of something else", Stack, InFantasy.Replace("Array[ExtResource(\"2_stack\")]", "Array[ExtResource(\"4_other\")]") },
		{ "an entry that is not in the file", Stack, InFantasy.Replace("Resource_s1", "Resource_s9") },
		{ "a stack of another type", Stack.Replace("2_stack", "4_other"), InFantasy },
		{ "a misspelt stack property", Stack + "\nCuont = 3", InFantasy },
		{ "a count with a fraction", Stack.Replace("Count = 3", "Count = 1.5"), InFantasy },
		{ "a stack with no item", "script = ExtResource(\"2_stack\")\nCount = 3", InFantasy },
		{ "an item that is not an item file", Stack.Replace("3_potion", "1_starting"), InFantasy }
	};

	[Theory]
	[MemberData(nameof(FilesThatAreNotAStartingInventory))]
	public void ReadStarting_RefusesAFileThatIsNotAStartingInventory(string what, string stack, string resource)
	{
		(InventorySnapshot starting, List<string> problems) = ReadStarting(Starting(stack, resource), OneItem);

		Assert.NotNull(what);
		Assert.Null(starting);
		Assert.Single(problems);
	}

	[Fact]
	public void AReference_CarriesTheUidOfTheFileItNames_AndOnlyThen()
	{
		var withUid = new Dictionary<string, string> { ["Items/demo_potion.tres"] = (ItemHeader + Potion + "\n").Replace("format=3]", "format=3 uid=\"uid://potion\"]") };

		Assert.Contains("has no uid yet", Assert.Single(ReadStarting(Starting(Stack, InFantasy).Replace("path=\"res://Items/demo_potion.tres\"", "uid=\"uid://potion\" path=\"res://Items/demo_potion.tres\""), OneItem).Problems));
		Assert.Contains("with no uid", Assert.Single(ReadStarting(Starting(Stack, InFantasy), withUid).Problems));
		Assert.Empty(ReadStarting(Starting(Stack, InFantasy).Replace("path=\"res://Items/demo_potion.tres\"", "uid=\"uid://potion\" path=\"res://Items/demo_potion.tres\""), withUid).Problems);
	}

	[Fact]
	public void ReadCatalogue_RefusesAListOfSomethingElse_AndAnEntryThatIsNotAnItemFile()
	{
		const string Header =
			"[gd_resource type=\"Resource\" script_class=\"ItemCatalogue\" format=3]\n\n"
			+ "[ext_resource type=\"Script\" uid=\"uid://abc\" path=\"res://Items/ItemCatalogue.cs\" id=\"1_catalogue\"]\n"
			+ "[ext_resource type=\"Script\" uid=\"uid://def\" path=\"res://Items/ItemData.cs\" id=\"2_item\"]\n"
			+ "[ext_resource type=\"Resource\" path=\"res://Items/demo_potion.tres\" id=\"3_potion\"]\n\n"
			+ "[resource]\nscript = ExtResource(\"1_catalogue\")\n";

		Assert.Empty(ReadCatalogue(Header + "Items = Array[ExtResource(\"2_item\")]([ExtResource(\"3_potion\")])\n", OneItem).Problems);
		Assert.Single(ReadCatalogue(Header + "Items = Array[ExtResource(\"1_catalogue\")]([ExtResource(\"3_potion\")])\n", OneItem).Problems);
		Assert.Single(ReadCatalogue(Header + "Items = Array[ExtResource(\"2_item\")]([ExtResource(\"1_catalogue\")])\n", OneItem).Problems);
		Assert.Single(ReadCatalogue(Header + "Itmes = Array[ExtResource(\"2_item\")]([])\n", OneItem).Problems);
		Assert.Contains("twice", Assert.Single(ReadCatalogue(Header + "Items = Array[ExtResource(\"2_item\")]([ExtResource(\"3_potion\"), ExtResource(\"3_potion\")])\n", OneItem).Problems));
	}
}
