using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GodotRPGProject.Tests;

/// <summary>
/// The Godot project's own files a test reads, beyond the resources that
/// <see cref="GameFiles"/> finds for the tools too.
/// </summary>
public static class ProjectFiles
{
	/// <summary>The project's <c>Game/</c> folder: what the game calls <c>res://</c>.</summary>
	public static string GameDirectory => GameFiles.GameDirectory;

	/// <summary>Reads a file by its path inside <c>Game/</c>, one folder per argument.</summary>
	public static string ReadText(params string[] pathInsideGame) =>
		GameFiles.ReadText(pathInsideGame);

	/// <summary>
	/// Every conversation file under <c>Dialogue/Conversations/</c>, in a fixed order. Fails
	/// when the folder is missing, so a wrong path cannot pass as a project with nothing in it.
	/// </summary>
	public static ConversationFile[] ConversationFiles()
	{
		string folder = Path.Combine(GameDirectory, "Dialogue", "Conversations");

		if (!Directory.Exists(folder))
			throw new DirectoryNotFoundException($"There is no conversations folder at {folder}.");

		return Find(folder, "*.json").Select(path => new ConversationFile(GameFiles.InsideGame(path), File.ReadAllText(path))).ToArray();
	}

	/// <summary>
	/// Every debug preset under <c>Debug/Presets/</c>, by file name, in a fixed order. Fails
	/// when the folder is missing, for the same reason as <see cref="ConversationFiles"/>.
	/// </summary>
	public static (string Name, string Json)[] PresetFiles()
	{
		string folder = Path.Combine(GameDirectory, "Debug", "Presets");

		if (!Directory.Exists(folder))
			throw new DirectoryNotFoundException($"There is no presets folder at {folder}.");

		return Find(folder, "*.json").Select(path => (Path.GetFileName(path), File.ReadAllText(path))).ToArray();
	}

	/// <summary>Every translation table file in <c>Game/</c>, in a fixed order.</summary>
	public static TranslationFile[] TranslationFiles() =>
		Find(GameDirectory, "*.po").Select(path => new TranslationFile(GameFiles.InsideGame(path), File.ReadAllText(path))).ToArray();

	private static IEnumerable<string> Find(string folder, string pattern) =>
		Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories)
			.Where(path => !GameFiles.InsideGame(path).StartsWith(".godot/"))
			.OrderBy(path => path, StringComparer.Ordinal);
}
