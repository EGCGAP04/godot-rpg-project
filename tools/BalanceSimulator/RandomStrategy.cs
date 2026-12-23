using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Someone pressing buttons: walks the game's own combat menu, and at each step picks any of
/// what can be chosen there, each as likely. It never flees.
/// </summary>
/// <remarks>
/// <para>
/// It goes through <see cref="OrderEntry"/>, the menu the combat screen shows, so it can do
/// whatever the player can and nothing else. The odds are of each step, not of each order: an
/// attack is as likely as opening the list of skills, however many it has.
/// </para>
/// <para>
/// <b>Its dice are its own,</b> so the rolls of the fight stay the fight's. They go on from
/// one round to the next, so one of these plays one fight.
/// </para>
/// </remarks>
public sealed class RandomStrategy : IPartyStrategy
{
	private static readonly CombatCommand[] Commands = Enum.GetValues<CombatCommand>().Where(command => command != CombatCommand.Flee).ToArray();

	private readonly ICombatRandom _dice;

	public RandomStrategy(ICombatRandom dice)
	{
		_dice = dice ?? throw new ArgumentNullException(nameof(dice));
	}

	public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight)
	{
		OrderEntry menu = OrderEntry.For(fight);

		while (menu.Step != OrderStep.Complete)
		{
			switch (menu.Step)
			{
				case OrderStep.Command:
					menu.Choose(AnyOf(Commands.Where(menu.CanChoose)));
					break;
				case OrderStep.SkillList:
					menu.ChooseSkill(AnyOf(Open(menu.Skills.Select(entry => entry.CanChoose))));
					break;
				case OrderStep.ItemList:
					menu.ChooseItem(AnyOf(Open(menu.Items.Select(entry => entry.CanChoose))));
					break;
				case OrderStep.Target:
					menu.ChooseTarget(AnyOf(menu.Targets));
					break;
				default:
					throw new InvalidOperationException($"The menu is at {menu.Step}, which this strategy does not know.");
			}
		}

		return menu.Orders;
	}

	/// <summary>The positions of a list's entries that can be chosen.</summary>
	private static IEnumerable<int> Open(IEnumerable<bool> canChoose) =>
		canChoose.Select((can, index) => (can, index)).Where(entry => entry.can).Select(entry => entry.index);

	private T AnyOf<T>(IEnumerable<T> choices)
	{
		T[] list = choices.ToArray();
		return list[_dice.Index(list.Length)];
	}
}
