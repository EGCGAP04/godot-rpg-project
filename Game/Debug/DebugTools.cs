using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The debug tooling (#75), in debug builds only. At startup it applies the preset asked
/// for on the command line, after <c>--</c>: where the run starts, and effects on the
/// decision registry's flags. Afterwards, the <c>debug_overlay</c> action (F3) opens and
/// closes <see cref="DebugOverlay"/>. The rules for reading a preset live in
/// <see cref="DebugArguments"/> and <see cref="DebugPreset"/>, which have no Godot
/// dependency and are covered by unit tests.
/// </summary>
/// <remarks>
/// <para>
/// Registered after <c>Pause</c>, <c>DecisionRegistry</c> and <c>Party</c> under
/// <c>[autoload]</c>: autoloads enter the tree in that order, and this one needs the
/// registry's state, the party's for its snapshots, and the pause for its overlay. All of
/// it runs in <c>_EnterTree</c>, before <c>Main</c> reads <c>GameState</c> from its own.
/// </para>
/// <para>
/// A preset that cannot be read or names a flag wrongly stops the game with exit code 1.
/// A run that went on in the default state instead would look exactly like one that
/// started where it was asked to.
/// </para>
/// <para>
/// The overlay pauses the tree while it is open, through the <c>Pause</c> autoload,
/// which holds every reason the tree is paused for. So closing it leaves the tree paused
/// for a fight or a forced conversation behind it, one that started while it was open
/// included, and a fight that ends behind it does not set the world running (#107).
/// </para>
/// </remarks>
public partial class DebugTools : Node
{
	public static DebugTools Instance { get; private set; }

	/// <summary>
	/// Emitted once the overlay has closed. Whatever it was open over had lost the
	/// keyboard focus to it, and takes it back here.
	/// </summary>
	[Signal]
	public delegate void OverlayClosedEventHandler();

	private DebugOverlay _overlay;

	/// <summary>The snapshots taken from the overlay. Here and not in it, so they outlive closing it.</summary>
	public SnapshotShelf Shelf { get; } = new();

	/// <summary>Whether the overlay is open.</summary>
	public bool IsOpen => _overlay != null;

	public override void _EnterTree()
	{
		// A release build has no debug tooling at all: the node leaves, and Instance
		// stays null, which is how other code can tell.
		if (!OS.IsDebugBuild())
		{
			QueueFree();
			return;
		}

		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
		ApplyStartupPreset();
	}

	// _Input, not _UnhandledInput: a focused control in the overlay, such as the snapshot's
	// name, would otherwise take the key before this sees it.
	public override void _Input(InputEvent @event)
	{
		if (!@event.IsActionPressed("debug_overlay"))
			return;

		GetViewport().SetInputAsHandled();

		if (IsOpen)
			Close();
		else
			Open();
	}

	/// <summary>Opens the overlay over everything else, and pauses the tree.</summary>
	public void Open()
	{
		if (IsOpen)
			return;

		Pause.Instance.Add(PauseReason.DebugOverlay);

		// Under the root, after the main scene, so it is the last node in the tree. Godot
		// hands _Input to the last node first.
		_overlay = GD.Load<PackedScene>("res://Debug/debug_overlay.tscn").Instantiate<DebugOverlay>();
		GetTree().Root.AddChild(_overlay);
	}

	/// <summary>Closes the overlay, and unpauses the tree unless something else holds it paused.</summary>
	public void Close()
	{
		if (!IsOpen)
			return;

		_overlay.QueueFree();
		_overlay = null;

		Pause.Instance.Remove(PauseReason.DebugOverlay);

		EmitSignal(SignalName.OverlayClosed);
	}

	private void ApplyStartupPreset()
	{
		DecisionState state = DecisionRegistry.Instance.State;
		PartyState party = Party.Instance.State;
		DebugPreset preset;

		try
		{
			DebugArguments arguments = DebugArguments.Parse(OS.GetCmdlineUserArgs());

			if (arguments.IsEmpty)
				return;

			DebugPreset file = arguments.PresetPath == null
				? DebugPreset.None
				: DebugPreset.Read(arguments.PresetPath.GetFile(), ReadFile(arguments.PresetPath));

			preset = file.Then(arguments.Overrides);
		}
		catch (DataFileException exception)
		{
			Stop(exception.Message);
			return;
		}

		string[] problems = preset.Validate(state.Catalogue, party.Roster).ToArray();

		if (problems.Length > 0)
		{
			Stop(string.Join("\n", problems));
			return;
		}

		GameState.Instance.StartAt(preset.Start);
		IReadOnlyList<string> refusals = preset.Apply(new DialogueContext(state, party));

		if (refusals.Count > 0)
		{
			Stop(string.Join("\n", refusals));
			return;
		}

		GD.Print($"Debug: preset applied; starting in {preset.Start.World}, cycle {preset.Start.Cycle}.");

		foreach (FlagDeclaration flag in state.Catalogue.Flags.Values.OrderBy(flag => flag.Name, System.StringComparer.Ordinal))
		{
			string value = flag.Type == FlagType.Bool ? (state.GetFlag(flag.Name) ? "true" : "false") : state.GetCounter(flag.Name).ToString(System.Globalization.CultureInfo.InvariantCulture);
			GD.Print($"Debug:   {flag.Name} = {value}");
		}

		GD.Print($"Debug:   party: {string.Join(", ", party.Members)}");
	}

	private void Stop(string problem)
	{
		GD.PushError($"Debug: the preset was not applied, so the game stops.\n{problem}");
		GetTree().Quit(1);
	}

	/// <summary>The text of a preset file, from <c>res://</c> or an absolute path.</summary>
	/// <exception cref="DataFileException">The file cannot be read.</exception>
	private static string ReadFile(string path)
	{
		string text = FileAccess.GetFileAsString(path);
		Error error = FileAccess.GetOpenError();

		if (error != Error.Ok)
			throw new DataFileException(path.GetFile(), "", $"could not read {path}: {error}");

		return text;
	}
}
