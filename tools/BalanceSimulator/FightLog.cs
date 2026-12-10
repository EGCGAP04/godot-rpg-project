using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// One fight told line by line: what the combat screen's log says, from
/// <see cref="CombatLog"/> and the game's own text, and what the screen shows around it, the
/// health and mana of everyone as each round starts.
/// </summary>
/// <remarks>
/// The health and mana are copied from the events, which carry the value they leave, as the
/// screen does: nothing here works them out again.
/// </remarks>
public static class FightLog
{
	/// <param name="strategy">The name of the strategy that played it.</param>
	/// <param name="translate">A key's text, as <see cref="GameText.Of"/> gives it.</param>
	public static string Of(SimulatedFight fight, string strategy, Func<string, string> translate)
	{
		ArgumentNullException.ThrowIfNull(fight);
		ArgumentNullException.ThrowIfNull(translate);

		CombatLineup lineup = fight.Case.Lineup;
		CombatantNames names = CombatantNames.Of(lineup, translate);
		Standing[] party = lineup.Party.Select((setup, position) => new Standing(names.Of(CombatantId.Party(position)), setup)).ToArray();
		Standing[] enemies = lineup.Enemies.Select((setup, position) => new Standing(names.Of(CombatantId.Enemy(position)), setup)).ToArray();

		string level = fight.Case.Level is int at ? FormattableString.Invariant($", level {at}") : "";
		var log = new StringBuilder(FormattableString.Invariant($"Seed {fight.Seed}: {lineup.Encounter.Id}, {lineup.World}{level}, {strategy}\n"));

		foreach (CombatEvent happened in fight.Events)
		{
			Copy(happened, id => (id.Side == CombatSide.Party ? party : enemies)[id.Position]);
			string line = CombatLog.LineFor(happened, names, translate);

			if (happened is RoundStarted)
			{
				log.Append($"{line}\n");
				log.Append($"  [{string.Join(", ", party.AsEnumerable())}]\n");
				log.Append($"  [{string.Join(", ", enemies.AsEnumerable())}]\n");
			}
			else if (line != null)
			{
				log.Append($"  {line}\n");
			}
		}

		return log.Append(EndOf(fight)).Append('\n').ToString();
	}

	private static string EndOf(SimulatedFight fight)
	{
		string rounds = FormattableString.Invariant($"{fight.Rounds:N0} {(fight.Rounds == 1 ? "round" : "rounds")}");

		return fight.Ending switch
		{
			FightEnding.Won => $"Won in {rounds}.",
			FightEnding.Lost => $"Lost in {rounds}.",
			FightEnding.TimedOut => $"Cut short after {rounds}, neither won nor lost.",
			_ => throw new ArgumentException($"A fight ended as {fight.Ending}, which the log does not know.", nameof(fight))
		};
	}

	private static void Copy(CombatEvent happened, Func<CombatantId, Standing> find)
	{
		switch (happened)
		{
			case AttackResolved hit:
				find(hit.Target).HealthPoints = hit.HealthAfter;
				break;
			case Healed healed:
				find(healed.Target).HealthPoints = healed.HealthAfter;
				break;
			case Drained drained:
				find(drained.User).HealthPoints = drained.HealthAfter;
				break;
			case SkillUsed used:
				find(used.User).ManaPoints = used.ManaAfter;
				break;
			case Meditated meditated:
				find(meditated.Member).ManaPoints = meditated.ManaAfter;
				break;
		}
	}

	/// <summary>How someone stands: their name, and the health and mana they have left.</summary>
	private sealed class Standing
	{
		private readonly string _name;
		private readonly BaseStats _most;

		public Standing(string name, CombatantSetup setup)
		{
			_name = name;
			_most = setup.Stats;
			HealthPoints = setup.HealthPoints;
			ManaPoints = setup.ManaPoints;
		}

		public int HealthPoints { get; set; }

		public int ManaPoints { get; set; }

		public override string ToString()
		{
			if (HealthPoints == 0)
				return $"{_name} knocked out";

			// Most enemies have no mana, and neither does anyone in the Real world.
			string mana = _most.ManaPoints == 0 ? "" : FormattableString.Invariant($" {ManaPoints}/{_most.ManaPoints} MP");
			return FormattableString.Invariant($"{_name} {HealthPoints}/{_most.HealthPoints} HP{mana}");
		}
	}
}
