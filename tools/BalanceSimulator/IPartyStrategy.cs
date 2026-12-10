using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// A way to play the party's side of a fight: what each member is told to do, round after
/// round. It stands where the combat screen's menu stands in the game.
/// </summary>
/// <remarks>
/// It gives orders and nothing else: the fight's dice are not its own, and the runner refuses
/// whatever the game's menu would not offer. <see cref="PartyStrategies"/> has them by name.
/// </remarks>
public interface IPartyStrategy
{
	/// <summary>
	/// The round's orders, one for each of <see cref="CombatRunner.MembersToOrder"/>. Asked
	/// once a round, while the fight waits for them, and it changes nothing in the fight.
	/// </summary>
	IReadOnlyList<CombatOrder> OrdersFor(CombatRunner fight);
}
