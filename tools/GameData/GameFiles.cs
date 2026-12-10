using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>
/// Finds the Godot project's own files from inside a build's output, which is deep under
/// <c>tests/</c> or <c>tools/</c>, by walking up until a folder holds
/// <c>Game/project.godot</c>.
/// </summary>
public static class GameFiles
{
	/// <summary>The project's <c>Game/</c> folder: what the game calls <c>res://</c>.</summary>
	public static string GameDirectory { get; } = FindGameDirectory();

	/// <summary>Reads a file by its path inside <c>Game/</c>, one folder per argument.</summary>
	public static string ReadText(params string[] pathInsideGame) =>
		File.ReadAllText(Path.Combine(GameDirectory, Path.Combine(pathInsideGame)));

	/// <summary>
	/// Every file whose name matches <paramref name="pattern"/>, with its text, by its path
	/// inside <c>Game/</c> with forward slashes. In a fixed order, and without Godot's own
	/// <c>.godot/</c>.
	/// </summary>
	public static Dictionary<string, string> Find(string pattern) =>
		Directory.EnumerateFiles(GameDirectory, pattern, SearchOption.AllDirectories)
			.Select(path => (File: InsideGame(path), Path: path))
			.Where(file => !file.File.StartsWith(".godot/", StringComparison.Ordinal))
			.OrderBy(file => file.File, StringComparer.Ordinal)
			.ToDictionary(file => file.File, file => File.ReadAllText(file.Path));

	/// <summary>Every <c>.tres</c> of one of the game's resource classes, such as <c>SkillData</c>, as <see cref="Find"/> gives them.</summary>
	public static Dictionary<string, string> Resources(string scriptClass) => ResourcesAmong(Find("*.tres"), scriptClass);

	/// <summary>The files of <paramref name="files"/> that are of one of the game's resource classes.</summary>
	public static Dictionary<string, string> ResourcesAmong(IReadOnlyDictionary<string, string> files, string scriptClass) =>
		files
			.Where(file => file.Value.Contains($"script_class=\"{scriptClass}\"", StringComparison.Ordinal))
			.ToDictionary(file => file.Key, file => file.Value);

	/// <summary>A path as the game names it: inside <c>Game/</c>, with forward slashes.</summary>
	public static string InsideGame(string path) => Path.GetRelativePath(GameDirectory, path).Replace('\\', '/');

	private static string FindGameDirectory()
	{
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
		{
			string game = Path.Combine(directory.FullName, "Game");

			if (File.Exists(Path.Combine(game, "project.godot")))
				return game;
		}

		throw new DirectoryNotFoundException($"No Game/project.godot in any folder above {AppContext.BaseDirectory}.");
	}
}
