using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The debug tooling (#75), in debug builds only. At startup it applies the preset asked
/// for on the command line, after <c>--</c>: where the run starts, effects on the decision
/// registry's flags, and since #107 the health, mana and items to start with; and it keeps
/// the fight to start with and the seed of every fight, for <c>Main</c> and the combat
/// screen to read. Afterwards, the <c>debug_overlay</c> action (F3) opens and
/// closes <see cref="DebugOverlay"/>. The rules for reading a preset live in
/// <see cref="DebugArguments"/> and <see cref="DebugPreset"/>, which have no Godot
/// dependency and are covered by unit tests.
/// </summary>
/// <remarks>
/// <para>
/// Registered after <c>Pause</c>, <c>DecisionRegistry</c>, <c>Party</c> and
/// <c>Inventory</c> under <c>[autoload]</c>: autoloads enter the tree in that order, and
/// this one needs the registry's state, the party's and the inventory's for the preset and
/// its snapshots, and the pause for its overlay. All of it runs in <c>_EnterTree</c>, before
/// <c>Main</c> reads <c>GameState</c> from its own and takes the snapshot a defeat goes back
/// to, so a run that starts hurt loses back to being hurt.
/// </para>
/// <para>
/// A preset that cannot be read, names a flag, a character, an item or a group wrongly, or
/// sets a value out of range stops the game with exit code 1.
/// A run that went on in the default state instead would look exactly like one that
/// started where it was asked to.
/// </para>
/// <para>
/// While a fight is in progress (<see cref="FightInProgress"/>), the overlay does not change
/// the party or the items, nor restore a snapshot (#107): the fight took its own copy of
/// both when it started and writes it back when it ends, over whatever was changed
/// meanwhile. The combat screen says when it starts and when it goes, and
/// <see cref="FightChanged"/> lets the overlay follow it while it is open.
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

	/// <summary>Emitted when a fight starts or ends, so the overlay can lock and unlock what the fight holds a copy of.</summary>
	[Signal]
	public delegate void FightChangedEventHandler();

	/// <summary>What the overlay says while a fight is in progress.</summary>
	public const string FightInProgressNote = "A fight is in progress: it holds its own copy of the party and the items, and writes it back when it ends.";

	private DebugOverlay _overlay;

	/// <summary>The snapshots taken from the overlay. Here and not in it, so they outlive closing it.</summary>
	public SnapshotShelf Shelf { get; } = new();

	/// <summary>Whether the overlay is open.</summary>
	public bool IsOpen => _overlay != null;

	/// <summary>
	/// The seed every fight of the run uses, from <c>--seed</c> or a preset's <c>seed</c>, so
	/// a fight repeats from the seed it printed (#107). Null when none was given: each fight
	/// then chooses its own.
	/// </summary>
	public int? FixedSeed { get; private set; }

	/// <summary>
	/// The group to fight first, from <c>--fight</c> or a preset's <c>fight</c> (#107):
	/// <c>Main</c> starts it once the first fade in ends, in place of the world's opening
	/// conversation, and the combat screen run on its own fights it instead of its usual
	/// group. Null when none was given.
	/// </summary>
	public EncounterData StartingFight { get; private set; }

	/// <summary>
	/// Whether a fight is in progress: from the moment the combat screen has started until
	/// it leaves the tree, which is after <c>Main</c> has written back what the fight left.
	/// </summary>
	public bool FightInProgress { get; private set; }

	/// <summary>Called by the combat screen once it has started, with true, and as it leaves the tree, with false.</summary>
	public void SetFightInProgress(bool inProgress)
	{
		if (FightInProgress == inProgress)
			return;

		FightInProgress = inProgress;
		EmitSignal(SignalName.FightChanged);
	}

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

		// Under the root, after the main scene, so it is the last node in the tree. Godot
		// hands _Input to the last node first.
		_overlay = GD.Load<PackedScene>("res://Debug/debug_overlay.tscn").Instantiate<DebugOverlay>();
		GetTree().Root.AddChild(_overlay);

		// Paused only once the overlay is in the tree, so a failure above cannot leave the
		// game paused with nothing open to unpause it.
		Pause.Instance.Add(PauseReason.DebugOverlay);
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
		InventoryState inventory = Inventory.Instance.State;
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

		string[] problems = preset.Validate(state.Catalogue, party.Roster, inventory.Catalogue, id => ResourceLoader.Exists(EncounterData.PathOf(id))).ToArray();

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

		// Last, once the world is settled and the effects have recruited whoever they recruit.
		IReadOnlyList<string> outOfRange = preset.ApplyPartyAndItems(party, inventory);

		if (outOfRange.Count > 0)
		{
			Stop(string.Join("\n", outOfRange));
			return;
		}

		if (preset.Fight != null)
		{
			string path = EncounterData.PathOf(preset.Fight);
			StartingFight = ResourceLoader.Load(path) as EncounterData;

			if (StartingFight == null)
			{
				Stop($"'fight' asks for the group '{preset.Fight}', and {path} is not a group of enemies.");
				return;
			}
		}

		FixedSeed = preset.Seed;
		World world = preset.Start.World;

		GD.Print($"Debug: preset applied; starting in {world}, cycle {preset.Start.Cycle}.");

		foreach (FlagDeclaration flag in state.Catalogue.Flags.Values.OrderBy(flag => flag.Name, System.StringComparer.Ordinal))
		{
			string value = flag.Type == FlagType.Bool ? (state.GetFlag(flag.Name) ? "true" : "false") : state.GetCounter(flag.Name).ToString(System.Globalization.CultureInfo.InvariantCulture);
			GD.Print($"Debug:   {flag.Name} = {value}");
		}

		GD.Print($"Debug:   party in the {world} world: {string.Join(", ", party.Members.Select(id => Describe(party, id, world)))}");
		GD.Print($"Debug:   items in the {world} world: {string.Join(", ", inventory.Catalogue.Items.Select(item => $"{item.Id} {inventory.CountOf(world, item.Id)}"))}");

		if (StartingFight != null)
			GD.Print($"Debug:   first fight: {StartingFight.Id}");

		if (FixedSeed != null)
			GD.Print($"Debug:   seed of every fight: {FixedSeed}");
	}

	private static string Describe(PartyState party, string id, World world)
	{
		CharacterProgress progress = party.ProgressOf(id, world);
		BaseStats most = party.StatsOf(id, world);
		return $"{id} (HP {progress.HealthPoints}/{most.HealthPoints}, MP {progress.ManaPoints}/{most.ManaPoints})";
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
