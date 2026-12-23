using System;
using System.Collections.Generic;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Runs fights on the game's combat core with nobody at the controls: a strategy gives the
/// orders, and every enemy attack is answered with the whole of its damage, because nobody
/// dodges.
/// </summary>
/// <remarks>
/// <b>The dice are the game's,</b> one <see cref="SeededCombatRandom"/> per fight, and only
/// the fight rolls them. So a fight is the one the game plays from the same seed, as long as
/// the party is the same and is given the same orders.
/// </remarks>
public sealed class FightSimulator
{
	private readonly StatFormulas _formulas;
	private readonly CombatTuningValues _tuning;
	private readonly int _maxRounds;

	/// <param name="maxRounds">
	/// The most rounds a fight is given, 1 or more. Nothing in the rules keeps two sides that
	/// heal faster than they hurt from fighting for ever.
	/// </param>
	public FightSimulator(LoadedGame game, int maxRounds)
	{
		ArgumentNullException.ThrowIfNull(game);

		if (maxRounds < 1)
			throw new ArgumentOutOfRangeException(nameof(maxRounds), maxRounds, "A fight is given 1 round or more.");

		_formulas = new StatFormulas(game.StatTuning);
		_tuning = game.CombatTuning;
		_maxRounds = maxRounds;
	}

	/// <summary>Runs one fight of a case from a seed.</summary>
	/// <param name="strategy">Who plays it. One that rolls dice of its own has to be new, or it does not repeat.</param>
	/// <exception cref="InvalidOperationException">The party fled, which no strategy here does: a report would have no column for it.</exception>
	public SimulatedFight Run(FightCase fightCase, IPartyStrategy strategy, int seed)
	{
		ArgumentNullException.ThrowIfNull(fightCase);
		ArgumentNullException.ThrowIfNull(strategy);

		CombatLineup lineup = fightCase.Lineup;
		CombatRunner fight = CombatRunner.Start(lineup.Party, lineup.Enemies, lineup.Items, canFlee: !lineup.Encounter.CannotFlee, _formulas, _tuning, new SeededCombatRandom(seed));
		var events = new List<CombatEvent>();

		while (fight.Step != CombatStep.Finished)
		{
			if (fight.Step == CombatStep.EnemyAttackPending)
				fight.AnswerEnemyAttack(fight.PendingAttack.Result.Damage);
			else if (fight.Round <= _maxRounds)
				fight.SubmitOrders(strategy.OrdersFor(fight));
			else
				return new SimulatedFight(fightCase, seed, FightEnding.TimedOut, _maxRounds, events, Aftermath: null);

			events.AddRange(fight.TakeEvents());
		}

		return new SimulatedFight(fightCase, seed, EndingOf(fight.Result), fight.Round, events, CombatAftermath.Of(lineup, fight));
	}

	private static FightEnding EndingOf(CombatResult result) => result switch
	{
		CombatResult.Won => FightEnding.Won,
		CombatResult.Lost => FightEnding.Lost,
		_ => throw new InvalidOperationException($"A simulated fight ended as {result}, which no strategy should bring about.")
	};
}
