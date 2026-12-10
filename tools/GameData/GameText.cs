using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.GameData;

/// <summary>The game's text in one language, from its own translation tables.</summary>
/// <remarks>
/// A key with no text is given back as it is, which is what Godot shows on screen: a missing
/// one, an empty one, and one marked fuzzy.
/// </remarks>
public sealed class GameText
{
	private readonly Dictionary<string, string> _byKey;

	private GameText(Dictionary<string, string> byKey)
	{
		_byKey = byKey;
	}

	/// <summary>Reads every table of a language, such as <c>en</c>.</summary>
	/// <exception cref="DataFileException">A table is malformed.</exception>
	public static GameText Load(string locale) => From(GameFiles.Find($"*.{locale}.po"));

	/// <summary>Reads the text of some <c>.po</c> files, by their path inside <c>Game/</c>.</summary>
	/// <exception cref="DataFileException">A table is malformed.</exception>
	public static GameText From(IReadOnlyDictionary<string, string> files)
	{
		ArgumentNullException.ThrowIfNull(files);

		return new GameText(files
			.SelectMany(file => TranslationTableReader.Read(file.Key, file.Value).Entries)
			.Where(entry => !entry.IsFuzzy && entry.Text.Length > 0)
			.ToDictionary(entry => entry.Key, entry => entry.Text));
	}

	/// <summary>A key's text, or the key itself when it has none.</summary>
	public string Of(string key) => _byKey.GetValueOrDefault(key, key);
}
