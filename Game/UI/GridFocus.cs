using System;
using System.Collections.Generic;

/// <summary>
/// Where the focus goes, one step in a direction, in a grid of entries filled by rows,
/// some of which cannot be chosen: the combat screen's lists of skills and items (#106).
/// </summary>
/// <remarks>
/// <para>
/// Engine-free, so the way through a grid is tested without a screen, which only gives
/// Godot's focus to the entry this answers.
/// </para>
/// <para>
/// <b>Left and right walk the entries in their order,</b> from the end of one row to the
/// start of the next, and go round the grid, so every entry that can be chosen is
/// reached by them alone. <b>Up and down go to the row above or below,</b> round the
/// grid's rows: to the same column, or else to the nearest one in that row that can be
/// chosen, the left one on a tie, and past a row with none. An entry that cannot be chosen
/// is passed over, and if no other can be reached that way, the focus stays.
/// </para>
/// <para>
/// The first version walked only round the row or the column, which left an entry on a
/// diagonal out of reach: of three entries with the first disabled, the third (found in
/// review).
/// </para>
/// </remarks>
public static class GridFocus
{
	/// <summary>The entry the focus goes to from <paramref name="current"/>, one step in one direction.</summary>
	/// <param name="canChoose">Whether each entry can be chosen, in their order.</param>
	/// <param name="columns">How many columns the grid has. The entries fill it by rows.</param>
	/// <param name="current">The entry the focus is on.</param>
	/// <param name="columnStep">-1 for left, 1 for right, 0 for neither.</param>
	/// <param name="rowStep">-1 for up, 1 for down, 0 for neither.</param>
	/// <returns>The entry to give the focus to: <paramref name="current"/> when no other can take it.</returns>
	/// <exception cref="ArgumentOutOfRangeException">There is no column, or <paramref name="current"/> is not an entry.</exception>
	/// <exception cref="ArgumentException">The step is not one place in one direction.</exception>
	public static int Move(IReadOnlyList<bool> canChoose, int columns, int current, int columnStep, int rowStep)
	{
		ArgumentNullException.ThrowIfNull(canChoose);

		if (columns < 1)
			throw new ArgumentOutOfRangeException(nameof(columns), columns, "A grid has one column at least.");

		if (current < 0 || current >= canChoose.Count)
			throw new ArgumentOutOfRangeException(nameof(current), current, $"The grid has {canChoose.Count} entries.");

		if (Math.Abs(columnStep) + Math.Abs(rowStep) != 1)
			throw new ArgumentException($"A step is one place in one direction, not ({columnStep}, {rowStep}).");

		return columnStep != 0
			? AlongTheEntries(canChoose, current, columnStep)
			: AcrossTheRows(canChoose, columns, current, rowStep);
	}

	private static int AlongTheEntries(IReadOnlyList<bool> canChoose, int current, int step)
	{
		int count = canChoose.Count;

		for (int moved = 1; moved < count; moved++)
		{
			int index = ((current + step * moved) % count + count) % count;

			if (canChoose[index])
				return index;
		}

		return current;
	}

	private static int AcrossTheRows(IReadOnlyList<bool> canChoose, int columns, int current, int step)
	{
		int rows = (canChoose.Count + columns - 1) / columns;
		int row = current / columns;
		int column = current % columns;

		for (int moved = 1; moved < rows; moved++)
		{
			int other = ((row + step * moved) % rows + rows) % rows;

			// The same column first, then one further each way, the left one first.
			for (int distance = 0; distance < columns; distance++)
			{
				foreach (int near in new[] { column - distance, column + distance })
				{
					int index = other * columns + near;

					if (near >= 0 && near < columns && index < canChoose.Count && canChoose[index])
						return index;
				}
			}
		}

		return current;
	}
}
