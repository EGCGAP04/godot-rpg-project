using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Checks every flag the game's code names against the catalogue. The enemies' ids, which
/// the registry's history of fights records, are <see cref="EnemyDataTests"/>'s.
/// </summary>
/// <remarks>
/// The flag search is textual, like <see cref="GameKeysTests"/>, but it looks for calls
/// such as <c>SetFlag("world.fantasy_closed", true)</c> rather than for any string that
/// starts like a flag: <c>world.</c> is both a group of flags and the prefix of the
/// worlds' names in the translation tables. A name built at run time is invisible to it,
/// and so are the fight counters, <see cref="DecisionState.Wins"/>,
/// <see cref="DecisionState.Losses"/> and <see cref="DecisionState.Escapes"/>, which
/// <see cref="DecisionStateTests.New_WorksWithTheProjectCatalogue"/> covers. Reading
/// constants would not help: a constant may just as well hold a translation key.
/// </remarks>
public class GameFlagsTests
{
	/// <summary>
	/// A call that names a flag, with the method in group 1 and the name in group 2.
	/// <see cref="GameKeysTests"/> uses it too, to skip those names.
	/// </summary>
	public static readonly Regex FlagCall = new("\\b(GetFlag|GetCounter|SetFlag|AddToCounter)\\(\\s*\"([^\"]+)\"");

	private static IEnumerable<string> GameFiles(string extension) =>
		Directory.EnumerateFiles(ProjectFiles.GameDirectory, $"*{extension}", SearchOption.AllDirectories)
			.Where(path => !Path.GetRelativePath(ProjectFiles.GameDirectory, path).StartsWith(".godot"))
			.OrderBy(path => path, StringComparer.Ordinal);

	[Fact]
	public void EveryFlagTheCodeNames_IsDeclaredWithItsType()
	{
		FlagCatalogue catalogue = FlagCatalogue.Read(ProjectFiles.ReadText("Decisions", "flags.json"));
		var problems = new List<string>();
		var searched = new List<string>();

		foreach (string path in GameFiles(".cs"))
		{
			searched.Add(Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/'));
			string[] lines = File.ReadAllLines(path);

			for (int i = 0; i < lines.Length; i++)
			{
				foreach (Match match in FlagCall.Matches(lines[i]))
				{
					string method = match.Groups[1].Value;
					string name = match.Groups[2].Value;
					FlagType needed = method is "GetFlag" or "SetFlag" ? FlagType.Bool : FlagType.Counter;
					string problem = FlagUses.Problem(catalogue, name, needed, inEffect: method is "SetFlag" or "AddToCounter");

					if (problem != null)
						problems.Add($"{Path.GetRelativePath(ProjectFiles.GameDirectory, path)}:{i + 1}: {method}: {problem}.");
				}
			}
		}

		// No code names a flag yet: the demo's flags are set by its conversations. So the
		// search cannot be required to find a call. Instead it must have read the code that
		// would hold one, and the pattern must match the shape of a call, or a broken
		// search would pass as a clean game.
		Assert.Contains("Main.cs", searched);
		Assert.Contains("Autoloads/DecisionRegistry.cs", searched);
		Assert.Equal("world.fantasy_closed", FlagCall.Match("state.SetFlag(\"world.fantasy_closed\", true);").Groups[2].Value);
		Assert.Empty(problems);
	}
}
