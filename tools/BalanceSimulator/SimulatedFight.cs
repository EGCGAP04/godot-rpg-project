using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>How a simulated fight ended.</summary>
public enum FightEnding
{
	/// <summary>Every enemy went down.</summary>
	Won,

	/// <summary>The whole party went down.</summary>
	Lost,

	/// <summary>It reached the most rounds it was given and was cut there: neither won nor lost.</summary>
	TimedOut
}

/// <summary>One fight, run to its end or to its last round.</summary>
/// <param name="Case">What was fought.</param>
/// <param name="Seed">The seed of its dice, which repeats it with the same strategy.</param>
/// <param name="Ending">How it ended.</param>
/// <param name="Rounds">The rounds it took: for one cut short, the most it was given.</param>
/// <param name="Events">Everything that happened, in order.</param>
/// <param name="Aftermath">What the party leaves with, by the game's own rules. Null for a fight cut short, which leaves nothing.</param>
public sealed record SimulatedFight(FightCase Case, int Seed, FightEnding Ending, int Rounds, IReadOnlyList<CombatEvent> Events, CombatAftermath Aftermath);
