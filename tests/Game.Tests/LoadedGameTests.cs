using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// <see cref="LoadedGame"/> over the game's own files, and over copies of them with something
/// broken on purpose. Nothing here writes to the project: the files are read into memory and
/// changed there.
/// </summary>
public class LoadedGameTests
{
	private const string Hero = "Characters/demo_hero.tres";
	private const string Wall = "Enemy/Encounters/demo_wall.tres";
	private const string Patrol = "Enemy/Encounters/demo_patrol.tres";
	private const string Potion = "Items/demo_potion.tres";
	private const string Spark = "Skills/demo_spark.tres";

	private static Dictionary<string, string> TheGame() => GameFiles.Find("*.tres");

	/// <summary>The game's files with a piece of one replaced, which has to be in it.</summary>
	private static Dictionary<string, string> With(string file, string from, string to)
	{
		Dictionary<string, string> files = TheGame();
		string text = files[file].Replace("\r\n", "\n");
		Assert.Contains(from, text);
		files[file] = text.Replace(from, to);
		return files;
	}

	private static IReadOnlyList<string> Problems(IReadOnlyDictionary<string, string> files) =>
		Assert.Throws<GameDataException>(() => LoadedGame.From(files)).Problems;

	[Fact]
	public void Load_ReadsTheGame()
	{
		LoadedGame game = LoadedGame.Load();

		Assert.Equal(new[] { "demo_hero", "demo_friend", "demo_newcomer" }, game.Roster.Characters.Select(character => character.Id));
		Assert.Equal("demo_hero", game.Roster.Protagonist.Id);
		Assert.Equal(new[] { "demo_patrol", "demo_showcase", "demo_wall" }, game.Encounters.Keys);
		Assert.All(game.Encounters, pair => Assert.Equal(pair.Key, pair.Value.Id));
		Assert.Equal(new[] { "demo_potion" }, game.Items.Items.Select(item => item.Id));
		Assert.Equal(3, new InventoryState(game.Items, game.StartingInventory).CountOf(World.Fantasy, "demo_potion"));
		Assert.NotNull(game.StatTuning);
		Assert.NotNull(game.CombatTuning);
		Assert.NotNull(game.Curves);
	}

	[Theory]
	[InlineData(LoadedGame.StatTuningFile)]
	[InlineData(LoadedGame.CombatTuningFile)]
	[InlineData(LoadedGame.RosterFile)]
	[InlineData(LoadedGame.CatalogueFile)]
	[InlineData(LoadedGame.StartingInventoryFile)]
	public void From_RefusesAGameWithoutOneOfItsFiles(string file)
	{
		Dictionary<string, string> files = TheGame();
		Assert.True(files.Remove(file));

		Assert.Equal($"{file}: there is no such file.", Assert.Single(Problems(files)));
	}

	[Fact]
	public void From_RefusesAGameWithNoGroups()
	{
		Dictionary<string, string> files = TheGame().Where(file => !file.Key.StartsWith(EncounterReader.Folder, StringComparison.Ordinal)).ToDictionary(file => file.Key, file => file.Value);

		Assert.Contains("there is no group of enemies", Assert.Single(Problems(files)));
	}

	[Fact]
	public void From_SaysEverythingThatIsWrong_EachWithItsFile()
	{
		Dictionary<string, string> files = With(LoadedGame.StatTuningFile, "EvasionCap = 50.0\n", "");
		files[Wall] = files[Wall].Replace("CannotFlee = true", "CannotFlee = maybe");

		GameDataException refused = Assert.Throws<GameDataException>(() => LoadedGame.From(files));

		Assert.Equal(2, refused.Problems.Count);
		Assert.StartsWith($"{LoadedGame.StatTuningFile}: it does not write EvasionCap.", refused.Problems[0]);
		Assert.StartsWith($"{Wall}: it writes CannotFlee as maybe", refused.Problems[1]);
		Assert.Equal(string.Join(Environment.NewLine, refused.Problems), refused.Message);
	}

	[Fact]
	public void From_NamesTheFileThatUsesABrokenOne()
	{
		// A skill is read through whoever has it, so a broken one is told from there.
		IReadOnlyList<string> problems = Problems(With(Spark, "ManaCost = 3", "ManaCost = -3"));

		Assert.Contains(problems, problem => problem.StartsWith(LoadedGame.RosterFile, StringComparison.Ordinal) && problem.Contains(Hero, StringComparison.Ordinal) && problem.Contains(Spark, StringComparison.Ordinal));
		Assert.Contains(problems, problem => problem.StartsWith("Enemy/Encounters/demo_showcase.tres", StringComparison.Ordinal) && problem.Contains(Spark, StringComparison.Ordinal));
	}

	[Fact]
	public void From_RefusesAUidPassLeftHalfway()
	{
		// The skill was saved by the editor and has its uid; the hero was not, and does not
		// name it yet.
		string declared = TheGame()[Hero].Split('\n').Single(line => line.Contains($"path=\"res://{Spark}\"", StringComparison.Ordinal));
		string byHand = declared[..declared.IndexOf(" uid=", StringComparison.Ordinal)] + declared[declared.IndexOf(" path=", StringComparison.Ordinal)..];

		Assert.Contains(Problems(With(Hero, declared, byHand)), problem => problem.Contains("with no uid", StringComparison.Ordinal));
	}

	[Fact]
	public void From_RefusesTwoGroupsWithOneId()
	{
		Assert.Equal($"{Wall}: another group already has the id 'demo_patrol'.", Assert.Single(Problems(With(Wall, "Id = \"demo_wall\"", "Id = \"demo_patrol\""))));
		Assert.Contains("Id = \"demo_patrol\"", TheGame()[Patrol]);
	}

	[Fact]
	public void From_SaysWhichFileWritesALineTwice()
	{
		Assert.StartsWith($"{LoadedGame.CombatTuningFile}: ", Assert.Single(Problems(With(LoadedGame.CombatTuningFile, "FocusRounds = 3", "FocusRounds = 3\nFocusRounds = 4"))));
	}

	/// <summary>What a badly solved merge leaves. One file of each reader, so none is left out.</summary>
	[Theory]
	[InlineData(LoadedGame.StatTuningFile, "")]
	[InlineData(LoadedGame.CombatTuningFile, "")]
	[InlineData(LoadedGame.RosterFile, "")]
	[InlineData(LoadedGame.CatalogueFile, "")]
	[InlineData(LoadedGame.StartingInventoryFile, "")]
	[InlineData(Wall, "")]
	[InlineData(Hero, LoadedGame.RosterFile)]
	[InlineData(Potion, LoadedGame.CatalogueFile)]
	[InlineData(Spark, LoadedGame.RosterFile)]
	[InlineData("Enemy/strong_enemy.tres", Wall)]
	public void From_RefusesAFileWithTwoResources_AndNamesIt(string file, string readThrough)
	{
		Dictionary<string, string> files = TheGame();
		files[file] += "\n[resource]\nId = \"another\"\n";

		Assert.Contains(Problems(files), problem =>
			problem.StartsWith(readThrough == "" ? file : readThrough, StringComparison.Ordinal)
			&& problem.Contains(file, StringComparison.Ordinal)
			&& problem.Contains("it has 2 [resource] sections, and a file holds one resource.", StringComparison.Ordinal));
	}

	[Fact]
	public void From_RefusesFilesThatAreRightOneByOne_AndDoNotGoTogether()
	{
		// An item given at the start and left out of the catalogue.
		Dictionary<string, string> noCatalogue = With(LoadedGame.CatalogueFile, "([ExtResource(\"3_potion\")])", "([])");
		Assert.Contains("the catalogue has no such item", Assert.Single(Problems(noCatalogue)));
		Assert.True(noCatalogue.ContainsKey(Potion));

		// A character whose health cannot be worked out at the highest level.
		Assert.StartsWith($"{LoadedGame.RosterFile}: ", Assert.Single(Problems(With(Hero, "HealthPointsGrowth = 4.0", "HealthPointsGrowth = 400000000.0"))));
	}
}
