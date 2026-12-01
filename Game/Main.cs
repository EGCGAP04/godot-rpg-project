using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Coordinates the run: which world scene is loaded, the player that outlives every
/// one of them, the combat overlay, the dialogue box and the status screen. It is the only node that sees
/// all of them, and it talks to <see cref="WorldScene"/> rather than to any concrete
/// world, so adding or changing a world is scene work rather than code here. Whether a
/// fight, a conversation or a transition can start is decided by
/// <see cref="ConversationRules"/>, and whether the menu can open by
/// <see cref="MenuRules"/>, from what is going on at that moment.
/// </summary>
public partial class Main : Node2D
{
	/// <summary>
	/// How long new combat triggers are ignored after a fight ends, or a world is swapped
	/// or reloaded. After a win or a flight it keeps the enemy the player still touches from
	/// starting the next fight at once; the contact is checked again when it ends. After a
	/// swap or a reload it covers the phantom contact of #61, see the note on
	/// <see cref="SwapWorld"/>. A defeat starts only the reload's.
	/// </summary>
	[Export]
	public float CombatCooldown = 1.0f;

	[Export]
	public PackedScene RealWorldScene { get; set; }

	[Export]
	public PackedScene FantasyWorldScene { get; set; }

	[Export]
	public PackedScene NightmareWorldScene { get; set; }

	private WorldScene _world;
	private Player _player;
	private ScreenFade _fade;
	private Label _worldLabel;
	private CombatScreen _combat;
	private PendingFight _pendingFight;
	private bool _combatOnCooldown;

	// Set when a cooldown ends, and read on the next physics frame: see RecheckContacts.
	private bool _recheckContacts;
	private bool _transitioning;
	private DialogueBox _dialogue;
	private ConversationKind? _conversationKind;
	private PendingFight _queuedFight;
	private StatusScreen _menu;

	// What the current world was entered with, given back on a defeat (#107): the whole
	// party, and that world's inventory. Taken on entering a world, after its heal, and at
	// startup, never on a reload: taken then, it would hold the items the lost fight spent
	// and a party knocked out. In memory until M9 saves it.
	private PartySnapshot _entryParty;
	private InventorySnapshot _entryItems;

	/// <summary>
	/// A fight asked for and not started yet, or queued behind a conversation: its group, and
	/// the enemy on the map that asked for it. A fight the debug tooling starts has no enemy
	/// (#107).
	/// </summary>
	private sealed record PendingFight(EncounterData Encounter, Enemy Enemy)
	{
		/// <summary>Whether it can still be fought: its enemy, if it has one, was not freed meanwhile.</summary>
		public bool StillThere => Enemy == null || IsInstanceValid(Enemy);
	}

	/// <summary>What is going on right now, for <see cref="ConversationRules"/> and <see cref="MenuRules"/> to decide on.</summary>
	private GameActivity Activity => new(
		InCombat: _combat != null || _pendingFight != null,
		Transitioning: _transitioning,
		OnCombatCooldown: _combatOnCooldown,
		Conversation: _conversationKind,
		FightQueued: _queuedFight != null,
		MenuOpen: _menu != null);

	// Runs in _EnterTree, not _Ready, on purpose: a CharacterBody2D registers its
	// transform with the physics server when it enters the tree, and a parent's
	// _EnterTree runs before its children enter. Building the first world and placing
	// the player here means the server never sees the position authored in main.tscn.
	// Moving it later (in _Ready) leaves enemy areas paired against that stale
	// transform for one frame, which fires a phantom body_entered — immediately
	// followed by body_exited — from wherever the player node happened to be placed.
	public override void _EnterTree()
	{
		_player = GetNode<Player>("Player");
		_fade = GetNode<ScreenFade>("Hud/ScreenFade");
		_worldLabel = GetNode<Label>("Hud/WorldLabel");

		// No world is authored in main.tscn: GameState is the single source of truth
		// for which one the run is in, so the first one is built from it like every
		// other one after it.
		EnterWorld(GameState.Instance.CurrentWorld);

		// The startup preset is already applied: DebugTools, an autoload, applies it in its
		// own _EnterTree, which runs before this one. So a run that starts in a world
		// with a preset's health or items loses back to those.
		RememberEntry(GameState.Instance.CurrentWorld);
	}

	public override void _Ready()
	{
		GameState.Instance.WorldChanged += OnWorldChanged;
		GameState.Instance.JumpRequested += OnJumpRequested;

		// The first fade in is a transition like any other. Left unmarked, the menu could
		// open over it, and the opening conversation, refused with the menu open, was lost.
		_transitioning = true;
		_fade.FadeTo(ScreenFade.Clear, () =>
		{
			_transitioning = false;

			if (DebugTools.Instance?.StartingFight is EncounterData fight)
				StartFirstFight(fight);
			else
				StartOpeningConversation();
		});
	}

	/// <summary>
	/// Starts the fight the debug tooling asked for with <c>--fight</c> or a preset (#107), in
	/// place of the world's opening conversation, which would hold it off: the Real world's
	/// starts at once. It goes through the same rules as a contact with an enemy, with no
	/// enemy on the map.
	/// </summary>
	private void StartFirstFight(EncounterData fight)
	{
		if (_world.OpeningConversation.Length > 0)
			GD.Print($"Debug: fighting {fight.Id} first, so the opening conversation '{_world.OpeningConversation}' is skipped.");

		if (!RequestFight(new PendingFight(fight, null)))
			GD.PushError($"Debug: the fight against {fight.Id} asked for at startup was refused.");
	}

	// --- World transitions ---

	private void OnTransitionRequested()
	{
		// A fight in progress owns the enemy nodes the outgoing world is about to free,
		// and a transition already under way must not be restarted by a second contact
		// with the exit before the world is gone. A conversation keeps every exit closed.
		if (!ConversationRules.CanTransition(Activity))
			return;

		_transitioning = true;
		_fade.FadeTo(ScreenFade.Opaque, () => GameState.Instance.Advance());
	}

	// The debug tooling's jump (#75) takes the same road as an exit: the same guards, the
	// same fade, and the swap through WorldChanged. A jump that skipped them would bring
	// back the phantom contact of #61, and the tool would produce fights the game never
	// could. A refused jump is only reported in the log, since a signal has no answer.
	private void OnJumpRequested(World world, int cycle)
	{
		if (!ConversationRules.CanTransition(Activity))
		{
			GD.Print($"Debug: jump to {world}, cycle {cycle} refused: a fight, a transition or a conversation is in progress, or the menu is open.");
			return;
		}

		_transitioning = true;
		_fade.FadeTo(ScreenFade.Opaque, () => GameState.Instance.JumpTo(new CyclePosition(world, cycle)));
	}

	private void OnWorldChanged(World world)
	{
		// Deferred for the same reason combat is: the chain that gets here starts in an
		// Area2D's body_entered, and adding or freeing nodes inside a physics callback
		// is not allowed.
		CallDeferred(MethodName.SwapWorld, (int)world);
	}

	/// <summary>
	/// Replaces the loaded world, keeping the player alive across the swap.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is where #40 comes back, and the fix that worked there does <b>not</b> work
	/// here. The incoming world's enemy <c>Area2D</c>s pair against the transform the
	/// physics server holds for the player, and a player already in the tree leaves that
	/// transform stale for at least a frame — so an enemy sitting where the player stood
	/// in the world it just left reports a contact that never happened.
	/// </para>
	/// <para>
	/// Measured, not assumed: moving the player before the world is added, waiting a
	/// physics frame before adding it, and detaching the player from the tree and
	/// reattaching it after — all three still produced the phantom fight, with the player
	/// 80px from the enemy that triggered it. What does work is refusing triggers while
	/// <c>_transitioning</c> is set and for <see cref="CombatCooldown"/> afterwards, both
	/// of which were confirmed active at the moment the phantom arrived. Hence the
	/// cooldown started here, and the <c>_transitioning</c> check in
	/// <see cref="OnCombatRequested"/>.
	/// </para>
	/// <para>
	/// A player who genuinely lands on an enemy at the new world's spawn is pulled into
	/// the fight once the cooldown lapses: <c>body_entered</c> does not fire again, but
	/// <see cref="RecheckContacts"/> asks (#105). By then the phantom pair is gone, so it
	/// finds only a real contact (measured).
	/// </para>
	/// </remarks>
	private void SwapWorld(int world)
	{
		// Both, and in this order: QueueFree alone would leave the outgoing world in the
		// tree until the end of the frame, with its enemies' areas still registered while
		// the incoming world is added. RemoveChild detaches it immediately.
		_world.QueueFree();
		RemoveChild(_world);

		EnterWorld((World)world);

		// Entering a world heals everyone there, the whole roster and not only the members
		// (#107): the design's healing on switching worlds. Only here, on a transition, and
		// never at startup, so what a debug preset sets stands.
		Party.Instance.State.HealEveryone((World)world);
		RememberEntry((World)world);
		StartCombatCooldown();

		_fade.FadeTo(ScreenFade.Clear, () =>
		{
			_transitioning = false;
			StartOpeningConversation();
		});
	}

	/// <summary>
	/// Builds a world, puts the player at its spawn, and makes it the current one.
	/// </summary>
	private void EnterWorld(World world)
	{
		WorldScene next = SceneFor(world).Instantiate<WorldScene>();
		next.CombatRequested += OnCombatRequested;
		next.TransitionRequested += OnTransitionRequested;
		next.ConversationRequested += OnConversationRequested;

		AddChild(next);
		MoveChild(next, 0);
		_world = next;

		_player.GlobalPosition = next.PlayerSpawnPosition;
		UpdateWorldLabel();
	}

	/// <summary>Takes the snapshot a defeat in this world goes back to.</summary>
	private void RememberEntry(World world)
	{
		_entryParty = Party.Instance.State.TakeSnapshot();
		_entryItems = Inventory.Instance.State.TakeSnapshot(world);
	}

	/// <summary>
	/// Reloads the current world from its start after a defeat (#107): a new instance of its
	/// scene, with its enemies back and the player at its spawn, and the party and that
	/// world's items as they were on entering it, with or without the experience as
	/// <paramref name="outcome"/> says. The run stays in the same world and cycle, so
	/// nothing goes through <c>WorldChanged</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// It is the phantom contact of #61 again, and at its worst: the enemy that won comes
	/// back where it was, and the player was touching it. <see cref="OnCombatFinished"/>
	/// set <c>_transitioning</c> before unpausing, and this starts the cooldown, as
	/// <see cref="SwapWorld"/> does, so the contact is refused (measured headless).
	/// </para>
	/// <para>
	/// The world label is rebuilt by <see cref="EnterWorld"/>, and the world's opening
	/// conversation runs again once the fade in has finished, as on entering.
	/// </para>
	/// </remarks>
	/// <param name="outcome">A <see cref="DefeatOutcome"/>, as an <c>int</c> because the call is deferred.</param>
	private void RestartWorld(int outcome)
	{
		var defeat = (DefeatOutcome)outcome;
		World world = GameState.Instance.CurrentWorld;

		// M9 changes only the Game Over: its screen, and a load of the last save.
		GD.Print(DefeatRules.KeepsTheExperience(defeat)
			? $"Defeat in the {world} world: the level restarts as it was entered, keeping the experience."
			: $"Game Over in the {world} world: no screen and no save until M9, so the world restarts as it was entered.");

		_world.QueueFree();
		RemoveChild(_world);
		EnterWorld(world);
		StartCombatCooldown();

		_fade.FadeTo(ScreenFade.Clear, () =>
		{
			_transitioning = false;
			StartOpeningConversation();
		});

		// Last, so a failure here, which the tests rule out, leaves the world reloaded and
		// visible rather than a black screen with every exit closed. Not a new entry: the
		// snapshot stays the one taken on entering.
		PartyState party = Party.Instance.State;
		party.Restore(DefeatRules.Restoring(party, _entryParty, world, defeat));
		Inventory.Instance.State.Restore(_entryItems);
	}

	private PackedScene SceneFor(World world) => world switch
	{
		World.Real => RealWorldScene,
		World.Fantasy => FantasyWorldScene,
		World.Nightmare => NightmareWorldScene,
		_ => RealWorldScene
	};

	public override void _Notification(int what)
	{
		// The world label is built here rather than translated by Godot, so a change of
		// language has to rebuild it.
		if (what == NotificationTranslationChanged && _worldLabel != null)
			UpdateWorldLabel();
	}

	// Temporary, until there is a real HUD: without it there is nothing on screen
	// that says which world or cycle the run is in. Built from a translated template,
	// so the label has auto-translation off in main.tscn.
	private void UpdateWorldLabel()
	{
		World world = GameState.Instance.CurrentWorld;
		string worldName = Tr($"world.{world.ToString().ToLowerInvariant()}");
		_worldLabel.Text = TextTemplate.Fill(Tr("ui.hud.world_and_cycle"), ("world", worldName), ("cycle", GameState.Instance.CurrentCycle));
	}

	// --- Combat ---

	private void OnCombatRequested(Enemy enemy)
	{
		// A fight is against the enemy's group, and the screen refuses to start without one.
		// Refused here, before anything pauses, so a broken enemy only logs an error.
		if (enemy.Encounter == null)
		{
			GD.PushError($"{enemy.GetPath()} has no Encounter, so touching it starts no fight.");
			return;
		}

		RequestFight(new PendingFight(enemy.Encounter, enemy));
	}

	/// <summary>Asks for a fight, as <see cref="ConversationRules"/> decides.</summary>
	/// <returns>Whether it starts or was queued; false when it was refused.</returns>
	private bool RequestFight(PendingFight fight)
	{
		switch (ConversationRules.OnCombatRequest(Activity))
		{
			case CombatRequestOutcome.Start:
				_pendingFight = fight;
				CallDeferred(MethodName.StartCombat);
				return true;

			// The enemy is still touching the player, and its area will not report that
			// again, so the fight is kept for when the conversation ends.
			case CombatRequestOutcome.Queue:
				_queuedFight = fight;
				return true;

			default:
				return false;
		}
	}

	// The fight is _pendingFight, set by whoever deferred the call.
	private void StartCombat()
	{
		World world = GameState.Instance.CurrentWorld;
		EncounterData encounter = _pendingFight.Encounter;

		// Refused before the screen is built, so nothing pauses (#107). Only a debug preset
		// or the debug overlay can leave nobody standing: whoever goes down leaves a fight with 1.
		if (!CombatLineup.AnyoneStanding(Party.Instance.State, world))
		{
			GD.PushError($"Nobody in the party has health left in the {world} world, so the fight against {encounter.Id} is refused.");
			_pendingFight = null;
			return;
		}

		_combat = GD.Load<PackedScene>("res://Combat/combat_screen.tscn").Instantiate<CombatScreen>();
		_combat.Encounter = encounter;
		_combat.CombatFinished += OnCombatFinished;

		AddChild(_combat);

		// Paused only once the screen has started. Anything that stops its _Ready is logged by
		// Godot and does not reach here, and a pause then would leave the game on a black screen.
		if (!_combat.Started)
		{
			GD.PushError($"The combat screen against {encounter.Id} did not start, so the fight is dropped; the error before this one says why.");
			_combat.QueueFree();
			RemoveChild(_combat);
			_combat = null;
			_pendingFight = null;
			return;
		}

		Pause.Instance.Add(PauseReason.Combat);
	}

	private void OnCombatFinished()
	{
		// Read now: the screen is freed below.
		CombatAftermath aftermath = _combat.Aftermath;

		// A defeat reloads the world (#107). The screen faded its own cover to black before
		// it finished, while this one is still clear: blacked out at once, before the screen
		// goes, so the map never shows for a frame between the fight and the reload.
		bool reload = aftermath.IsTotalDefeat;

		if (reload)
			_fade.SetAlpha(ScreenFade.Opaque);

		// After a win the enemy is gone, if the fight had one on the map: the debug tooling
		// starts fights without one. After a defeat it is not freed either: the reload brings
		// the whole world back. After a flight, the enemy stays on the map, and the player
		// where they are.
		if (aftermath.DefeatsTheEnemy)
			_pendingFight.Enemy?.QueueFree();

		_pendingFight = null;
		_combat.QueueFree();
		_combat = null;

		// The reload is a transition, through the guard every transition takes. Nothing can
		// refuse it today: the fight is over, and no conversation, menu or transition can
		// start during one. If something ever does, the world stays as it is.
		if (reload && !ConversationRules.CanTransition(Activity))
		{
			GD.PushError("The world cannot be reloaded after the defeat now, so the player stays where they are.");
			_fade.SetAlpha(ScreenFade.Clear);
			reload = false;
		}

		// With a reload, the flag goes up before unpausing, so the first physics frame
		// already refuses a contact; and the fight starts no cooldown of its own, since the
		// reload starts one and two at once cut each other short (#66).
		if (reload)
			_transitioning = true;
		else
			StartCombatCooldown();

		// The fight's reason only: the debug overlay, opened during the fade out, keeps the
		// world stopped behind it until it closes.
		Pause.Instance.Remove(PauseReason.Combat);

		// Deferred, so it runs once this handler is done and the fight is written below, and
		// asked for here, before anything that could fail, so a failure there cannot leave
		// the screen black with every exit closed.
		if (reload)
			CallDeferred(MethodName.RestartWorld, (int)DefeatRules.For(aftermath.World));

		// Everything from here on comes last, on purpose. An exception thrown in a signal
		// handler is logged and the game goes on, but the rest of the handler does not
		// run: anywhere earlier, a failure here would leave the game paused under the
		// overlay. Here, the worst it can do is lose this fight's experience or items, or
		// leave the fight out of the history.
		World world = aftermath.World;
		PartyState party = Party.Instance.State;

		// What the fight left first: each member's health and mana, then the experience
		// for those standing. It is the award the screen announced: the aftermath's preview
		// is the same computation, and the screen did not write the party. Nothing heals
		// afterwards (#107): health and mana last from one fight to the next, and entering
		// a world gives them back. After a defeat the reload then puts back what the world
		// was entered with.
		aftermath.ApplyTo(party);

		// The items the fight spent, after the party and before the history, which stays last.
		// Spent is spent, however the fight ended.
		aftermath.ApplyTo(Inventory.Instance.State);

		DecisionRegistry.Instance.State.RecordCombat(world, GameState.Instance.CurrentCycle, aftermath.Lineup.Encounter, aftermath.Outcome);
	}

	private void StartCombatCooldown()
	{
		_combatOnCooldown = true;

		// SceneTreeTimer ignores the pause state by default, so the cooldown is
		// started before unpausing on purpose: it must already be active on the
		// first physics frame the world map runs again.
		GetTree().CreateTimer(CombatCooldown).Timeout += () =>
		{
			_combatOnCooldown = false;
			_recheckContacts = true;
		};
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!_recheckContacts)
			return;

		_recheckContacts = false;
		RecheckContacts();
	}

	/// <summary>
	/// Asks for the fight against an enemy the player is still touching once a cooldown
	/// is over, through <see cref="OnCombatRequested"/> and its rules like any contact.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A contact refused while the cooldown ran is never reported again:
	/// <c>body_entered</c> fires once per entry. Measured in #105 after a flight, which
	/// leaves the player on the enemy: standing still, or stepping off and back on before
	/// the cooldown ended, the player stood on it and no fight ever started. The cooldown
	/// delays a contact; it does not drop it.
	/// </para>
	/// <para>
	/// It runs on a physics frame rather than in the timer's callback because the timer
	/// ignores the pause: a cooldown that ends behind the menu, the debug overlay or a
	/// forced conversation is checked once the tree runs again, when the player can
	/// still be touching the enemy. Behind a voluntary conversation the rules queue the
	/// fight. With more than one enemy touching, the first in the tree is fought.
	/// </para>
	/// </remarks>
	private void RecheckContacts()
	{
		Enemy touching = EnemiesIn(_world).FirstOrDefault(enemy => !enemy.IsQueuedForDeletion() && enemy.OverlapsBody(_player));

		if (touching != null)
			OnCombatRequested(touching);
	}

	private static IEnumerable<Enemy> EnemiesIn(Node node)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is Enemy enemy)
				yield return enemy;

			foreach (Enemy nested in EnemiesIn(child))
				yield return nested;
		}
	}

	// --- Conversations ---

	private void OnConversationRequested(string conversation)
	{
		StartConversation(conversation, ConversationKind.Voluntary);
	}

	// Runs from a fade's callback, like clearing _transitioning, so the conversation never
	// starts before the world is visible. A killed tween skips its callback, so every fade
	// with one runs with _transitioning set, which ConversationRules.CanTransition refuses
	// to fade over.
	private void StartOpeningConversation()
	{
		if (_world.OpeningConversation.Length > 0)
			StartConversation(_world.OpeningConversation, ConversationKind.Forced);
	}

	/// <summary>
	/// Starts a conversation, if one can start now. The player stops answering to movement
	/// either way; a forced conversation also pauses the world.
	/// </summary>
	/// <remarks>
	/// The conversation is read and started before anything changes here, so a file that
	/// fails to load leaves the game as it was, with the error in the log. One that shows
	/// nothing at all, because no line's condition holds, ends there without a box.
	/// </remarks>
	private void StartConversation(string id, ConversationKind kind)
	{
		if (!ConversationRules.CanStartConversation(Activity))
			return;

		DialogueRunner runner = DialogueRunner.Start(
			ConversationLoader.Load(id),
			new DialogueContext(DecisionRegistry.Instance.State, Party.Instance.State),
			refusal => GD.PushError(refusal));

		if (runner.Step == DialogueStep.End)
			return;

		_dialogue = GD.Load<PackedScene>("res://UI/dialogue_box.tscn").Instantiate<DialogueBox>();
		_dialogue.Begin(runner);
		_dialogue.Finished += OnConversationFinished;
		_conversationKind = kind;
		_player.CanMove = false;

		AddChild(_dialogue);

		if (ConversationRules.PausesWorld(kind))
			Pause.Instance.Add(PauseReason.ForcedConversation);
	}

	private void OnConversationFinished()
	{
		bool paused = ConversationRules.PausesWorld(_conversationKind.Value);

		_dialogue.QueueFree();
		_dialogue = null;
		_conversationKind = null;
		_player.CanMove = true;

		if (paused)
			Pause.Instance.Remove(PauseReason.ForcedConversation);

		// A fight requested during the conversation starts now, bypassing the guards that
		// would have refused a new request: it was accepted when it arrived.
		PendingFight queued = _queuedFight;
		_queuedFight = null;

		if (queued?.StillThere == true)
		{
			_pendingFight = queued;
			CallDeferred(MethodName.StartCombat);
		}
	}

	// --- The menu ---

	// _UnhandledInput, so a press something else used never opens the menu: the status
	// screen marks the press that closes it, and without that this would open it again
	// on the same press (verified headless both ways, #92).
	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("open_menu"))
			return;

		// The overlay pauses the tree, so this node hears nothing while it is open; the
		// guard is here so that does not depend on it.
		if (DebugTools.Instance?.IsOpen == true)
			return;

		if (!MenuRules.CanOpen(Activity))
			return;

		GetViewport().SetInputAsHandled();
		OpenMenu();
	}

	/// <summary>Opens the status screen over the world, and pauses the world behind it.</summary>
	private void OpenMenu()
	{
		_menu = GD.Load<PackedScene>("res://UI/status_screen.tscn").Instantiate<StatusScreen>();
		_menu.Closed += CloseMenu;
		AddChild(_menu);

		Pause.Instance.Add(PauseReason.Menu);
	}

	private void CloseMenu()
	{
		// The screen asks once, but nothing here should rely on it: two presses in one
		// frame reached it before it was freed, and the second found no menu (#120).
		if (_menu == null)
			return;

		_menu.QueueFree();
		_menu = null;

		Pause.Instance.Remove(PauseReason.Menu);
	}
}
