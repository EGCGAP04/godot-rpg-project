using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>One row of the report: a case, played with one strategy.</summary>
public sealed record ReportRow(FightCase Case, string Strategy, FightTally Tally);

/// <summary>
/// The report as text: the wins of each strategy in one table, and then a section for each
/// group and party with everything else.
/// </summary>
/// <remarks>
/// <para>
/// Markdown, so it can go into an Issue or a pull request as it is. The same rows always give
/// the same text: no time, no date, and numbers written the same on every machine.
/// </para>
/// <para>
/// <b>It only informs.</b> Nothing in it says whether a number is good.
/// </para>
/// </remarks>
public static class BalanceReport
{
	/// <summary>What an average over no fights shows.</summary>
	private const string Nothing = "—";

	/// <param name="rows">The rows in the order to show them: every case with the same strategies.</param>
	/// <param name="asked">What was asked for, whose numbers the report names.</param>
	public static string Of(IReadOnlyList<ReportRow> rows, SimulatorArguments asked)
	{
		ArgumentNullException.ThrowIfNull(rows);
		ArgumentNullException.ThrowIfNull(asked);

		var report = new StringBuilder();

		report.Append("# Balance report\n\n");
		report.Append(Inv($"{asked.World} world, {asked.Fights:N0} {Counted(asked.Fights, "fight")} per row, run seed {asked.RunSeed}, at most {asked.MaxRounds:N0} {Counted(asked.MaxRounds, "round")} each. "));

		// Half of a 95% interval for a share of one half, the widest there is.
		report.Append(Inv($"Win shares are within ±{98 / Math.Sqrt(asked.Fights):F1} points, with 95% confidence, and closer the further they are from 50%. "));
		report.Append("Rounds are over the fights that ended; what is left and who was knocked out, over those won.\n\n");
		report.Append(Summary(rows));

		foreach (IGrouping<(string, string), ReportRow> section in rows.GroupBy(row => (GroupOf(row), PartyOf(row))))
		{
			ReportRow[] ofTheSection = section.ToArray();

			report.Append($"\n## {GroupOf(ofTheSection[0])}, {asked.World}: {PartyOf(ofTheSection[0])}\n\n");
			report.Append(Results(ofTheSection)).Append('\n');
			report.Append(Hits(ofTheSection));
			report.Append(FightsToLookAt(ofTheSection, asked.MaxRounds));
		}

		return report.ToString();
	}

	private static string Summary(IReadOnlyList<ReportRow> rows)
	{
		string[] strategies = rows.Select(row => row.Strategy).Distinct().ToArray();

		return MarkdownTable.Of(
			new[] { "Group", "Party", "Level" }.Concat(strategies).ToArray(),
			textColumns: 2,
			rows.GroupBy(row => row.Case)
				.Select(ofACase => new[] { GroupOf(ofACase.First()), PartyOf(ofACase.First()), LevelOf(ofACase.First()) }
					.Concat(strategies.Select(strategy => Percent(ofACase.Single(row => row.Strategy == strategy).Tally.WonPercent)))
					.ToArray())
				.ToArray());
	}

	private static string Results(IReadOnlyList<ReportRow> rows) => MarkdownTable.Of(
		new[] { "Level", "Strategy", "Won", "Rounds", "HP left", "Items left", "Knocked out", "Timeouts" },
		textColumns: 2,
		rows.Select(row => new[]
		{
			LevelOf(row),
			row.Strategy,
			Percent(row.Tally.WonPercent),
			Number(row.Tally.Rounds, "F1"),
			row.Tally.HealthLeftPercent is double health ? Inv($"{health:F0}%") : Nothing,
			row.Tally.ItemsLeft is double items ? Inv($"{items:F1} of {row.Case.Lineup.Items.Sum(carried => carried.Count)}") : Nothing,
			Number(row.Tally.KnockedOut, "F2"),
			Inv($"{row.Tally.TimedOut:N0}")
		}).ToArray());

	private static string Hits(IReadOnlyList<ReportRow> rows) => MarkdownTable.Of(
		new[] { "Level", "Strategy", "Side", "Damage per fight", "Missed", "Evaded", "Critical", "Plain hit" },
		textColumns: 3,
		rows.SelectMany(row => new[] { HitsOf(row, "party", row.Tally.Party), HitsOf(row, "enemies", row.Tally.Enemies) }).ToArray());

	private static string[] HitsOf(ReportRow row, string side, SideTally hits)
	{
		return new[]
		{
			LevelOf(row),
			row.Strategy,
			side,
			Number(row.Tally.Fights == 0 ? null : (double)hits.Damage / row.Tally.Fights, "F1"),
			Share(hits.Missed),
			Share(hits.Evaded),
			Share(hits.Critical),
			Share(hits.Plain)
		};

		string Share(long some) => Percent(hits.Hits == 0 ? null : 100.0 * some / hits.Hits);
	}

	/// <summary>
	/// The fights worth running again one by one, with the arguments that do it: for each row
	/// the first that did not end as most of them, the longest, and the first cut short.
	/// </summary>
	private static string FightsToLookAt(IReadOnlyList<ReportRow> rows, int maxRounds)
	{
		var lines = new StringBuilder();

		foreach (ReportRow row in rows)
		{
			FightTally tally = row.Tally;

			if (tally.Won * 2L >= tally.Fights)
				Add("first loss", tally.FirstLost);
			else
				Add("first win", tally.FirstWon);

			if (tally.Longest is var (rounds, longest))
				Add(Inv($"longest, {rounds:N0} {Counted(rounds, "round")}"), longest);

			Add("first timeout", tally.FirstTimedOut);

			void Add(string what, int? seed)
			{
				if (seed is int found)
					lines.Append($"- {(row.Case.Level is null ? "" : $"level {LevelOf(row)}, ")}{row.Strategy}, {what}: `{SimulatorArguments.ForOneFight(row.Case, row.Strategy, found, maxRounds)}`\n");
			}
		}

		return lines.Length == 0 ? "" : $"\nFights to look at:\n{lines}";
	}

	private static string GroupOf(ReportRow row) => row.Case.Lineup.Encounter.Id;

	private static string PartyOf(ReportRow row) => string.Join(", ", row.Case.Lineup.MemberIds);

	private static string LevelOf(ReportRow row) => row.Case.Level is int level ? Inv($"{level}") : "age";

	/// <summary>
	/// A share with one decimal. <c>100.0%</c> means every one and <c>0.0%</c> none: a share
	/// that only rounds to either says which side of it it is on.
	/// </summary>
	private static string Percent(double? share)
	{
		if (share is not double known)
			return Nothing;

		string rounded = Inv($"{known:F1}%");

		return rounded switch
		{
			"100.0%" when known < 100 => ">99.9%",
			"0.0%" when known > 0 => "<0.1%",
			_ => rounded
		};
	}

	private static string Number(double? number, string format) => number is double known ? known.ToString(format, CultureInfo.InvariantCulture) : Nothing;

	private static string Counted(int count, string what) => count == 1 ? what : $"{what}s";

	private static string Inv(FormattableString text) => FormattableString.Invariant(text);
}
