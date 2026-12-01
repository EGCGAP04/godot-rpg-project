using Godot;

/// <summary>
/// The one owner of the scene tree's pause (#107). Whoever needs the world to stop adds
/// its <see cref="PauseReason"/>, and removes it when it is done; the tree is paused while
/// any is held. The rule lives in <see cref="PauseReasons"/>, which has no Godot
/// dependency and is covered by unit tests.
/// </summary>
/// <remarks>
/// <para>
/// Nothing else writes <c>GetTree().Paused</c>: <c>PauseOwnerTests</c> reads every script
/// as text and fails on any other that does. So nobody has to guess whether a pause was
/// theirs to lift, which is what left the world running behind the debug overlay.
/// </para>
/// <para>
/// First under <c>[autoload]</c>, so it is in the tree before anything that pauses:
/// <c>DebugTools</c> among the autoloads, and <c>Main</c>. Its <c>Instance</c> is set in
/// <c>_EnterTree</c>, for the reason <c>GameState</c> gives.
/// </para>
/// </remarks>
public partial class Pause : Node
{
	public static Pause Instance { get; private set; }

	private readonly PauseReasons _reasons = new();

	/// <summary>Whether the tree is paused for any reason.</summary>
	public bool IsPaused => _reasons.IsPaused;

	public override void _EnterTree()
	{
		Instance = this;
	}

	/// <summary>Whether the tree is paused for this reason.</summary>
	public bool Holds(PauseReason reason) => _reasons.Holds(reason);

	/// <summary>Pauses the tree for a reason, on top of any other held.</summary>
	/// <exception cref="System.InvalidOperationException">The reason is already held. Nothing changes then.</exception>
	public void Add(PauseReason reason)
	{
		_reasons.Add(reason);
		GetTree().Paused = _reasons.IsPaused;
	}

	/// <summary>Lets go of a reason, and unpauses the tree if no other is held.</summary>
	/// <exception cref="System.InvalidOperationException">The reason is not held. Nothing changes then.</exception>
	public void Remove(PauseReason reason)
	{
		_reasons.Remove(reason);
		GetTree().Paused = _reasons.IsPaused;
	}
}
