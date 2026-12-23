using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace GodotRPGProject.GameData;

/// <summary>One <c>[heading]</c> of a <c>.tres</c> with the <c>name = value</c> lines under it.</summary>
public sealed record ResourceSection(string Kind, IReadOnlyDictionary<string, string> Attributes, IReadOnlyDictionary<string, string> Values)
{
	/// <summary>
	/// The lines that set a property of the resource: every one but its script and the
	/// metadata the editor adds.
	/// </summary>
	public IEnumerable<KeyValuePair<string, string>> Properties =>
		Values.Where(pair => pair.Key != "script" && !pair.Key.StartsWith("metadata/", StringComparison.Ordinal));

	/// <summary>What a property written between quotes holds. Empty when it is not written, or not as text.</summary>
	public string Text(string name) => Regex.Match(Values.GetValueOrDefault(name, ""), "^\"(.*)\"$").Groups[1].Value;
}

/// <summary>
/// Reads a Godot resource file as the text it is: its sections, and what each kind of
/// value in one refers to. Everything in this folder is built on it.
/// </summary>
/// <remarks>
/// <para>
/// The classes of the game's resources are Godot types, which cannot be loaded without the
/// engine. So each reader here rebuilds the plain value a file stands for, through the same
/// checks the game applies, and answers with that value or with every reason there is none.
/// The unit tests and the tools share them, so a file means the same to both.
/// </para>
/// <para>
/// <b>A number a file does not write is 0, as in the game:</b> the editor leaves out every
/// value equal to its default. A name Godot does not know is the mistake that hides: Godot
/// ignores the line. So each reader refuses a property its resource does not export, and a
/// test keeps each list of properties equal to what the resource's source exports.
/// </para>
/// </remarks>
public static class ResourceText
{
	/// <summary>The sections of a <c>.tres</c> or a <c>.tscn</c>, in the order the file writes them.</summary>
	public static List<ResourceSection> Sections(string text)
	{
		var sections = new List<ResourceSection>();
		Dictionary<string, string> values = null;

		foreach (string line in text.Split('\n').Select(line => line.TrimEnd('\r')))
		{
			Match heading = Regex.Match(line, @"^\[(\w+)(.*)\]$");

			if (heading.Success)
			{
				values = new Dictionary<string, string>();
				Dictionary<string, string> attributes = Regex.Matches(heading.Groups[2].Value, "(\\w+)=\"([^\"]*)\"")
					.ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
				sections.Add(new ResourceSection(heading.Groups[1].Value, attributes, values));
				continue;
			}

			Match value = Regex.Match(line, @"^([\w/]+) = (.*)$");

			if (value.Success && values != null)
				values.Add(value.Groups[1].Value, value.Groups[2].Value);
		}

		return sections;
	}

	/// <summary>
	/// The <c>[resource]</c> section, which holds the resource the file is, or null with the
	/// reason in <paramref name="problem"/>. A file has one: a second is what a badly solved
	/// merge leaves.
	/// </summary>
	internal static ResourceSection Resource(List<ResourceSection> sections, out string problem)
	{
		ResourceSection[] found = sections.Where(section => section.Kind == "resource").ToArray();

		problem = found.Length switch
		{
			0 => "no [resource] section.",
			1 => null,
			_ => $"it has {found.Length} [resource] sections, and a file holds one resource."
		};

		return problem == null ? found[0] : null;
	}

	/// <summary>The id a file gives the script at <paramref name="path"/>, or null when it does not use it.</summary>
	internal static string ScriptId(List<ResourceSection> sections, string path) =>
		sections
			.Where(section => section.Kind == "ext_resource" && section.Attributes.GetValueOrDefault("path") == path)
			.Select(section => section.Attributes.GetValueOrDefault("id"))
			.FirstOrDefault();

	/// <summary>The sub-resource <c>SubResource("…")</c> names, or null when it names none of the file's.</summary>
	internal static ResourceSection SubResource(List<ResourceSection> sections, string reference) =>
		Referenced(sections, reference, "SubResource", "sub_resource");

	/// <summary>The other file <c>ExtResource("…")</c> names, as the section that declares it, or null.</summary>
	internal static ResourceSection ExtResource(List<ResourceSection> sections, string reference) =>
		Referenced(sections, reference, "ExtResource", "ext_resource");

	private static ResourceSection Referenced(List<ResourceSection> sections, string reference, string call, string kind)
	{
		Match match = Regex.Match(reference ?? "", $@"^{call}\(""([^""]+)""\)$");

		return match.Success
			? sections.FirstOrDefault(section => section.Kind == kind && section.Attributes.GetValueOrDefault("id") == match.Groups[1].Value)
			: null;
	}

	/// <summary>The path inside <c>Game/</c> of the file a section declares, or empty.</summary>
	internal static string PathInsideGame(ResourceSection declaration)
	{
		string path = declaration?.Attributes.GetValueOrDefault("path") ?? "";
		return path.StartsWith("res://", StringComparison.Ordinal) ? path["res://".Length..] : "";
	}

	/// <summary>
	/// The entries of a list such as <c>Array[ExtResource("2_item")]([…])</c> whose type is the
	/// script at <paramref name="scriptPath"/>. A list the file leaves out
	/// (<paramref name="written"/> is null) has none. One that is not of that type has none
	/// either, and says so in <paramref name="problems"/>, starting with <paramref name="what"/>.
	/// </summary>
	/// <param name="what">The list with its verb, such as "its effects are".</param>
	internal static string[] ListEntries(List<ResourceSection> sections, string written, string scriptPath, string what, List<string> problems)
	{
		if (written == null)
			return Array.Empty<string>();

		string script = ScriptId(sections, scriptPath);
		Match list = Regex.Match(written, @"^Array\[ExtResource\(""([^""]+)""\)\]\(\[(.*)\]\)$");

		if (!list.Success || script == null || list.Groups[1].Value != script)
		{
			problems.Add($"{what} '{written}', not a list of {Path.GetFileNameWithoutExtension(scriptPath)}.");
			return Array.Empty<string>();
		}

		return SplitEntries(list.Groups[2].Value);
	}

	/// <summary>The entries between the brackets of a list.</summary>
	internal static string[] SplitEntries(string entries) =>
		entries.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

	/// <summary>
	/// The text of the file a reference such as <c>ExtResource("4_spark")</c> names, among
	/// <paramref name="files"/>, or null after saying in <paramref name="problems"/> why there
	/// is none, starting with <paramref name="what"/>.
	/// </summary>
	/// <param name="files">The files it may name, by their path inside <c>Game/</c>.</param>
	/// <param name="kind">What those files are, such as "a skill file".</param>
	internal static (string File, string Text)? ReferencedFile(List<ResourceSection> sections, string reference, IReadOnlyDictionary<string, string> files, string what, string kind, List<string> problems)
	{
		ResourceSection target = ExtResource(sections, reference);
		string file = PathInsideGame(target);

		if (target == null || !files.TryGetValue(file, out string text))
		{
			problems.Add($"{what}, '{reference}', is not {kind} of the game.");
			return null;
		}

		if (UidProblem(target, file, OwnUid(text), what) is string problem)
		{
			problems.Add(problem);
			return null;
		}

		return (file, text);
	}

	/// <summary>The uid a <c>.tres</c> or a <c>.tscn</c> gives itself in its heading, or null.</summary>
	internal static string OwnUid(string text) =>
		Sections(text).FirstOrDefault(section => section.Kind is "gd_resource" or "gd_scene")?.Attributes.GetValueOrDefault("uid");

	/// <summary>
	/// What is wrong with the uid a reference carries, starting with <paramref name="what"/>,
	/// or null when it is right.
	/// </summary>
	/// <param name="own">The uid of the file it names, or null when that file has none.</param>
	/// <remarks>
	/// A reference carries a uid exactly when the file it names has one, and then that same
	/// uid. One that is another file's would load that file, whatever the path says; one
	/// missing where the file has a uid was written by hand, since the editor writes it on
	/// every reference it saves. A file written by hand has no uid until the editor saves it,
	/// and then the references to it are named by their path alone.
	/// </remarks>
	internal static string UidProblem(ResourceSection reference, string file, string own, string what)
	{
		string given = reference.Attributes.GetValueOrDefault("uid");

		if (given == own)
			return null;

		return own == null
			? $"{what} names {file} as {given}, and that file has no uid yet."
			: $"{what} names {file} {(given == null ? "with no uid" : $"as {given}")}, and that file's uid is {own}.";
	}
}
