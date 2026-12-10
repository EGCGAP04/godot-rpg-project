using System;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>Exercises <see cref="MarkdownTable"/>.</summary>
public class MarkdownTableTests
{
	[Fact]
	public void TheColumns_ArePadded_TextToTheLeftAndNumbersToTheRight()
	{
		string table = MarkdownTable.Of(new[] { "Group", "Won", "HP" }, textColumns: 1, new[] { new[] { "a", "1.5%", "9" }, new[] { "patrol", "100.0%", "—" } });

		Assert.Equal(
			"| Group  |    Won |  HP |\n" +
			"| ------ | -----: | --: |\n" +
			"| a      |   1.5% |   9 |\n" +
			"| patrol | 100.0% |   — |\n",
			table);
	}

	[Fact]
	public void ARowWithACellTooFew_IsRefused()
	{
		Assert.Throws<ArgumentException>(() => MarkdownTable.Of(new[] { "a", "b" }, 1, new[] { new[] { "1" } }));
	}
}
