using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="GridFocus"/>: left and right walk the entries in order, up and
/// down go to another row, and every entry that can be chosen can be reached.
/// </summary>
public class GridFocusTests
{
	/// <summary>A grid's entries as text: <c>x</c> for one that can be chosen, <c>.</c> for one that cannot.</summary>
	private static bool[] Grid(string entries) => entries.Select(entry => entry == 'x').ToArray();

	private static int Right(string entries, int current, int columns = 2) => GridFocus.Move(Grid(entries), columns, current, 1, 0);

	private static int Left(string entries, int current, int columns = 2) => GridFocus.Move(Grid(entries), columns, current, -1, 0);

	private static int Down(string entries, int current, int columns = 2) => GridFocus.Move(Grid(entries), columns, current, 0, 1);

	private static int Up(string entries, int current, int columns = 2) => GridFocus.Move(Grid(entries), columns, current, 0, -1);

	[Fact]
	public void Right_GoesToTheNextEntry_FromTheEndOfARowToTheStartOfTheNext()
	{
		Assert.Equal(1, Right("xxxx", 0));
		Assert.Equal(2, Right("xxxx", 1));
		Assert.Equal(1, Left("xxxx", 2));
	}

	[Fact]
	public void RightAndLeft_GoRoundTheGrid()
	{
		Assert.Equal(0, Right("xxxx", 3));
		Assert.Equal(3, Left("xxxx", 0));
		Assert.Equal(0, Right("xxx", 2));
	}

	[Fact]
	public void Down_GoesToTheSameColumn_OfTheRowBelow()
	{
		Assert.Equal(2, Down("xxxx", 0));
		Assert.Equal(3, Down("xxxx", 1));
		Assert.Equal(1, Up("xxxx", 3));
	}

	[Fact]
	public void UpAndDown_GoRoundTheRows()
	{
		Assert.Equal(0, Down("xxxx", 2));
		Assert.Equal(2, Up("xxxx", 0));
		Assert.Equal(5, Up("xxxxxx", 1));
	}

	[Fact]
	public void AnEntryOnADiagonal_IsReached_EitherWay()
	{
		// Found in review: walking only round the row or the column, the last could not be reached.
		Assert.Equal(3, Right("x..x", 0));
		Assert.Equal(3, Down("x..x", 0));
		Assert.Equal(0, Up("x..x", 3));
		Assert.Equal(0, Left("x..x", 3));
	}

	[Fact]
	public void OfThreeEntries_WithTheFirstDisabled_TheThirdIsReached()
	{
		// Also found in review: from the second, the row had only the first, and the column nothing below.
		Assert.Equal(2, Right(".xx", 1));
		Assert.Equal(2, Down(".xx", 1));
		Assert.Equal(1, Up(".xx", 2));
		Assert.Equal(1, Left(".xx", 2));
	}

	[Fact]
	public void UpAndDown_PassOverARowWithNothingToChoose()
	{
		Assert.Equal(4, Down("xx..xx", 0));
		Assert.Equal(0, Down("xx..xx", 4));
		Assert.Equal(5, Up("xx..xx", 1));
	}

	[Fact]
	public void InAWiderGrid_UpAndDown_TakeTheNearestColumn_TheLeftOneOnATie()
	{
		Assert.Equal(3, Down("xxx" + "x.x", 1, columns: 3));
		Assert.Equal(5, Down("xxx" + "..x", 0, columns: 3));
		Assert.Equal(0, Up("x.x" + "xxx", 4, columns: 3));
	}

	[Fact]
	public void WithNothingElseToChoose_TheFocusStays()
	{
		Assert.Equal(1, Right(".x..", 1));
		Assert.Equal(1, Left(".x..", 1));
		Assert.Equal(1, Down(".x..", 1));
		Assert.Equal(1, Up(".x..", 1));
		Assert.Equal(0, Right("x", 0));
		Assert.Equal(0, Down("x", 0));
	}

	[Fact]
	public void UpAndDown_StayInAGridOfOneRow()
	{
		Assert.Equal(0, Down("xx", 0));
		Assert.Equal(1, Up("xx", 1));
	}

	[Theory]
	[InlineData(1)]
	[InlineData(-1)]
	public void EveryEntryThatCanBeChosen_IsReachedByLeftOrRightAlone(int step)
	{
		// Every grid of the combat screen's size or smaller, and every start that can be chosen.
		for (int count = 1; count <= 8; count++)
		{
			for (int mask = 0; mask < 1 << count; mask++)
			{
				bool[] grid = Enumerable.Range(0, count).Select(index => (mask & (1 << index)) != 0).ToArray();
				int[] open = Enumerable.Range(0, count).Where(index => grid[index]).ToArray();

				foreach (int start in open)
				{
					var reached = new HashSet<int> { start };
					int current = start;

					for (int press = 0; press < count; press++)
					{
						current = GridFocus.Move(grid, 2, current, step, 0);
						reached.Add(current);
					}

					Assert.Equal(open, reached.Order());
				}
			}
		}
	}

	[Fact]
	public void Move_RefusesWhatIsNotOneStepInAGrid()
	{
		bool[] grid = Grid("xxxx");

		Assert.Throws<ArgumentNullException>(() => GridFocus.Move(null, 2, 0, 1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => GridFocus.Move(grid, 0, 0, 1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => GridFocus.Move(grid, 2, -1, 1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => GridFocus.Move(grid, 2, 4, 1, 0));
		Assert.Throws<ArgumentOutOfRangeException>(() => GridFocus.Move(Array.Empty<bool>(), 2, 0, 1, 0));
		Assert.Throws<ArgumentException>(() => GridFocus.Move(grid, 2, 0, 0, 0));
		Assert.Throws<ArgumentException>(() => GridFocus.Move(grid, 2, 0, 1, 1));
		Assert.Throws<ArgumentException>(() => GridFocus.Move(grid, 2, 0, 2, 0));
		Assert.Throws<ArgumentException>(() => GridFocus.Move(grid, 2, 0, 0, -2));
	}
}
