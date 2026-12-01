using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The debug tooling's overlay (#75): where the run is, a jump to any world and cycle, the
/// language, the party (#92, in <see cref="PartyPanel"/>), the items (#106, in
/// <see cref="InventoryPanel"/>), every flag of the catalogue with
/// its value, the snapshots, a reset of the persistent flags, and the history of fights. <see cref="DebugTools"/> opens and closes
/// it; the rows are built here, from the catalogue, when it opens.
/// </summary>
/// <remarks>
/// <para>
/// While a fight is in progress, the overlay says so under where the run is, and nothing in
/// it changes the party or the items: the two panels lock themselves, and every snapshot's
/// <i>Restore</i> is disabled (#107). Taking a snapshot, the flags, the language and the jump,
/// which the game refuses during a fight, still work. It follows
/// <see cref="DebugTools.FightChanged"/>, so a fight that ends while it is open unlocks it.
/// </para>
/// <para>
/// Every change goes through the registry's API, so its signals fire as if the game had
/// made it, and the overlay listens to <c>FlagChanged</c>, so a change the game makes
/// while it is open shows too.
/// </para>
/// <para>
/// Its text is not translated: it is a tool, not part of the game, so it is in English
/// and has no keys. The panel turns auto-translation off, and every control inherits it.
/// </para>
/// </remarks>
public partial class DebugOverlay : CanvasLayer
{
	private const int FontSize = 10;
	private const int MaxCycle = 99;
	private static readonly Color PanelColour = new(0.1f, 0.1f, 0.1f);
	private static readonly Color FieldColour = new(0.16f, 0.16f, 0.16f);
	private static readonly Color FieldBorderColour = new(0.45f, 0.45f, 0.45f);

	private readonly Dictionary<string, Control> _flagControls = new();

	private DecisionState _state;
	private VBoxContainer _content;
	private Label _position;
	private OptionButton _jumpWorld;
	private SpinBox _jumpCycle;
	private Label _jumpWarning;
	private LineEdit _snapshotName;
	private VBoxContainer _snapshotList;
	private readonly List<Button> _restoreButtons = new();
	private VBoxContainer _fightList;
	private Label _fightNote;

	public override void _Ready()
	{
		_state = DecisionRegistry.Instance.State;
		_content = GetNode<VBoxContainer>("Panel/Scroll/Content");
		var panel = GetNode<Panel>("Panel");
		panel.Theme = new Theme { DefaultFontSize = FontSize };

		// The default theme draws a text field as a line under it with rounded ends, which
		// at this size read as a box with its bottom border cut. A whole border instead,
		// for every field of the overlay, the number boxes' included.
		var field = new StyleBoxFlat { BgColor = FieldColour, BorderColor = FieldBorderColour };
		field.SetBorderWidthAll(1);
		field.SetContentMarginAll(4);
		panel.Theme.SetStylebox("normal", "LineEdit", field);

		// The default unticked box is dark grey with a faint edge, and on this panel it could
		// hardly be told from the background. Drawn like the text fields instead: their fill,
		// inside their border. The ticked one is left as it is, since it stands out already.
		panel.Theme.SetIcon("unchecked", "CheckBox", UntickedBox(FieldBorderColour));
		panel.Theme.SetIcon("unchecked_disabled", "CheckBox", UntickedBox(FieldBorderColour.Darkened(0.4f)));

		// Opaque: the default panel lets the world show through, and the check boxes were
		// lost against the tiles behind them.
		panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = PanelColour });

		BuildPosition();
		BuildLanguage();
		BuildParty();
		BuildItems();
		BuildFlags();
		BuildSnapshots();
		BuildFights();

		_state.FlagChanged += OnFlagChanged;
		GameState.Instance.WorldChanged += OnWorldChanged;
		DebugTools.Instance.FightChanged += OnFightChanged;
		OnFightChanged();
		_jumpWorld.CallDeferred(Control.MethodName.GrabFocus);
	}

	/// <summary>A box the size of Godot's own, filled like a text field and edged in <paramref name="border"/>.</summary>
	private static ImageTexture UntickedBox(Color border)
	{
		const int Size = 16;
		Image image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
		image.Fill(Colors.Transparent);
		image.FillRect(new Rect2I(1, 1, Size - 2, Size - 2), border);
		image.FillRect(new Rect2I(2, 2, Size - 4, Size - 4), FieldColour);
		return ImageTexture.CreateFromImage(image);
	}

	/// <summary>
	/// Empties a list the overlay rebuilds. Each row leaves the tree at once, and is freed at
	/// the end of the frame: freed alone, it stayed for that frame beside the new ones, and
	/// the list showed twice.
	/// </summary>
	private static void Empty(Node list)
	{
		foreach (Node child in list.GetChildren())
		{
			list.RemoveChild(child);
			child.QueueFree();
		}
	}

	public override void _ExitTree()
	{
		_state.FlagChanged -= OnFlagChanged;
		GameState.Instance.WorldChanged -= OnWorldChanged;
		DebugTools.Instance.FightChanged -= OnFightChanged;
	}

	/// <summary>Shows the note and disables every snapshot's <i>Restore</i> while a fight is in progress, and the other way round.</summary>
	private void OnFightChanged()
	{
		bool locked = DebugTools.Instance.FightInProgress;
		_fightNote.Visible = locked;

		foreach (Button restore in _restoreButtons)
			restore.Disabled = locked;
	}

	// --- Where the run is, and the jump ---

	private void BuildPosition()
	{
		_content.AddChild(new Label { Text = "Debug (F3 closes)" });
		_position = new Label();
		_content.AddChild(_position);

		_fightNote = new Label { Text = DebugTools.FightInProgressNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
		_content.AddChild(_fightNote);

		var row = new HBoxContainer();
		row.AddChild(new Label { Text = "Jump to" });

		_jumpWorld = new OptionButton();
		foreach (World world in Enum.GetValues<World>())
			_jumpWorld.AddItem(world.ToString(), (int)world);
		_jumpWorld.Selected = (int)GameState.Instance.CurrentWorld;
		_jumpWorld.ItemSelected += _ => UpdateJumpWarning();
		row.AddChild(_jumpWorld);

		row.AddChild(new Label { Text = "cycle" });
		_jumpCycle = new SpinBox { MinValue = CycleProgression.FirstCycle, MaxValue = MaxCycle, Rounded = true, Value = GameState.Instance.CurrentCycle };
		row.AddChild(_jumpCycle);

		var jump = new Button { Text = "Jump" };
		jump.Pressed += OnJumpPressed;
		row.AddChild(jump);

		_jumpWarning = new Label();
		row.AddChild(_jumpWarning);
		_content.AddChild(row);

		UpdatePosition();
	}

	private void OnJumpPressed()
	{
		var target = new CyclePosition((World)_jumpWorld.GetSelectedId(), (int)_jumpCycle.Value);

		// Closed first, so the tree is as it was and the fade can be seen.
		DebugTools.Instance.Close();
		GameState.Instance.RequestJump(target);
	}

	private void UpdatePosition()
	{
		_position.Text = $"Now: {GameState.Instance.CurrentWorld}, cycle {GameState.Instance.CurrentCycle}";
		UpdateJumpWarning();
	}

	// The jump can reach a world the flags keep closed tonight; this is the one place the
	// tool steps outside the game's rules, so it says so.
	private void UpdateJumpWarning()
	{
		var world = (World)_jumpWorld.GetSelectedId();
		bool open = world == World.Real || DecisionRegistry.Instance.Unlocks.IsUnlocked(world);
		_jumpWarning.Text = open ? "" : "(closed tonight)";
	}

	private void OnWorldChanged(World world) => UpdatePosition();

	// --- Language ---

	private void BuildLanguage()
	{
		var row = new HBoxContainer();
		row.AddChild(new Label { Text = "Language" });

		var locales = new OptionButton();
		string current = TranslationServer.GetLocale().Split('_')[0];

		for (int i = 0; i < LocalizationNames.Locales.Count; i++)
			locales.AddItem(LocalizationNames.Locales[i], i);

		locales.Selected = Math.Max(0, LocalizationNames.Locales.ToList().IndexOf(current));
		locales.ItemSelected += index => TranslationServer.SetLocale(LocalizationNames.Locales[(int)index]);
		row.AddChild(locales);
		_content.AddChild(row);
	}

	// --- The party ---

	private void BuildParty()
	{
		AddHeading("Party");
		_content.AddChild(new PartyPanel());
	}

	// --- The items ---

	private void BuildItems()
	{
		AddHeading("Items");
		_content.AddChild(new InventoryPanel());
	}

	// --- Flags ---

	private void BuildFlags()
	{
		AddHeading("Flags");

		foreach (FlagDeclaration flag in _state.Catalogue.Flags.Values.OrderBy(flag => flag.Name, StringComparer.Ordinal))
		{
			var row = new HBoxContainer { TooltipText = flag.Description };
			row.AddChild(new Label { Text = flag.Name, CustomMinimumSize = new Vector2(200, 0), TooltipText = flag.Description, MouseFilter = Control.MouseFilterEnum.Pass });
			row.AddChild(new Label { Text = flag.Lifetime.ToString().ToLowerInvariant(), CustomMinimumSize = new Vector2(80, 0) });

			Control control = flag.Type == FlagType.Bool ? FlagCheckBox(flag.Name) : CounterSpinBox(flag.Name);
			row.AddChild(control);
			_flagControls[flag.Name] = control;
			_content.AddChild(row);
		}
	}

	private CheckBox FlagCheckBox(string name)
	{
		var box = new CheckBox { ButtonPressed = _state.GetFlag(name) };
		box.Toggled += pressed => _state.SetFlag(name, pressed);
		return box;
	}

	private SpinBox CounterSpinBox(string name)
	{
		var box = new SpinBox { MinValue = 0, MaxValue = int.MaxValue, Rounded = true, Value = _state.GetCounter(name) };

		// The registry only adds, so the new value is reached by the difference. Both are 0
		// or more, so the subtraction cannot overflow.
		box.ValueChanged += value => _state.AddToCounter(name, (int)value - _state.GetCounter(name));
		return box;
	}

	private void OnFlagChanged(string name)
	{
		if (_flagControls.TryGetValue(name, out Control control))
		{
			if (control is CheckBox box)
				box.SetPressedNoSignal(_state.GetFlag(name));
			else if (control is SpinBox spin)
				spin.SetValueNoSignal(_state.GetCounter(name));
		}

		// A fight raises FlagChanged on its total once it is in the history.
		if (DecisionState.FightCounters.Contains(name))
			RefreshFights();

		UpdateJumpWarning();
	}

	// --- Snapshots and the persistent flags ---

	private void BuildSnapshots()
	{
		AddHeading("Snapshots (cycle and run flags, the fights, the party and the items)");

		var row = new HBoxContainer();
		_snapshotName = new LineEdit { PlaceholderText = "name, or empty for a number", CustomMinimumSize = new Vector2(200, 0) };
		row.AddChild(_snapshotName);

		var take = new Button { Text = "Take" };
		take.Pressed += OnTakePressed;
		row.AddChild(take);
		_content.AddChild(row);

		_snapshotList = new VBoxContainer();
		_content.AddChild(_snapshotList);
		RefreshSnapshots();

		var reset = new Button { Text = "Reset persistent flags", SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
		reset.Pressed += () => _state.ResetPersistent();
		_content.AddChild(reset);
	}

	private void OnTakePressed()
	{
		var position = new CyclePosition(GameState.Instance.CurrentWorld, GameState.Instance.CurrentCycle);
		DebugTools.Instance.Shelf.Take(_state, Party.Instance.State, Inventory.Instance.State, position, _snapshotName.Text);
		_snapshotName.Text = "";
		RefreshSnapshots();
	}

	private void RefreshSnapshots()
	{
		Empty(_snapshotList);
		_restoreButtons.Clear();

		foreach (ShelvedSnapshot snapshot in DebugTools.Instance.Shelf.Snapshots)
		{
			string name = snapshot.Name;
			var row = new HBoxContainer();
			row.AddChild(new Label { Text = $"{name}  ({snapshot.TakenAt.World}, cycle {snapshot.TakenAt.Cycle})", CustomMinimumSize = new Vector2(280, 0) });

			// A fight in progress would write its own copy of the party and the items over it.
			var restore = new Button { Text = "Restore", Disabled = DebugTools.Instance.FightInProgress };
			_restoreButtons.Add(restore);
			restore.Pressed += () =>
			{
				DebugTools.Instance.Shelf.Restore(_state, Party.Instance.State, Inventory.Instance.State, name);

				// The list follows the totals' FlagChanged, and a snapshot with the same totals
				// raises none, though its fights may be others.
				RefreshFights();
			};
			row.AddChild(restore);

			var delete = new Button { Text = "Delete" };
			delete.Pressed += () =>
			{
				DebugTools.Instance.Shelf.Remove(name);
				RefreshSnapshots();
			};
			row.AddChild(delete);
			_snapshotList.AddChild(row);
		}
	}

	// --- Fights ---

	private void BuildFights()
	{
		AddHeading("Fights");
		_fightList = new VBoxContainer();
		_content.AddChild(_fightList);
		RefreshFights();
	}

	private void RefreshFights()
	{
		Empty(_fightList);

		if (_state.Combats.Count == 0)
			_fightList.AddChild(new Label { Text = "none yet" });

		foreach (CombatRecord fight in _state.Combats)
			_fightList.AddChild(new Label { Text = fight.ToString() });
	}

	private void AddHeading(string text)
	{
		_content.AddChild(new HSeparator());
		_content.AddChild(new Label { Text = text });
	}
}
