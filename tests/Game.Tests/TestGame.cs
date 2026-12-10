using System.Linq;

namespace GodotRPGProject.Tests;

/// <summary>
/// A whole game for the simulator's tests, with the numbers of <see cref="TestRoster"/>,
/// <see cref="TestTuning"/> and <see cref="TestFights"/> instead of the files', so tuning the
/// game does not break them.
/// </summary>
internal static class TestGame
{
	/// <summary>
	/// A game with these groups of enemies, the characters <c>hero</c> (the protagonist),
	/// <c>abe</c>, <c>bea</c>, <c>cid</c> and <c>dan</c>, and a starting inventory of 2 potions
	/// and a bomb in the Fantasy world, 5 potions and 2 bombs in the Real one, and nothing in
	/// the Nightmare one.
	/// </summary>
	public static LoadedGame With(params EncounterValues[] groups) =>
		With(TestRoster.With("abe", "bea", "cid", "dan"), groups);

	/// <summary>The same game, with another roster.</summary>
	public static LoadedGame With(CharacterRosterValues roster, params EncounterValues[] groups) => new(
		TestTuning.Values(),
		TestRoster.Curves(),
		TestTuning.Combat(),
		roster,
		new ItemCatalogueValues(new[] { TestFights.Potion, TestFights.Bomb, TestFights.Leech }),
		new InventorySnapshot(new[]
		{
			TestFights.In(World.Real, ("potion", 5), ("bomb", 2)),
			TestFights.In(World.Fantasy, ("potion", 2), ("bomb", 1))
		}),
		groups.ToDictionary(group => group.Id));

	/// <summary>A group of enemies that only attack, called by their ids.</summary>
	public static EncounterValues Group(string id, bool cannotFlee, params (string Id, BaseStats Stats)[] enemies) =>
		new(id, enemies.Select(enemy => new EnemyValues(enemy.Id, EnemyValues.NameKeyOf(enemy.Id), enemy.Stats, experience: 5, attackWeight: 0, skills: TestFights.NoSkills)), cannotFlee);
}
