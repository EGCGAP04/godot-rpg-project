using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Requires every reference between the project's files to be right both ways it is written:
/// the path names a file there is, and the uid is that file's.
/// </summary>
/// <remarks>
/// <b>Godot loads a reference by its uid first, and by its path only when it knows no such
/// uid.</b> So a uid that is another file's loads that file, in silence, while everything that
/// reads the project as text follows the path. With the strong enemy's uid on a group's
/// reference to the weak one, the game fought the strong one and every test passed (#130).
/// </remarks>
public class ProjectReferencesTests
{
	/// <summary>Every scene and resource of the project, with its text, by its path inside <c>Game/</c>.</summary>
	private static Dictionary<string, string> ScenesAndResources() =>
		GameFiles.Find("*.tscn").Concat(GameFiles.Find("*.tres")).ToDictionary(file => file.Key, file => file.Value);

	/// <summary>
	/// The uid of every file that has one, by its path inside <c>Game/</c>. A scene and a
	/// resource write theirs in their heading; a script keeps it in the <c>.uid</c> beside it,
	/// and an imported file, such as an image, in its <c>.import</c>.
	/// </summary>
	private static Dictionary<string, string> Uids()
	{
		var uids = new Dictionary<string, string>();

		foreach ((string file, string text) in ScenesAndResources())
		{
			if (ResourceText.OwnUid(text) is string own)
				uids.Add(file, own);
		}

		foreach ((string file, string text) in GameFiles.Find("*.uid"))
			uids.Add(file[..^".uid".Length], text.Trim());

		foreach ((string file, string text) in GameFiles.Find("*.import"))
			uids.Add(file[..^".import".Length], Regex.Match(text, "^uid=\"(.+)\"\r?$", RegexOptions.Multiline).Groups[1].Value);

		return uids;
	}

	/// <summary>What is wrong with the references of a scene or a resource.</summary>
	/// <param name="exists">Whether there is a file at a path inside <c>Game/</c>.</param>
	private static List<string> Problems(string text, IReadOnlyDictionary<string, string> uids, Func<string, bool> exists)
	{
		var problems = new List<string>();

		foreach (ResourceSection reference in References(text))
		{
			string file = ResourceText.PathInsideGame(reference);

			if (!exists(file))
				problems.Add($"it names {reference.Attributes.GetValueOrDefault("path")}, and there is no such file.");
			else if (ResourceText.UidProblem(reference, file, uids.GetValueOrDefault(file), "it") is string problem)
				problems.Add(problem);
		}

		return problems;
	}

	private static IEnumerable<ResourceSection> References(string text) =>
		ResourceText.Sections(text).Where(section => section.Kind == "ext_resource");

	[Fact]
	public void EveryReference_NamesAFileThereIs_ByTheUidItHas()
	{
		Dictionary<string, string> files = ScenesAndResources();
		Dictionary<string, string> uids = Uids();

		string[] problems = files
			.SelectMany(file => Problems(file.Value, uids, path => File.Exists(Path.Combine(ProjectFiles.GameDirectory, path))).Select(problem => $"{file.Key}: {problem}"))
			.ToArray();

		// One of each kind, so a broken search cannot pass as a project with nothing wrong: a
		// scene that names a script, a scene and an image, and a resource that names another.
		string[] named = files.SelectMany(file => References(file.Value).Select(reference => $"{file.Key} -> {ResourceText.PathInsideGame(reference)}")).ToArray();

		Assert.Contains("main.tscn -> Main.cs", named);
		Assert.Contains("main.tscn -> Player/player.tscn", named);
		Assert.Contains("Enemy/Encounters/demo_patrol.tres -> Enemy/weak_enemy.tres", named);
		Assert.Contains("Characters/roster.tres -> Characters/demo_hero.tres", named);
		Assert.Contains(named, each => each.EndsWith(".png", StringComparison.Ordinal));
		Assert.Empty(problems);
	}

	[Fact]
	public void NoTwoFiles_HaveTheSameUid()
	{
		// A file copied outside the editor keeps the uid of the one it came from, and then
		// which of the two Godot loads is chance.
		string[] shared = Uids()
			.GroupBy(file => file.Value, file => file.Key)
			.Where(group => group.Count() > 1)
			.Select(group => $"{group.Key}: {string.Join(", ", group)}")
			.ToArray();

		Assert.Empty(shared);
	}

	[Fact]
	public void TheMainScene_IsNamedByItsUid()
	{
		string scene = Regex.Match(ProjectFiles.ReadText("project.godot"), "^run/main_scene=\"(.+)\"\r?$", RegexOptions.Multiline).Groups[1].Value;

		Assert.Equal(Uids()["main.tscn"], scene);
	}

	// --- The search itself, on files written here ---

	private static readonly Dictionary<string, string> TwoFiles = new() { ["Enemy/weak.tres"] = "uid://weak", ["Enemy/strong.tres"] = "uid://strong" };

	private static List<string> ProblemsOf(string reference) =>
		Problems($"[gd_scene format=3]\n\n{reference}\n\n[node name=\"World\" type=\"Node2D\"]\n", TwoFiles, file => TwoFiles.ContainsKey(file) || file == "Enemy/new.tres");

	[Theory]
	[InlineData("[ext_resource type=\"Resource\" uid=\"uid://weak\" path=\"res://Enemy/weak.tres\" id=\"1\"]")]
	[InlineData("[ext_resource type=\"Resource\" path=\"res://Enemy/new.tres\" id=\"1\"]")]
	public void AGoodReference_HasNoProblems_NorDoesOneToAFileWithNoUidYet(string reference)
	{
		Assert.Empty(ProblemsOf(reference));
	}

	[Theory]
	[InlineData("[ext_resource type=\"Resource\" uid=\"uid://strong\" path=\"res://Enemy/weak.tres\" id=\"1\"]", "it names Enemy/weak.tres as uid://strong, and that file's uid is uid://weak.")]
	[InlineData("[ext_resource type=\"Resource\" path=\"res://Enemy/weak.tres\" id=\"1\"]", "it names Enemy/weak.tres with no uid, and that file's uid is uid://weak.")]
	[InlineData("[ext_resource type=\"Resource\" uid=\"uid://new\" path=\"res://Enemy/new.tres\" id=\"1\"]", "it names Enemy/new.tres as uid://new, and that file has no uid yet.")]
	[InlineData("[ext_resource type=\"Resource\" uid=\"uid://weak\" path=\"res://Enemy/gone.tres\" id=\"1\"]", "it names res://Enemy/gone.tres, and there is no such file.")]
	public void AWrongReference_IsReported(string reference, string expected)
	{
		Assert.Equal(expected, Assert.Single(ProblemsOf(reference)));
	}
}
