using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GodotRPGProject.BalanceSimulator;

/// <summary>
/// Writes a Markdown table with its columns padded to one width, so it reads the same in a
/// terminal as where it is rendered.
/// </summary>
public static class MarkdownTable
{
	/// <summary>Writes a table, with the columns of text to the left and the rest, numbers, to the right.</summary>
	/// <param name="textColumns">How many columns, from the first, are text.</param>
	/// <param name="rows">Each with a cell for every header.</param>
	public static string Of(IReadOnlyList<string> headers, int textColumns, IReadOnlyList<IReadOnlyList<string>> rows)
	{
		if (rows.Any(row => row.Count != headers.Count))
			throw new ArgumentException($"Every row has {headers.Count} cells, one for each header.", nameof(rows));

		// Three is the least a column of dashes takes with its colon.
		int[] widths = headers.Select((header, column) => Math.Max(3, rows.Select(row => row[column].Length).Append(header.Length).Max())).ToArray();
		var table = new StringBuilder();

		Write(headers.Select(Padded));
		Write(widths.Select((width, column) => column < textColumns ? new string('-', width) : new string('-', width - 1) + ":"));

		foreach (IReadOnlyList<string> row in rows)
			Write(row.Select(Padded));

		return table.ToString();

		string Padded(string cell, int column) => column < textColumns ? cell.PadRight(widths[column]) : cell.PadLeft(widths[column]);

		void Write(IEnumerable<string> cells) => table.Append("| ").AppendJoin(" | ", cells).Append(" |\n");
	}
}
