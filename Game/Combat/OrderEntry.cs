using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a member can be told to do, as the combat menu's row lists it.</summary>
public enum CombatCommand
{
	Attack,

	/// <summary>Opens the list of skills: focusing and meditating first, then the member's own.</summary>
	Skills,

	/// <summary>Opens the list of the items the fight carries.</summary>
	Items,

	Defend,
	Flee
}

/// <summary>Where the giving of a round's orders stands.</summary>
public enum OrderStep
{
	/// <summary><see cref="OrderEntry.Member"/> is choosing a command.</summary>
	Command,

	/// <summary><see cref="OrderEntry.Member"/> is choosing from <see cref="OrderEntry.Skills"/>.</summary>
	SkillList,

	/// <summary><see cref="OrderEntry.Member"/> is choosing from <see cref="OrderEntry.Items"/>.</summary>
	ItemList,

	/// <summary><see cref="OrderEntry.Member"/> is choosing whom, from <see cref="OrderEntry.Targets"/>.</summary>
	Target,

	/// <summary>Every member has an order, in <see cref="OrderEntry.Orders"/>.</summary>
	Complete
}

/// <summary>What one entry of the list of skills is.</summary>
public enum SkillEntryKind
{
	Focus,
	Meditate,

	/// <summary>One of the member's skills, in <see cref="SkillEntry.Skill"/>.</summary>
	Skill
}

/// <summary>One entry of a member's list of skills, and whether they can choose it.</summary>
/// <param name="Skill">The skill, for <see cref="SkillEntryKind.Skill"/>; null for focusing and meditating.</param>
public sealed record SkillEntry(SkillEntryKind Kind, SkillValues Skill, bool CanChoose);

/// <summary>One entry of the list of items: the item, and how many are left once the orders given so far take theirs.</summary>
public sealed record ItemEntry(ItemValues Item, int Left)
{
	/// <summary>Whether a member can choose it: one is left.</summary>
	public bool CanChoose => Left > 0;
}

/// <summary>A skill a member has in a fight, and whether they can be ordered to use it now: the runner's <see cref="CombatRunner.CanUseSkill"/>.</summary>
public sealed record SkillOption(SkillValues Skill, bool CanUse);

/// <summary>
/// What the menu offers one member who needs an order: whether they can meditate, and
/// their skills with whether each can be used.
/// </summary>
public sealed record MemberMenu(CombatantId Member, bool CanMeditate, IReadOnlyList<SkillOption> Skills);

/// <summary>
/// The way through the combat menu for one round: a command for each member who needs an
/// order, an entry of a list if the command opens one, then a target if the order needs
/// one, then the next member, with a way back.
/// </summary>
/// <remarks>
/// <para>
/// Engine-free, so the menu's rules are tested without the screen, which only shows the
/// step it is at and calls what the player chooses. <see cref="For"/> builds it from a
/// runner waiting for orders.
/// </para>
/// <para>
/// <b>The commands</b> (<see cref="Choose"/>): attacking goes on to choose a target among
/// the enemies; <i>Skills</i> and <i>Items</i> open their lists; defending is an order
/// already, and the next member chooses. Fleeing is the whole party's, so it can be chosen
/// from any member's menu: it forgets the orders given so far, and the orders are complete
/// with the flee alone, only in a fight that can be fled (<see cref="CanChoose"/>).
/// </para>
/// <para>
/// <b>The list of skills</b> (<see cref="Skills"/>) is focusing, meditating, then the
/// member's skills in their order. Meditating is offered only to the members who can, and a
/// skill only with the mana it costs: the screen shows the others disabled, in their place.
/// <b>The list of items</b> (<see cref="Items"/>) is the same for every member: the items
/// the fight carries when the round starts, each with what is left once the orders given
/// so far take theirs, so two members cannot both choose the last one. An item at 0 is
/// disabled, and <i>Items</i> is when none can be chosen.
/// </para>
/// <para>
/// <b>An entry of a list</b> (<see cref="ChooseSkill"/>, <see cref="ChooseItem"/>) goes on
/// to choose a target among the enemies standing for one aimed at one enemy, and among the
/// members who need an order, the chooser included, for one aimed at an ally. Focusing,
/// meditating and one aimed at every enemy are an order already.
/// </para>
/// <para>
/// <b>Going back</b> (<see cref="Back"/>, on <c>cancel</c>): from a target to the list it
/// came from, or to the commands for an attack; from a list to the commands; from the
/// commands to the member before, whose order is forgotten (and whose item is free again),
/// on the last step of that order: its target if it had one, its list if it came from one,
/// and its commands if not. On the first member's commands there is nowhere to go, and
/// nothing happens. <see cref="ChosenEntry"/> says which entry of the list the order came
/// from, so the screen's focus lands back on it, whichever way the step was reached.
/// </para>
/// </remarks>
public sealed class OrderEntry
{
	private readonly IReadOnlyList<MemberMenu> _members;
	private readonly IReadOnlyList<CarriedItem> _items;
	private readonly bool _canFlee;
	private readonly List<CombatOrder> _orders = new();

	// The order waiting for its target: what it gives once the target is chosen, and where
	// it came from, to go back there.
	private Func<CombatantId, CombatOrder> _aimed;
	private OrderStep _aimedFrom;

	/// <param name="members">Who needs an order, in order, with what the menu offers each: the runner's <see cref="CombatRunner.MembersToOrder"/>.</param>
	/// <param name="foes">Whom they can attack: the enemies standing, in the group's order.</param>
	/// <param name="items">The items the fight carries as the round starts: the runner's <see cref="CombatRunner.Items"/>. Those at 0 are left out, and a count below 0 is refused.</param>
	/// <param name="canFlee">Whether the fight can be fled: the runner's <see cref="CombatRunner.CanFlee"/>.</param>
	public OrderEntry(IEnumerable<MemberMenu> members, IEnumerable<CombatantId> foes, IEnumerable<CarriedItem> items, bool canFlee)
	{
		ArgumentNullException.ThrowIfNull(members);
		ArgumentNullException.ThrowIfNull(foes);
		ArgumentNullException.ThrowIfNull(items);

		MemberMenu[] menus = members.ToArray();
		CombatantId[] attackable = foes.ToArray();
		CarriedItem[] carried = items.ToArray();

		if (menus.Length == 0)
			throw new ArgumentException("A round's orders need someone to give them to.", nameof(members));

		if (menus.Any(menu => menu?.Skills is null || menu.Skills.Any(option => option?.Skill is null)))
			throw new ArgumentException("Every member needs a menu, with every skill in it.", nameof(members));

		CombatantId[] ids = menus.Select(menu => menu.Member).ToArray();

		if (ids.Any(member => member.Side != CombatSide.Party) || ids.Distinct().Count() != ids.Length)
			throw new ArgumentException("The members are each a member of the party, once.", nameof(members));

		if (attackable.Length == 0)
			throw new ArgumentException("A round's orders need someone to attack.", nameof(foes));

		if (attackable.Any(target => target.Side != CombatSide.Enemy) || attackable.Distinct().Count() != attackable.Length)
			throw new ArgumentException("The foes are each an enemy, once.", nameof(foes));

		if (carried.Any(entry => entry?.Item is null) || carried.Select(entry => entry.Item.Id).Distinct().Count() != carried.Length)
			throw new ArgumentException("The items are each an item, once.", nameof(items));

		// The runner never hands one over, but leaving it out with those at 0 would hide whatever did.
		if (carried.Any(entry => entry.Count < 0))
			throw new ArgumentException("An item's count is 0 or more.", nameof(items));

		_members = Array.AsReadOnly(menus);
		Allies = Array.AsReadOnly(ids);
		Foes = Array.AsReadOnly(attackable);
		_items = Array.AsReadOnly(carried.Where(entry => entry.Count > 0).ToArray());
		_canFlee = canFlee;
	}

	/// <summary>The menu for a round of a runner waiting for orders, as it stands.</summary>
	/// <exception cref="InvalidOperationException">The runner is not waiting for orders.</exception>
	public static OrderEntry For(CombatRunner runner)
	{
		ArgumentNullException.ThrowIfNull(runner);

		if (runner.Step != CombatStep.AwaitingOrders)
			throw new InvalidOperationException($"A menu is for a fight waiting for orders, and this one is at {runner.Step}.");

		IEnumerable<MemberMenu> members = runner.MembersToOrder.Select(id => new MemberMenu(
			id,
			runner.CanMeditate(id),
			runner.Party[id.Position].Skills.Select(skill => new SkillOption(skill, runner.CanUseSkill(id, skill.Id))).ToArray()));

		IEnumerable<CombatantId> foes = runner.Enemies.Where(enemy => !enemy.IsDown).Select(enemy => enemy.Id);

		return new OrderEntry(members, foes, runner.Items, runner.CanFlee);
	}

	public OrderStep Step { get; private set; } = OrderStep.Command;

	/// <summary>The member choosing now. Not there once the orders are complete.</summary>
	/// <exception cref="InvalidOperationException">The orders are complete.</exception>
	public CombatantId Member => Menu.Member;

	/// <summary>The enemies a member can aim at: those standing, in the group's order.</summary>
	public IReadOnlyList<CombatantId> Foes { get; }

	/// <summary>The members an order can aim at: those who need one, in the party's order.</summary>
	public IReadOnlyList<CombatantId> Allies { get; }

	/// <summary>Whom the member can choose now: <see cref="Foes"/> or <see cref="Allies"/>, as the order waiting says.</summary>
	/// <exception cref="InvalidOperationException">The member is not choosing a target.</exception>
	public IReadOnlyList<CombatantId> Targets
	{
		get
		{
			Require(OrderStep.Target, "list the targets");
			return TargetSide == CombatSide.Enemy ? Foes : Allies;
		}
	}

	/// <summary>Which side the member is choosing a target on. Meaningful only while <see cref="Step"/> is <see cref="OrderStep.Target"/>.</summary>
	public CombatSide TargetSide { get; private set; } = CombatSide.Enemy;

	/// <summary>Whether <see cref="Back"/> has somewhere to go.</summary>
	public bool CanGoBack => Step is OrderStep.Target or OrderStep.SkillList or OrderStep.ItemList || (Step == OrderStep.Command && _orders.Count > 0);

	/// <summary>
	/// The entry of the list the member's order came from: the one chosen, while its target
	/// is chosen and once back on the list from there, and the one of the order forgotten
	/// by going back to the member before. Null at any other time, as on opening a list.
	/// </summary>
	/// <remarks>
	/// For the screen to put the focus back on it. It is the order's, not the screen's: a
	/// number the screen kept for itself was one for every member, so going back over a
	/// member who had opened a list landed on the wrong entry (found in review).
	/// </remarks>
	public int? ChosenEntry { get; private set; }

	/// <summary>The orders given so far, in the members' order; all of them once <see cref="Step"/> is <see cref="OrderStep.Complete"/>.</summary>
	public IReadOnlyList<CombatOrder> Orders => _orders.AsReadOnly();

	/// <summary>
	/// The list of skills of the member choosing now: focusing, meditating, then their
	/// skills, each with whether they can choose it.
	/// </summary>
	/// <exception cref="InvalidOperationException">The orders are complete.</exception>
	public IReadOnlyList<SkillEntry> Skills
	{
		get
		{
			MemberMenu menu = Menu;
			var entries = new List<SkillEntry>
			{
				new(SkillEntryKind.Focus, null, CanChoose: true),
				new(SkillEntryKind.Meditate, null, menu.CanMeditate)
			};

			entries.AddRange(menu.Skills.Select(option => new SkillEntry(SkillEntryKind.Skill, option.Skill, option.CanUse)));
			return entries.AsReadOnly();
		}
	}

	/// <summary>
	/// The list of items: those the fight carries as the round starts, in its order, each
	/// with what is left once the orders given so far take theirs.
	/// </summary>
	public IReadOnlyList<ItemEntry> Items =>
		_items.Select(carried => new ItemEntry(carried.Item, carried.Count - _orders.OfType<ItemOrder>().Count(order => order.ItemId == carried.Item.Id))).ToArray();

	/// <summary>Whether the member choosing a command can choose this one.</summary>
	/// <exception cref="InvalidOperationException">The member is not choosing a command.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The command is not one of the menu's.</exception>
	public bool CanChoose(CombatCommand command)
	{
		Require(OrderStep.Command, "ask about a command");

		return command switch
		{
			// Focusing is always in the list of skills.
			CombatCommand.Attack or CombatCommand.Skills or CombatCommand.Defend => true,
			CombatCommand.Items => Items.Any(entry => entry.CanChoose),
			CombatCommand.Flee => _canFlee,
			_ => throw new ArgumentOutOfRangeException(nameof(command), command, "The menu has no such command.")
		};
	}

	/// <summary>
	/// The member chooses a command: an attack goes on to choose whom, a list opens, a flee
	/// completes the orders alone, and defending is the member's order, so the next member
	/// chooses.
	/// </summary>
	/// <exception cref="InvalidOperationException">
	/// The member is not choosing a command, or cannot choose this one.
	/// </exception>
	/// <exception cref="ArgumentOutOfRangeException">The command is not one of the menu's.</exception>
	public void Choose(CombatCommand command)
	{
		if (!CanChoose(command))
			throw new InvalidOperationException($"{Member} cannot choose to {command} now.");

		CombatantId member = Member;

		switch (command)
		{
			case CombatCommand.Attack:
				Aim(target => new AttackOrder(member, target), CombatSide.Enemy, from: OrderStep.Command);
				break;
			case CombatCommand.Skills:
				Step = OrderStep.SkillList;
				break;
			case CombatCommand.Items:
				Step = OrderStep.ItemList;
				break;
			case CombatCommand.Defend:
				Give(new DefendOrder(member));
				break;
			case CombatCommand.Flee:
				_orders.Clear();
				_orders.Add(new FleeOrder(member));
				Step = OrderStep.Complete;
				break;
		}
	}

	/// <summary>
	/// The member chooses an entry of <see cref="Skills"/>: one aimed at a single combatant
	/// goes on to choose whom; the rest are the member's order.
	/// </summary>
	/// <exception cref="InvalidOperationException">The member is not choosing from the list of skills, or cannot choose this entry.</exception>
	/// <exception cref="ArgumentOutOfRangeException">There is no such entry.</exception>
	public void ChooseSkill(int index)
	{
		Require(OrderStep.SkillList, "choose a skill");
		IReadOnlyList<SkillEntry> skills = Skills;

		if (index < 0 || index >= skills.Count)
			throw new ArgumentOutOfRangeException(nameof(index), index, $"The list of skills has {skills.Count} entries.");

		SkillEntry entry = skills[index];

		if (!entry.CanChoose)
			throw new InvalidOperationException($"{Member} cannot choose entry {index} of the list of skills now.");

		CombatantId member = Member;

		switch (entry.Kind)
		{
			case SkillEntryKind.Focus:
				Give(new FocusOrder(member));
				break;
			case SkillEntryKind.Meditate:
				Give(new MeditateOrder(member));
				break;
			default:
				string id = entry.Skill.Id;
				ChosenEntry = index;
				AimOrGive(entry.Skill.Target, target => new SkillOrder(member, id, target), OrderStep.SkillList);
				break;
		}
	}

	/// <summary>
	/// The member chooses an entry of <see cref="Items"/>: one aimed at a single combatant
	/// goes on to choose whom; one aimed at every enemy is the member's order.
	/// </summary>
	/// <exception cref="InvalidOperationException">The member is not choosing from the list of items, or none of this one is left.</exception>
	/// <exception cref="ArgumentOutOfRangeException">There is no such entry.</exception>
	public void ChooseItem(int index)
	{
		Require(OrderStep.ItemList, "choose an item");
		IReadOnlyList<ItemEntry> items = Items;

		if (index < 0 || index >= items.Count)
			throw new ArgumentOutOfRangeException(nameof(index), index, $"The list of items has {items.Count} entries.");

		ItemEntry entry = items[index];

		if (!entry.CanChoose)
			throw new InvalidOperationException($"None of '{entry.Item.Id}' is left for {Member}.");

		CombatantId member = Member;
		string id = entry.Item.Id;
		ChosenEntry = index;
		AimOrGive(entry.Item.Target, target => new ItemOrder(member, id, target), OrderStep.ItemList);
	}

	/// <summary>The member's order waiting goes to this target. The next member chooses, or the orders are complete.</summary>
	/// <exception cref="InvalidOperationException">The member is not choosing a target.</exception>
	/// <exception cref="ArgumentException">The target is not one of <see cref="Targets"/>.</exception>
	public void ChooseTarget(CombatantId target)
	{
		if (!Targets.Contains(target))
			throw new ArgumentException($"{target} is not one the order can go to.", nameof(target));

		Give(_aimed(target));
	}

	/// <summary>Goes one step back, if there is a step to go back to.</summary>
	/// <returns>Whether it went back. On the first member's commands it does not, and nothing changes.</returns>
	/// <exception cref="InvalidOperationException">The orders are complete.</exception>
	public bool Back()
	{
		if (Step == OrderStep.Complete)
			throw new InvalidOperationException("The orders are complete, and are not taken back.");

		if (!CanGoBack)
			return false;

		switch (Step)
		{
			case OrderStep.Target:
				Step = _aimedFrom;
				return true;

			case OrderStep.SkillList or OrderStep.ItemList:
				Step = OrderStep.Command;
				ChosenEntry = null;
				return true;
		}

		CombatOrder forgotten = _orders[^1];
		_orders.RemoveAt(_orders.Count - 1);
		CombatantId member = forgotten.Actor;

		switch (forgotten)
		{
			case AttackOrder:
				Aim(target => new AttackOrder(member, target), CombatSide.Enemy, from: OrderStep.Command);
				break;
			case SkillOrder { Target: CombatantId target } skill:
				Aim(chosen => new SkillOrder(member, skill.SkillId, chosen), target.Side, from: OrderStep.SkillList);
				break;
			case ItemOrder { Target: CombatantId target } item:
				Aim(chosen => new ItemOrder(member, item.ItemId, chosen), target.Side, from: OrderStep.ItemList);
				break;
			case FocusOrder or MeditateOrder or SkillOrder:
				Step = OrderStep.SkillList;
				break;
			case ItemOrder:
				Step = OrderStep.ItemList;
				break;
			default:
				Step = OrderStep.Command;
				break;
		}

		ChosenEntry = EntryOf(forgotten);
		return true;
	}

	/// <summary>The entry of the member's list an order of theirs came from, or null for one given from the commands.</summary>
	private int? EntryOf(CombatOrder order)
	{
		int index = order switch
		{
			FocusOrder => Skills.ToList().FindIndex(entry => entry.Kind == SkillEntryKind.Focus),
			MeditateOrder => Skills.ToList().FindIndex(entry => entry.Kind == SkillEntryKind.Meditate),
			SkillOrder skill => Skills.ToList().FindIndex(entry => entry.Skill?.Id == skill.SkillId),
			ItemOrder item => Items.ToList().FindIndex(entry => entry.Item.Id == item.ItemId),
			_ => -1
		};

		return index >= 0 ? index : null;
	}

	private MemberMenu Menu => Step != OrderStep.Complete
		? _members[_orders.Count]
		: throw new InvalidOperationException("Every member has an order already.");

	/// <summary>An order aimed at one combatant waits for its target; one aimed at every enemy is given now.</summary>
	private void AimOrGive(SkillTarget aim, Func<CombatantId?, CombatOrder> order, OrderStep from)
	{
		switch (aim)
		{
			case SkillTarget.OneFoe:
				Aim(target => order(target), CombatSide.Enemy, from);
				break;
			case SkillTarget.OneAlly:
				Aim(target => order(target), CombatSide.Party, from);
				break;
			case SkillTarget.AllFoes:
				Give(order(null));
				break;
			default:
				throw new InvalidOperationException($"An entry has the target {aim}, which its values refuse.");
		}
	}

	private void Aim(Func<CombatantId, CombatOrder> order, CombatSide side, OrderStep from)
	{
		_aimed = order;
		_aimedFrom = from;
		TargetSide = side;
		Step = OrderStep.Target;
	}

	/// <summary>Keeps the member's order, and the next member chooses, or the orders are complete.</summary>
	private void Give(CombatOrder order)
	{
		_orders.Add(order);
		_aimed = null;
		ChosenEntry = null;
		Step = _orders.Count == _members.Count ? OrderStep.Complete : OrderStep.Command;
	}

	private void Require(OrderStep step, string what)
	{
		if (Step != step)
			throw new InvalidOperationException($"Cannot {what} at {Step}.");
	}
}
