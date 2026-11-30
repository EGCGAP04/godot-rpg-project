using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace GodotRPGProject.Tests;

/// <summary>
/// Exercises <see cref="PauseReasons"/>: the tree is paused while any reason is held, and
/// each holder adds and removes its own once.
/// </summary>
public class PauseReasonsTests
{
	public static IEnumerable<object[]> EveryReason() => Enum.GetValues<PauseReason>().Select(reason => new object[] { reason });

	[Fact]
	public void Nothing_IsHeldAtFirst()
	{
		var reasons = new PauseReasons();

		Assert.False(reasons.IsPaused);
		Assert.All(Enum.GetValues<PauseReason>(), reason => Assert.False(reasons.Holds(reason)));
	}

	[Theory]
	[MemberData(nameof(EveryReason))]
	public void AReason_PausesUntilItIsRemoved(PauseReason reason)
	{
		var reasons = new PauseReasons();

		reasons.Add(reason);
		Assert.True(reasons.IsPaused);
		Assert.True(reasons.Holds(reason));

		reasons.Remove(reason);
		Assert.False(reasons.IsPaused);
		Assert.False(reasons.Holds(reason));
	}

	[Fact]
	public void TheTree_StaysPausedWhileAnotherReasonIsHeld()
	{
		// The debug overlay opened during a fight's fade out: the fight ends first.
		var reasons = new PauseReasons();
		reasons.Add(PauseReason.Combat);
		reasons.Add(PauseReason.DebugOverlay);

		reasons.Remove(PauseReason.Combat);

		Assert.True(reasons.IsPaused);
		Assert.True(reasons.Holds(PauseReason.DebugOverlay));
		Assert.False(reasons.Holds(PauseReason.Combat));
	}

	[Fact]
	public void TheOrderOfRemoving_DoesNotMatter()
	{
		// A forced conversation that started while the debug overlay was open: the overlay closes first.
		var reasons = new PauseReasons();
		reasons.Add(PauseReason.DebugOverlay);
		reasons.Add(PauseReason.ForcedConversation);

		reasons.Remove(PauseReason.DebugOverlay);
		Assert.True(reasons.IsPaused);

		reasons.Remove(PauseReason.ForcedConversation);
		Assert.False(reasons.IsPaused);
	}

	[Fact]
	public void EveryReason_CanBeHeldAtOnce()
	{
		var reasons = new PauseReasons();

		foreach (PauseReason reason in Enum.GetValues<PauseReason>())
			reasons.Add(reason);

		foreach (PauseReason reason in Enum.GetValues<PauseReason>())
		{
			Assert.True(reasons.IsPaused);
			reasons.Remove(reason);
		}

		Assert.False(reasons.IsPaused);
	}

	[Fact]
	public void AddingAReasonAlreadyHeld_Throws_AndChangesNothing()
	{
		var reasons = new PauseReasons();
		reasons.Add(PauseReason.Menu);

		var exception = Assert.Throws<InvalidOperationException>(() => reasons.Add(PauseReason.Menu));
		Assert.Contains("Menu", exception.Message);

		// Held once, not twice: one removal unpauses.
		reasons.Remove(PauseReason.Menu);
		Assert.False(reasons.IsPaused);
	}

	[Fact]
	public void RemovingAReasonNotHeld_Throws_AndChangesNothing()
	{
		var reasons = new PauseReasons();
		reasons.Add(PauseReason.Combat);

		var exception = Assert.Throws<InvalidOperationException>(() => reasons.Remove(PauseReason.DebugOverlay));
		Assert.Contains("DebugOverlay", exception.Message);

		Assert.True(reasons.IsPaused);
		Assert.True(reasons.Holds(PauseReason.Combat));
	}

	[Fact]
	public void RemovingFromNothing_Throws()
	{
		var reasons = new PauseReasons();

		Assert.Throws<InvalidOperationException>(() => reasons.Remove(PauseReason.Combat));
		Assert.False(reasons.IsPaused);
	}

	[Fact]
	public void AReasonOutsideTheEnum_IsRefused()
	{
		var reasons = new PauseReasons();
		var unknown = (PauseReason)99;

		Assert.Throws<ArgumentOutOfRangeException>(() => reasons.Add(unknown));
		Assert.Throws<ArgumentOutOfRangeException>(() => reasons.Remove(unknown));
		Assert.Throws<ArgumentOutOfRangeException>(() => reasons.Holds(unknown));
		Assert.False(reasons.IsPaused);
	}
}
