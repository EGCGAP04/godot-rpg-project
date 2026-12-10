using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Reads the solution as text: CI builds and checks every project through it, and exporting
/// the game must build none but the game.
/// </summary>
/// <remarks>
/// It is worth a test because other tools write that file: the C# Dev Kit rewrites it when it
/// loads it, and adding a project from an editor gives it a line in every configuration.
/// </remarks>
public class SolutionTests
{
	private const string GameProject = "Godot RPG Project.csproj";

	private static readonly string Solution = ProjectFiles.ReadText("Godot RPG Project.sln").Replace("\r\n", "\n");

	/// <summary>Each project's id, by its path from <c>Game/</c> with forward slashes.</summary>
	private static Dictionary<string, string> Projects() =>
		Regex.Matches(Solution, @"^Project\(""[^""]+""\) = ""[^""]+"", ""([^""]+)"", ""(\{[^""]+\})""$", RegexOptions.Multiline)
			.ToDictionary(match => match.Groups[1].Value.Replace('\\', '/'), match => match.Groups[2].Value);

	private static bool IsBuiltIn(string projectId, string configuration) =>
		Solution.Contains($"{projectId}.{configuration}|Any CPU.Build.0 = ", StringComparison.Ordinal);

	[Fact]
	public void EveryProjectOfTheRepository_IsInTheSolution()
	{
		string root = Path.GetFullPath(Path.Combine(ProjectFiles.GameDirectory, ".."));

		string[] projects = new[] { "Game", "tests", "tools" }
			.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.csproj", SearchOption.AllDirectories))
			.Select(path => Path.GetRelativePath(ProjectFiles.GameDirectory, path).Replace('\\', '/'))
			.Where(path => !path.StartsWith(".godot/", StringComparison.Ordinal))
			.ToArray();

		Assert.Contains(GameProject, projects);
		Assert.Equal(projects.Order(StringComparer.Ordinal), Projects().Keys.Order(StringComparer.Ordinal));
	}

	[Fact]
	public void Debug_BuildsEveryProject()
	{
		Assert.All(Projects(), project => Assert.True(IsBuiltIn(project.Value, "Debug"), $"{project.Key} is not built in Debug, which is what CI builds."));
	}

	[Theory]
	[InlineData("ExportDebug")]
	[InlineData("ExportRelease")]
	public void AnExport_BuildsTheGameAlone(string configuration)
	{
		Assert.All(Projects(), project => Assert.True(IsBuiltIn(project.Value, configuration) == (project.Key == GameProject), $"{project.Key} in {configuration}"));
	}
}
