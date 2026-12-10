using System.Collections.Generic;
using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Every member attacks the first enemy standing, every round: the fight of someone who never
/// opens the other menus. It is the floor the other strategies are measured against.
/// </summary>
public sealed class AttackStrategy : IPartyStrategy
{
	public IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight)
	{
		CombatantId target = TargetRule.FirstStanding(fight);
		return fight.MembersToOrder.Select(member => new AttackOrder(member, target)).ToArray();
	}
}
