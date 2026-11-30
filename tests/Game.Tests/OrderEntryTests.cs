using System;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="OrderEntry"/>: a command for each member in turn, an entry of the
/// list of skills or items, a target, and the way back with <c>cancel</c>.
/// </summary>
public class OrderEntryTests
{
	private static readonly CombatantId P0 = CombatantId.Party(0), P1 = CombatantId.Party(1), P3 = CombatantId.Party(3);
	private static readonly CombatantId E0 = CombatantId.Enemy(0), E2 = CombatantId.Enemy(2);

	private static SkillValues Skill(string id, SkillTarget target, EffectKind kind) =>
		new(id, SkillValues.NameKeyOf(id), 3, target, new[] { new EffectValues(kind, 100, perLevelPercent: 0, drainPercent: 0) });

	private static readonly SkillValues Spark = Skill("spark", SkillTarget.OneFoe, EffectKind.AttackDamage);
	private static readonly SkillValues Mend = Skill("mend", SkillTarget.OneAlly, EffectKind.HealthShare);
	private static readonly SkillValues Wave = Skill("wave", SkillTarget.AllFoes, EffectKind.FixedDamage);

	private static MemberMenu Menu(CombatantId member, bool canMeditate = false, params SkillOption[] skills) => new(member, canMeditate, skills);

	/// <summary>One potion, two bombs and no leech: the leech is left out of the list.</summary>
	private static readonly CarriedItem[] Bag =
	{
		new(TestFights.Potion, 1),
		new(TestFights.Bomb, 2),
		new(TestFights.Leech, 0)
	};

	/// <summary>
	/// Members 0, 1 and 3 need orders (2 is down); enemies 0 and 2 can be attacked (1 is
	/// down). Member 0 has spark and mend, and wave without the mana for it; members 1 and 3
	/// can meditate and have no skills. The fight carries <see cref="Bag"/>, and can be fled
	/// unless it says not.
	/// </summary>
	private static OrderEntry Entry(bool canFlee = true, CarriedItem[] items = null) =>
		new(
			new[]
			{
				Menu(P0, false, new SkillOption(Spark, true), new SkillOption(Mend, true), new SkillOption(Wave, false)),
				Menu(P1, true),
				Menu(P3, true)
			},
			new[] { E0, E2 },
			items ?? Bag,
			canFlee);

	/// <summary>An entry for the given members and foes, where nobody meditates or has a skill, there are no items, and the fight can be fled.</summary>
	private static OrderEntry Entry(CombatantId[] members, CombatantId[] foes) =>
		new(members?.Select(member => Menu(member)), foes, TestFights.NoItems, canFlee: true);

	[Fact]
	public void ItStarts_WithTheFirstMembersCommand()
	{
		OrderEntry entry = Entry();

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P0, entry.Member);
		Assert.Equal(new[] { E0, E2 }, entry.Foes);
		Assert.Equal(new[] { P0, P1, P3 }, entry.Allies);
		Assert.Empty(entry.Orders);
	}

	[Fact]
	public void ACommandThenATarget_GiveTheMemberAnOrder_AndPassToTheNext()
	{
		OrderEntry entry = Entry();

		entry.Choose(CombatCommand.Attack);
		Assert.Equal(OrderStep.Target, entry.Step);
		Assert.Equal(P0, entry.Member);
		Assert.Equal(new[] { E0, E2 }, entry.Targets);

		entry.ChooseTarget(E2);
		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P1, entry.Member);
		Assert.Equal(new CombatOrder[] { new AttackOrder(P0, E2) }, entry.Orders);
	}

	[Fact]
	public void EveryMembersOrder_CompletesIt_InTheMembersOrder()
	{
		OrderEntry entry = Entry();

		foreach (CombatantId target in new[] { E2, E0, E0 })
		{
			entry.Choose(CombatCommand.Attack);
			entry.ChooseTarget(target);
		}

		Assert.Equal(OrderStep.Complete, entry.Step);
		Assert.Equal(new CombatOrder[] { new AttackOrder(P0, E2), new AttackOrder(P1, E0), new AttackOrder(P3, E0) }, entry.Orders);
		Assert.Throws<InvalidOperationException>(() => entry.Member);
	}

	[Fact]
	public void TheOrders_AreTheOnesTheRunnerTakes()
	{
		PartyState party = TestRoster.Party("abe");
		party.Recruit("abe");
		CombatLineup lineup = CombatLineup.For(party, TestFights.NoInventory(), World.Fantasy, TestFights.Foe());
		var random = new ScriptedCombatRandom();
		random.Index(0, among: 2); // the tie between the members
		random.Index(1, among: 2); // the foe, first, picks abe
		random.Hit();
		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);
		OrderEntry entry = OrderEntry.For(runner);

		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(CombatantId.Enemy(0));
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(CombatantId.Enemy(0));
		runner.SubmitOrders(entry.Orders);

		Assert.Equal(CombatStep.EnemyAttackPending, runner.Step);
		random.RequireUsedUp();
	}

	// --- The commands ---

	[Fact]
	public void Defending_IsTheMembersOrder_AndTheNextChooses()
	{
		OrderEntry entry = Entry();

		entry.Choose(CombatCommand.Defend);

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P1, entry.Member);
		Assert.Equal(new CombatOrder[] { new DefendOrder(P0) }, entry.Orders);
	}

	[Fact]
	public void SkillsAndItems_OpenTheirLists()
	{
		OrderEntry entry = Entry();

		entry.Choose(CombatCommand.Skills);
		Assert.Equal((OrderStep.SkillList, P0), (entry.Step, entry.Member));

		entry.Back();
		entry.Choose(CombatCommand.Items);
		Assert.Equal((OrderStep.ItemList, P0), (entry.Step, entry.Member));
		Assert.Empty(entry.Orders);
	}

	[Fact]
	public void CanChoose_OffersItems_OnlyWithOneToChoose_AndFleeing_OnlyWhereTheFightAllows()
	{
		OrderEntry entry = Entry(canFlee: false);

		Assert.True(entry.CanChoose(CombatCommand.Attack));
		Assert.True(entry.CanChoose(CombatCommand.Skills));
		Assert.True(entry.CanChoose(CombatCommand.Items));
		Assert.True(entry.CanChoose(CombatCommand.Defend));
		Assert.False(entry.CanChoose(CombatCommand.Flee));

		Assert.True(Entry(canFlee: true).CanChoose(CombatCommand.Flee));
		Assert.False(Entry(items: TestFights.NoItems).CanChoose(CombatCommand.Items));
		Assert.False(Entry(items: new[] { new CarriedItem(TestFights.Potion, 0) }).CanChoose(CombatCommand.Items));
	}

	[Fact]
	public void ACommandThatCannotBeChosen_IsRefused_AndChangesNothing()
	{
		foreach (OrderEntry entry in new[] { Entry(canFlee: false), Entry(items: TestFights.NoItems) })
		{
			CombatCommand command = entry.CanChoose(CombatCommand.Flee) ? CombatCommand.Items : CombatCommand.Flee;

			Assert.Throws<InvalidOperationException>(() => entry.Choose(command));

			Assert.Equal(OrderStep.Command, entry.Step);
			Assert.Equal(P0, entry.Member);
			Assert.Empty(entry.Orders);
		}
	}

	[Fact]
	public void ACommandTheMenuDoesNotHave_IsRefused()
	{
		Assert.Throws<ArgumentOutOfRangeException>(() => Entry().CanChoose((CombatCommand)99));
		Assert.Throws<ArgumentOutOfRangeException>(() => Entry().Choose((CombatCommand)99));
	}

	[Fact]
	public void CanChoose_OutsideACommand_IsRefused()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);

		Assert.Throws<InvalidOperationException>(() => entry.CanChoose(CombatCommand.Defend));
		Assert.Throws<InvalidOperationException>(() => entry.Choose(CombatCommand.Defend));
	}

	[Fact]
	public void Fleeing_FromAnyMembersMenu_ForgetsTheOrdersGiven_AndCompletesAlone()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(E2);

		entry.Choose(CombatCommand.Flee);

		Assert.Equal(OrderStep.Complete, entry.Step);
		Assert.Equal(new CombatOrder[] { new FleeOrder(P1) }, entry.Orders);
		Assert.False(entry.CanGoBack);
	}

	[Fact]
	public void Fleeing_FromTheFirstMembersMenu_IsTheirs()
	{
		OrderEntry entry = Entry();

		entry.Choose(CombatCommand.Flee);

		Assert.Equal(new CombatOrder[] { new FleeOrder(P0) }, entry.Orders);
	}

	// --- The list of skills ---

	[Fact]
	public void TheListOfSkills_IsFocusMeditateThenTheMembersOwn_EachWithWhetherItCanBeChosen()
	{
		OrderEntry entry = Entry();

		Assert.Equal(
			new[]
			{
				new SkillEntry(SkillEntryKind.Focus, null, true),
				new SkillEntry(SkillEntryKind.Meditate, null, false),
				new SkillEntry(SkillEntryKind.Skill, Spark, true),
				new SkillEntry(SkillEntryKind.Skill, Mend, true),
				new SkillEntry(SkillEntryKind.Skill, Wave, false)
			},
			entry.Skills);

		entry.Choose(CombatCommand.Defend);

		Assert.Equal(
			new[] { new SkillEntry(SkillEntryKind.Focus, null, true), new SkillEntry(SkillEntryKind.Meditate, null, true) },
			entry.Skills);
	}

	[Fact]
	public void FocusingAndMeditating_FromTheList_AreTheMembersOrder()
	{
		OrderEntry entry = Entry();

		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(0);
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(1);

		Assert.Equal((OrderStep.Command, P3), (entry.Step, entry.Member));
		Assert.Equal(new CombatOrder[] { new FocusOrder(P0), new MeditateOrder(P1) }, entry.Orders);
	}

	[Fact]
	public void ASkillOnOneEnemy_GoesOnToChooseAmongTheEnemies()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);

		entry.ChooseSkill(2);
		Assert.Equal(OrderStep.Target, entry.Step);
		Assert.Equal(CombatSide.Enemy, entry.TargetSide);
		Assert.Equal(new[] { E0, E2 }, entry.Targets);

		entry.ChooseTarget(E2);
		Assert.Equal(new CombatOrder[] { new SkillOrder(P0, "spark", E2) }, entry.Orders);
	}

	[Fact]
	public void ASkillOnAnAlly_GoesOnToChooseAmongTheMembers_TheChooserIncluded()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);

		entry.ChooseSkill(3);
		Assert.Equal(CombatSide.Party, entry.TargetSide);
		Assert.Equal(new[] { P0, P1, P3 }, entry.Targets);
		Assert.Throws<ArgumentException>(() => entry.ChooseTarget(E0));

		entry.ChooseTarget(P0);
		Assert.Equal(new CombatOrder[] { new SkillOrder(P0, "mend", P0) }, entry.Orders);
	}

	[Fact]
	public void ASkillOnEveryEnemy_IsAnOrderAlready()
	{
		OrderEntry entry = new(new[] { Menu(P0, false, new SkillOption(Wave, true)) }, new[] { E0, E2 }, TestFights.NoItems, canFlee: true);
		entry.Choose(CombatCommand.Skills);

		entry.ChooseSkill(2);

		Assert.Equal(OrderStep.Complete, entry.Step);
		Assert.Equal(new CombatOrder[] { new SkillOrder(P0, "wave", null) }, entry.Orders);
	}

	[Fact]
	public void AnEntryOfTheListOfSkillsThatCannotBeChosen_IsRefused_AndChangesNothing()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);

		Assert.Throws<InvalidOperationException>(() => entry.ChooseSkill(1));
		Assert.Throws<InvalidOperationException>(() => entry.ChooseSkill(4));
		Assert.Throws<ArgumentOutOfRangeException>(() => entry.ChooseSkill(5));
		Assert.Throws<ArgumentOutOfRangeException>(() => entry.ChooseSkill(-1));

		Assert.Equal(OrderStep.SkillList, entry.Step);
		Assert.Empty(entry.Orders);
	}

	// --- The list of items ---

	[Fact]
	public void TheListOfItems_IsTheFightsItems_InItsOrder_LeavingOutThoseAtNone()
	{
		OrderEntry entry = Entry();

		Assert.Equal(new[] { new ItemEntry(TestFights.Potion, 1), new ItemEntry(TestFights.Bomb, 2) }, entry.Items);
	}

	[Fact]
	public void AnItemOnAnAlly_GoesOnToChooseAmongTheMembers()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Items);

		entry.ChooseItem(0);
		Assert.Equal(CombatSide.Party, entry.TargetSide);

		entry.ChooseTarget(P1);
		Assert.Equal(new CombatOrder[] { new ItemOrder(P0, "potion", P1) }, entry.Orders);
	}

	[Fact]
	public void AnItemOnEveryEnemy_IsAnOrderAlready()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Items);

		entry.ChooseItem(1);

		Assert.Equal((OrderStep.Command, P1), (entry.Step, entry.Member));
		Assert.Equal(new CombatOrder[] { new ItemOrder(P0, "bomb", null) }, entry.Orders);
	}

	[Fact]
	public void AnItemChosen_IsTakenFromWhatIsLeft_SoTheLastOneCannotBeChosenTwice()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.ChooseTarget(P0);

		Assert.Equal(new[] { new ItemEntry(TestFights.Potion, 0), new ItemEntry(TestFights.Bomb, 2) }, entry.Items);
		Assert.False(entry.Items[0].CanChoose);

		entry.Choose(CombatCommand.Items);
		Assert.Throws<InvalidOperationException>(() => entry.ChooseItem(0));
		Assert.Throws<ArgumentOutOfRangeException>(() => entry.ChooseItem(2));
		Assert.Equal(OrderStep.ItemList, entry.Step);
	}

	[Fact]
	public void Items_IsDisabled_OnceEveryItemIsTaken()
	{
		OrderEntry entry = Entry(items: new[] { new CarriedItem(TestFights.Potion, 1) });
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.ChooseTarget(P0);

		Assert.False(entry.CanChoose(CombatCommand.Items));
	}

	[Fact]
	public void GoingBack_OverAnItemsOrder_FreesTheItem()
	{
		OrderEntry entry = Entry(items: new[] { new CarriedItem(TestFights.Potion, 1) });
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.ChooseTarget(P0);

		entry.Back();

		Assert.Equal(new[] { new ItemEntry(TestFights.Potion, 1) }, entry.Items);
	}

	[Fact]
	public void EveryCommand_GivesOrdersTheRunnerTakes()
	{
		PartyState party = TestRoster.Party("abe", "bea");
		party.Recruit("abe");
		party.Recruit("bea");
		party.SetManaPoints("bea", World.Fantasy, 0);
		InventoryState inventory = TestFights.Inventory(TestFights.In(World.Fantasy, ("potion", 1)));
		var gentle = new EncounterValues("gentle", new[] { new EnemyValues("gentle", "enemy.gentle", TestTuning.Stats(healthPoints: 1000, attackDamage: 1, agility: 10, hitRate: 100), 7, attackWeight: 0, skills: TestFights.NoSkills) }, cannotFlee: false);
		CombatLineup lineup = CombatLineup.For(party, inventory, World.Fantasy, gentle);
		var random = new ScriptedCombatRandom();
		random.Index(0, among: 3).Index(0, among: 2); // the ties between the members
		random.Index(0, among: 3); // the gentle foe, first, picks the hero
		random.Hit();
		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);
		OrderEntry entry = OrderEntry.For(runner);

		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.ChooseTarget(CombatantId.Party(0));
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(0);
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(1);
		runner.SubmitOrders(entry.Orders);
		runner.AnswerEnemyAttack(runner.PendingAttack.Result.Damage);

		var events = runner.TakeEvents();
		Assert.Contains(new ItemUsed(CombatantId.Party(0), "potion", 0), events);
		Assert.Contains(new Focused(CombatantId.Party(1), TestTuning.Combat().FocusRounds), events);
		Assert.Contains(new Meditated(CombatantId.Party(2), 2, 2), events);
		random.RequireUsedUp();
	}

	// --- Built from a runner ---

	[Fact]
	public void For_OffersWhatTheRunnerLets()
	{
		var spark = new SkillValues("spark", "skill.spark", 15, SkillTarget.OneFoe, new[] { new EffectValues(EffectKind.AttackDamage, 150, 0, 0) });
		CombatantSetup[] party =
		{
			new("speaker.a", TestTuning.Stats(healthPoints: 10, manaPoints: 20, agility: 3), 10, 20, 1, new[] { spark }),
			new("speaker.b", TestTuning.Stats(healthPoints: 10, manaPoints: 20, agility: 2), 10, 10, 1, new[] { spark }),
			new("speaker.c", TestTuning.Stats(healthPoints: 10, manaPoints: 20, agility: 1), 0, 20, 1, new[] { spark })
		};
		CombatantSetup[] enemies = { CombatantSetup.AtFull("enemy.a", TestTuning.Stats(healthPoints: 5)), new("enemy.b", TestTuning.Stats(healthPoints: 5), 0, 0, 1, TestRoster.NoSkills) };
		CombatRunner runner = CombatRunner.Start(party, enemies, new[] { new CarriedItem(TestFights.Potion, 2) }, canFlee: false, TestTuning.Formulas(), TestTuning.Combat(), new ScriptedCombatRandom());

		OrderEntry entry = OrderEntry.For(runner);

		Assert.Equal(new[] { P0, P1 }, entry.Allies);
		Assert.Equal(new[] { E0 }, entry.Foes);
		Assert.Equal(new[] { new ItemEntry(TestFights.Potion, 2) }, entry.Items);
		Assert.False(entry.CanChoose(CombatCommand.Flee));
		Assert.Equal(new[] { false, true }, entry.Skills.Take(3).Skip(1).Select(skill => skill.CanChoose));

		entry.Choose(CombatCommand.Defend);
		Assert.Equal(new[] { true, false }, entry.Skills.Take(3).Skip(1).Select(skill => skill.CanChoose));
	}

	[Fact]
	public void For_RefusesAFightNotWaitingForOrders()
	{
		var random = new ScriptedCombatRandom();
		random.Index(0, among: 1);
		random.Hit();
		CombatLineup lineup = CombatLineup.For(TestRoster.Party(), TestFights.NoInventory(), World.Fantasy, TestFights.Foe());
		CombatRunner runner = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: true, TestTuning.Formulas(), TestTuning.Combat(), random);
		runner.SubmitOrders(new CombatOrder[] { new DefendOrder(P0) });

		Assert.Throws<InvalidOperationException>(() => OrderEntry.For(runner));
		Assert.Throws<ArgumentNullException>(() => OrderEntry.For(null));
	}

	// --- Going back ---

	[Fact]
	public void Back_FromAnAttacksTarget_GoesToTheSameMembersCommand()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);

		Assert.True(entry.Back());

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P0, entry.Member);
	}

	[Fact]
	public void Back_FromATargetOfAnEntry_GoesToItsList()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(2);

		Assert.True(entry.Back());
		Assert.Equal(OrderStep.SkillList, entry.Step);

		entry.Back();
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);

		Assert.True(entry.Back());
		Assert.Equal(OrderStep.ItemList, entry.Step);
	}

	[Fact]
	public void Back_FromAList_GoesToTheCommands()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);

		Assert.True(entry.CanGoBack);
		Assert.True(entry.Back());

		Assert.Equal((OrderStep.Command, P0), (entry.Step, entry.Member));
	}

	[Fact]
	public void Back_FromACommand_GoesToTheTargetOfTheMemberBefore_AndForgetsTheirOrder()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(E2);
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(E0);

		Assert.True(entry.Back());

		Assert.Equal(OrderStep.Target, entry.Step);
		Assert.Equal(P1, entry.Member);
		Assert.Equal(new CombatOrder[] { new AttackOrder(P0, E2) }, entry.Orders);

		entry.ChooseTarget(E2);
		Assert.Equal(new CombatOrder[] { new AttackOrder(P0, E2), new AttackOrder(P1, E2) }, entry.Orders);
	}

	[Fact]
	public void Back_ToAMemberWhoAimedAtAnAlly_LandsOnTheirTarget_AmongTheAllies()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(3);
		entry.ChooseTarget(P3);

		Assert.True(entry.Back());

		Assert.Equal((OrderStep.Target, P0, CombatSide.Party), (entry.Step, entry.Member, entry.TargetSide));
		entry.ChooseTarget(P1);
		Assert.Equal(new CombatOrder[] { new SkillOrder(P0, "mend", P1) }, entry.Orders);

		Assert.True(entry.Back());
		Assert.True(entry.Back());
		Assert.Equal(OrderStep.SkillList, entry.Step);
	}

	[Fact]
	public void Back_ToAMemberWhoseItemHadATarget_LandsOnIt_AndGoesBackToTheListOfItems()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.ChooseTarget(P0);

		Assert.True(entry.Back());
		Assert.Equal((OrderStep.Target, P0, CombatSide.Party), (entry.Step, entry.Member, entry.TargetSide));

		Assert.True(entry.Back());
		Assert.Equal(OrderStep.ItemList, entry.Step);
	}

	[Theory]
	[InlineData(0, OrderStep.SkillList)]
	[InlineData(1, OrderStep.ItemList)]
	public void Back_ToAMemberWhoseOrderCameFromAList_WithNoTarget_LandsOnTheList(int which, OrderStep list)
	{
		// Focusing is the first entry of the skills, and the bombs the second of the items.
		OrderEntry entry = Entry();

		if (which == 0)
		{
			entry.Choose(CombatCommand.Skills);
			entry.ChooseSkill(0);
		}
		else
		{
			entry.Choose(CombatCommand.Items);
			entry.ChooseItem(1);
		}

		Assert.True(entry.Back());

		Assert.Equal((list, P0), (entry.Step, entry.Member));
		Assert.Empty(entry.Orders);
		Assert.Equal(which, entry.ChosenEntry);
	}

	[Fact]
	public void Back_OnTheFirstMembersCommand_DoesNothing()
	{
		OrderEntry entry = Entry();

		Assert.False(entry.CanGoBack);
		Assert.False(entry.Back());

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P0, entry.Member);
	}

	[Fact]
	public void CanGoBack_SaysWhetherBackWouldGoAnywhere()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);
		Assert.True(entry.CanGoBack);

		entry.ChooseTarget(E0);
		Assert.True(entry.CanGoBack);
	}

	[Fact]
	public void Back_AllTheWay_ReturnsToTheStart()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(E0);
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(1);
		entry.Choose(CombatCommand.Items);

		while (entry.Back())
		{
		}

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P0, entry.Member);
		Assert.Empty(entry.Orders);
	}

	[Fact]
	public void Back_ToAMemberWhoDefended_GoesToTheirCommand()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Defend);

		Assert.True(entry.Back());

		Assert.Equal(OrderStep.Command, entry.Step);
		Assert.Equal(P0, entry.Member);
		Assert.Empty(entry.Orders);
	}

	[Fact]
	public void Back_OnceComplete_IsRefused()
	{
		OrderEntry entry = Entry(new[] { P0 }, new[] { E0 });
		entry.Choose(CombatCommand.Attack);
		entry.ChooseTarget(E0);

		Assert.Throws<InvalidOperationException>(() => entry.Back());
		Assert.False(entry.CanGoBack);
	}

	// --- The entry chosen, for the focus ---

	[Fact]
	public void OpeningAList_HasNoEntryChosen()
	{
		OrderEntry entry = Entry();
		Assert.Null(entry.ChosenEntry);

		entry.Choose(CombatCommand.Skills);

		Assert.Null(entry.ChosenEntry);
	}

	[Fact]
	public void AnEntryAimedAtOne_StaysChosen_WhileItsTargetIsChosen_AndBackOnItsList()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(2);
		Assert.Equal(2, entry.ChosenEntry);

		entry.Back();
		Assert.Equal((OrderStep.SkillList, 2), (entry.Step, entry.ChosenEntry));

		entry.Back();
		Assert.Equal((OrderStep.Command, (int?)null), (entry.Step, entry.ChosenEntry));

		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		entry.Back();
		Assert.Equal((OrderStep.ItemList, 0), (entry.Step, entry.ChosenEntry));
	}

	[Fact]
	public void TheNextMember_HasNoEntryChosen()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(2);
		entry.ChooseTarget(E0);

		Assert.Equal((OrderStep.Command, P1), (entry.Step, entry.Member));
		Assert.Null(entry.ChosenEntry);
	}

	[Theory]
	[InlineData(CombatCommand.Attack)]
	[InlineData(CombatCommand.Skills)]
	public void Back_OverAMemberWhoChoseSomethingElse_LandsOnTheEntryOfTheOrderBefore(CombatCommand next)
	{
		// Found in review: the screen kept one entry for every member, and the next member's
		// command forgot it, so the focus came back to focusing instead of the spark.
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(2);
		entry.ChooseTarget(E0);
		entry.Choose(next);

		while (entry.Member == P1)
			entry.Back();

		Assert.Equal((OrderStep.Target, 2), (entry.Step, entry.ChosenEntry));

		entry.Back();
		Assert.Equal((OrderStep.SkillList, 2), (entry.Step, entry.ChosenEntry));
	}

	[Fact]
	public void Back_OverAMemberWhoChoseFromTheirOwnList_LandsOnTheEntryOfTheMemberBefore()
	{
		// Also found in review: the next member's entry took the place of the one before's.
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(1);
		entry.Choose(CombatCommand.Items);
		entry.ChooseItem(0);
		Assert.Equal((P1, 0), (entry.Member, entry.ChosenEntry));

		entry.Back();
		entry.Back();
		Assert.Equal((OrderStep.Command, P1, (int?)null), (entry.Step, entry.Member, entry.ChosenEntry));

		entry.Back();
		Assert.Equal((OrderStep.ItemList, P0, 1), (entry.Step, entry.Member, entry.ChosenEntry));
	}

	[Fact]
	public void Back_ToAMemberWhoMeditated_LandsOnMeditating()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Defend);
		entry.Choose(CombatCommand.Skills);
		entry.ChooseSkill(1);

		entry.Back();

		Assert.Equal((OrderStep.SkillList, P1, 1), (entry.Step, entry.Member, entry.ChosenEntry));
	}

	[Theory]
	[InlineData(CombatCommand.Attack)]
	[InlineData(CombatCommand.Defend)]
	public void Back_ToAMemberWhoseOrderCameFromTheCommands_HasNoEntryChosen(CombatCommand command)
	{
		OrderEntry entry = Entry();
		entry.Choose(command);

		if (command == CombatCommand.Attack)
			entry.ChooseTarget(E0);

		entry.Back();

		Assert.Equal(P0, entry.Member);
		Assert.Null(entry.ChosenEntry);
	}

	// --- What it refuses ---

	[Fact]
	public void AStepOutOfTurn_IsRefused()
	{
		OrderEntry entry = Entry();

		Assert.Throws<InvalidOperationException>(() => entry.ChooseTarget(E0));
		Assert.Throws<InvalidOperationException>(() => entry.Targets);
		Assert.Throws<InvalidOperationException>(() => entry.ChooseSkill(0));
		Assert.Throws<InvalidOperationException>(() => entry.ChooseItem(0));

		entry.Choose(CombatCommand.Skills);
		Assert.Throws<InvalidOperationException>(() => entry.ChooseItem(0));
		Assert.Throws<InvalidOperationException>(() => entry.Choose(CombatCommand.Attack));

		entry.ChooseSkill(2);
		Assert.Throws<InvalidOperationException>(() => entry.ChooseSkill(2));
	}

	[Fact]
	public void ATargetThatCannotBeChosen_IsRefused_AndChangesNothing()
	{
		OrderEntry entry = Entry();
		entry.Choose(CombatCommand.Attack);

		Assert.Throws<ArgumentException>(() => entry.ChooseTarget(CombatantId.Enemy(1)));
		Assert.Throws<ArgumentException>(() => entry.ChooseTarget(P1));

		Assert.Equal(OrderStep.Target, entry.Step);
		Assert.Empty(entry.Orders);
	}

	[Fact]
	public void Constructor_RefusesNobodyToOrder_AndNobodyToAttack()
	{
		Assert.Throws<ArgumentException>(() => Entry(Array.Empty<CombatantId>(), new[] { E0 }));
		Assert.Throws<ArgumentException>(() => Entry(new[] { P0 }, Array.Empty<CombatantId>()));
		Assert.Throws<ArgumentNullException>(() => Entry(null, new[] { E0 }));
		Assert.Throws<ArgumentNullException>(() => Entry(new[] { P0 }, null));
		Assert.Throws<ArgumentNullException>(() => new OrderEntry(new[] { Menu(P0) }, new[] { E0 }, null, canFlee: true));
	}

	[Fact]
	public void Constructor_RefusesTheWrongSide_Repeats_AndWhatIsMissing()
	{
		Assert.Throws<ArgumentException>(() => Entry(new[] { E0 }, new[] { E2 }));
		Assert.Throws<ArgumentException>(() => Entry(new[] { P0, P0 }, new[] { E0 }));
		Assert.Throws<ArgumentException>(() => Entry(new[] { P0 }, new[] { P1 }));
		Assert.Throws<ArgumentException>(() => Entry(new[] { P0 }, new[] { E0, E0 }));
		Assert.Throws<ArgumentException>(() => new OrderEntry(new MemberMenu[] { null }, new[] { E0 }, TestFights.NoItems, canFlee: true));
		Assert.Throws<ArgumentException>(() => new OrderEntry(new[] { new MemberMenu(P0, false, null) }, new[] { E0 }, TestFights.NoItems, canFlee: true));
		Assert.Throws<ArgumentException>(() => new OrderEntry(new[] { Menu(P0, false, new SkillOption(null, true)) }, new[] { E0 }, TestFights.NoItems, canFlee: true));
		Assert.Throws<ArgumentException>(() => new OrderEntry(new[] { Menu(P0) }, new[] { E0 }, new[] { new CarriedItem(TestFights.Potion, 1), new CarriedItem(TestFights.Potion, 2) }, canFlee: true));
		Assert.Throws<ArgumentException>(() => new OrderEntry(new[] { Menu(P0) }, new[] { E0 }, new CarriedItem[] { null }, canFlee: true));
	}

	[Fact]
	public void Constructor_RefusesACountBelowNone()
	{
		// Found in review: it was left out with those at 0.
		Assert.Throws<ArgumentException>(() => new OrderEntry(new[] { Menu(P0) }, new[] { E0 }, new[] { new CarriedItem(TestFights.Potion, -1) }, canFlee: true));
	}
}
