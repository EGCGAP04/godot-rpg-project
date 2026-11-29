using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The combat screen: the party against a group, a round at a time. It shows what a
/// <see cref="CombatRunner"/> works out and decides nothing about the fight itself.
/// </summary>
/// <remarks>
/// <para>
/// Everything with a rule is engine-free and tested on its own: <see cref="CombatLineup"/>
/// says who goes in, <see cref="OrderEntry"/> walks the menu, <see cref="CombatLog"/> and
/// <see cref="CombatantNames"/> give the text, and <see cref="CombatAftermath"/> and
/// <see cref="CombatResultPages"/> say what the fight left. What is here is the timing,
/// the input and the controls.
/// </para>
/// <para>
/// <b>The party is not written while the fight is on.</b> The screen keeps its own copy
/// of the health, the mana and the focus shown, and each line of the log copies into it
/// the value its event carries, so the numbers move with the text and not before it: the
/// runner has already worked out the whole round when the first line appears. Between
/// rounds the two agree. <c>Main</c> writes the party once, from <see cref="Aftermath"/>,
/// after <see cref="CombatFinished"/>.
/// </para>
/// <para>
/// <b>The commands are a row,</b> walked with <c>move_left</c> and <c>move_right</c> like
/// the enemies. One the member cannot choose (<see cref="OrderEntry.CanChoose"/>) stays
/// in its place, disabled, and the focus passes over it.
/// </para>
/// <para>
/// <b>The log runs on a clock.</b> Each line waits <see cref="LineDelay"/> before the next
/// one, and <c>confirm</c> ends the wait. An enemy's attack is answered when its turn in
/// the log comes, with the damage the pipeline worked out, so its line appears the moment
/// it is answered. The result pages ignore <c>confirm</c> for <see cref="ResultInputDelay"/>,
/// so a player hurrying the log does not skip the first one.
/// </para>
/// <para>
/// Input is read in <see cref="_Input"/>, before the controls, and every press the screen
/// uses is marked as handled, like the status screen, and so is every event Godot's own
/// navigation could act on (#120, see <see cref="MenuInput"/>). With the debug overlay
/// open it acts on nothing, though its stick still sees every release, and its clock stops. It runs with <c>process_mode = Always</c>, because
/// <c>Main</c> pauses the tree around it.
/// </para>
/// </remarks>
public partial class CombatScreen : CanvasLayer
{
	/// <summary>Emitted when the fight is over and the screen has faded out. It does not free itself.</summary>
	[Signal]
	public delegate void CombatFinishedEventHandler();

	public const string TuningPath = "res://Combat/combat_tuning.tres";

	/// <summary>The group fought when the scene runs on its own, and only then.</summary>
	public const string StandaloneEncounterPath = "res://Enemy/Encounters/demo_patrol.tres";

	private const int LogLines = 4;

	private enum Phase
	{
		/// <summary>Fading in or out: input is ignored.</summary>
		Transition,
		Ordering,
		Playing,
		Result
	}

	/// <summary>The group fought. Set by <c>Main</c> before the screen is added to the tree.</summary>
	[Export]
	public EncounterData Encounter { get; set; }

	/// <summary>How long each line of the log stays before the next, in seconds.</summary>
	[Export]
	public double LineDelay { get; set; } = 0.6;

	/// <summary>How long the result ignores <c>confirm</c> when it appears, in seconds.</summary>
	[Export]
	public double ResultInputDelay { get; set; } = 0.4;

	/// <summary>What the fight left, once it is over. Null until then.</summary>
	public CombatAftermath Aftermath { get; private set; }

	private Phase _phase = Phase.Transition;
	private PartyState _party;
	private CombatLineup _lineup;
	private CombatRunner _runner;
	private CombatantNames _names;
	private OrderEntry _entry;
	private readonly StickPresses _stick = new();

	// The log: what is still to be shown, and the last lines that were.
	private readonly Queue<CombatEvent> _toShow = new();
	private readonly List<CombatEvent> _shown = new();
	private double _wait;

	// What each combatant shows, which follows the log rather than the runner.
	private int[] _partyHealth;
	private int[] _enemyHealth;
	private int[] _partyMana;
	private int[] _partyFocus;

	private ExperienceAward _award;
	private IReadOnlyList<string> _pages;
	private int _page;

	private HBoxContainer _enemies;
	private HBoxContainer _members;
	private Label _logLabel;
	private Label _resultLabel;
	private Control _commands;
	private readonly Dictionary<RowButton, Button> _commandButtons = new();

	/// <summary>
	/// The row of buttons as the scene still has it, until the screen shows the lists of
	/// skills and items: focusing and meditating are the first two entries of the list of
	/// skills, chosen from the row in one press.
	/// </summary>
	private enum RowButton
	{
		Attack,
		Defend,
		Focus,
		Meditate,
		Flee
	}
	private ScreenFade _fade;

	public override void _Ready()
	{
		if (Encounter == null)
		{
			// In the game Main gives every fight its group, and refuses an enemy without one,
			// so a screen with none was added by mistake.
			if (GetTree().CurrentScene != this)
				throw new InvalidOperationException("The combat screen was added without an Encounter.");

			Encounter = GD.Load<EncounterData>(StandaloneEncounterPath);
		}

		_enemies = GetNode<HBoxContainer>("Enemies");
		_members = GetNode<HBoxContainer>("Members");
		_logLabel = GetNode<Label>("LogPanel/LogLabel");
		_resultLabel = GetNode<Label>("LogPanel/ResultLabel");
		_commands = GetNode<Control>("Commands");
		_commandButtons[RowButton.Attack] = GetNode<Button>("Commands/AttackButton");
		_commandButtons[RowButton.Defend] = GetNode<Button>("Commands/DefendButton");
		_commandButtons[RowButton.Focus] = GetNode<Button>("Commands/FocusButton");
		_commandButtons[RowButton.Meditate] = GetNode<Button>("Commands/MeditateButton");
		_commandButtons[RowButton.Flee] = GetNode<Button>("Commands/FleeButton");
		_fade = GetNode<ScreenFade>("ScreenFade");

		_party = Party.Instance.State;
		World world = GameState.Instance.CurrentWorld;
		_lineup = CombatLineup.For(_party, Inventory.Instance.State, world, Encounter.ToValues());

		var random = new SeededCombatRandom();
		_runner = CombatRunner.Start(
			_lineup.Party,
			_lineup.Enemies,
			_lineup.Items,
			canFlee: !_lineup.Encounter.CannotFlee,
			new StatFormulas(GD.Load<StatTuning>(Party.TuningPath).ToValues()),
			GD.Load<CombatTuning>(TuningPath).ToValues(),
			random);

		_partyHealth = _lineup.Party.Select(member => member.HealthPoints).ToArray();
		_enemyHealth = _lineup.Enemies.Select(enemy => enemy.HealthPoints).ToArray();
		_partyMana = _lineup.Party.Select(member => member.ManaPoints).ToArray();
		_partyFocus = new int[_lineup.Party.Count];
		_names = CombatantNames.Of(_lineup, key => Tr(key));

		BuildEnemies();
		BuildMembers();
		foreach ((RowButton command, Button button) in _commandButtons)
			button.Pressed += () => OnCommandPressed(command);

		_commands.Visible = false;
		_resultLabel.Visible = false;

		if (DebugTools.Instance != null)
			DebugTools.Instance.OverlayClosed += OnOverlayClosed;

		GD.Print($"Combat started, seed {random.Seed}. {string.Join(", ", _lineup.MemberIds)} in the {world} world vs {_lineup.Encounter.Id} ({string.Join(", ", _lineup.Encounter.Enemies.Select(enemy => enemy.Id))})");

		// The screen starts black, so the map is never cut away; the first round is
		// ordered once the fade in has finished.
		_phase = Phase.Transition;
		_fade.FadeTo(ScreenFade.Clear, BeginOrders);
	}

	public override void _ExitTree()
	{
		if (DebugTools.Instance != null)
			DebugTools.Instance.OverlayClosed -= OnOverlayClosed;
	}

	public override void _Notification(int what)
	{
		// The names, the numbers, the log and the result are built in code, so a change of
		// language rebuilds them. It can arrive before _Ready.
		if (what != NotificationTranslationChanged || _lineup == null)
			return;

		_names = CombatantNames.Of(_lineup, key => Tr(key));
		RefreshEnemies();
		RefreshMembers();
		RefreshLog();

		if (_phase == Phase.Result)
			ShowPage(keepPage: true);
	}

	public override void _Process(double delta)
	{
		if (DebugTools.Instance?.IsOpen == true)
			return;

		if (_phase == Phase.Playing || _phase == Phase.Result)
			_wait -= delta;

		if (_phase == Phase.Playing && _wait <= 0)
			Advance();
	}

	public override void _Input(InputEvent @event)
	{
		// Every direction is read on every event, before the overlay's guard, so the
		// stick's state sees every release, one made behind the overlay too (#120).
		bool left = _stick.Pressed(@event, "move_left");
		bool right = _stick.Pressed(@event, "move_right");
		bool up = _stick.Pressed(@event, "move_up");
		bool down = _stick.Pressed(@event, "move_down");

		// Godot hands every _Input to the nodes before the controls, so a key pressed in
		// the debug overlay would also act here.
		if (DebugTools.Instance?.IsOpen == true)
			return;

		// Only the screen moves its focus: Godot's own navigation would read the stick
		// early, an arrow's repeats and Space (#120).
		if (MenuInput.IsGodotNavigation(@event))
			GetViewport().SetInputAsHandled();

		bool confirm = @event.IsActionPressed("confirm");
		bool cancel = @event.IsActionPressed("cancel");

		if (!(confirm || cancel || left || right || up || down))
			return;

		// Every one of these is the screen's while it is open.
		GetViewport().SetInputAsHandled();

		switch (_phase)
		{
			case Phase.Ordering when confirm:
				Confirm();
				break;
			case Phase.Ordering when cancel:
				if (_entry.Back())
				{
					// The row has no lists yet: a step back that lands on one goes on to the commands.
					while (_entry.Step is OrderStep.SkillList or OrderStep.ItemList)
						_entry.Back();

					ShowOrderStep();
				}
				break;
			case Phase.Ordering when (left || right) && _entry.Step == OrderStep.Command:
				MoveCommandFocus(left ? Side.Left : Side.Right);
				break;
			case Phase.Ordering when (left || right) && _entry.Step == OrderStep.Target:
				MoveTargetFocus(left ? Side.Left : Side.Right);
				break;
			case Phase.Playing when confirm:
				_wait = 0;
				break;
			case Phase.Result when confirm && _wait <= 0:
				NextPage();
				break;
		}
	}

	// --- Orders ---

	private void BeginOrders()
	{
		_entry = OrderEntry.For(_runner);
		_phase = Phase.Ordering;

		// The log has caught up with the runner here, so the rounds a focus has left are the runner's.
		for (int position = 0; position < _partyFocus.Length; position++)
			_partyFocus[position] = _runner.FocusRoundsLeft(CombatantId.Party(position));

		ShowOrderStep();
	}

	private void Confirm()
	{
		if (_entry.Step == OrderStep.Command && FocusedCommand() is RowButton command)
			Choose(command);
		else if (_entry.Step == OrderStep.Target && FocusedEnemy() is CombatantId target)
			ChooseTarget(target);
	}

	private void OnCommandPressed(RowButton command)
	{
		if (_phase == Phase.Ordering && _entry.Step == OrderStep.Command && CanChoose(command))
			Choose(command);
	}

	private bool CanChoose(RowButton command) => command switch
	{
		RowButton.Attack => _entry.CanChoose(CombatCommand.Attack),
		RowButton.Defend => _entry.CanChoose(CombatCommand.Defend),
		RowButton.Flee => _entry.CanChoose(CombatCommand.Flee),
		RowButton.Focus => _entry.Skills[0].CanChoose,
		_ => _entry.Skills[1].CanChoose
	};

	private void Choose(RowButton command)
	{
		switch (command)
		{
			case RowButton.Attack:
				_entry.Choose(CombatCommand.Attack);
				break;
			case RowButton.Defend:
				_entry.Choose(CombatCommand.Defend);
				break;
			case RowButton.Flee:
				_entry.Choose(CombatCommand.Flee);
				break;
			default:
				_entry.Choose(CombatCommand.Skills);
				_entry.ChooseSkill(command == RowButton.Focus ? 0 : 1);
				break;
		}

		AfterAChoice();
	}

	private void ChooseTarget(CombatantId target)
	{
		_entry.ChooseTarget(target);
		AfterAChoice();
	}

	/// <summary>The round is played once every order is in; until then, the next step shows.</summary>
	private void AfterAChoice()
	{
		if (_entry.Step == OrderStep.Complete)
			Play();
		else
			ShowOrderStep();
	}

	/// <summary>Shows the step the orders are at: the menu for a command, the enemies for a target.</summary>
	private void ShowOrderStep()
	{
		_commands.Visible = _entry.Step == OrderStep.Command;
		RefreshMembers();
		LinkCommands();
		LinkTargets();

		if (DebugTools.Instance?.IsOpen == true)
			return;

		if (_entry.Step == OrderStep.Command)
			_commandButtons[RowButton.Attack].GrabFocus();
		else if (_entry.Step == OrderStep.Target)
			EnemyButton(_entry.Foes[0]).GrabFocus();
	}

	private void MoveCommandFocus(Side side)
	{
		Button current = FocusedCommand() is RowButton focused ? _commandButtons[focused] : _commandButtons[RowButton.Attack];

		if (GetViewport().GuiGetFocusOwner() != current)
			current.GrabFocus();

		current.FindValidFocusNeighbor(side)?.GrabFocus();
	}

	private RowButton? FocusedCommand()
	{
		Control owner = GetViewport().GuiGetFocusOwner();

		foreach ((RowButton command, Button button) in _commandButtons)
		{
			if (button == owner)
				return command;
		}

		return null;
	}

	/// <summary>
	/// Makes the commands the member can choose a row the focus goes round, and disables
	/// the rest where they stand.
	/// </summary>
	private void LinkCommands()
	{
		if (_entry.Step != OrderStep.Command)
			return;

		List<Button> open = new();

		foreach ((RowButton command, Button button) in _commandButtons)
		{
			bool canChoose = CanChoose(command);
			button.Disabled = !canChoose;
			button.FocusMode = canChoose ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;

			if (canChoose)
				open.Add(button);
		}

		for (int index = 0; index < open.Count; index++)
		{
			Button button = open[index];
			NodePath self = button.GetPath();
			button.FocusNeighborLeft = open[(index - 1 + open.Count) % open.Count].GetPath();
			button.FocusNeighborRight = open[(index + 1) % open.Count].GetPath();
			button.FocusNeighborTop = self;
			button.FocusNeighborBottom = self;
			button.FocusNext = self;
			button.FocusPrevious = self;
		}
	}

	private void MoveTargetFocus(Side side)
	{
		Button current = FocusedEnemy() is CombatantId focused ? EnemyButton(focused) : EnemyButton(_entry.Foes[0]);

		if (GetViewport().GuiGetFocusOwner() != current)
			current.GrabFocus();

		current.FindValidFocusNeighbor(side)?.GrabFocus();
	}

	private CombatantId? FocusedEnemy()
	{
		Control owner = GetViewport().GuiGetFocusOwner();

		for (int position = 0; position < _enemies.GetChildCount(); position++)
		{
			if (_enemies.GetChild(position) == owner && _entry.Foes.Contains(CombatantId.Enemy(position)))
				return CombatantId.Enemy(position);
		}

		return null;
	}

	/// <summary>
	/// Makes the standing enemies a row the focus goes round, and the rest unreachable.
	/// </summary>
	private void LinkTargets()
	{
		IReadOnlyList<CombatantId> targets = _entry?.Foes ?? Array.Empty<CombatantId>();
		bool choosing = _phase == Phase.Ordering && _entry.Step == OrderStep.Target;

		for (int position = 0; position < _enemies.GetChildCount(); position++)
		{
			Button button = _enemies.GetChild<Button>(position);
			int index = targets.ToList().IndexOf(CombatantId.Enemy(position));
			button.FocusMode = choosing && index >= 0 ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;

			if (index < 0)
				continue;

			NodePath self = button.GetPath();
			button.FocusNeighborLeft = EnemyButton(targets[(index - 1 + targets.Count) % targets.Count]).GetPath();
			button.FocusNeighborRight = EnemyButton(targets[(index + 1) % targets.Count]).GetPath();
			button.FocusNeighborTop = self;
			button.FocusNeighborBottom = self;
			button.FocusNext = self;
			button.FocusPrevious = self;
		}
	}

	// --- The log ---

	private void Play()
	{
		_commands.Visible = false;
		_phase = Phase.Playing;
		GetViewport().GuiReleaseFocus();
		LinkTargets();
		RefreshMembers();
		_runner.SubmitOrders(_entry.Orders);
		TakeEvents();
		Advance();
	}

	private void TakeEvents()
	{
		foreach (CombatEvent happened in _runner.TakeEvents())
			_toShow.Enqueue(happened);
	}

	/// <summary>
	/// The log's next step: the next line, or the enemy's attack whose turn it is, or the
	/// next round's orders, or the result.
	/// </summary>
	private void Advance()
	{
		while (_toShow.Count > 0)
		{
			CombatEvent happened = _toShow.Dequeue();

			if (Show(happened))
			{
				_wait = LineDelay;
				return;
			}
		}

		switch (_runner.Step)
		{
			case CombatStep.EnemyAttackPending:
				_runner.AnswerEnemyAttack(_runner.PendingAttack.Result.Damage);
				TakeEvents();
				Advance();
				break;
			case CombatStep.AwaitingOrders:
				BeginOrders();
				break;
			case CombatStep.Finished:
				ShowResult();
				break;
		}
	}

	/// <summary>Shows one event, if it has a line, and copies what it changed into what the screen shows.</summary>
	/// <returns>Whether it had a line.</returns>
	private bool Show(CombatEvent happened)
	{
		switch (happened)
		{
			case AttackResolved attack:
				(attack.Target.Side == CombatSide.Party ? _partyHealth : _enemyHealth)[attack.Target.Position] = attack.HealthAfter;
				break;
			case Meditated meditated:
				_partyMana[meditated.Member.Position] = meditated.ManaAfter;
				break;
			case SkillUsed used when used.User.Side == CombatSide.Party:
				_partyMana[used.User.Position] = used.ManaAfter;
				break;
			case Healed healed:
				(healed.Target.Side == CombatSide.Party ? _partyHealth : _enemyHealth)[healed.Target.Position] = healed.HealthAfter;
				break;
			case Drained drained:
				(drained.User.Side == CombatSide.Party ? _partyHealth : _enemyHealth)[drained.User.Position] = drained.HealthAfter;
				break;
			case Focused focused:
				_partyFocus[focused.Member.Position] = focused.Rounds;
				break;
			case CombatantDowned downed when downed.Combatant.Side == CombatSide.Party:
				_partyFocus[downed.Combatant.Position] = 0;
				break;
		}

		string line = CombatLog.LineFor(happened, _names, key => Tr(key));

		if (line == null)
			return false;

		GD.Print($"  {line}");
		_shown.Add(happened);

		if (_shown.Count > LogLines)
			_shown.RemoveAt(0);

		RefreshLog();
		RefreshEnemies();
		RefreshMembers();
		return true;
	}

	// --- The result ---

	private void ShowResult()
	{
		Aftermath = CombatAftermath.Of(_lineup, _runner);
		_award = Aftermath.PreviewAward(_party);
		_phase = Phase.Result;
		_page = 0;
		_logLabel.Visible = false;
		_resultLabel.Visible = true;
		ShowPage(keepPage: false);

		string standing = Aftermath.Standing.Count == 0 ? "nobody" : string.Join(", ", Aftermath.Standing);
		GD.Print($"Combat over: {Aftermath.Result}. Standing: {standing}. Experience {_award.Experience}.");

		foreach (MemberGain gain in _award.Gains)
			GD.Print($"  {gain.Id}: level {gain.Before.Level} ({gain.Before.Experience}) -> level {gain.After.Level} ({gain.After.Experience})");
	}

	private void ShowPage(bool keepPage)
	{
		_pages = CombatResultPages.Pages(Aftermath, _award, _party.Roster, key => Tr(key));
		_page = Math.Min(_page, _pages.Count - 1);
		_resultLabel.Text = _pages[_page];

		if (!keepPage)
			_wait = ResultInputDelay;
	}

	private void NextPage()
	{
		if (_page + 1 < _pages.Count)
		{
			_page++;
			ShowPage(keepPage: false);
			return;
		}

		_phase = Phase.Transition;
		_fade.FadeTo(ScreenFade.Opaque, () => EmitSignal(SignalName.CombatFinished));
	}

	// --- The controls ---

	private void BuildEnemies()
	{
		for (int position = 0; position < _lineup.Enemies.Count; position++)
		{
			var id = CombatantId.Enemy(position);

			// Built in code, so it does not translate itself: Godot would look the finished
			// text up as a key again.
			var button = new Button
			{
				AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
				FocusMode = Control.FocusModeEnum.None,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
			};
			button.Pressed += () => OnEnemyPressed(id);
			_enemies.AddChild(button);
		}

		RefreshEnemies();
	}

	private void OnEnemyPressed(CombatantId id)
	{
		if (_phase == Phase.Ordering && _entry.Step == OrderStep.Target && _entry.Foes.Contains(id))
			ChooseTarget(id);
	}

	private void BuildMembers()
	{
		foreach (CombatantSetup _ in _lineup.Party)
		{
			_members.AddChild(new Label
			{
				AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
				SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
			});
		}

		RefreshMembers();
	}

	private Button EnemyButton(CombatantId id) => _enemies.GetChild<Button>(id.Position);

	private void RefreshEnemies()
	{
		for (int position = 0; position < _lineup.Enemies.Count; position++)
		{
			Button button = _enemies.GetChild<Button>(position);
			int health = _enemyHealth[position];

			button.Text = $"{_names.Of(CombatantId.Enemy(position))}\n{Points("ui.stat.health_points", health, _lineup.Enemies[position].Stats.HealthPoints)}";
			button.Disabled = health == 0;
		}
	}

	private void RefreshMembers()
	{
		CombatantId? choosing = _phase == Phase.Ordering && _entry.Step != OrderStep.Complete ? _entry.Member : (CombatantId?)null;

		for (int position = 0; position < _lineup.Party.Count; position++)
		{
			var id = CombatantId.Party(position);
			Label label = _members.GetChild<Label>(position);
			CombatantSetup member = _lineup.Party[position];
			string marker = choosing == id ? "> " : "";

			var lines = new List<string>
			{
				marker + _names.Of(id),
				Points("ui.stat.health_points", _partyHealth[position], member.Stats.HealthPoints),
				Points("ui.stat.mana_points", _partyMana[position], member.Stats.ManaPoints)
			};

			if (_partyFocus[position] > 0)
				lines.Add(TextTemplate.Fill(Tr("ui.combat.focused"), ("rounds", _partyFocus[position])));

			label.Text = string.Join("\n", lines);

			// A member down is dimmed.
			label.Modulate = _partyHealth[position] == 0 ? new Color(1, 1, 1, 0.4f) : Colors.White;
		}
	}

	private void RefreshLog() =>
		_logLabel.Text = string.Join("\n", _shown.Select(happened => CombatLog.LineFor(happened, _names, key => Tr(key))));

	private string Points(string statKey, int current, int most) =>
		TextTemplate.Fill(Tr("ui.status.points"), ("stat", Tr(statKey)), ("current", current), ("max", most));

	// The overlay took the focus while it was open, and the control that had it is gone.
	private void OnOverlayClosed()
	{
		if (_phase == Phase.Ordering)
			ShowOrderStep();
	}
}
