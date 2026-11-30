using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

/// <summary>One effect of a preset, with where it was written, so a problem can say so.</summary>
/// <param name="Source">Where it was written, such as <c>no_fantasy.json: do 1</c>.</param>
/// <param name="Effect">The effect, as <see cref="FlagEffectParser"/> built it.</param>
public sealed record PresetEffect(string Source, FlagEffect Effect);

/// <summary>The health and mana a preset sets for one character, in the world the run starts in (#107).</summary>
/// <param name="Source">Where it was written, such as <c>lose_to_the_wall.json: party demo_hero</c>.</param>
/// <param name="Id">The character, a member of the party or not.</param>
/// <param name="HealthPoints">The health to set, or null to leave it as it is.</param>
/// <param name="ManaPoints">The mana to set, or null to leave it as it is.</param>
public sealed record PresetStats(string Source, string Id, int? HealthPoints, int? ManaPoints);

/// <summary>How many of one item a preset sets, in the world the run starts in (#107).</summary>
/// <param name="Source">Where it was written, such as <c>lose_to_the_wall.json: items demo_potion</c>.</param>
/// <param name="Id">The item.</param>
/// <param name="Count">How many there are to be.</param>
public sealed record PresetItem(string Source, string Id, int Count);

/// <summary>
/// A state for the game to start in (#75): where the run starts, and effects on the
/// decision registry's flags, written in the dialogue's effect language. Since #107 also a
/// fight to start with, the seed of every fight, and the health, mana and items to start
/// with. Read from a preset file or from the command line, through
/// <see cref="DebugArguments"/>. Deliberately a plain C# class with no Godot dependency, so
/// it is unit-tested without the engine; the <c>DebugTools</c> autoload reads the files and
/// applies the result.
/// </summary>
/// <remarks>
/// <para>
/// Every flag starts at its starting value, so an <c>add</c> sets a counter to its
/// amount. A preset may change a persistent flag too: it describes the whole game's
/// state, not one save slot's.
/// </para>
/// <para>
/// The health, mana and items are set in the world the run starts in, and last of all
/// (<see cref="ApplyPartyAndItems"/>): after the command line has had its say on the world,
/// which changes the most a character has, and after the effects, so a character recruited
/// there is already in. Nothing is cut to fit: a value out of range is a mistake to report,
/// not to round away. They are read only from a file; the command line has no argument for
/// them.
/// </para>
/// <para>
/// A file is read property by property through <see cref="StrictJson"/>, like every other
/// data file, so a repeated or unknown property is an error.
/// </para>
/// </remarks>
public sealed class DebugPreset
{
	/// <summary>The version of the file format this game reads.</summary>
	public const int Format = 1;

	/// <summary>The shape of a group's id, for error messages.</summary>
	public const string IdShapeText = "lowercase letters, digits and underscores, starting with a letter, such as 'demo_patrol'";

	private static readonly string[] FileProperties = { "format", "description", "world", "cycle", "do", "fight", "seed", "party", "items" };
	private static readonly string[] RequiredProperties = { "format", "description" };
	private static readonly string[] StatsProperties = { "hp", "mp" };

	/// <param name="world">Where the run starts, or null to leave it to a preset applied before.</param>
	/// <param name="cycle">The cycle the run starts in, or null to leave it to a preset applied before.</param>
	/// <param name="effects">The effects, in the order they apply.</param>
	/// <param name="fight">The id of the group to fight first, or null to leave it to a preset applied before.</param>
	/// <param name="seed">The seed of every fight, or null to leave it to a preset applied before.</param>
	/// <param name="party">The health and mana to set, in the order they apply; none when null.</param>
	/// <param name="items">The item counts to set, in the order they apply; none when null.</param>
	/// <exception cref="ArgumentOutOfRangeException">
	/// <paramref name="cycle"/> is before the first cycle, <paramref name="world"/> is not
	/// declared, or <paramref name="seed"/> is negative.
	/// </exception>
	/// <exception cref="ArgumentException"><paramref name="fight"/> is not a group's id, or a list holds an empty entry.</exception>
	public DebugPreset(
		World? world,
		int? cycle,
		IReadOnlyList<PresetEffect> effects,
		string fight = null,
		int? seed = null,
		IReadOnlyList<PresetStats> party = null,
		IReadOnlyList<PresetItem> items = null)
	{
		ArgumentNullException.ThrowIfNull(effects);

		if (world is World declared && !Enum.IsDefined(declared))
			throw new ArgumentOutOfRangeException(nameof(world), world, "Not a declared world.");

		if (cycle < CycleProgression.FirstCycle)
			throw new ArgumentOutOfRangeException(nameof(cycle), cycle, $"Cycles are numbered from {CycleProgression.FirstCycle}.");

		if (fight is not null && !EncounterValues.IsId(fight))
			throw new ArgumentException($"'{fight}' is not a group's id.", nameof(fight));

		if (seed < 0)
			throw new ArgumentOutOfRangeException(nameof(seed), seed, "Seeds go from 0 up.");

		if (effects.Contains(null) || party?.Contains(null) == true || items?.Contains(null) == true)
			throw new ArgumentException("A preset's lists cannot hold an empty entry.");

		World = world;
		Cycle = cycle;
		Effects = effects.ToArray();
		Fight = fight;
		Seed = seed;
		Party = party?.ToArray() ?? Array.Empty<PresetStats>();
		Items = items?.ToArray() ?? Array.Empty<PresetItem>();
	}

	/// <summary>A preset that changes nothing.</summary>
	public static DebugPreset None { get; } = new(null, null, Array.Empty<PresetEffect>());

	/// <summary>Where the run starts, or null when this preset does not say.</summary>
	public World? World { get; }

	/// <summary>The cycle the run starts in, or null when this preset does not say.</summary>
	public int? Cycle { get; }

	/// <summary>The effects on the flags, in the order they apply.</summary>
	public IReadOnlyList<PresetEffect> Effects { get; }

	/// <summary>
	/// The id of the group <c>Main</c> fights once the first fade in ends, in place of the
	/// world's opening conversation, or null when this preset does not say.
	/// </summary>
	public string Fight { get; }

	/// <summary>The seed every fight of the run uses, from 0 up, or null when this preset does not say.</summary>
	public int? Seed { get; }

	/// <summary>The health and mana to set in the world the run starts in, in the order they apply.</summary>
	public IReadOnlyList<PresetStats> Party { get; }

	/// <summary>The item counts to set in the world the run starts in, in the order they apply.</summary>
	public IReadOnlyList<PresetItem> Items { get; }

	/// <summary>Where the run starts: what the preset says, and the first world and cycle for what it does not.</summary>
	public CyclePosition Start => new(World ?? global::World.Real, Cycle ?? CycleProgression.FirstCycle);

	/// <summary>Reads a preset file from its text.</summary>
	/// <param name="file">The name its errors give it, such as <c>no_fantasy.json</c>.</param>
	/// <exception cref="DataFileException">The text is not a valid preset, or one of its effects does not parse.</exception>
	public static DebugPreset Read(string file, string json)
	{
		using JsonDocument document = StrictJson.Parse(file, json);
		Dictionary<string, JsonElement> fields = StrictJson.Properties(document.RootElement, file, "", FileProperties, RequiredProperties);
		int format = StrictJson.Integer(fields["format"], file, "", "format");

		if (format != Format)
			throw new DataFileException(file, "", $"format {format} is not supported; this game reads format {Format}");

		if (string.IsNullOrWhiteSpace(StrictJson.Text(fields["description"], file, "", "description")))
			throw new DataFileException(file, "", "'description' is empty; say what state the preset starts in");

		World? world = null;

		if (fields.TryGetValue("world", out JsonElement worldField))
		{
			string text = StrictJson.Text(worldField, file, "", "world");
			world = WorldNamed(text) ?? throw new DataFileException(file, "", $"'{text}' is not a world; the worlds are {WorldList}");
		}

		int? cycle = null;

		if (fields.TryGetValue("cycle", out JsonElement cycleField))
		{
			cycle = StrictJson.Integer(cycleField, file, "", "cycle");

			if (cycle < CycleProgression.FirstCycle)
				throw new DataFileException(file, "", $"'cycle' is {cycle}, but cycles are numbered from {CycleProgression.FirstCycle}");
		}

		var effects = new List<PresetEffect>();

		if (fields.TryGetValue("do", out JsonElement doField))
		{
			List<JsonElement> entries = StrictJson.List(doField, file, "", "do");

			for (int i = 0; i < entries.Count; i++)
			{
				string where = $"do {i + 1}";
				effects.Add(ParseEffect(StrictJson.Text(entries[i], file, where, "do"), file, where));
			}
		}

		string fight = null;

		if (fields.TryGetValue("fight", out JsonElement fightField))
		{
			fight = StrictJson.Text(fightField, file, "", "fight");

			if (!EncounterValues.IsId(fight))
				throw new DataFileException(file, "", $"'fight' is '{fight}', which is not a group's id: {IdShapeText}");
		}

		int? seed = null;

		if (fields.TryGetValue("seed", out JsonElement seedField))
		{
			seed = StrictJson.Integer(seedField, file, "", "seed");

			if (seed < 0)
				throw new DataFileException(file, "", $"'seed' is {seed}, but seeds are whole numbers from 0 to {int.MaxValue}");
		}

		var party = new List<PresetStats>();

		if (fields.TryGetValue("party", out JsonElement partyField))
		{
			foreach ((string id, JsonElement entry) in StrictJson.Properties(partyField, file, "party", null, Array.Empty<string>()))
			{
				string where = $"party {id}";
				Dictionary<string, JsonElement> stats = StrictJson.Properties(entry, file, where, StatsProperties, Array.Empty<string>());

				if (stats.Count == 0)
					throw new DataFileException(file, where, "sets neither 'hp' nor 'mp'; leave the character out instead");

				party.Add(new PresetStats(
					$"{file}: {where}",
					id,
					stats.TryGetValue("hp", out JsonElement hp) ? StrictJson.Integer(hp, file, where, "hp") : null,
					stats.TryGetValue("mp", out JsonElement mp) ? StrictJson.Integer(mp, file, where, "mp") : null));
			}
		}

		var items = new List<PresetItem>();

		if (fields.TryGetValue("items", out JsonElement itemsField))
		{
			foreach ((string id, JsonElement count) in StrictJson.Properties(itemsField, file, "items", null, Array.Empty<string>()))
			{
				string where = $"items {id}";
				items.Add(new PresetItem($"{file}: {where}", id, StrictJson.Integer(count, file, where, id)));
			}
		}

		return new DebugPreset(world, cycle, effects, fight, seed, party, items);
	}

	/// <summary>
	/// The world called <paramref name="name"/> in a preset: its name in lower case, as in
	/// <c>real</c>, or null when no world is called that.
	/// </summary>
	public static World? WorldNamed(string name) =>
		Enum.GetValues<World>().Cast<World?>().FirstOrDefault(world => world.ToString().ToLowerInvariant() == name);

	/// <summary>Every world's name in a preset, for error messages.</summary>
	public static string WorldList => string.Join(", ", Enum.GetValues<World>().Select(world => $"'{world.ToString().ToLowerInvariant()}'"));

	/// <summary>Parses one effect's text, saying where it was written when it does not parse.</summary>
	/// <exception cref="DataFileException">The text is not a valid effect.</exception>
	public static PresetEffect ParseEffect(string text, string file, string where)
	{
		try
		{
			return new PresetEffect(where.Length == 0 ? file : $"{file}: {where}", FlagEffectParser.Parse(text));
		}
		catch (FlagSyntaxException exception)
		{
			throw new DataFileException(file, where, exception.Message.TrimEnd('.'));
		}
	}

	/// <summary>
	/// This preset with <paramref name="later"/> applied on top: its world, cycle, fight and
	/// seed, where it gives them, and its effects, health, mana and items after these.
	/// </summary>
	public DebugPreset Then(DebugPreset later)
	{
		ArgumentNullException.ThrowIfNull(later);

		return new DebugPreset(
			later.World ?? World,
			later.Cycle ?? Cycle,
			Effects.Concat(later.Effects).ToArray(),
			later.Fight ?? Fight,
			later.Seed ?? Seed,
			Party.Concat(later.Party).ToArray(),
			Items.Concat(later.Items).ToArray());
	}

	/// <summary>
	/// Checks every flag the effects write against <paramref name="catalogue"/>: it has to
	/// be declared, and written with its type. And every character they recruit or dismiss
	/// against <paramref name="roster"/>: it has to be in it, and not be the protagonist.
	/// And every name the rest gives: each character whose health or mana it sets has to be
	/// in the roster, each item in <paramref name="items"/>, and the group to fight has to
	/// exist.
	/// </summary>
	/// <param name="groupExists">Whether there is a group with this id. The game looks for its file.</param>
	/// <returns>
	/// Every problem found, each a sentence that starts with where it was written, an effect's
	/// in the same words <see cref="DialogueValidator"/> uses. Empty when everything is valid.
	/// The numbers are checked when they are applied, against the party as it is then.
	/// </returns>
	public IReadOnlyList<string> Validate(FlagCatalogue catalogue, CharacterRosterValues roster, ItemCatalogueValues items, Func<string, bool> groupExists)
	{
		ArgumentNullException.ThrowIfNull(catalogue);
		ArgumentNullException.ThrowIfNull(roster);
		ArgumentNullException.ThrowIfNull(items);
		ArgumentNullException.ThrowIfNull(groupExists);

		var problems = new List<string>();

		foreach (PresetEffect effect in Effects)
		{
			foreach ((string name, FlagType type) in FlagUses.InEffect(effect.Effect))
			{
				string problem = FlagUses.Problem(catalogue, name, type, inEffect: true);

				if (problem != null)
					problems.Add($"{effect.Source}: {problem}.");
			}

			if (PartyUses.ProblemInEffect(roster, effect.Effect) is string partyProblem)
				problems.Add($"{effect.Source}: {partyProblem}.");
		}

		foreach (PresetStats stats in Party)
		{
			if (PartyUses.ProblemInName(roster, stats.Id) is string problem)
				problems.Add($"{stats.Source}: {problem}.");
		}

		foreach (PresetItem item in Items.Where(item => !items.Contains(item.Id)))
			problems.Add($"{item.Source}: '{item.Id}' is not an item of the catalogue, which has: {string.Join(", ", items.Items.Select(each => each.Id))}.");

		if (Fight is not null && !groupExists(Fight))
			problems.Add($"'fight' asks for the group '{Fight}', and there is no such group.");

		return problems;
	}

	/// <summary>Applies every effect to <paramref name="context"/>, in order.</summary>
	/// <returns>
	/// Every effect the party refused, each a sentence that starts with where the effect was
	/// written. A refused effect changes nothing and the ones after it still apply. Empty
	/// when everything was applied.
	/// </returns>
	/// <remarks>Validate first: an undeclared flag or an unknown character throws halfway, with the earlier effects already applied.</remarks>
	public IReadOnlyList<string> Apply(DialogueContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var refusals = new List<string>();

		foreach (PresetEffect effect in Effects)
		{
			if (!effect.Effect.TryApply(context, out string refusal))
				refusals.Add($"{effect.Source}: '{effect.Effect.Describe()}' was refused: {refusal}");
		}

		return refusals;
	}

	/// <summary>
	/// Sets the health, mana and item counts this preset gives, in the world the run starts
	/// in. Called after <see cref="Apply"/>, so the most a character has is the one at the
	/// level the effects left. Strict and atomic: every value is checked before any is set,
	/// and nothing is cut to fit, so <c>hp: 0</c> is the only way to start knocked out.
	/// </summary>
	/// <returns>
	/// Every value out of range, each a sentence that starts with where it was written. When
	/// there is any, nothing has changed. Empty when everything was set.
	/// </returns>
	/// <remarks>Validate first: a character or an item nobody has throws.</remarks>
	public IReadOnlyList<string> ApplyPartyAndItems(PartyState party, InventoryState inventory)
	{
		ArgumentNullException.ThrowIfNull(party);
		ArgumentNullException.ThrowIfNull(inventory);

		World world = Start.World;
		var problems = new List<string>();

		foreach (PresetStats stats in Party)
		{
			BaseStats most = party.StatsOf(stats.Id, world);
			int level = party.ProgressOf(stats.Id, world).Level.Level;

			if (stats.HealthPoints is int health && (health < 0 || health > most.HealthPoints))
				problems.Add($"{stats.Source}: 'hp' is {health}, but '{stats.Id}' has from 0 to {most.HealthPoints} in the {world} world, at level {level}.");

			if (stats.ManaPoints is int mana && (mana < 0 || mana > most.ManaPoints))
				problems.Add($"{stats.Source}: 'mp' is {mana}, but '{stats.Id}' has from 0 to {most.ManaPoints} in the {world} world, at level {level}.");
		}

		foreach (PresetItem item in Items.Where(item => item.Count < 0 || item.Count > InventoryState.MaximumCount))
			problems.Add($"{item.Source}: {item.Count} is not a count; a world holds from 0 to {InventoryState.MaximumCount} of an item.");

		if (problems.Count > 0)
			return problems;

		foreach (PresetStats stats in Party)
		{
			if (stats.HealthPoints is int health)
				party.SetHealthPoints(stats.Id, world, health);

			if (stats.ManaPoints is int mana)
				party.SetManaPoints(stats.Id, world, mana);
		}

		foreach (PresetItem item in Items)
		{
			int now = inventory.CountOf(world, item.Id);

			if (item.Count > now)
				inventory.Add(world, item.Id, item.Count - now);
			else
				inventory.Spend(world, item.Id, now - item.Count);
		}

		return problems;
	}
}
