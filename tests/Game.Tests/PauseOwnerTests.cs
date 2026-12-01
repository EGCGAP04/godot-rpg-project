using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Requires the <c>Pause</c> autoload to be the only code that writes the scene tree's
/// pause, and to be the first autoload (#107).
/// </summary>
/// <remarks>
/// Writing the pause needs the engine, so this reads every script as text, as
/// <see cref="MenusTests"/> does. Before #107 four places wrote it, each guessing whether
/// the pause was its own, and two of those guesses were wrong (measured headless): a
/// fight that ended behind the debug overlay set the world running behind it, and closing
/// the overlay unpaused a forced conversation that started while it was open.
/// </remarks>
public class PauseOwnerTests
{
	private const string Owner = "Autoloads/Pause.cs";

	/// <summary>
	/// An assignment to a <c>Paused</c> property, which is how C# writes the tree's pause,
	/// or a write of it by name, which would get round the first.
	/// </summary>
	private static readonly Regex[] Writes =
	{
		new(@"\.Paused\s*=(?!=)", RegexOptions.Compiled),
		new(@"\bSet(Deferred)?\s*\(\s*(SceneTree\.PropertyName\.Paused|""paused"")", RegexOptions.Compiled)
	};

	/// <summary>Scripts that paused the tree before #107, which the search has to read, or it is broken.</summary>
	private static readonly string[] FormerWriters = { "Main.cs", "Debug/DebugTools.cs" };

	/// <summary>Every script under <c>Game/</c>, by its path there, with its text.</summary>
	private static Dictionary<string, string> Scripts()
	{
		var scripts = new Dictionary<string, string>();

		foreach (string path in Directory.EnumerateFiles(ProjectFiles.GameDirectory, "*.cs", SearchOption.AllDirectories))
		{
			string name = Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/');

			if (!name.StartsWith(".godot/"))
				scripts.Add(name, File.ReadAllText(path));
		}

		Assert.Subset(scripts.Keys.ToHashSet(), FormerWriters.Append(Owner).ToHashSet());
		return scripts;
	}

	/// <summary>Each line of the text that writes the pause, as <c>file:line</c>.</summary>
	private static IEnumerable<string> WritesIn(string name, string text)
	{
		string[] lines = text.Split('\n');

		for (int i = 0; i < lines.Length; i++)
		{
			if (Writes.Any(write => write.IsMatch(lines[i])))
				yield return $"{name}:{i + 1}";
		}
	}

	[Theory]
	[InlineData("\t\tGetTree().Paused = true;")]
	[InlineData("tree.Paused=false;")]
	[InlineData("GetTree().Set(SceneTree.PropertyName.Paused, true);")]
	[InlineData("GetTree().SetDeferred(\"paused\", false);")]
	public void TheSearch_FindsAWrite(string line)
	{
		Assert.Single(WritesIn("Sample.cs", line));
	}

	[Theory]
	[InlineData("if (GetTree().Paused == false)")]
	[InlineData("bool paused = GetTree().Paused;")]
	[InlineData("public bool IsPaused => _reasons.IsPaused;")]
	public void TheSearch_LeavesAReadAlone(string line)
	{
		Assert.Empty(WritesIn("Sample.cs", line));
	}

	[Fact]
	public void ThePauseAutoload_WritesThePause()
	{
		// Without its own writes, a search that finds nothing would pass as a project that obeys.
		Assert.NotEmpty(WritesIn(Owner, Scripts()[Owner]));
	}

	[Fact]
	public void NoOtherScript_WritesThePause()
	{
		string[] others = Scripts()
			.Where(script => script.Key != Owner)
			.SelectMany(script => WritesIn(script.Key, script.Value))
			.ToArray();

		Assert.True(others.Length == 0, $"Only {Owner} may write the tree's pause; add or remove a PauseReason through it instead. Found: {string.Join(", ", others)}");
	}

	[Fact]
	public void ThePauseAutoload_IsTheFirstAutoload()
	{
		// Autoloads enter the tree in the order they are listed, and DebugTools, among them,
		// pauses for its overlay.
		string[] lines = ProjectFiles.ReadText("project.godot").Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
		int section = Array.IndexOf(lines, "[autoload]");
		Assert.True(section >= 0, "project.godot has no [autoload] section.");

		string first = lines.Skip(section + 1).First(line => line.Length > 0);

		Assert.Equal($"Pause=\"*res://{Owner}\"", first);
	}
}
