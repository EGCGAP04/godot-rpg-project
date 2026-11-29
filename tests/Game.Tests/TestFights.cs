using System;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Groups of enemies and whole fights for the tests, with numbers of their own.</summary>
internal static class TestFights
{
	/// <summary>What an enemy that only attacks carries: no skills, which its attack weight of 0 goes with.</summary>
	public static readonly EnemySkillValues[] NoSkills = Array.Empty<EnemySkillValues>();

	/// <summary>What a fight with no items carries.</summary>
	public static readonly CarriedItem[] NoItems = Array.Empty<CarriedItem>();

	/// <summary>An item that heals an ally for 15.</summary>
	public static readonly ItemValues Potion = new("potion", "item.potion", SkillTarget.OneAlly, new[] { new EffectValues(EffectKind.FixedHealth, 15, perLevelPercent: 0, drainPercent: 0) });

	/// <summary>An item that hits every enemy for 10, and heals nobody.</summary>
	public static readonly ItemValues Bomb = new("bomb", "item.bomb", SkillTarget.AllFoes, new[] { new EffectValues(EffectKind.FixedDamage, 10, perLevelPercent: 0, drainPercent: 0) });

	/// <summary>An item that hits one enemy for 10 and steals half of it, so it heals its user.</summary>
	public static readonly ItemValues Leech = new("leech", "item.leech", SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.FixedDamage, 10, perLevelPercent: 0, drainPercent: 50) });

	/// <summary>An inventory over a catalogue of <see cref="Potion"/>, <see cref="Bomb"/> and <see cref="Leech"/>, in that order.</summary>
	public static InventoryState Inventory(params WorldInventory[] worlds) =>
		new(new ItemCatalogueValues(new[] { Potion, Bomb, Leech }), new InventorySnapshot(worlds));

	/// <summary>One world of an inventory's snapshot.</summary>
	public static WorldInventory In(World world, params (string Id, int Count)[] items) =>
		new(world, items.Select(item => new ItemCount(item.Id, item.Count)).ToArray());

	/// <summary>An inventory with no items at all, for a lineup that carries none.</summary>
	public static InventoryState NoInventory() =>
		new(new ItemCatalogueValues(Array.Empty<ItemValues>()), new InventorySnapshot(Array.Empty<WorldInventory>()));

	/// <summary>A group of one enemy, with the enemy's own id as the group's.</summary>
	public static EncounterValues Group(string enemyId) =>
		new(enemyId, new[] { new EnemyValues(enemyId, EnemyValues.NameKeyOf(enemyId), TestTuning.Stats(healthPoints: 10), experience: 5, attackWeight: 0, skills: NoSkills) }, cannotFlee: false);

	/// <summary>What <see cref="Group"/> leaves in the history.</summary>
	public static CombatRecord Record(World world, int cycle, string enemyId, FightOutcome outcome) =>
		new(world, cycle, enemyId, new[] { enemyId }, outcome);

	/// <summary>
	/// A foe with 4 health points, 25 attack and 10 agility, worth 7 experience: it acts
	/// before any of <see cref="TestRoster"/>'s characters, downs one at level 1 in the
	/// Fantasy world with a hit, and goes down to one of theirs.
	/// </summary>
	public static EncounterValues Foe() =>
		new("test_foe", new[] { new EnemyValues("foe", "enemy.foe", TestTuning.Stats(healthPoints: 4, attackDamage: 25, agility: 10, hitRate: 100), experience: 7, attackWeight: 0, skills: NoSkills) }, cannotFlee: false);

	/// <summary>
	/// A win in the Fantasy world, against <see cref="Foe"/>, for a party of two or more:
	/// the foe downs the last member, and the protagonist ends it before anyone else acts.
	/// </summary>
	public static CombatAftermath AWinWhereTheLastGoesDown(PartyState party)
	{
		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Foe());
		int members = lineup.Party.Count;
		Assert.True(members >= 2, "The last member going down is a win only with someone else standing.");

		var random = new ScriptedCombatRandom();

		// The members tie on agility, and stay in the party's order.
		for (int left = members; left > 1; left--)
			random.Index(0, among: left);

		random.Index(members - 1, among: members);
		random.Hit();
		random.Hit();

		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);
		runner.SubmitOrders(Enumerable.Range(0, members).Select(member => (CombatOrder)new AttackOrder(CombatantId.Party(member), CombatantId.Enemy(0))).ToArray());
		runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);

		Assert.Equal(CombatResult.Won, runner.Result);
		random.RequireUsedUp();
		return CombatAftermath.Of(lineup, runner);
	}

	/// <summary>
	/// A group that outlasts any party of <see cref="TestRoster"/>'s: 1000 health points, 25
	/// attack and 10 agility, worth 7 experience, so it acts first and downs a member at level
	/// 1 in the Fantasy world with a hit.
	/// </summary>
	public static EncounterValues Pursuer() =>
		new("test_pursuer", new[] { new EnemyValues("pursuer", "enemy.pursuer", TestTuning.Stats(healthPoints: 1000, attackDamage: 25, agility: 10, hitRate: 100), experience: 7, attackWeight: 0, skills: NoSkills) }, cannotFlee: false);

	/// <summary>
	/// A flight in the Fantasy world, from <see cref="Pursuer"/>, for a party of two or more.
	/// With <paramref name="lastGoesDownFirst"/>, the first round is a fight in which the
	/// pursuer downs the last member, and the party flees in the second.
	/// </summary>
	public static CombatAftermath AFlight(PartyState party, bool lastGoesDownFirst)
	{
		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Pursuer());
		int members = lineup.Party.Count;
		Assert.True(members >= 2, "A flight here is for a party of two or more.");

		var random = new ScriptedCombatRandom();
		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);

		if (lastGoesDownFirst)
		{
			// The members tie on agility, and stay in the party's order.
			for (int left = members; left > 1; left--)
				random.Index(0, among: left);

			random.Index(members - 1, among: members);
			random.Hit();

			for (int member = 0; member < members - 1; member++)
				random.Hit();

			runner.SubmitOrders(Enumerable.Range(0, members).Select(member => (CombatOrder)new AttackOrder(CombatantId.Party(member), CombatantId.Enemy(0))).ToArray());
			runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);
			Assert.Equal(CombatStep.AwaitingOrders, runner.Step);
		}

		int standing = runner.MembersToOrder.Count;

		for (int left = standing; left > 1; left--)
			random.Index(0, among: left);

		random.Percent(0);
		runner.SubmitOrders(new CombatOrder[] { new FleeOrder(CombatantId.Party(0)) });

		Assert.Equal(CombatResult.Fled, runner.Result);
		random.RequireUsedUp();
		return CombatAftermath.Of(lineup, runner);
	}

	/// <summary>A loss in the Fantasy world, against <see cref="Foe"/>, for the protagonist alone.</summary>
	public static CombatAftermath ALoss(PartyState party)
	{
		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, Foe());
		Assert.Single(lineup.Party);

		var random = new ScriptedCombatRandom();
		random.Index(0, among: 1);
		random.Hit();

		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);
		runner.SubmitOrders(new CombatOrder[] { new AttackOrder(CombatantId.Party(0), CombatantId.Enemy(0)) });
		runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);

		Assert.Equal(CombatResult.Lost, runner.Result);
		random.RequireUsedUp();
		return CombatAftermath.Of(lineup, runner);
	}
}
