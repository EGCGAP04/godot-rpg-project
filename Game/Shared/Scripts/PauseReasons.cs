using System;
using System.Collections.Generic;

/// <summary>Something the scene tree is paused for. It stays paused while any is held.</summary>
public enum PauseReason
{
	/// <summary>A fight is on screen, and exploration waits behind it.</summary>
	Combat,

	/// <summary>A conversation the game forced stops the world, timers included.</summary>
	ForcedConversation,

	/// <summary>The player's menu is open.</summary>
	Menu,

	/// <summary>The debug overlay is open.</summary>
	DebugOverlay
}

/// <summary>
/// Every reason the scene tree is paused for at one moment. The tree is paused while any
/// is held. Deliberately a plain C# class with no Godot dependency, so the rule is
/// unit-tested without the engine; the <c>Pause</c> autoload holds one and is the only
/// code that writes the tree's pause.
/// </summary>
/// <remarks>
/// <para>
/// Before #107, four places paused the tree and each guessed whether the pause was its
/// own, which left two gaps (both measured headless): the debug overlay opened during a
/// fight's fade out was left with the world running behind it once the fight ended, and
/// a forced conversation that started while the overlay was open was unpaused when the
/// overlay closed. With every reason held at once, neither can happen.
/// </para>
/// <para>
/// Adding a reason already held, or removing one that is not, throws. Each holder adds
/// its reason once and removes it once, so either is a mistake in that holder's code,
/// which should be seen rather than absorbed.
/// </para>
/// </remarks>
public sealed class PauseReasons
{
	private readonly HashSet<PauseReason> _held = new();

	/// <summary>Whether any reason is held, which is whether the tree is paused.</summary>
	public bool IsPaused => _held.Count > 0;

	/// <summary>Whether the tree is paused for this reason.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The reason is not one of the enum's.</exception>
	public bool Holds(PauseReason reason)
	{
		CheckDefined(reason);
		return _held.Contains(reason);
	}

	/// <summary>Pauses the tree for a reason, on top of any other held.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The reason is not one of the enum's.</exception>
	/// <exception cref="InvalidOperationException">The reason is already held. Nothing changes then.</exception>
	public void Add(PauseReason reason)
	{
		CheckDefined(reason);

		if (!_held.Add(reason))
			throw new InvalidOperationException($"The tree is already paused for {reason}.");
	}

	/// <summary>Lets go of a reason. The tree stays paused if another is held.</summary>
	/// <exception cref="ArgumentOutOfRangeException">The reason is not one of the enum's.</exception>
	/// <exception cref="InvalidOperationException">The reason is not held. Nothing changes then.</exception>
	public void Remove(PauseReason reason)
	{
		CheckDefined(reason);

		if (!_held.Remove(reason))
			throw new InvalidOperationException($"The tree is not paused for {reason}.");
	}

	private static void CheckDefined(PauseReason reason)
	{
		if (!Enum.IsDefined(reason))
			throw new ArgumentOutOfRangeException(nameof(reason), reason, "There is no such reason to pause.");
	}
}
