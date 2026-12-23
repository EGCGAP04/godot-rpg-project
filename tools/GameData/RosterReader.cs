using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GodotRPGProject.GameData;

/// <summary>What a roster file lists, as paths inside <c>Game/</c>, and the reasons it is not a roster.</summary>
public sealed record RosterListing(string Protagonist, IReadOnlyList<string> Others, IReadOnlyList<string> Problems);

/// <summary>
/// Reads <c>Characters/roster.tres</c>: which character files it names and in which role, and
/// the <see cref="CharacterRosterValues"/> it stands for with them.
/// </summary>
public static class RosterReader
{
	/// <summary>The character files a roster names, and in which role.</summary>
	public static RosterListing ReadListing(string text)
	{
		var problems = new List<string>();
		List<ResourceSection> sections = ResourceText.Sections(text);
		ResourceSection resource = ResourceText.Resource(sections, out string missing);

		if (resource == null)
			return new RosterListing(null, Array.Empty<string>(), new[] { missing });

		Dictionary<string, string> paths = sections
			.Where(section => section.Kind == "ext_resource")
			.ToDictionary(section => section.Attributes.GetValueOrDefault("id", ""), section => section.Attributes.GetValueOrDefault("path", ""));

		string script = Regex.Match(resource.Values.GetValueOrDefault("script", ""), "^ExtResource\\(\"(.+)\"\\)$").Groups[1].Value;

		if (paths.GetValueOrDefault(script) != "res://Characters/CharacterRoster.cs")
			problems.Add("the resource is not a CharacterRoster.");

		string PathOf(string id, string role)
		{
			if (paths.TryGetValue(id, out string path))
				return path.Replace("res://", "");

			problems.Add($"{role} points at '{id}', which the file does not declare.");
			return null;
		}

		Match protagonist = Regex.Match(resource.Values.GetValueOrDefault("Protagonist", ""), "^ExtResource\\(\"(.+)\"\\)$");
		string protagonistPath = null;

		if (protagonist.Success)
			protagonistPath = PathOf(protagonist.Groups[1].Value, "the protagonist");
		else
			problems.Add("no protagonist.");

		var others = new List<string>();

		// The editor writes the array's type before the list, and how it writes the type
		// has changed between versions; only the list matters here.
		Match list = Regex.Match(resource.Values.GetValueOrDefault("Others", ""), @"^Array\[.*?\]\(\[(.*)\]\)$");

		if (resource.Values.ContainsKey("Others") && !list.Success)
			problems.Add($"the others are '{resource.Values["Others"]}', not a list.");

		foreach (string entry in ResourceText.SplitEntries(list.Groups[1].Value))
		{
			Match reference = Regex.Match(entry, "^ExtResource\\(\"(.+)\"\\)$");

			if (!reference.Success)
				problems.Add($"the others hold '{entry}', which is not a character's file.");
			else if (PathOf(reference.Groups[1].Value, "an entry of the others") is string path)
				others.Add(path);
		}

		return new RosterListing(protagonistPath, others, problems);
	}

	/// <summary>
	/// What is wrong with a listing, given the character files there are: what it already said
	/// of itself, a file that is not a character's, one listed twice and one left out.
	/// </summary>
	public static List<string> Problems(RosterListing listing, IReadOnlyCollection<string> characterFiles)
	{
		var problems = new List<string>(listing.Problems);
		List<string> listed = listing.Others.Prepend(listing.Protagonist).Where(path => path != null).ToList();

		foreach (string path in listed.Distinct().Where(path => !characterFiles.Contains(path)))
			problems.Add($"{path} is listed, and is not a character's file.");

		foreach (string path in listed.GroupBy(path => path).Where(group => group.Count() > 1).Select(group => group.Key))
			problems.Add($"{path} is listed more than once.");

		foreach (string path in characterFiles.Where(path => !listed.Contains(path)).OrderBy(path => path, StringComparer.Ordinal))
			problems.Add($"{path} is a character's file, and the roster does not list it.");

		return problems;
	}

	/// <summary>The roster a file stands for, or the reasons it is not one.</summary>
	/// <param name="characterFiles">Every character's file, by its path inside <c>Game/</c>: the roster lists them all.</param>
	/// <param name="skillFiles">The skill files those characters may name, by the same.</param>
	public static (CharacterRosterValues Roster, List<string> Problems) Read(string text, IReadOnlyDictionary<string, string> characterFiles, IReadOnlyDictionary<string, string> skillFiles)
	{
		RosterListing listing = ReadListing(text);
		List<string> problems = Problems(listing, characterFiles.Keys.ToList());

		foreach (ResourceSection reference in ResourceText.Sections(text).Where(section => section.Kind == "ext_resource"))
		{
			string file = ResourceText.PathInsideGame(reference);

			if (characterFiles.TryGetValue(file, out string character) && ResourceText.UidProblem(reference, file, ResourceText.OwnUid(character), "it") is string problem)
				problems.Add(problem);
		}

		if (problems.Count > 0)
			return (null, problems);

		var characters = new List<CharacterValues>();

		foreach (string path in listing.Others.Prepend(listing.Protagonist))
		{
			(CharacterValues character, List<string> found) = CharacterReader.Read(characterFiles[path], skillFiles);

			if (character == null)
				problems.Add($"its character {path} is not one: {string.Join(" ", found)}");
			else
				characters.Add(character);
		}

		if (problems.Count > 0)
			return (null, problems);

		try
		{
			return (new CharacterRosterValues(characters[0], characters.Skip(1)), problems);
		}
		catch (ArgumentException exception)
		{
			problems.Add(exception.Message);
			return (null, problems);
		}
	}
}
