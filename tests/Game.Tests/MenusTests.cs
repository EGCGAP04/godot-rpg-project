using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Requires every menu to read its input the way #117 and #120 settled: its stick sees
/// every event before the debug overlay's guard, and Godot's own navigation never sees one
/// while the menu acts.
/// </summary>
/// <remarks>
/// A menu is a script that keeps a <see cref="StickPresses"/>. What it does with Godot's
/// input needs the engine, so this reads the menu's <c>_Input</c> as text, as
/// <c>GameFlagsTests</c> reads the calls that name a flag: the order of three things in
/// it is the rule. Measured in #120: with the guard first, a release behind the overlay
/// was never seen; without the call to <see cref="MenuInput"/>, one push of the stick moved
/// the combat screen two steps; and with that call before the guard, the overlay would
/// lose Godot's navigation, which is how it moves its own focus.
/// </remarks>
public class MenusTests
{
	private const string Guard = "DebugTools.Instance?.IsOpen == true";
	private const string StickRead = "_stick.Pressed(";
	private const string KeepFromGodot = "MenuInput.IsGodotNavigation(@event)";

	/// <summary>A field that keeps a stick's presses, however it is built.</summary>
	private static readonly Regex StickField = new(@"\bStickPresses\s+_\w+\s*=", RegexOptions.Compiled);

	/// <summary>The menus there are today, which the search has to find, or it is broken.</summary>
	private static readonly string[] KnownMenus = { "Combat/CombatScreen.cs", "UI/StatusScreen.cs", "UI/DialogueBox.cs" };

	/// <summary>
	/// Every script under <c>Game/</c> that keeps a stick's presses, with its <c>_Input</c>.
	/// Fails when it misses a menu there is today, so a broken search cannot pass as menus
	/// that follow the rule.
	/// </summary>
	private static Dictionary<string, string> Menus()
	{
		var menus = new Dictionary<string, string>();

		foreach (string path in Directory.EnumerateFiles(ProjectFiles.GameDirectory, "*.cs", SearchOption.AllDirectories))
		{
			string name = Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/');

			if (name.StartsWith(".godot/"))
				continue;

			string text = File.ReadAllText(path);

			if (StickField.IsMatch(text))
				menus.Add(name, InputMethodOf(name, text));
		}

		Assert.Subset(menus.Keys.ToHashSet(), KnownMenus.ToHashSet());
		return menus;
	}

	/// <summary>The body of the script's <c>_Input</c>, up to the brace that closes it.</summary>
	private static string InputMethodOf(string name, string text)
	{
		int start = text.IndexOf("public override void _Input(InputEvent @event)", StringComparison.Ordinal);

		if (start < 0)
			throw new InvalidDataException($"{name} keeps a StickPresses but has no _Input.");

		int end = text.IndexOf("\n\t}\n", start, StringComparison.Ordinal);

		if (end < 0)
			throw new InvalidDataException($"{name}: the end of _Input was not found.");

		return text[start..end];
	}

	[Fact]
	public void EveryMenu_HandsEveryEventToItsStick_BeforeTheOverlaysGuard()
	{
		Assert.All(Menus(), menu =>
		{
			int guard = menu.Value.IndexOf(Guard, StringComparison.Ordinal);
			int lastRead = menu.Value.LastIndexOf(StickRead, StringComparison.Ordinal);

			Assert.True(guard >= 0, $"{menu.Key}: its _Input has no debug overlay's guard.");
			Assert.True(lastRead >= 0, $"{menu.Key}: its _Input reads no direction through its stick.");
			Assert.True(lastRead < guard, $"{menu.Key}: a direction is read after the overlay's guard, so a release behind the overlay is never seen.");
		});
	}

	[Fact]
	public void EveryMenu_KeepsGodotsNavigation_AfterTheOverlaysGuard()
	{
		Assert.All(Menus(), menu =>
		{
			int guard = menu.Value.IndexOf(Guard, StringComparison.Ordinal);
			int keep = menu.Value.IndexOf(KeepFromGodot, StringComparison.Ordinal);

			Assert.True(keep >= 0, $"{menu.Key}: its _Input lets Godot's own navigation through.");
			Assert.True(keep > guard, $"{menu.Key}: it keeps Godot's navigation before the overlay's guard, so the overlay would lose it.");
		});
	}

	/// <summary>
	/// The box outlives its conversation by the rest of the frame. A press it let through
	/// then reached the character in front of the player, who started it again (measured
	/// headless in #130).
	/// </summary>
	[Fact]
	public void TheDialogueBox_KeepsEveryPress_OnceTheConversationIsOver()
	{
		string input = Menus()["UI/DialogueBox.cs"];
		Match end = Regex.Match(input, @"if \(_runner\.Step == DialogueStep\.End\)\s*\{\s*GetViewport\(\)\.SetInputAsHandled\(\);\s*return;\s*\}");

		Assert.True(end.Success, "The box does not keep the presses that reach it once the conversation is over.");
		Assert.True(end.Index > input.IndexOf(Guard, StringComparison.Ordinal), "The box keeps those presses before the overlay's guard, so the overlay would lose them.");
		Assert.Single(Regex.Matches(input, @"DialogueStep\.End"));
	}
}
