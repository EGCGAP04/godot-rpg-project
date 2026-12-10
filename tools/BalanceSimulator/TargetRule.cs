using System.Linq;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Whom a strategy aims at. It is a class of its own so that strategies compared with each
/// other share it: what tells them apart is then what they do, never whom they do it to.
/// </summary>
public static class TargetRule
{
	/// <summary>The first enemy standing, in the group's order.</summary>
	public static CombatantId FirstStanding(CombatRunner fight) => fight.Enemies.First(enemy => !enemy.IsDown).Id;
}
