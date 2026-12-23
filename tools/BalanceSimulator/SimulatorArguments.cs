using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>What the simulator was asked for on its command line.</summary>
/// <remarks>
/// <code>
/// --fight &lt;group&gt;        the id of a group of enemies; all of them if left out
/// --world &lt;world&gt;        real, fantasy or nightmare; fantasy if left out
/// --party &lt;ids&gt;          the members, the protagonist first, with commas; if left out,
///                        the protagonist alone and then everyone
/// --levels &lt;levels&gt;      one, or a range such as 1-6; 1-3 if left out
/// --strategy &lt;name&gt;      attack, sensible or random; the three if left out
/// --fights &lt;number&gt;      the fights of each row, up to 10000000; 10000 if left out
/// --max-rounds &lt;number&gt;  the rounds a fight is given; 200 if left out
/// --run-seed &lt;number&gt;    the seed the fights' seeds are drawn from; 1 if left out
/// --seed &lt;number&gt;        runs one fight, the one of this seed, and shows its log
/// </code>
/// <para>
/// Strict, as the game's own command line is: an argument nobody knows, given twice, with no
/// value or with one out of range is an error and never ignored, because a report that had
/// quietly left one out would look like an answer to the question asked.
/// </para>
/// <para>
/// <b><c>--seed</c> is what it is in the game, the seed of a fight.</b> With it the rest has to
/// name one fight, so <c>--fight</c>, <c>--party</c>, one level and <c>--strategy</c> are
/// needed, and what only a report has is refused. Whether the game has such a group, such
/// members or such a level is not known here: <see cref="FightCase.For"/> says.
/// </para>
/// </remarks>
public sealed record SimulatorArguments
{
	public const int DefaultFights = 10_000;

	/// <summary>
	/// The most fights a row takes. Their seeds are held together, and at ten million a share
	/// is already within ±0.03 points.
	/// </summary>
	public const int MostFights = 10_000_000;

	public const int DefaultMaxRounds = 200;
	public const int DefaultRunSeed = 1;

	private const string Source = "command line";

	private static readonly string[] Known = { "--fight", "--world", "--party", "--levels", "--strategy", "--fights", "--max-rounds", "--run-seed", "--seed" };

	private SimulatorArguments()
	{
	}

	/// <summary>The one group to fight, or null for every group.</summary>
	public string Fight { get; private init; }

	public World World { get; private init; } = World.Fantasy;

	/// <summary>The one party to fight with, or null for the protagonist alone and then everyone.</summary>
	public IReadOnlyList<string> Party { get; private init; }

	/// <summary>
	/// The levels, from the lowest. One entry that is null in the Real world, where a level is
	/// an age. They are counted out as they are read, never held: how high they can go is the
	/// game's to say, so a range that goes far past it must stop at the first one there is not.
	/// </summary>
	public IEnumerable<int?> Levels { get; private init; }

	public IReadOnlyList<string> Strategies { get; private init; } = PartyStrategies.Names;

	public int Fights { get; private init; } = DefaultFights;

	public int MaxRounds { get; private init; } = DefaultMaxRounds;

	public int RunSeed { get; private init; } = DefaultRunSeed;

	/// <summary>The seed of the one fight to run, or null for a report.</summary>
	public int? Seed { get; private init; }

	/// <summary>Reads the command line.</summary>
	/// <exception cref="DataFileException">Something in it is wrong. The message says what.</exception>
	public static SimulatorArguments Parse(IReadOnlyList<string> arguments)
	{
		ArgumentNullException.ThrowIfNull(arguments);

		Dictionary<string, string> given = Pairs(arguments);
		World world = given.TryGetValue("--world", out string worldName) ? WorldNamed(worldName) : World.Fantasy;

		if (world == World.Real && given.ContainsKey("--levels"))
			throw Wrong("'--levels' does not go with '--world real', where a character's level is their age");

		if (given.ContainsKey("--seed"))
			CheckOneFight(given, world);

		return new SimulatorArguments
		{
			Fight = given.TryGetValue("--fight", out string group) ? Id("--fight", group) : null,
			World = world,
			Party = given.TryGetValue("--party", out string party) ? party.Split(',').Select(member => Id("--party", member)).ToArray() : null,
			Levels = world == World.Real ? new int?[] { null } : LevelsOf(given.GetValueOrDefault("--levels", "1-3")),
			Strategies = given.TryGetValue("--strategy", out string strategy) ? new[] { StrategyNamed(strategy) } : PartyStrategies.Names,
			Fights = Number(given, "--fights", lowest: 1, highest: MostFights) ?? DefaultFights,
			MaxRounds = Number(given, "--max-rounds", lowest: 1) ?? DefaultMaxRounds,
			RunSeed = Number(given, "--run-seed", lowest: 0) ?? DefaultRunSeed,
			Seed = Number(given, "--seed", lowest: 0)
		};
	}

	/// <summary>The arguments that run one fight again, for <see cref="Parse"/> to read back.</summary>
	public static string ForOneFight(FightCase fightCase, string strategy, int seed, int maxRounds)
	{
		ArgumentNullException.ThrowIfNull(fightCase);

		CombatLineup lineup = fightCase.Lineup;
		var arguments = new List<string>
		{
			$"--fight {lineup.Encounter.Id}",
			$"--world {NameOf(lineup.World)}",
			$"--party {string.Join(",", lineup.MemberIds)}"
		};

		if (fightCase.Level is int level)
			arguments.Add(string.Create(CultureInfo.InvariantCulture, $"--levels {level}"));

		arguments.Add($"--strategy {strategy}");

		// A fight cut short at another limit is not cut at the usual one.
		if (maxRounds != DefaultMaxRounds)
			arguments.Add(string.Create(CultureInfo.InvariantCulture, $"--max-rounds {maxRounds}"));

		arguments.Add(string.Create(CultureInfo.InvariantCulture, $"--seed {seed}"));
		return string.Join(" ", arguments);
	}

	private static Dictionary<string, string> Pairs(IReadOnlyList<string> arguments)
	{
		var given = new Dictionary<string, string>();

		for (int i = 0; i < arguments.Count; i += 2)
		{
			string argument = arguments[i];

			if (!Known.Contains(argument))
				throw Wrong($"unknown argument '{argument}'; the ones the simulator reads are {Listed(Known)}");

			if (i + 1 >= arguments.Count)
				throw Wrong($"'{argument}' needs a value after it");

			if (!given.TryAdd(argument, arguments[i + 1]))
				throw Wrong($"'{argument}' appears twice");
		}

		return given;
	}

	private static void CheckOneFight(Dictionary<string, string> given, World world)
	{
		string[] needed = world == World.Real ? new[] { "--fight", "--party", "--strategy" } : new[] { "--fight", "--party", "--levels", "--strategy" };
		string[] missing = needed.Where(argument => !given.ContainsKey(argument)).ToArray();

		if (missing.Length > 0)
			throw Wrong($"'--seed' runs one fight, so it also needs {Listed(missing)}");

		if (world != World.Real && LevelsOf(given["--levels"]).Skip(1).Any())
			throw Wrong($"'--seed' runs one fight, so it needs one level, and '--levels {given["--levels"]}' is more");

		string[] ofAReport = new[] { "--fights", "--run-seed" }.Where(given.ContainsKey).ToArray();

		if (ofAReport.Length > 0)
			throw Wrong($"'--seed' runs one fight, so {Listed(ofAReport)} {(ofAReport.Length == 1 ? "does" : "do")} not go with it");
	}

	private static string Id(string argument, string value) =>
		EncounterValues.IsId(value) ? value : throw Wrong($"'{value}', in '{argument}', is not an id: lowercase letters, digits and underscores, starting with a letter");

	private static World WorldNamed(string name)
	{
		foreach (World world in Enum.GetValues<World>())
		{
			if (NameOf(world) == name)
				return world;
		}

		throw Wrong($"'{name}' is not a world; the worlds are {Listed(Enum.GetValues<World>().Select(NameOf).ToArray())}");
	}

	private static string NameOf(World world) => world.ToString().ToLowerInvariant();

	private static string StrategyNamed(string name) =>
		PartyStrategies.Names.Contains(name) ? name : throw Wrong($"'{name}' is not a strategy; the strategies are {Listed(PartyStrategies.Names)}");

	private static IEnumerable<int?> LevelsOf(string value)
	{
		string[] ends = value.Split('-');

		if (ends.Length > 2 || !IsNumber(ends[0], 1, out int first) || !IsNumber(ends[^1], 1, out int last) || first > last)
			throw Wrong($"'--levels {value}' is neither a level nor a range of them, such as 3 or 1-6; levels are whole numbers from 1");

		return Enumerable.Range(0, last - first + 1).Select(each => (int?)(first + each));
	}

	private static int? Number(Dictionary<string, string> given, string argument, int lowest, int highest = int.MaxValue)
	{
		if (!given.TryGetValue(argument, out string value))
			return null;

		return IsNumber(value, lowest, out int number) && number <= highest
			? number
			: throw Wrong($"'{argument} {value}' is not a whole number from {lowest} to {highest}");
	}

	// NumberStyles.None takes digits only, so a sign or a number past int.MaxValue fails here.
	private static bool IsNumber(string text, int lowest, out int number) =>
		int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= lowest;

	/// <summary>Names in quotes, with commas and an "and" before the last.</summary>
	private static string Listed(IReadOnlyList<string> names)
	{
		string[] quoted = names.Select(name => $"'{name}'").ToArray();
		return quoted.Length == 1 ? quoted[0] : $"{string.Join(", ", quoted[..^1])} and {quoted[^1]}";
	}

	private static DataFileException Wrong(string problem) => new(Source, "", problem);
}
