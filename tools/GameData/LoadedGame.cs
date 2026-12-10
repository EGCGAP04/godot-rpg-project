using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>The game's files do not make a game a fight can be run on. <see cref="Problems"/> says every reason.</summary>
public sealed class GameDataException : Exception
{
	public GameDataException(IReadOnlyList<string> problems)
		: base(string.Join(Environment.NewLine, problems))
	{
		Problems = problems;
	}

	/// <summary>Each reason, starting with the file it is in.</summary>
	public IReadOnlyList<string> Problems { get; }
}

/// <summary>
/// Everything a fight needs, read from the game's own files: the tuning, the characters, the
/// items, the starting inventory and the groups of enemies.
/// </summary>
/// <remarks>
/// <b>Strict:</b> one file that is wrong and there is no game, so nobody measures fights over
/// numbers that are not the ones in the files. It says everything it found wrong at once, as
/// the tests over each kind of file would.
/// </remarks>
public sealed class LoadedGame
{
	public const string StatTuningFile = "Stats/stat_tuning.tres";
	public const string CombatTuningFile = "Combat/combat_tuning.tres";
	public const string RosterFile = "Characters/roster.tres";
	public const string CatalogueFile = "Items/items.tres";
	public const string StartingInventoryFile = "Items/starting_inventory.tres";

	// Internal for the tests, which put a game together with numbers of their own. A tool reads one.
	internal LoadedGame(StatTuningValues statTuning, ExperienceCurves curves, CombatTuningValues combatTuning, CharacterRosterValues roster, ItemCatalogueValues items, InventorySnapshot startingInventory, IReadOnlyDictionary<string, EncounterValues> encounters)
	{
		StatTuning = statTuning;
		Curves = curves;
		CombatTuning = combatTuning;
		Roster = roster;
		Items = items;
		StartingInventory = startingInventory;
		Encounters = encounters;
	}

	public StatTuningValues StatTuning { get; }

	public ExperienceCurves Curves { get; }

	public CombatTuningValues CombatTuning { get; }

	public CharacterRosterValues Roster { get; }

	public ItemCatalogueValues Items { get; }

	public InventorySnapshot StartingInventory { get; }

	/// <summary>Every group of enemies, by its id.</summary>
	public IReadOnlyDictionary<string, EncounterValues> Encounters { get; }

	/// <summary>Reads the game this build belongs to.</summary>
	/// <exception cref="GameDataException">A file is missing or wrong.</exception>
	public static LoadedGame Load() => From(GameFiles.Find("*.tres"));

	/// <summary>Reads a game from its <c>.tres</c> files, by their path inside <c>Game/</c>.</summary>
	/// <exception cref="GameDataException">A file is missing or wrong.</exception>
	public static LoadedGame From(IReadOnlyDictionary<string, string> files)
	{
		ArgumentNullException.ThrowIfNull(files);

		var problems = new List<string>();
		Dictionary<string, string> skillFiles = GameFiles.ResourcesAmong(files, "SkillData");
		Dictionary<string, string> itemFiles = GameFiles.ResourcesAmong(files, "ItemData");
		Dictionary<string, string> enemyFiles = GameFiles.ResourcesAmong(files, "EnemyData");
		Dictionary<string, string> characterFiles = GameFiles.ResourcesAmong(files, "CharacterData");

		ExperienceCurves curves = null;

		StatTuningValues statTuning = ReadFile(files, StatTuningFile, problems, text =>
		{
			(StatTuningValues tuning, ExperienceCurves read, List<string> found) = TuningReader.ReadStats(text);
			curves = read;
			return (tuning, found);
		});

		CombatTuningValues combatTuning = ReadFile(files, CombatTuningFile, problems, TuningReader.ReadCombat);
		CharacterRosterValues roster = ReadFile(files, RosterFile, problems, text => RosterReader.Read(text, characterFiles, skillFiles));
		ItemCatalogueValues items = ReadFile(files, CatalogueFile, problems, text => ItemReader.ReadCatalogue(text, itemFiles));
		InventorySnapshot starting = ReadFile(files, StartingInventoryFile, problems, text => ItemReader.ReadStarting(text, itemFiles));

		var encounters = new SortedDictionary<string, EncounterValues>(StringComparer.Ordinal);

		foreach (string file in GameFiles.ResourcesAmong(files, "EncounterData").Keys)
		{
			EncounterValues encounter = ReadFile(files, file, problems, text => EncounterReader.Read(text, enemyFiles, skillFiles));

			if (encounter != null && !encounters.TryAdd(encounter.Id, encounter))
				problems.Add($"{file}: another group already has the id '{encounter.Id}'.");
		}

		if (encounters.Count == 0 && problems.Count == 0)
			problems.Add($"{EncounterReader.Folder}: there is no group of enemies.");

		// The files can be right one by one and not go together: a character whose stats
		// cannot be worked out up to the highest level, or an item the catalogue leaves out.
		if (problems.Count == 0)
		{
			Check(RosterFile, () => new PartyState(roster, curves), problems);
			Check(StartingInventoryFile, () => new InventoryState(items, starting), problems);
		}

		if (problems.Count > 0)
			throw new GameDataException(problems);

		return new LoadedGame(statTuning, curves, combatTuning, roster, items, starting, encounters);
	}

	private static T ReadFile<T>(IReadOnlyDictionary<string, string> files, string file, List<string> problems, Func<string, (T Value, List<string> Problems)> read)
		where T : class
	{
		if (!files.TryGetValue(file, out string text))
		{
			problems.Add($"{file}: there is no such file.");
			return null;
		}

		try
		{
			(T value, List<string> found) = read(text);
			problems.AddRange(found.Select(problem => $"{file}: {problem}"));
			return value;
		}
		catch (ArgumentException exception)
		{
			// A line written twice, which no reader expects.
			problems.Add($"{file}: {exception.Message}");
			return null;
		}
	}

	private static void Check(string file, Action build, List<string> problems)
	{
		try
		{
			build();
		}
		catch (ArgumentException exception)
		{
			problems.Add($"{file}: {exception.Message}");
		}
	}
}
