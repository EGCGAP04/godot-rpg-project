using System;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// The party's section of the debug overlay (#92): for a character and a world chosen
/// here, whether they are in the party, their level, their health and mana (#107), and the
/// derived stats the design hides from the player. It also gives experience, as a fight won
/// would.
/// </summary>
/// <remarks>
/// <para>
/// Built in code from the roster, so a new character shows without touching it. Every
/// change goes through the party's own rules: <c>TryRecruit</c> and <c>TryDismiss</c>,
/// whose refusals show here in their own words; <c>Award</c>, which gives every member
/// the whole amount; <c>Restore</c> over a snapshot edited by <see cref="PartyEdits"/> for
/// a level, which the game itself never sets; and <c>SetHealthPoints</c> and
/// <c>SetManaPoints</c>, whose boxes go from 0 to the most, so the party's own clamp never
/// cuts what is set.
/// </para>
/// <para>
/// While a fight is in progress it changes nothing (#107): the fight holds its own copy of
/// the party and writes it back when it ends. Choosing a character and a world still works,
/// so the party can be looked at.
/// </para>
/// <para>
/// It listens to the party, so a change made anywhere shows, and whatever it changes
/// shows on the status screen behind the overlay. The derived stats come from
/// <see cref="DerivedStatsTable"/>, over the tuning in <c>stat_tuning.tres</c>.
/// </para>
/// </remarks>
public partial class PartyPanel : VBoxContainer
{
	private PartyState _party;
	private StatFormulas _formulas;
	private OptionButton _character;
	private OptionButton _world;
	private CheckBox _inParty;
	private SpinBox _level;
	private Label _levelRange;
	private Button _setLevel;
	private SpinBox _experience;
	private Button _give;
	private SpinBox _health;
	private Label _healthMost;
	private SpinBox _mana;
	private Label _manaMost;
	private Button _setStats;
	private Label _summary;
	private GridContainer _derived;
	private Label _message;
	private bool _refreshQueued;

	private string Character => _party.Roster.Characters[_character.Selected].Id;

	private World World => (World)_world.GetSelectedId();

	public override void _Ready()
	{
		_party = Party.Instance.State;
		_formulas = new StatFormulas(GD.Load<StatTuning>(Party.TuningPath).ToValues());

		BuildSelection();
		BuildChanges();

		_summary = new Label();
		AddChild(_summary);

		_derived = new GridContainer { Columns = 3 };
		_derived.AddThemeConstantOverride("h_separation", 16);
		AddChild(_derived);

		_message = new Label();
		AddChild(_message);

		_party.MembersChanged += QueueRefresh;
		_party.ProgressChanged += OnProgressChanged;
		DebugTools.Instance.FightChanged += QueueRefresh;
		Refresh();
	}

	public override void _ExitTree()
	{
		_party.MembersChanged -= QueueRefresh;
		_party.ProgressChanged -= OnProgressChanged;
		DebugTools.Instance.FightChanged -= QueueRefresh;
	}

	private void BuildSelection()
	{
		var row = new HBoxContainer();
		row.AddChild(new Label { Text = "Character" });

		_character = new OptionButton();
		foreach (CharacterValues character in _party.Roster.Characters)
			_character.AddItem(character.Id);
		_character.ItemSelected += _ => OnSelectionChanged();
		row.AddChild(_character);

		row.AddChild(new Label { Text = "world" });
		_world = new OptionButton();
		foreach (World world in Enum.GetValues<World>())
			_world.AddItem(world.ToString(), (int)world);
		_world.Selected = (int)GameState.Instance.CurrentWorld;
		_world.ItemSelected += _ => OnSelectionChanged();
		row.AddChild(_world);

		_inParty = new CheckBox { Text = "In party" };
		_inParty.Toggled += OnInPartyToggled;
		row.AddChild(_inParty);
		AddChild(row);
	}

	private void BuildChanges()
	{
		var row = new HBoxContainer();
		row.AddChild(new Label { Text = "Level" });
		_level = new SpinBox { Rounded = true };
		row.AddChild(_level);
		_levelRange = new Label();
		row.AddChild(_levelRange);

		_setLevel = new Button { Text = "Set" };
		_setLevel.Pressed += OnSetLevelPressed;
		row.AddChild(_setLevel);

		row.AddChild(new Label { Text = "   Experience" });
		_experience = new SpinBox { MinValue = 1, MaxValue = 1_000_000, Rounded = true, Value = 10 };
		row.AddChild(_experience);

		_give = new Button { Text = "Give to party" };
		_give.Pressed += OnGivePressed;
		row.AddChild(_give);
		AddChild(row);

		var stats = new HBoxContainer();
		stats.AddChild(new Label { Text = "HP" });
		_health = new SpinBox { MinValue = 0, Rounded = true };
		stats.AddChild(_health);
		_healthMost = new Label();
		stats.AddChild(_healthMost);

		stats.AddChild(new Label { Text = "   MP" });
		_mana = new SpinBox { MinValue = 0, Rounded = true };
		stats.AddChild(_mana);
		_manaMost = new Label();
		stats.AddChild(_manaMost);

		_setStats = new Button { Text = "Set" };
		_setStats.Pressed += OnSetStatsPressed;
		stats.AddChild(_setStats);
		AddChild(stats);
	}

	private void OnSelectionChanged()
	{
		_message.Text = "";
		QueueRefresh();
	}

	private void OnProgressChanged(string id, World world) => QueueRefresh();

	private void OnInPartyToggled(bool pressed)
	{
		string refusal;
		bool done = pressed ? _party.TryRecruit(Character, out refusal) : _party.TryDismiss(Character, out refusal);

		_message.Text = done ? "" : refusal;

		// A refusal changes nothing and raises nothing, so the box is put back by hand.
		QueueRefresh();
	}

	private void OnSetLevelPressed()
	{
		try
		{
			_party.Restore(PartyEdits.WithLevel(_party.TakeSnapshot(), _party.Roster, Character, World, (int)_level.Value));
			_message.Text = "";
		}
		catch (ArgumentException refusal)
		{
			_message.Text = refusal.Message;
		}

		QueueRefresh();
	}

	private void OnSetStatsPressed()
	{
		// The boxes go from 0 to the most, so nothing here is cut to fit. A health of 0
		// leaves the character knocked out, as a fight would.
		_party.SetHealthPoints(Character, World, (int)_health.Value);
		_party.SetManaPoints(Character, World, (int)_mana.Value);
		_message.Text = "";

		QueueRefresh();
	}

	private void OnGivePressed()
	{
		ExperienceAward award = _party.Award(World, (long)_experience.Value);

		_message.Text = award.Experience == 0
			? $"The {World} world gives no experience."
			: string.Create(CultureInfo.InvariantCulture, $"Gave {award.Experience} to each of: {string.Join(", ", award.Gains.Select(gain => gain.Id))}.");

		QueueRefresh();
	}

	/// <summary>
	/// Asks for <see cref="Refresh"/> once, at the end of the frame, however many times it is
	/// asked for meanwhile. One press can raise many signals: a level is set by restoring a
	/// whole snapshot, which raises one for every character and world it changed, and the
	/// panel was rebuilt for each and once more after.
	/// </summary>
	private void QueueRefresh()
	{
		if (_refreshQueued)
			return;

		_refreshQueued = true;
		CallDeferred(MethodName.Refresh);
	}

	/// <summary>Shows the chosen character in the chosen world as the party holds them now.</summary>
	private void Refresh()
	{
		_refreshQueued = false;
		CharacterValues character = _party.Roster.Get(Character);
		CharacterProgress progress = _party.ProgressOf(character.Id, World);
		BaseStats stats = _party.StatsOf(character.Id, World);

		// Nothing changes the party while a fight holds its own copy of it.
		bool locked = DebugTools.Instance.FightInProgress;

		_inParty.SetPressedNoSignal(_party.IsMember(character.Id));
		_inParty.Disabled = locked || character.Id == _party.Roster.Protagonist.Id;
		_level.Editable = !locked;
		_setLevel.Disabled = locked;
		_experience.Editable = !locked;
		_give.Disabled = locked;
		_health.Editable = !locked;
		_mana.Editable = !locked;
		_setStats.Disabled = locked;

		int lowest = character.StartingLevel(World);
		int highest = _party.Curves.For(World)?.HighestLevel ?? lowest;

		_level.MinValue = lowest;
		_level.MaxValue = highest;
		_level.SetValueNoSignal(progress.Level.Level);
		_levelRange.Text = lowest == highest ? "(fixed)" : $"({lowest}-{highest})";

		// The most first, so the value is not cut to the most of the character shown before.
		_health.MaxValue = stats.HealthPoints;
		_health.SetValueNoSignal(progress.HealthPoints);
		_healthMost.Text = $"/ {stats.HealthPoints}";
		_mana.MaxValue = stats.ManaPoints;
		_mana.SetValueNoSignal(progress.ManaPoints);
		_manaMost.Text = $"/ {stats.ManaPoints}";

		_summary.Text = string.Create(CultureInfo.InvariantCulture,
			$"Level {progress.Level.Level}, experience {progress.Level.Experience}, HP {progress.HealthPoints}/{stats.HealthPoints}, MP {progress.ManaPoints}/{stats.ManaPoints}");

		foreach (Node cell in _derived.GetChildren())
		{
			_derived.RemoveChild(cell);
			cell.QueueFree();
		}

		AddCells("", "Attack", "Skill");

		foreach (DerivedStatRow row in DerivedStatsTable.For(_formulas, stats))
			AddCells(row.Name, DerivedStatsTable.Format(row.Attack), row.Skill is double skill ? DerivedStatsTable.Format(skill) : "");
	}

	private void AddCells(params string[] texts)
	{
		foreach (string text in texts)
			_derived.AddChild(new Label { Text = text });
	}
}
