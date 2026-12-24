# Project Conventions

This document describes the architectural conventions followed throughout the project. It's meant to keep the codebase consistent as it grows, especially since this is a learning project built without prior Godot experience.

## Folder Structure

The project follows a **feature-based** structure: each system has its own folder containing its scenes, scripts, and assets together, instead of splitting by file type.

```text
Game/ (res://)
├── project.godot    # Project settings: autoloads, input map, rendering, translation tables
├── main.tscn        # Entry point; Main.cs coordinates worlds, player and combat
├── Player/          # Player character: movement, sprite, input handling
├── Enemy/           # Enemy scenes and stats, contact detection on the map
├── Characters/      # The characters as resources, and the plain values the rules read
├── Stats/           # Stat formulas, growth with the level, experience curves and their tuning
├── Party/           # Who is in the party, and each character's progress in each world
├── Skills/          # Skills and their effects, as resources and the plain values the rules read
├── Items/           # Items, the catalogue, the starting inventory and the inventory per world
├── Combat/          # Turn-based combat system: turn order, actions
├── World/           # Exploration maps: tilemaps, collisions, transitions, things to talk to
├── Dialogue/        # Branching dialogue: the conversation files, their reader, runner and validator
├── Decisions/       # The flag catalogue, the decision registry's state, and what opens each world
├── Localization/    # Translation tables of no single conversation, their reader and validator
├── Debug/           # The debug tooling: presets, the overlay and its autoload (debug builds only)
├── UI/              # Menus, HUD, dialogue boxes, the shared screen fade
├── Shared/
│   ├── Fonts/        # Shared fonts used across the project
│   ├── Scripts/      # Generic utilities, extensions, helper classes
│   └── Theme/        # Global UI theme resources
└── Autoloads/       # Global singletons (Pause, GameState, DecisionRegistry, Party, Inventory)
```

`Shared/` holds anything that doesn't belong to a single feature. `Autoloads/` is kept separate since it's infrastructure, not a feature.

Two pieces of C# live **outside** `Game/`, at the repository root: the unit tests, in `tests/Game.Tests/`, and the tools that run the game's rules without the game, in `tools/`. See [Engine-Free Game Logic](#engine-free-game-logic) for why, and [Balance Simulator](#balance-simulator) for the first tool.

## Code Formatting

`.editorconfig` at the repository root is the single source of truth for whitespace: UTF-8, LF line endings, a final newline, no trailing whitespace, and **tabs** for `.cs` files, matching what Godot's own C# script templates emit. The JSON data files use tabs too, though for them the rule only guides the editor: `dotnet format` checks C# alone.

These are enforced, not merely documented: CI runs `dotnet format --verify-no-changes` over the solution and fails the `build` check on any file that does not match. The check covers every project of the solution: `Game/`, `tests/Game.Tests/` and `tools/BalanceSimulator/`, with the sources they share in `tools/GameData/`. Run it locally before pushing:

```bash
cd Game && dotnet format "Godot RPG Project.sln" --verify-no-changes
```

Drop `--verify-no-changes` to have it apply the fixes instead of just reporting them.

## Naming Conventions

- **Folders:** `PascalCase`
- **Scene files (`.tscn`):** `snake_case`
- **C# scripts and classes:** `PascalCase`
- **Scene tree nodes:** `PascalCase`
- **C# fields/properties:** standard C# conventions (`PascalCase` for public properties, `_camelCase` for private fields)
- **Data files (`.json`):** `snake_case`, like scenes. A conversation's file name is its id (see [Dialogue Format](#dialogue-format))

## Node Communication Pattern

Godot offers several ways for nodes to communicate. This project follows a consistent default to avoid mixing styles as it grows:

- **Signals** are the default for communication **between different scenes** (e.g. an `Enemy` notifying its world that the player touched it, or the combat screen notifying `Main` that the fight is over). Signals decouple nodes from each other — the emitter doesn't need to know who's listening.
- **Direct references** are only used for **tight parent-child relationships within the same scene** (e.g. `Player.cs` accessing its own child `AnimationPlayer`), where the coupling doesn't matter because those nodes will always exist together.
- **Autoloads** hold global state that needs to persist across scene changes (e.g. `GameState`). Godot autoloads aren't automatically globally accessible in C# like they are in GDScript, so every Autoload script exposes a static `Instance` property set in **`_EnterTree()`**:
  ```csharp
  public partial class GameState : Node
  {
      public static GameState Instance { get; private set; }
      public override void _EnterTree() { Instance = this; }
  }
  ```
  Access elsewhere as `GameState.Instance.SomeField`.

  **`_EnterTree`, not `_Ready`, and this is load-bearing.** Autoloads enter the tree before the main scene, but their `_Ready` has not run by the time the main scene's own `_EnterTree` does — measured, after a `NullReferenceException` from `Main._EnterTree`. `Main` has to read `GameState` that early, because `_EnterTree` is where it must place the player before any `Area2D` registers against a stale transform. Setting `Instance` in `_EnterTree` makes an Autoload usable from anywhere, including that window.

## Feature Scene Skeleton

When creating the first scene of a feature (e.g. `Player/player.tscn`), the root node should be named after the scene/feature itself (e.g. root node `Player`, not a generic `Node2D`), with a matching C# script (`Player.cs`) attached to it. This keeps the scene tree self-explanatory when the scene is instanced elsewhere — instead of seeing a generic `Node2D` under `main.tscn`, you see `Player` and the world scene it sits beside.

## Combat Overlay Architecture

Combat does **not** replace the exploration scene. `Combat/combat_screen.tscn` is a `CanvasLayer` instanced on top of the paused world map. Keeping the map alive means the player's position survives the fight for free, with no state to save and restore.

The flow is:

1. `Enemy` (an `Area2D`) detects player contact and emits `CombatTriggered(enemy)`.
2. The `WorldScene` re-emits it as `CombatRequested(enemy)`.
3. `Main` (on `main.tscn`) handles it: it instances `combat_screen.tscn`, hands it the group of enemies the touched enemy carries, adds it as a child and, once the screen has started (`CombatScreen.Started`), pauses the tree for `PauseReason.Combat` (see [The Pause](#the-pause)).
4. When the fight is over and the screen has faded out, `CombatScreen` emits `CombatFinished`, and `Main` reads what it left from its `Aftermath`. `Main` frees the enemy after a win (`DefeatsTheEnemy`); after a loss (`IsTotalDefeat`) it blacks its own fade out at once and asks for the world to be reloaded (see [Defeat and Healing](#defeat-and-healing)); after a flight it does neither. Then it frees the overlay, removes the fight's reason to pause, and only then writes the fight into the party, takes the items it spent out of the inventory, and records it in the decision registry (see [After a fight](#after-a-fight) and [Fights](#fights) for why last).

`Main` is the coordinator because it is the only node that sees both the `Player` and the world — the `Player` is a **sibling** of the world scene, not a child of it. It holds a `WorldScene`, never a concrete world, so the same flow works in all three.

Five details are load-bearing:

- **The overlay must be added deferred.** The trigger fires inside a physics callback (`body_entered`), where adding or freeing nodes is not allowed, so `Main` uses `CallDeferred(MethodName.StartCombat)`, with no arguments: the fight waits in `_pendingFight`, its group and the enemy on the map that asked for it. A fight the debug tooling starts has no enemy (see [Presets](#presets)).
- **`CombatScreen` sets `process_mode = 3` (Always).** Otherwise the paused tree would freeze the overlay too, and the clock of its log would never run.
- **The group is assigned before `AddChild`,** so it is already set when `CombatScreen._Ready()` runs.
- **The player is spawned from `Main._EnterTree()`, not `_Ready()`.** A `CharacterBody2D` registers its transform with the physics server when it enters the tree, and a parent's `_EnterTree` runs before its children enter, so spawning there is what keeps the server from ever seeing the position authored in `main.tscn`. Moving the player afterwards leaves enemy areas paired against that stale transform for one frame, which reports a contact — a `body_entered` followed immediately by `body_exited` — that never happened. `WorldScene.PlayerSpawnPosition` is a computed property rather than a value cached in `_Ready` for the same reason: it has to be readable before the world's `_Ready` has run.
- **The fade tween is created on the `ScreenFade` node itself** (`CreateTween()`), not on the tree. A tween is bound to the node that creates it and follows that node's process mode, and `UI/screen_fade.tscn` sets `process_mode = Always`, which is what keeps the fade playing while the world is paused. The same scene is reused for world transitions, so the two never drift apart in colour or duration.

`Main` also guards against starting more than one combat: a trigger arriving while a fight is pending or running is ignored, which matters when two enemies overlap the player in the same frame. The same guard also holds for a short cooldown after a fight ends, so a player who wins or flees next to another enemy is not pulled straight into the next fight. An enemy that carries no group is refused before anything pauses, with an error in the log; the screen itself falls back to `demo_patrol` only when it is the scene's root, and throws anywhere else. **A fight with nobody standing is refused before the screen is built** (`CombatLineup.AnyoneStanding`), with an error in the log and nothing paused: only a debug preset or the debug overlay can leave the party there, since whoever goes down leaves a fight with 1 health point. And a screen whose `_Ready` failed for any other reason never sets `Started`, so `Main` frees it instead of pausing: an exception in `_Ready` is logged by Godot and never reaches the code that added the node, and a pause then left the game on a black screen.

**The cooldown delays a contact; it does not drop it** (#105). `body_entered` fires once per entry, so a contact refused while the cooldown ran is never reported again. A flight is the first ending that leaves the player on the enemy, and measuring it found the gap: standing still, or stepping off and back on before the second was over, the player stood on the enemy and no fight ever started. So when a cooldown ends, `Main.RecheckContacts` asks, through `OnCombatRequested` and its rules like any contact, for the fight against an enemy the player still touches; with several, the first in the tree. It runs on the next physics frame rather than in the timer's callback, because the timer ignores the pause: a cooldown that ends behind the menu, the debug overlay or a forced conversation is checked once the tree runs again (measured with the menu), and one behind a voluntary conversation is queued like any contact. Stepping off for good before the end starts nothing.

## World and Cycle Coordination

The game is three worlds traversed in a fixed order, and each pass through them is one cycle. `GameState` (an Autoload) owns where the run is; `CycleProgression` — engine-free and unit-tested — owns the rule for what comes next; `Main` owns the scenes.

The flow mirrors the combat one:

1. A `WorldExit` (an `Area2D`, instanced as the bed in the Real world and as the way out of the other two) detects the player and emits `ExitTriggered`.
2. The `WorldScene` re-emits it as `TransitionRequested`.
3. `Main` fades to black, then calls `GameState.Advance()`.
4. `GameState` asks `CycleProgression` for the next position, passing the worlds the decision registry has open at that moment, and emits `CycleChanged` when the cycle changes, then `WorldChanged`.
5. `Main` swaps the world scene, places the player at its `PlayerSpawn`, heals everyone there, takes the snapshot a defeat goes back to (see [Defeat and Healing](#defeat-and-healing)), and fades back in.

`main.tscn` authors **no** world at all. `Main` builds the first one from `GameState.CurrentWorld` in `_EnterTree`, exactly as it builds every later one, so there is one source of truth for which world the run is in rather than a scene and an Autoload that have to agree.

### The phantom contact across a swap, and what actually fixes it

Swapping worlds recreates the bug from the player-spawn fix, but with the player **already in the tree**. The incoming world's enemy `Area2D`s pair against the transform the physics server holds for the player, and a body that is already registered and merely moved leaves that transform stale for at least a frame. An enemy standing where the player stood in the world it just left therefore reports a contact that never happened.

Three fixes that look obviously right were tried and **measured to fail**, each with the player 80px away from the enemy that triggered the fight:

- moving the player to the new spawn *before* the new world is added;
- waiting a physics frame between moving the player and adding the world;
- removing the player from the tree, adding the world, then reattaching the player — an exact replica of the start-up ordering that does work.

What works is refusing the trigger: `Main` ignores combat requests while a transition is in flight and for `CombatCooldown` after one completes. Both were confirmed active at the instant the phantom arrived. This is the same mechanism already used after a fight that ends without a reload. Until #105 the same trade-off came with it: a player who genuinely landed on an enemy at the new world's spawn was not pulled into a fight either, because `body_entered` does not fire again once the cooldown lapses. Now the check at the cooldown's end pulls them in a second after arriving, and it does not bring the phantom back: a second later the phantom pair is gone, and the check finds nothing (measured with an enemy where the player stood in the outgoing world, and one at the incoming world's spawn). Right after the player is moved, `OverlapsBody` still reads the stale pair, as #40 found; a second later it no longer does.

**Do not "simplify" this by removing the guards and relying on ordering.** It has been tried.

## Defeat and Healing

How the party gets its health and mana back, and what losing a fight does, in each world (#107). Until M9 there are no saves, so the world's start stands in for the last save point.

### Healing on entering a world

**Health and mana come back in full on entering a world, and last from one fight to the next within a visit.** It is the design's healing on switching worlds. `Main.SwapWorld` calls `PartyState.HealEveryone(world)` once the new world is in: every character of the roster, in the party or not, so nobody rejoins with the wounds of another cycle. Only there, on a transition, and never at startup, so what a debug preset sets stands. Nothing heals after a fight: a member who went down stays at 1 health point, and the others at what they had left.

### Defeat per world

**Losing means the whole party is knocked out.** `CombatAftermath.IsTotalDefeat` says so, and `Combat/DefeatRules`, engine-free, says what it does in each world:

| World | `DefeatRules.For` | What comes back |
|---|---|---|
| Real, Fantasy | `GameOver` | Health, mana and items as on entering, and the experience and levels too, as loading a save would |
| Nightmare | `RestartLevel` | Health, mana and items as on entering; the experience is kept, since the Nightmare saves constantly |

**Both reload the world from its start:** a new instance of its scene, with its enemies back and the player at its spawn, in the same world and cycle, so nothing goes through `WorldChanged`. **Neither touches who is in the party, the other worlds, or the flags:** the game is to remember decisions and defeats, and the defeat stays in the history. The world's opening conversation runs again, as on entering. M9 changes only the Game Over: its screen, and loading the last save.

**What comes back is the snapshot taken on entering,** in memory until M9 saves it. `Main.RememberEntry` keeps the whole party's snapshot and that world's inventory: at startup, after the debug preset (which `DebugTools` applies in its own `_EnterTree`, before `Main`'s), and in `SwapWorld`, after the heal. **Never on a reload:** taken then, it would hold the items the lost fight spent and a party knocked out. `DefeatRules.Restoring` builds the party to restore from it, engine-free: that world's health and mana as they were — in full for the kept level when the character entered full, so levelling up in the Nightmare before a defeat restores the new level's full health and mana — its levels and experience too with a Game Over, and everything else as it is now. It does not heal someone who entered below their most: a run that started hurt from a preset (or a visit that starts below full) loses back to what it entered with. A level forced lower from the debug overlay during the visit cuts the health and mana to what it gives, so `PartyState.Restore` always accepts the result.

### The order after a defeat

`CombatScreen` fades its own cover to black before it emits `CombatFinished`, while `Main`'s fade is still clear. So `OnCombatFinished`, with a defeat:

1. Sets `Main`'s fade to black at once (`SetAlpha`), before the screen goes, so the map never shows for a frame between the fight and the reload. The enemy is not freed: the whole world comes back.
2. Asks `ConversationRules.CanTransition`, as any transition does. Nothing can refuse it today; if something ever does, the fade goes back to clear and the player stays where they are, with an error in the log.
3. Sets `_transitioning` before removing the fight's reason to pause, so the first physics frame already refuses a contact, and starts no cooldown of its own: the reload starts one, and two at once cut each other short (#66).
4. Asks for `RestartWorld` deferred, before anything that could fail, then writes what the fight left and records it, as after any fight.

`RestartWorld` swaps the world, starts the cooldown, fades in, and restores the snapshot last, so a failure there leaves the world reloaded and visible. **The reload is the phantom contact of #61 at its worst:** the enemy that won comes back where it was, and the player was touching it. Measured headless: the contact arrives with the player at the spawn and is refused, by `_transitioning` and by the cooldown; with only the cooldown it is still refused; with neither, a phantom fight starts.

## The Pause

**The tree is paused through one owner, the `Pause` autoload** (#107), which knows every reason it is paused for. `PauseReasons`, engine-free in `Shared/Scripts/`, is the set of reasons, `PauseReason`: `Combat`, `ForcedConversation`, `Menu` and `DebugOverlay`. Whoever stops the world adds its reason and removes it when done, and `Pause` sets `GetTree().Paused` after every change, to whether any reason is left. Adding a reason already held, or removing one that is not, throws: each caller already guards against doing it twice, so one that does is a bug to see.

Before it, four places wrote the pause, and each guessed whether the pause was its own. Two cases were measured broken: with the debug overlay open during a fight's fade out, the fight unpaused the tree and the player walked behind the overlay; and a forced conversation that started with the overlay open was unpaused when it closed. Both hold the tree paused now.

- **It is the first autoload,** because `DebugTools` reaches it, and the rest may.
- **No other script writes the pause.** `PauseOwnerTests` reads every script of the game as text and refuses a `.Paused =` or a `Set("paused", …)` outside `Autoloads/Pause.cs`, and requires `Pause` first under `[autoload]`.
- **The inventory outside a fight, when it exists, asks for no reason:** it never pauses a world.

## Dialogue Flow

A conversation is the third thing `Main` coordinates, next to combat and world transitions, and it follows their shape:

1. An `Interactable` (an `Area2D`, `World/interactable.tscn`) holds the id of a conversation. When the player stands inside it, faces it and presses `confirm`, it emits `InteractionTriggered(conversation)` and marks the press as handled.
2. The `WorldScene` re-emits it as `ConversationRequested(conversation)`.
3. `Main` checks it can start, loads the file through `ConversationLoader`, starts a `DialogueRunner` over a `DialogueContext` of the registry's state and the party's (`DecisionRegistry.Instance.State` and `Party.Instance.State`, since #91), and adds `UI/dialogue_box.tscn` with the runner in it.
4. When the runner reaches the end, the `DialogueBox` emits `Finished`, and `Main` frees it and gives the world back.

An interactable's area is wider than the thing it holds, which has a `StaticBody2D` of its own, so the player stops next to it rather than inside it. Facing it is `Facing.IsToward`: the target lies further along the player's `Facing` than along the other axis, with the exact diagonal counting for both.

### Two kinds of conversation

- **A voluntary conversation**, started by the player, leaves the world running: enemies keep moving and timers keep counting, so talking is never a pause.
- **A forced conversation**, started by the game, pauses the tree, which stops every fight and every timer on the tree's clock. The only way to start one today is a world's `OpeningConversation`, which `Main` starts each time the player arrives there, from the fade in's callback, so never before the world is visible.

Both keep the player still, through `Player.CanMove`, and every exit closed. Held directions are not even read while it is off, so moving through a choice's options does not turn the player; since they are polled, they are right again on the first frame back.

**Whether a fight, a conversation or a transition can start is decided by `ConversationRules`,** an engine-free class, from a `GameActivity` that `Main` builds from its own state at that moment. An open menu refuses all three (see [Status Screen](#status-screen)). The guards that existed before conversations (a fight running or pending, a transition, the cooldown) come first and still refuse a fight. Otherwise, **a fight requested during a conversation is queued, never dropped,** and starts as soon as the conversation ends. An area does not report a body already inside it a second time, so a dropped request would leave the enemy standing on the player with no fight.

### The box and its input

- **The box reads input in `_Input`, and marks every press it uses as handled.** `_Input` runs before any node's `_UnhandledInput`, which is where the interactables listen. Without it, the `confirm` that ends a conversation reaches the character the player was talking to and starts the conversation again, on the same press (verified headless by removing it). The box is freed at the end of the frame, so it also keeps the presses that reach it once the conversation is over: a second `confirm` in that frame started it again (#130).
- `confirm` moves past a line or picks the highlighted option, and `move_up` / `move_down` move the highlight, going round at either end. The stick moves it one option per push, through `StickPresses`, as in the status screen. A choice keeps the last line on screen, since that line is usually the question.
- **Every text is a key, and the labels translate themselves,** so a change of language shows at once. A narration line shows no name.
- The box is a `CanvasLayer` with `process_mode = Always`, because a forced conversation pauses the tree around it.
- **The box ignores input while the debug overlay is open,** and so do the combat screen and the status screen. Godot runs every node's `_Input` before any control sees the event, so without that a key pressed in the overlay also moved the conversation behind it; combat v1, which listened in `_UnhandledInput`, still received `confirm` with an overlay control holding the focus (both measured headless). Each hands the event to its stick before ignoring it, so a release made behind the overlay counts (#120).
- **The box keeps from Godot's own navigation every event it could act on,** as every menu does (see [Status Screen](#status-screen)). Its options are labels, with no focus to move, so today that changes nothing it shows; it is there so the box cannot be the one menu that lets them through.

**A conversation that shows nothing ends at once, without a box.** When no line's condition holds and the start node goes straight to `END`, `DialogueRunner.Start` is already at the end. That is what lets a world have an opening conversation that only sometimes has something to say, as the demo's morning does. A conversation that fails to load is read before anything changes, so the game carries on as it was, with the error in the log.

## Status Screen

The status screen is the player's menu, for now its only page: one member of the party at a time, with their level and base stats in the world the run is in (#92). It is the fourth thing `Main` coordinates, and it follows the dialogue box's shape:

1. `Main` reads `open_menu` in `_UnhandledInput`. If `MenuRules.CanOpen` allows, it adds `UI/status_screen.tscn` and pauses the tree for `PauseReason.Menu` (see [The Pause](#the-pause)).
2. The screen emits `Closed` on `open_menu` or `cancel`, and `Main` frees it and removes the menu's reason, which unpauses the tree unless something else holds it.

**The menu opens only while exploring.** `MenuRules`, an engine-free class beside `ConversationRules`, reads the same `GameActivity`: not during a fight, a transition or a conversation of either kind, not while a fight waits to start, and not over a menu already open. While it is open, `GameActivity.MenuOpen` makes `ConversationRules` refuse a fight, a conversation and every exit. The exit matters because the debug overlay can open over the screen and ask for a jump, which would change the world behind it. A fight is refused rather than queued: the tree is paused, physics with it, so no enemy can reach the player meanwhile.

**The menu pauses every world, the Nightmare's timer included** (decided 2026-11-27). The inventory, when it exists, will pause none.

### What it shows

- **`Party/StatusSheet`**, engine-free, is what the screen shows of one character in one world: the level, the experience since the last level and what the next one costs, the points left, and the base stats.
- **In the Real world the level is an age and there is no experience.** At a world's highest level there is no next level either, which the sheet settles before asking the curve, since `ToNextLevel` throws there.
- **`UI/StatusText`**, engine-free, turns a sheet into the screen's lines. The stats' names are keys of their own, `ui.stat.*`, because the combat screen names the same stats.
- **The derived stats are not on it.** The design hides them from the player; they show in the debug overlay.
- Its text is built in code, so its labels have auto-translation off and the screen rebuilds them on `NotificationTranslationChanged` (see [In the game](#in-the-game)). The members' buttons and the world's name hold keys and translate themselves.
- **It listens to the party's signals,** so a change made behind it shows at once. If the member shown leaves, the focus goes to the protagonist.

### Focus and input

- **Each member is a `Button` in a row, and the sheet follows the keyboard focus:** a button reports `FocusEntered`, and the screen shows that member.
- **The game's own actions move the focus, not Godot's `ui_*`.** `move_left` and `move_right` call `FindValidFocusNeighbor` on the focused button and `GrabFocus` on the answer, so a keyboard, WASD and a gamepad behave alike. Each button names its neighbours (`FocusNeighborLeft`, `FocusNeighborRight`), the first and the last naming each other so the row goes round, and names itself for every other direction.
- **The screen reads input in `_Input` and marks every press it uses as handled,** which does three things:
  - The press that closes it does not reach `Main`. Without the mark, `Main`, just unpaused, opened the screen again on the same press (verified headless by removing it).
  - Godot's own focus keys never see the event, so an arrow does not move the focus twice, and Tab, which is both `open_menu` and Godot's "next control", only closes. Since #120 that covers the events the screen does not use too: see the bullet on Godot's navigation below.
  - `move_up`, `move_down` and `confirm` do nothing yet, and are marked too.
- **A stick press goes through `StickPresses`, a key or a button through Godot** (#117). Godot sends an `InputEventJoypadMotion` every time an axis moves, and every one past the deadzone answers `true` to `IsActionPressed`, with no echo, so one push of the stick read that way moved a menu several steps (9 for one push, measured). `MenuInput.Pressed` hands a motion to the menu's own `StickPresses`, engine-free, which counts a press when the strength rises to `PressAt` (0.5) and a release only once it falls below `ReleaseBelow` (0.3): two thresholds chosen by the state, which is what makes it hysteresis. A menu reads every direction on every event, before deciding what to do with any, so the state sees every release, and before the debug overlay's guard, since a release made behind the overlay is a release too: read after it, the next push once the overlay closed did nothing (#120, measured). The combat screen and the dialogue box do the same.
- **Godot's own navigation never sees an event while a menu is open** (#120). Godot's GUI moves the focus by itself, and presses the focused button, on its built-in `ui_*` actions, whose bindings are not the game's. Measured headless on the combat screen and the status screen: `ui_right` reads the stick from a raw value of 0.5, before `StickPresses` counts a press, so one gradual push moved two steps; it takes an arrow's repeats, which `MenuInput.Pressed` ignores, so holding an arrow ran along the row; and `ui_accept` takes Space, which chose a command in a fight. So every menu, once past the overlay's guard, marks as handled every event `MenuInput.IsGodotNavigation` answers for: any motion of a stick, and any event of `ui_left`, `ui_right`, `ui_up`, `ui_down`, `ui_accept`, `ui_select`, `ui_focus_next` or `ui_focus_prev`, pressed or released, a repeat or not, used or not. Removing those bindings from the `ui_*` actions instead would take them from the debug overlay too, which navigates with Godot's GUI. Holding a direction to repeat a step, and Space as `confirm`, would be features of their own. `MenusTests` reads every menu's `_Input` as text and requires the order: the stick, then the overlay's guard, then the mark.
- **The screen closes once.** It is freed at the end of the frame, so a second press in the frame that closed it still reaches it: the screen keeps that press from the game, or a Tab would reopen it, and acts on none. `Main.CloseMenu` ignores a second call as well, so neither side relies on the other. Before #120, Escape and Tab in one frame emitted `Closed` twice, and the second logged a `NullReferenceException` in `Main` (measured).
- **It ignores input while the debug overlay is open,** like the box and the combat screen, after handing the event to its stick. Without that, `cancel` pressed in the overlay closed the screen and unpaused the tree behind the overlay (verified headless by removing it).
- **It takes the focus back when the overlay closes,** on `DebugTools.OverlayClosed`. The overlay takes the focus while it is open, and frees the control that had it.

## Dialogue Format

Branching dialogue is written in a JSON format of the project's own. Godot's localization system handles text, but has no notion of which line follows which or of what unlocks a branch, so that structure needs a format. Ink and Yarn Spinner were the alternatives, and both would have brought validation and editor tooling for free; this is a learning project, and designing the format teaches more here than integrating one. The cost is that the tooling has to be built. The validator below is where most of it is paid: with around a hundred endings planned, a dangling jump or a misspelt flag has to fail CI, not turn up in play. Both tools remain references — Ink for flow control, Yarn Spinner for line ids and localization.

**The JSON holds structure and keys, never text.** The text of every line lives in the localization tables, found by its key.

### A conversation

One file per conversation, directly in `Dialogue/Conversations/`. The file name is the conversation's id, which must be unique across the project. `ConversationLoader` looks for `<id>.json` in that folder only, while the tests that validate the project hand `DialogueValidator` the files of its subfolders too. So `EveryConversationInTheProject_IsWhereTheGameLoadsItFrom` refuses a conversation in a subfolder, which would otherwise pass them and fail to load; whether the game should read subfolders is to be decided with M11's content. Its text sits beside it, in one table per language: `example_first_meeting.en.po` and `example_first_meeting.es.po` (see [Localization](#localization)). `example_first_meeting.json` and `example_second_meeting.json` are the format's reference example: between them they use every feature it had in #71. The words about the party that #91 added (`recruit`, `dismiss`, `in_party` and `party_full`) are in `demo_recruit.json` and `demo_replace.json` instead.

```json
{
	"format": 1,
	"nodes": {
		"start": {
			"lines": [
				{ "speaker": "example_stranger", "line": "ask" }
			],
			"choices": [
				{ "option": "help", "do": ["set example.promised_help"], "next": "thanks" },
				{ "option": "give_key", "if": "example.has_key", "next": "thanks" },
				{ "option": "refuse", "next": "END" }
			]
		},
		"thanks": {
			"lines": [
				{ "speaker": "example_stranger", "line": "thanks" }
			],
			"next": "END"
		}
	}
}
```

- A conversation is a set of **nodes** and begins at `start`. A node is a block of **lines** read in order, ending in exactly one of a **choice** (`choices`) or a **jump** (`next`, to another node or to `END`).
- Every line names its `speaker`: a character's id, or `narrator` for narration, which the dialogue box shows with no name.
- Lines and options can carry a condition (`if`) and effects (`do`). A line whose condition does not hold is skipped; an option whose condition does not hold is not offered.
- Ids and names are lowercase words: letters, digits and underscores, starting with a letter. `END` is the only name in capitals, because it is not a node.
- `format` is the version of the format, so a later change can be migrated by a script that knows what it starts from.

### Keys

The key of a line or an option is its conversation, its node and its own name: `example_first_meeting.start.ask`. A speaker's name is `speaker.<id>`, in the shared `speaker` table. No conversation may take the name of a shared table — `speaker`, `ui`, `enemy`, `world` and any added later — since its keys would mix with that table's. Sorted, a conversation's table groups by node, which keeps it navigable at hundreds of lines. Renaming a node, or moving a line to another one, changes the key on purpose: the old text is left behind where it can be seen, instead of silently showing on the wrong line, as it would with keys made from line positions.

### Conditions and effects

Conditions and effects are written in a small language over the flags and the party, not as general expressions:

```text
example.has_key                       a boolean flag is set
not example.met_before
example.times_met >= 1                a counter compared with a number: == != < <= > >=
example.promised_help and not (example.key_returned or example.has_key)
in_party demo_friend                  a character is in the party
not in_party demo_friend and not party_full

set example.promised_help             effects set or clear a boolean flag,
clear example.has_key                 or add to a counter (a negative amount subtracts, down to 0),
add example.times_met 1
recruit demo_friend                   or change the party
dismiss demo_friend
```

`not` applies before `and` and `and` before `or`, as in C#, and parentheses group first. Ten words are reserved, so no flag and no character can be named after one or use one as a part of its name: `and`, `or`, `not`, `set`, `clear`, `add`, `recruit`, `dismiss`, `in_party` and `party_full`.

`FlagTokenizer` splits the text into tokens. `FlagConditionParser` builds a `FlagCondition` tree from them by recursive descent: one method per rule of the grammar, each asking the rule below it for its operands, which is where the precedence comes from. `FlagEffectParser` checks the five fixed shapes of an effect. Every error names the column where it starts.

### The party in a conversation

The name after `in_party`, `recruit` and `dismiss` is a character's id, as the roster has it (see [The Party](#the-party)). The party owns its state: who is in it is asked of the party, never derived from a flag, so nothing can leave the two disagreeing.

**A replacement is a `dismiss` and a `recruit` in the same `do` list,** applied in order, which is what lets it work in a full party:

```json
{ "option": "swap", "if": "in_party demo_friend and not in_party demo_newcomer", "do": ["dismiss demo_friend", "recruit demo_newcomer"], "next": "swapped" }
```

**An effect on the party can be refused,** when the party's rules do not allow it: recruiting someone already in it or into a full party, dismissing someone who is not in it. A refused effect does not throw. A full party is ordinary state that a conversation can run into, and an exception there would cut the conversation short. Instead the effect changes nothing and answers with the reason, the rest of the list still applies, and whoever applied it decides what a refusal means:

- In a conversation, the runner hands a sentence to the function `DialogueRunner.Start` was given, and goes on. `Main` logs it as an error: `Conversation 'demo_recruit', node 'start': 'recruit demo_friend' was refused: 'demo_friend' cannot join: the party already holds 4.` The function is given to `Start`, not subscribed to afterwards, because the first line's effects apply before `Start` returns. Without one, a refusal throws instead of passing in silence.
- In a debug preset, the game stops (see [Presets](#presets)).

A refusal is still a mistake in the content, so the conversation's own conditions should keep it from happening: the option that recruits is offered only with `not in_party … and not party_full`. `demo_recruit` and `demo_replace` are the models.

A character that does not exist is not a refusal. It throws when it is reached, like an undeclared flag, and the validator is what keeps it from getting there.

### Flags

Every flag is declared once, in `Decisions/flags.json`, with its type — `bool`, which starts `false`, or `counter`, which starts at 0 — its lifetime — `cycle`, `run` or `persistent` — and optionally a description for the debug tooling. A flag that is not declared does not exist.

A flag's name is a **group and a fact**, joined by a dot. The group says what the flag is about: usually the character it matters to, under the same id the character speaks with, and otherwise a place or a game system, such as `world.` or `combat.`. The fact says what is true once the flag is set, in the positive — `promised_help`, not `not_promised` — and a counter is named for what it counts. Lifetime and type stay out of the name, since the catalogue holds them, and so do cycle and world: a flag is written in one place and read in many.

**A choice is remembered only through the flags its option sets.** Nothing records choices on its own, so everything the game remembers is a declared flag, with a lifetime someone chose. The reference example shows the pattern, including a later answer replacing an earlier one with `clear`.

### Reading, running and validating

- **`ConversationReader`** reads one file and checks that it is well formed: the right properties with the right types, valid names, conditions and effects that parse, a `start` node, and jumps to nodes that exist. Every JSON object is read property by property, through `StrictJson`, instead of being deserialized. JSON allows a repeated property and `JsonDocument` accepts one without complaint (verified), while a deserializer would quietly keep one of the two. The reader takes the file's text, not a path: the game reads files through `FileAccess`, which sees inside the packed `res://` of an export, and the tests read them from disk.
- **`DialogueRunner`** walks one conversation a step at a time: a line, a choice, or the end. It is passive — whoever drives it asks what to show and calls `Advance` or `Choose`; in the game that is the dialogue box (see [Dialogue Flow](#dialogue-flow)) — and `DialogueRunner.Start` already applies the first line's effects. Conditions are evaluated when they are reached, so the effects of earlier lines count; a line's effects apply when it is shown, and an option's when it is chosen.
- **`DialogueValidator`** checks every conversation against the catalogue, the roster and each other, and reports every problem instead of the first: flags that are not declared or are used with the wrong type, characters that are not in the roster, a `recruit` or a `dismiss` of the protagonist (which the party would refuse every time), ids that repeat, nodes nothing leads to, and anywhere the player could be left stuck. Every choice must offer an option with no condition, and from every node there must be a way to `END` that depends on none. That is strict on purpose: two options with opposite conditions would also always leave a way out, and are still rejected. `EveryConversationInTheProject_IsValid` runs it over `Dialogue/Conversations/`, so a broken conversation fails the `build` check. `DialogueValidator.ValidateText` checks the other half: that each conversation has its table beside it, with a text for every line and option and nothing else, and that every speaker but `narrator` has a name. `EveryConversationInTheProject_HasItsText` runs it.

Conditions and effects reach the game through a `DialogueContext`, which carries two seams:

- **`IFlagStore`**, where they read and write flags. The decision registry's `DecisionState` implements it (see [Decision Registry](#decision-registry)).
- **`IPartyStore`**, where they ask about the party and change it. `PartyState` implements it (see [The Party](#the-party)).

A condition is evaluated against the context and an effect is applied to it, so the day the language speaks of something else, such as items, the context gains a property and no signature changes again. The tests use in-memory stand-ins for both, `InMemoryFlagStore` and `InMemoryPartyStore`, which reject any name they were not given. `PartyStoreContractTests` runs the same tests over `PartyState` and its stand-in, refusal words included, so a dialogue test over the stand-in says something about the game.

`FlagUses` lists the flags a condition or an effect names, and `PartyUses` the characters. The validators of conversations, world access and presets all go through them, so the same mistake reads the same wherever it is written.

## Localization

Every text the player sees comes from a translation table, in Spanish and English, so nothing on screen is written in code or in a scene. Console output (`GD.Print`) is for development and stays in English.

### The tables

The tables are gettext `.po` files. Godot loads them as they are, with nothing generated beside them and nothing to keep out of git, and each language is its own file, so correcting the Spanish touches the Spanish file alone. The format also has room for contexts, plurals and notes for whoever translates. CSV was the alternative, and it was rejected for three reasons: Godot imports every `.csv` under `res://` as a translation and writes binary files next to it, a compressed CSV table cannot list its keys at run time, and every row holds every language, so one correction rewrites the whole row.

```po
msgid ""
msgstr ""
"Language: es\n"
"Content-Type: text/plain; charset=UTF-8\n"

#. {attacker} and {target} are combatants' names; {damage}, a number.
msgid "ui.combat.log.hit"
msgstr "{attacker} golpea a {target}: {damage} de daño."
```

- **A table is a file `<name>.<locale>.po`, and every key in it starts with `<name>.`** That way two tables can never hold the same key. This matters because Godot merges every table of a language into one, and when a key appears twice it keeps one of them without saying.
- **The header must declare `Language`, matching the file name.** Godot loads a table without one as English, silently, so a Spanish table with a broken header would replace the English text.
- **The `msgid` is the key, never English text.** English is one more translation, in `*.en.po`, so correcting it does not change the key or break the other languages.
- **Notes for whoever translates (`#.`) are repeated in every language,** since each translator opens only their own file.
- **Entries go in a readable order:** a conversation's in the order of its JSON, the rest grouped by area.

### Where they live, and the keys

A conversation's table sits beside its JSON and is named after it. Every other table lives in `Localization/`, one per kind of key:

| Key | Table | Example |
|---|---|---|
| A line or an option | the conversation's | `example_first_meeting.start.help` |
| A speaker's name | `speaker` | `speaker.example_stranger` |
| The interface's text: `ui.<area>.<name>`, where the area is the screen or system it appears on | `ui` | `ui.combat.attack`, `ui.hud.world_and_cycle` |
| A world's name, from the `World` enum in lowercase | `world` | `world.fantasy` |
| An enemy's name, held by its `EnemyData` | `enemy` | `enemy.strong` |
| A skill's name, held by its `SkillData` | `skill` | `skill.demo_spark` |
| An item's name, held by its `ItemData` | `item` | `item.demo_potion` |

A new kind of content gets a pair of tables of its own in `Localization/`, as skills and items did in #106 (`item.en.po` and `item.es.po`). Those tables are what reserve the prefix: no conversation may take the name of a shared table, and there is no other list to keep up to date.

**Godot only uses the tables `project.godot` lists** under `internationalization/locale/translations`. Every new conversation adds two paths to that list, which is easy to forget, so the validator compares the list with the `.po` files on disk, both ways.

### Placeholders

A text with something in it from the code names its placeholders: `{attacker} hits {target}`, never `{0} hits {1}`. Each language puts them in whatever order reads naturally, and whoever translates sees what goes where.

```csharp
TextTemplate.Fill(translate(Hit), ("attacker", names.Of(attack.Attacker)), ("target", names.Of(attack.Target)), ("damage", attack.DamageTaken));
```

- **A placeholder is a word between braces.** Any other brace is plain text.
- **Values are written with the invariant culture,** so a number reads the same whatever the system's settings are. To format a number differently, pass it as a string.
- **A placeholder with no value is left showing,** instead of throwing. Pseudolocalization rewrites placeholders along with the rest of the text (`{hp}` comes back as `{h̀ṕ}`), and throwing there would break the very run meant to find untranslated text.
- **The validator checks that every language uses the same placeholders,** so a translation that loses one, or misspells it, fails CI.

### In the game

- **The starting language needs no code.** Godot starts in the system's language when a table exists for it (`es_AR` finds `es`) and falls back to English otherwise, and English is already Godot's default fallback, so `project.godot` does not repeat it. Remembering the player's choice waits for a place to store settings, in M9 at the latest.
- **A fixed text is a key, and Godot translates it by itself.** A `Control` whose `text` is a key shows its translation, and updates when the language changes: the Attack button holds `ui.combat.attack` in `combat_screen.tscn`.
- **A text built in code goes through `Tr()` and `TextTemplate`,** as the combat screen's names, numbers, log and result, the world and cycle label and the status screen's lines do. Those labels have `auto_translate_mode` set to *Disabled*; otherwise Godot would look the finished text up as a key again, and pseudolocalization would rewrite it twice. They are rebuilt on `NotificationTranslationChanged`, which Godot sends every node when the language changes.
- **The debug overlay switches the language** (see [Debug Tooling](#debug-tooling)), on every screen and while a fight pauses the tree. It replaced F2, a temporary key from #72.
- **The debug overlay's own text is the one exception to "every text is a key".** It is a tool, not part of the game, so it is in English, its panel has auto-translation off, and `GameKeysTests` skips `Debug/`.
- **Pseudolocalization checks that no text bypasses the tables.** It rewrites every translated text with accents and brackets (`[Åŧáćáŕ]`), so any text on screen without brackets did not come from a table. Turn it on for one run with an `override.cfg` beside `project.godot`, which `.gitignore` already lists:

  ```ini
  [internationalization]

  pseudolocalization/use_pseudolocalization=true
  ```

### Reading and validating

- **`TranslationTableReader`** reads a `.po` file and stops at its first problem, giving the line, just like `ConversationReader`. It reads comments, `msgid` and `msgstr`, texts split across quoted lines, and the escapes `\n`, `\t`, `\"` and `\\`. It refuses contexts and plurals rather than skipping them, since nothing needs them yet, and it refuses any line that is not part of the format. Entries marked `#, fuzzy` are kept but flagged: Godot ignores them, and a translation Poedit guessed would otherwise show as a raw key.
- **`LocalizationValidator`** checks every table together and reports every problem:
  - a file name or header that disagrees with its language;
  - a key outside its table's prefix;
  - a fuzzy or empty text;
  - a table or a key that one language lacks;
  - different placeholders in different languages;
  - two tables sharing a name;
  - any table `project.godot` does not register, or registers when the file does not exist.

  `EveryTableInTheProject_IsValid` runs it over the project.
- **`GameKeysTests`** checks every key the code, scenes and resources name against the shared tables, by searching for quoted strings that start with a table's name. Keys built at run time are invisible to that search, so each kind needs a test of its own; for the worlds' names, that test is `EveryWorld_HasAName`. It skips the flag names in calls such as `SetFlag("world.fantasy_closed", true)`, which `GameFlagsTests` checks instead.

## Decision Registry

The decision registry is what the game remembers of the player: every flag of the catalogue, the fights, and which optional worlds those open. It is in memory for now; saving it is M9's job, and the snapshot below is what M9 will save.

It follows the split of the combat core and its screen. The logic is engine-free in `Decisions/`, and the `DecisionRegistry` autoload is a thin node around it:

- **`DecisionState`** holds every flag's value and the history of fights, and implements `IFlagStore`, so the dialogue runner reads and writes it directly.
- **`WorldAccess`** reads `Decisions/world_access.json` and computes which optional worlds are open.
- **`DecisionRegistry`** loads both files in `_EnterTree`, through `FileAccess`, for the same reason `GameState` sets its `Instance` there: `Main` reads the autoloads from its own `_EnterTree`. It re-emits `DecisionState.FlagChanged` as a Godot signal, and starts each new cycle on `GameState.CycleChanged`. Outside code uses its `State`, rather than methods repeated on the node.

### Flags at run time

- **Only declared flags exist.** A name the catalogue does not declare, or one used with the wrong type, throws `ArgumentException`, whose message says which. It never answers with a default, so a misspelt flag cannot read as `false`.
- **A counter never goes below 0.** Taking 5 from 2 leaves 0, as with HP, and it also stops at `int.MaxValue` instead of overflowing. Throwing instead would cut a conversation short over an authoring mistake, and the debug tooling is where a counter that hit the floor shows. The floor is part of `IFlagStore`'s contract, so the tests' `InMemoryFlagStore` keeps it too.
- **`FlagChanged` fires only when a value actually changes,** once per flag. When one call changes several, it fires after all of them have their new values, so a listener never sees half a change.

Code names a flag as a string, as it does a translation key: `State.SetFlag("world.fantasy_closed", true)`. `GameFlagsTests` finds those calls by searching the source, and checks each name against the catalogue with its type. It searches for the calls, not for any string that starts like a flag, because `world.` is both a group of flags and the worlds' translation table; `GameKeysTests` skips the same calls for the same reason. A name built at run time is invisible to both. No code names a flag yet, since the demo's flags are set by its conversations, so `GameFlagsTests` cannot require finding a call; it requires having read `Main.cs` and `DecisionRegistry.cs` instead, and its pattern to match a sample call, so a broken search cannot pass as a clean game.

### Lifetimes and the slot's snapshot

- **`StartCycle`** resets every `cycle` flag, and nothing else. The autoload calls it on `GameState.CycleChanged`, which `GameState` emits before `WorldChanged` for exactly this: the new world's scene loads with the cycle's flags already cleared.
- **`TakeSnapshot`** copies what belongs to a save slot into a `SlotSnapshot`: the `cycle` and `run` flags and the history of fights. Persistent flags are never in it, since they belong to the game rather than to a slot. In memory a `run` flag and a `persistent` one behave the same; the snapshot is where they differ.
- **`Restore`** puts a snapshot back and leaves the persistent flags alone. A flag the snapshot does not mention goes back to its starting value. It refuses, and changes nothing, a snapshot that names an undeclared or persistent flag, uses a flag with the wrong type, or holds a negative counter. That is strict enough while every snapshot comes from the same catalogue; loading a save from an older version of the game is M9's to decide.

### Fights

`Main` calls `RecordCombat` when a fight ends, with the world, the cycle, the group fought (an `EncounterValues`) and a `FightOutcome`: `Won`, `Lost` or `Fled`. It adds a `CombatRecord` to the history, with the group's id and each of its enemies' ids in order, repeats included, and 1 to the outcome's counter, `combat.wins`, `combat.losses` or `combat.escapes` (`DecisionState.CounterFor`), always together, so the totals and the history never disagree. The counters are declared in the catalogue, and `DecisionState` refuses a catalogue without any of `DecisionState.FightCounters`, which is built from the enum, so a new outcome cannot be left out of it. Dialogue can read the totals like any counter. The history is not a flag: only code reads it, it belongs to the slot like the `run` flags, and each entry keeps its cycle, so "in this cycle" is a filter.

**It is the last step of `Main.OnCombatFinished`, after unpausing,** on purpose. An exception thrown in a signal handler is logged with its stack, and the game goes on, but the rest of that handler does not run (verified headless). Anywhere earlier, a failure would leave the game paused under the combat overlay. There, the worst it can do is leave one fight out of the history.

An enemy's `Id` is a lowercase word in its `EnemyData`, separate from its `NameKey`, so the history keeps meaning the same when the name's text changes, and a group's is the `Id` of its `EncounterData`. Both are empty by default, `EnemyDataTests` requires every `EnemyData` resource to have one of its own, and `EncounterDataTests` every group.

- **`FightOutcome` is apart from the core's `CombatResult`,** which also has `Ongoing`: a fight in the history is never still going on.
- **`CombatRecord` writes its equality by hand.** A record compares a list by reference, so two fights against the same enemies would differ; here they are equal when their enemies are the same ids in the same order. It keeps a copy of the list it is given, and checks itself when built: a group, at least one enemy, no empty id, an outcome that exists.
- **The debug overlay lists a fight as the record's own line:** `Fantasy, cycle 1: demo_patrol (weak, demo_clumsy), won`, or `lost`, or `fled`. It refreshes the list when any of `FightCounters` changes.
- **Every place that tells the outcomes apart is a `switch` expression ending in a throw,** and `FightOutcomesTests` puts every value of `FightOutcome` and every finished `CombatResult` through all of them: the counter, the record's word, the aftermath's outcome, the experience it gives and what it does to the map, and the result's first line. The compiler does not guard a `switch` over an enum, and its warnings do not stop the build; that test fails until a test fight ends in any new way. `Main` and the overlay only read answers given there, so it covers them too.

### World access

`Decisions/world_access.json` holds one condition per optional world, in the dialogue's condition language:

```json
{
	"format": 1,
	"worlds": {
		"fantasy": "not world.fantasy_closed",
		"nightmare": "not world.nightmare_closed"
	}
}
```

It holds exactly `fantasy` and `nightmare`; the Real world has no condition, since every cycle starts there. **A condition here may only ask about flags:** one with `in_party` or `party_full` is refused when the file is read. The decision registry is what opens the worlds, so a conversation that wants a world to depend on who was recruited sets a flag beside its `recruit`. Allowing the party here later would break no file, and forbidding it later would. `WorldAccess.Read` reads it through `StrictJson` like the catalogue, and `Validate` checks its flags against the catalogue, in the same words `DialogueValidator` uses; both share `FlagUses`. A test runs it over the project's file.

**That the Nightmare world needs the Fantasy world is code, not data:** `Unlocks` closes the Nightmare world whenever the Fantasy world is closed, whatever its own condition says, so no file can break the order. `GameState.Advance` asks the registry for the unlocks at the moment of moving on, with the flags as they are then, and stores nothing. The two `world.` flags are `cycle` flags that start `false`, so a cycle in which nothing sets them plays all three worlds.

## Debug Tooling

With around a hundred endings planned, checking them by playing each through by hand is not viable, so the decision registry has tooling of its own (#75). It is small on purpose and grows with the game. It exists in debug builds only: the `DebugTools` autoload frees itself when `OS.IsDebugBuild()` is false, and `DebugTools.Instance` stays null. Confirming nothing of it reaches a release export waits for the export configuration.

The logic is engine-free, as in the rest of the game. `DebugPreset` reads, checks and applies a preset, `DebugArguments` reads the command line, `SnapshotShelf` keeps the snapshots of the registry, the party and the inventory, `PartyEdits` forces a level and `DerivedStatsTable` lists the derived stats, all five covered by tests. `DebugTools`, `DebugOverlay`, `PartyPanel` and `InventoryPanel` are the nodes around them.

### The overlay

**F3 (the `debug_overlay` action) opens and closes `Debug/debug_overlay.tscn`.** `DebugTools` reads the action in `_Input`, so a focused text field in the overlay cannot swallow it, and adds the overlay under the root, after the main scene. It shows:

- where the run is, and a jump to any world and cycle, with a warning when the flags keep that world closed tonight;
- the language;
- the party (see [The party panel](#the-party-panel));
- the items of each world (see [The items panel](#the-items-panel));
- every flag of the catalogue with its lifetime and a check box or a number, and its description as a tooltip;
- the snapshots, with a name of their own or a number, each with Restore and Delete;
- a button that resets the persistent flags;
- the history of fights.

**Every change goes through the registry's API,** so its signals fire as if the game had made it: a number is set by adding the difference with `AddToCounter`. The overlay follows `FlagChanged`, so a change the game makes while it is open shows too. Its rows are built from the catalogue each time it opens.

**Opening pauses the tree for `PauseReason.DebugOverlay`, and closing removes that reason only,** so a fight or a forced conversation behind it stays paused, one that started while it was open included, and a fight that ends behind it does not set the world running (see [The Pause](#the-pause)). While the box, the combat screen and the status screen ignore input, nothing behind the overlay reacts to a key pressed in it (see [The box and its input](#the-box-and-its-input)). `DebugTools` emits `OverlayClosed` once it has closed, for whatever lost the keyboard focus to it.

**The overlay's text fields have a whole border,** set on its theme. The default theme draws a field as a line under it with rounded ends, which at the overlay's size read as a box with its bottom border cut.

**While a fight is in progress, the overlay changes neither the party nor the items, and restores no snapshot** (#107). The fight took its own copy of both when it started, and writes it back when it ends, over whatever was changed meanwhile: an edit that reached it would also break its count of items, the orders already given and the combatants' fixed positions. So the party and items panels lock themselves, every snapshot's *Restore* is disabled, and the overlay says *A fight is in progress* under where the run is. Choosing a character or a world to look at, taking a snapshot, the flags, the language and the jump still work; `Main` refuses the jump during a fight anyway. `CombatScreen` calls `DebugTools.SetFightInProgress` once it has started and as it leaves the tree, after `Main` has written the fight back, and `DebugTools.FightChanged` lets everything follow it, so a fight that ends with the overlay open unlocks it (measured headless). A long boss fight may one day want a *Current fight* section with narrow edits on the fight itself; nothing needs it yet.

### The party panel

`Debug/PartyPanel` is the overlay's party section (#92), built in code from the roster, so a new character shows without touching it. For a character and a world chosen there:

- **In party** puts the character in or out through `TryRecruit` and `TryDismiss`, and shows a refusal in the party's own words. It is disabled for the protagonist.
- **Set** puts the character at a level. The game never sets a level, so `PartyState` has no method for it: `PartyEdits.WithLevel` edits a copy of `TakeSnapshot`'s snapshot and `Restore` applies it, with the checks a loaded save gets. The experience towards the next level goes to 0, and health points and mana points are cut down to what the level gives, never raised. In the Real world the only level is the age.
- **Give to party** calls `Award`, so every member receives the whole amount, as after a fight won, and the Real world gives none.
- **HP** and **MP**, with their own **Set**, put the character's health and mana in that world through `SetHealthPoints` and `SetManaPoints` (#107). The boxes go from 0 to the most, so the party's clamp never cuts what is set; a health of 0 leaves the character knocked out.
- **The derived stats** of the character at that level, against an attack and against a skill, from `DerivedStatsTable` over the tuning in `stat_tuning.tres`: armor reduction, critical chance, hit chance, critical damage and evasion rate. The design hides them from the player, so this is the only place they show. The escape rate is not there: it compares two sides of a fight.

The panel follows the party's events, so a change made elsewhere shows in it, and what it changes shows on the status screen behind the overlay. During a fight every one of these is disabled.

### The items panel

`Debug/InventoryPanel` is the overlay's items section (#106), built in code from the catalogue, so a new item shows without touching it. For a world chosen there, the current one first, it lists every item with its count and a button to add one and one to take one away. They go through `InventoryState.Add` and `Spend`, and a button is disabled where it would pass 0 or `MaximumCount`, and every one during a fight. The panel follows `ItemsChanged`, so a fight's spending and a restore show in it.

It is the one way, for now, to give an item that is not in the starting inventory, the Real world's included, where none heals. A fight in the Real world leaves such an item out (see [From the party to the fight, and back](#from-the-party-to-the-fight-and-back)).

### Snapshots and the persistent flags

A snapshot holds what a save slot will: `DecisionState.TakeSnapshot`'s cycle and run flags and fights, `PartyState.TakeSnapshot`'s members and progress, and `InventoryState.TakeSnapshot`'s three inventories. The shelf keeps several in memory, each with a name or the lowest free number, and the world and cycle it was taken in; a name already on the shelf replaces that snapshot. **Restoring is one step over the three:** every part is checked before any is applied, so a snapshot one of them refuses changes none. **It brings back the flags, the fights, the party and the items, not the world and cycle.** Jumping is a separate step, because a jump to another cycle resets the cycle flags, and a restore that also jumped would undo part of itself depending on the order of the two.

Persistent flags are shared by every save slot, so nothing in a slot can bring them back to a clean slate. `DecisionState.ResetPersistent` does, leaving the slot's flags and the fights alone.

### The jump

**A jump takes the same road as an exit:** `GameState.RequestJump` emits `JumpRequested`, and `Main` answers it as it answers a `WorldExit`, with the same guards from `ConversationRules`, the same fade, and then `GameState.JumpTo`, which moves the run with the signals `Advance` emits. A jump to another cycle therefore resets its cycle flags, and the swap keeps the guards against the phantom contact (see [World and Cycle Coordination](#world-and-cycle-coordination)); a jump that skipped them would produce fights the game never could. It can reach a world the flags keep closed, which is the one place the tool steps outside the game's rules, and the overlay says so. A jump `Main` refuses, during a fight, a transition or a conversation, or with the menu open, is only printed, since a signal has no answer.

### Presets

A preset is a state for the game to start in. The project's presets live in `Debug/Presets/`:

```json
{
	"format": 1,
	"description": "Starts on the first evening with the Fantasy world closed, so the bed leads straight to the next morning.",
	"world": "real",
	"cycle": 1,
	"do": [
		"set world.fantasy_closed"
	]
}
```

- `format` and `description` are required; `world` (`real`, `fantasy` or `nightmare`), `cycle` (from 1), `do`, `fight`, `seed`, `party` and `items` are not. The run starts in the Real world, cycle 1, unless the preset says otherwise.
- `do` holds effects in the dialogue's effect language (see [Conditions and effects](#conditions-and-effects)). Every flag starts at its starting value, so `add example.times_met 3` sets the counter to 3. A preset may change a persistent flag, since it describes the whole game, not one slot.
- `do` can change the party too: `recruit demo_friend` starts with the friend recruited, as `with_friend.json` does. The party starts with the protagonist alone, so a `dismiss` only makes sense after a `recruit`.
- It is read through `StrictJson` and `FlagEffectParser`, and `Validate` checks its flags against the catalogue in `FlagUses`' words and its characters against the roster in `PartyUses`'.

Since #107 a preset can also start a fight and set what the party starts with:

```json
{
	"format": 1,
	"description": "The hero alone, hurt and with no potions, against the wall, with a seed that loses.",
	"world": "fantasy",
	"fight": "demo_wall",
	"seed": 1,
	"party": {
		"demo_hero": { "hp": 3, "mp": 0 }
	},
	"items": {
		"demo_potion": 0
	}
}
```

- **`fight`** is a group's id, and its file is `Enemy/Encounters/<id>.tres`. `Main` starts the fight once the first fade in ends, **in place of the world's opening conversation**, which would hold it off, and says so in the log. It goes through the rules a contact takes, with no enemy on the map, and a loss reloads the world as any does. The combat screen run on its own fights it instead of `demo_patrol`.
- **`seed`**, from 0 to `int.MaxValue`, makes every fight of the run use it, so a fight repeats from the seed it printed. The log adds *(fixed)* to it.
- **`party`** sets the health (`hp`) and mana (`mp`) of characters of the roster, members or not, and **`items`** the counts of the inventory, both in the world the run starts in. **They are applied last,** after the command line's world, which changes the most a character has, and after `do`, so a recruit has happened. **Nothing is cut to fit:** a value from 0 to the most at the level the character has then, and a count from 0 to 99, or the game stops. `hp: 0` starts a character knocked out, the one way to try a fight with nobody standing. They are read only from a file; the command line has no argument for them.
- `Validate` also checks the characters and items named against the roster and the catalogue, and that the group exists; `ApplyPartyAndItems` checks every number before it sets any. `EveryPresetInTheProject_Applies_OverTheGamesFiles` reads, checks and applies every preset in the project over the game's own flags, characters, items and groups, and fails when it finds none.
- `lose_to_the_wall.json` loses in every world, chosen with `--world`, and `fight_patrol.json` wins with the newcomer knocked out and the others hurt. Their seeds were chosen by running them headless.

**A preset is applied from the command line,** with the arguments after `--`, which Godot hands the game through `OS.GetCmdlineUserArgs()`:

```bash
godot --headless --path . --quit-after 800 -- --preset res://Debug/Presets/no_fantasy.json
godot --headless --path . --quit-after 800 -- --world fantasy --cycle 2 --do "set demo.stayed_up"
```

`--preset` takes a `res://` or an absolute path, once. `--world`, `--cycle`, `--fight` and `--seed` appear once at most, and `--do` as often as wanted; all of them apply on top of the file, the effects after its own. **Anything else is an error, never skipped,** since a run that quietly ignored a misspelt argument would start in another state than the one asked for and look as if it had worked.

**`DebugTools` applies it in `_EnterTree`,** registered after `DecisionRegistry`, `Party` and `Inventory` under `[autoload]`, so their state exists and `Main` has not yet read `GameState` nor taken the snapshot a defeat goes back to. `GameState.StartAt` sets the start without any signal, so the preset's cycle flags are not reset; it refuses once the main scene is in the tree (the main scene is already `CurrentScene` while the autoloads enter, so it checks `IsInsideTree`). Then it prints the world, the cycle, every flag, each member's health and mana, the world's items, and the fight and seed if there are any, so a headless run leaves its state in the log. It keeps the fight (`StartingFight`) and the seed (`FixedSeed`) for `Main` and the combat screen to read.

**A preset that cannot be applied stops the game with exit code 1,** and says why: a file that cannot be read or is malformed, an unknown argument, a flag misused, a character, an item or a group that does not exist, an effect the party refuses, or a health, mana or count out of range. A run that went on in the default state would look like one that worked, the same false result the terminal marker of a headless run exists to catch.

## Engine-Free Game Logic

Rules that are pure decisions — how much damage an attack does, whether a fight is over, who won — live in plain C# classes with no Godot base type and no `using Godot;`, next to the feature they belong to — `World/CycleProgression.cs`, `Player/DirectionResolver.cs`, the whole dialogue format in `Dialogue/`, the reading and checking of the translation tables in `Localization/`, the decision registry's state and world access in `Decisions/`, the debug tooling's presets, command line, snapshots, forced levels and table of derived stats in `Debug/`, the stat formulas, the growth of stats and the experience curves in `Stats/`, a character's values and the roster's in `Characters/`, an enemy's values and a group's in `Enemy/`, skills and their effects in `Skills/`, the items, their catalogue and the inventory's state in `Items/`, the party's state in `Party/`, what the status screen shows (`Party/StatusSheet.cs`, `UI/StatusText.cs`), the combat core in `Combat/` (its dice, the damage pipeline, the turn order, the runner of a fight, who goes into one and what it leaves, what a defeat does, the menu's way through a round and the screen's text), the strict reading of data files (`Shared/Scripts/StrictJson.cs`), the reasons the tree is paused for (`Shared/Scripts/PauseReasons.cs`), the rules for conversations (`Dialogue/ConversationRules.cs`), for the menu (`UI/MenuRules.cs`) and for facing something (`Player/Facing.cs`), and in `UI/`, one press per push of the stick (`StickPresses.cs`) and where the focus goes in a grid of entries (`GridFocus.cs`). The `Node` keeps what actually needs the engine: child nodes, input, timers, tweens, signals and UI.

The point is testability. A `Node` can only run inside a scene tree, so anything mixed into it can only be checked by playing the game; a plain class can be exercised directly by a unit test, and by a headless run, without an engine around it.

When a plain class and an Autoload hold the same number, the plain class decides it and the `Node` writes the result into the Autoload — never both applying the same arithmetic. `CombatRunner` owns the fight's health while it lasts; `CombatAftermath` writes what is left into the party's state once it is over, which is what carries it back out to the map.

### Where the tests live

The xUnit project sits at `tests/Game.Tests/`, outside `Game/`. Godot's C# SDK compiles every `.cs` file under the project folder and the editor scans all of `res://`, so a test project inside `Game/` would be built into the game's own assembly and shipped in the export unless an explicit `<Compile Remove>` and a `.gdignore` were maintained by hand forever. Keeping it out of `res://` costs nothing and removes both.

It does **not** use a `ProjectReference` to the Godot project. Instead it compiles the engine-free sources directly:

```xml
<Compile Include="..\..\Game\Combat\DamagePipeline.cs" Link="GameLogic\DamagePipeline.cs" />
```

Referencing the Godot project would pull its source generators into the test assembly, where they fail with `CS8785` because `GodotProjectDir` is not set outside a Godot build. Compiling the source directly also turns this whole convention into a compiler check: a `using Godot;` added to one of these files breaks the test project immediately, instead of waiting for someone to notice it in review.

**Every new engine-free class that gets tests needs its own `<Compile Include>` line** in `tests/Game.Tests/Game.Tests.csproj`. That is the deliberate trade: one line per class, in exchange for a test suite that never starts the engine. The classes of `tools/` need none: the test project takes both folders whole.

Even though it sits outside `Game/`, the test project **is** listed in `Game/Godot RPG Project.sln`. Without it, VS Code's C# Dev Kit treats it as a project no solution covers and generates its own solution under `workspaceStorage`, which on Linux writes a broken path for `Godot RPG Project.csproj` and fails every restore in the editor. One solution covering every project avoids that, and lets CI restore, build and test from a single `.sln` path. Godot does not rewrite the file when it already exists, so the entry survives opening the editor (verified).

The test project is deliberately mapped to `ActiveCfg` **without** a matching `Build.0` under `ExportDebug` and `ExportRelease`, so exporting the game does not compile the tests — a failing test should never be able to block an export. The same goes for every project in `tools/`. `SolutionTests` reads the file and requires it: every project of the repository listed, all of them built in `Debug`, and only the game in an export.

The file is stored in the format VS Code's C# Dev Kit writes (a newline after the BOM, indented configuration entries, a `SolutionProperties` section). The Dev Kit rewrites the solution into that shape whenever it loads it, so storing anything else means the editor produces a diff nobody asked for. Godot does not rewrite the file at all, so this format is stable for both tools.

## Stats as Resources

Per-entity stats live in `Resource` subclasses marked `[GlobalClass]`, authored as `.tres` files (e.g. `Enemy/EnemyData.cs` with `Enemy/weak_enemy.tres` and `Enemy/strong_enemy.tres`). An enemy has the seven base stats, fixed, with no level and no growth. A new enemy type is a new `.tres` file, with an `Id` of its own for the decision registry's history of fights, plus its name in the two `Localization/enemy.*.po` tables, not new code or per-instance values typed into a scene, and adding a stat means adding one property instead of changing every method signature it travels through.

A resource's defaults are empty or zero, never one real entity's values. The editor leaves out of a `.tres` every property that equals its default, so when `EnemyData`'s defaults were the weak enemy's stats, saving `weak_enemy.tres` emptied it of them. `EnemyDataTests` requires every enemy to write its name, its HP and the experience it gives, so every enemy gives at least 1, and refuses a line that is not one of its properties: Godot ignores a misspelt stat in silence. It rebuilds every enemy file as the `EnemyValues` the rules read.

**A group of enemies is a resource of its own,** `Enemy/EncounterData.cs`, in `Enemy/Encounters/`, named after its `Id`: from one enemy to four, the same kind as often as it is wanted, in the order they stand in the fight. Its `ToValues()` builds an `EncounterValues`, whose experience is the sum of its enemies'. The enemy on the map carries a group (`Enemy.Encounter`), and is one node whatever the group's size. `EncounterDataTests` rebuilds every group, and requires every enemy node on a map to carry one.

What changes while playing is the exception: a resource is shared by everything that loads it, so it holds what an entity is and never its current HP. The party's levels, experience and health points live in the `Party` autoload. See *The Party*.

A resource is a Godot type, so an engine-free class cannot take one. When plain logic needs a resource's numbers, the resource builds a plain value from them and the logic only ever sees that value: `Stats/StatTuning.cs` has a `ToValues()` that returns a `StatTuningValues`, which is what `StatFormulas` reads. See *Stat Formulas*. `Combat/CombatTuning.cs` does the same for combat's own numbers. A character does the same: `Characters/CharacterData.cs` builds a `CharacterValues`. See *Characters and Levels*. So do skills and items, and an enemy's skills: see *Skills and Items*.

## Stat Formulas

`Game/Stats/` holds the formulas that turn a combatant's base stats into what a fight uses. The debug overlay's party panel calls them, and so does the combat core's damage pipeline (accuracy, then evasion, then critical, then armor). See *Combat Core*.

| File | What it is |
|---|---|
| `BaseStats` | The seven base stats of one combatant as integers: health points, attack damage, armor, mana points, agility, luck and hit rate. It does not know whose they are, nor the level or the world that produced them. |
| `ActionKind` | `Attack` or `Skill`. Several formulas answer differently for the two. |
| `DiminishingReturns` | The one curve, `cap * stat / (stat + K)`. |
| `StatTuningValues` | Every tunable number, as a plain record. `ByAction` is a number with one value against attacks and another against skills. |
| `StatFormulas` | The formulas, built from a `StatTuningValues`. |
| `StatTuning`, `stat_tuning.tres` | The tuning as a resource and the game's one file of it. The only part that needs the engine. |

The same folder holds how stats grow with the level and what a level costs. See *Characters and Levels*.

### What they compute

Every result is a percentage written as the design writes it (**90 is 90%**, not 0.9), in `double`, and **never rounded**: rounding belongs to the end of whatever applies the result. Nothing here draws a random number. A formula returns a chance, and deciding whether it comes up needs a source of randomness the tests can control: the combat core's `ICombatRandom`.

| Method | Formula | Limits |
|---|---|---|
| `ArmorReduction(defender, kind)` | `cap * armor / (armor + K)` | approaches 90% against attacks, 80% against skills |
| `CriticalChance(attacker, kind)` | `cap * luck / (luck + K)` | approaches 95% on attacks, 90% on skills |
| `HitChance(attacker)` | the hit rate, 1 point is 1% | never below 25%, never above 100% |
| `CriticalDamage(attacker, kind)` | `150 + max(0, hit rate - 100) + attack damage / 5 + luck / 5` | at most 500% for attacks, 300% for skills |
| `EvasionRate(defender, kind)` | `armor / 30 + agility / 20 + luck / 10` | at most 50%; halved against skills |
| `EscapeRate(allies, enemies)` | `50 + allies' average agility / 20 + allies' average luck / 10 - enemies' average agility / 20 - enemies' average luck / 10` | never below 10%, never above 90% |

- **The curve needs no clamp.** It is 0 for a stat of 0, half the cap when the stat equals `K`, and approaches the cap without reaching it. `K` is the one knob of each use: the stat value that gives half the cap.
- **Hit rate above 100 is not lost.** It no longer improves the chance to hit, and feeds critical damage instead.
- **Evasion applies its cap first and the half after,** so a skill is evaded 25% of the time at most.
- **Evasion is the chance to evade an action that already landed,** which is why accuracy comes before it in the damage pipeline.
- **Escape uses each side's average,** so it does not depend on how many are on a side. Who counts on a side, such as whether a downed ally does, is the caller's to decide.

### A wrong input fails loudly

None of these mistakes would crash a formula. Each would return a believable percentage, so each is refused where the value is built, with an exception that names it:

- **A negative stat** is refused by `BaseStats`. A stat of 0 is valid, and gives 0% wherever it is the only input.
- **A tuning value of 0 or less, or one that is not a number,** is refused by `StatTuningValues`. So are a percentage above 100, a critical damage cap below its base, and an escape floor above its cap. A `K` of 0 would return the full cap for any stat.
- **An escape with nobody on a side** is refused by `EscapeRate`. An average over nobody, taken as 0, would answer with the base, as if both sides were evenly matched.
- **A kind of action that is neither** `Attack` nor `Skill` is refused, not treated as one of them.

Because the two types check themselves, no formula validates its numbers again.

### Tuning

Every number in the *Limits* column, the two bases (150 and 50) and the four `K` are provisional, and live in `Stats/stat_tuning.tres`, a `StatTuning` resource that can be edited in the Inspector. The divisors (`/ 5`, `/ 20`, `/ 30`, `/ 10`) are constants in `StatFormulas`: they are part of each formula's shape. The four `K` are 100 only so that the file has a value; choosing them is an open design decision.

- **`StatTuning`'s defaults are zero,** like every resource's (see *Stats as Resources*). No tuning value may be 0, so a value missing from the file is refused by `ToValues()` and never reaches a formula.
- **`StatTuningTests` reads the file as text** and requires it to write every value the resource exports, nothing else, and values `StatTuningValues` accepts. It reads the list of exports from `StatTuning.cs`, so a new one without its line in the file fails.
- **A new tuning number** needs four things: its export in `StatTuning`, its parameter in `StatTuningValues` with its check, its line in the file, and its name and its place in `tools/GameData/TuningReader.cs`, which the tests and the [Balance Simulator](#balance-simulator) read the file with. `TuningReaderTests` requires each number to reach its own parameter.
- **The formulas' own tests do not read the file.** They use `TestTuning`, with the design's numbers and round `K`s, so that tuning the game does not break them.
- **`ToValues()` cannot be unit-tested,** since `StatTuning` is a Godot type. That it hands each value to its own parameter was checked with a headless run; check it again when a value is added.

## Characters and Levels

A character is data: a `CharacterData` resource in `Game/Characters/`, authored as a `.tres` like an enemy. **Levels and stats are independent per character and per world,** so one file carries three sets of numbers. The party holds them, and what each one keeps while playing: see *The Party*.

| File | What it is |
|---|---|
| `Characters/CharacterData` | The resource: an `Id`, a `NameKey`, a `RealAge`, a `StatGrowth` for each world, held inside the same file as sub-resources, and a list of skills for each world (see *Skills and Items*). |
| `Stats/StatGrowth` | The resource for one world: for each of the seven stats, its value at level 1 and what each level adds. |
| `Characters/CharacterValues` | The same character as plain, checked values. What the engine-free rules read. |
| `Stats/StatLine`, `Stats/StatGrowthValues` | One stat's line, and the seven lines of one character in one world. |
| `Stats/ExperienceCurve`, `Stats/ExperienceCurves` | What each level costs in one world, and the curve of each world that has one. |
| `Stats/LevelProgress` | A level and the experience gathered towards the next. |

### Stats come from the level

**A stat is never stored.** It is a straight line, computed when it is needed and rounded down once:

```
stat = floor(base + growth * (level - 1))
```

So what a character keeps is a level, and changing a character's numbers changes every level of that character at once, saved games included. `CharacterValues.StatsAt(world, level)` returns the `BaseStats` the formulas read.

- **Growth may be a fraction,** and the two numbers are `decimal`, not `double`, because the result is rounded down. A growth of 0.29 over 100 levels is 28.999999999999996 in `double`, which rounds to 28 and not 29. Godot exports `double`; `StatLine.From` is the one place where they become `decimal`, through the number's text and not a cast, whose rounding changed in .NET 11.
- **The rule is the same in the three worlds.** In the Real world the level is the character's age, `RealAge`, so `base` is the stat at the age of 1. `StartingLevel(world)` is the age there and 1 in the other two.
- **Neither number may be negative,** and a level below 1 is refused. A line of 0 and 0 is a stat the character does not have.
- **A character needs health points where they start:** 1 or more in each world at its starting level, or `CharacterValues` refuses them.

### Experience

Going from a level to the next costs:

```
cost = max(1, floor(base * level ^ exponent))
```

`ExperienceCurve` holds one world's `base`, `exponent` and highest level, and `Add(progress, award)` returns the new `LevelProgress`. The Fantasy and the Nightmare world each have a curve. **The Real world has none:** `ExperienceCurves.For(World.Real)` is `null`, and adding experience there returns the progress untouched.

- **One award may raise several levels.** What is left over stays as experience towards the next.
- **At the highest level nothing is kept:** the experience is 0 and the rest of the award is lost.
- **A `LevelProgress` holds the experience gathered since the last level, not a total.** A total would tie the level to the curve, and retuning the curve would move the level of every character already played.
- **A retuned curve never takes a level away.** If a level now costs less than a character already holds, they rise on the next award, even one of 0. If the highest level was lowered below theirs, they stay where they are.
- **Experience is a 64-bit number, and the highest level is data,** because the design keeps open a mode that goes far past the standard highest level. A curve whose last level would not fit in 64 bits is refused when it is built, so `ToNextLevel` cannot fail in the middle of handing out a fight's experience.

The six numbers (base, exponent and highest level, for each of the two worlds) are in `Stats/stat_tuning.tres`, and `StatTuning.ToExperienceCurves()` builds the curves. They are provisional, like the rest of the tuning, and follow its rules: none may be 0, and `StatTuningTests` requires the file to write each one.

**Every enemy says how much experience it gives,** in `EnemyData.Experience`.

### A character's file

- **`Id`** is a lowercase word (letters, digits and underscores, starting with a letter), unique among the characters, and the file is named after it: `demo_hero.tres`. It is what the party, the dialogue and a save will call the character, so it never changes with the text.
- **`NameKey`** is `speaker.<Id>`. A party member is always someone who speaks, so the name is written once, in `Localization/speaker.*.po`, in both languages.
- **A stat of 0 is not written.** `StatGrowth`'s defaults are zero and the editor leaves out every value equal to its default, so, unlike the tuning, a line missing under a world is a 0 and not a mistake.
- **A misspelt stat is a mistake Godot hides:** it ignores a name the resource does not have, and the stat is 0. `CharacterDataTests` refuses any name under a world that `StatGrowth` does not export.
- **`CharacterDataTests` reads every character's file as text** and rebuilds it as a `CharacterValues`, through the same checks the game applies. It also requires the id to be unique and to match the file's name.
- **`ToValues()` cannot be unit-tested,** on either resource. That each hands every number to its own stat was checked with a headless run; check it again when a property is added.
- **Each world has its list of skills,** `RealSkills`, `FantasySkills` and `NightmareSkills`, each skill a reference to its file, once at most in a list. `CharacterValues.SkillsIn(world)` gives one. **Nothing heals in the Real world,** so its list refuses a skill that heals, life steal included.
- **A character written by hand has no `uid://`** until the editor saves the file, like a scene. The editor may also reorder the worlds inside the file and rename their ids, which changes nothing.

The three characters in the folder (`demo_hero`, `demo_friend` and `demo_newcomer`) are **placeholders**, like M6's demo conversation: enough to build and test the party with. The placeholder protagonist starts the Fantasy world with the 20 HP and 4 attack that `PlayerStats` had, and a test keeps them there: every measurement of the fights starts from them (see [Balance Simulator](#balance-simulator)).

## The Party

The party is who travels with the protagonist, and where every character stands in each world. It is in memory for now; saving it is M9's job, and the snapshot below is what M9 will save. It replaced the `PlayerStats` autoload in #90.

It follows the split of the decision registry. The logic is engine-free in `Party/`, and the `Party` autoload is a thin node around it:

| File | What it is |
|---|---|
| `Characters/CharacterRoster`, `Characters/roster.tres` | The resource that lists every character the game has: the protagonist, and the others in order. |
| `Characters/CharacterRosterValues` | The same list as plain, checked values. It refuses an id that appears twice. |
| `Party/PartyState` | The members, in order, and everyone's progress in each world, with the rules for changing both. |
| `Party/CharacterProgress` | What one character keeps in one world: a `LevelProgress`, and the health points and mana points left. |
| `Party/ExperienceAward`, `MemberGain` | What an award of experience does to each member, before and after. |
| `Party/PartySnapshot`, `ProgressRecord` | What a save slot keeps of the party. |
| `Party/StatusSheet` | What the status screen shows of one character in one world (see [Status Screen](#status-screen)). |
| `Autoloads/Party` | The node: it loads the roster and the experience curves in `_EnterTree`, and re-emits the state's events as the signals `MembersChanged` and `ProgressChanged(id, world)`. |

Outside code uses `Party.Instance.State`, rather than methods repeated on the node. `Party` is registered before `DebugTools`, which reaches it for its snapshots.

### The roster

**The party finds the characters through `Characters/roster.tres`,** not by searching the folder. The file names the protagonist and gives the others an order, at the cost of a second place to touch when a character is added. `CharacterRosterTests` reads it as text and requires every character's file to be listed exactly once, each to have its name in both languages, and the roster and the tuning's curves to make a party.

Being in the roster is not being in the party. The party starts with the protagonist alone.

### Members

- **The protagonist is always in the party and never leaves.** They are the first member.
- **The party holds four at most,** `PartyState.MaximumSize`, the protagonist included. Recruiting is optional, so a party of one is a valid party.
- **Nobody is in it twice.**
- **A change that breaks a rule is refused and changes nothing.** `TryRecruit` and `TryDismiss` answer `false` with the reason, and `Recruit` and `Dismiss` throw that same reason as an `InvalidOperationException`, so each rule is written once. The dialogue uses the first pair, through `IPartyStore`, because a conversation goes on after a refusal (see [The party in a conversation](#the-party-in-a-conversation)); code that should never break a rule uses the second. It is never ignored in silence: a conversation that recruits into a full party is a mistake in the game's content, and should be seen.
- **An id the roster does not have throws `ArgumentException`** in all four, and in `IsMember`.
- **`Members` is a list of ids,** in the order they joined. Whoever comes after a member who leaves moves up.

### Progress

**The party keeps the progress of every character of the roster, in the party or not, from the start.** So a character who leaves keeps their level, experience, health points and mana points without any code for it: leaving only takes them off the list of members.

- **Progress is per character and per world.** Everyone starts at `StartingLevel(world)` with everything full.
- **Stats are still computed, never stored.** `StatsOf(id, world)` computes the `BaseStats` at the level the character has there now.
- **Health points and mana points stay between 0 and what the level gives.** `SetHealthPoints` and `SetManaPoints` clamp, so callers never have to. `HealEveryone(world)` gives both back to the whole roster in a world, raising `ProgressChanged` once for each character it changed (see [Defeat and Healing](#defeat-and-healing)).
- **Levelling up does not heal.** A level reached raises what the health points and mana points can be, and leaves the ones the character has as they are.
- **`ProgressChanged` fires only on a real change,** and once everything the call changes has its value, like the registry's `FlagChanged`.

### Experience

**Every member standing at the end of a fight receives its whole experience; it is not split,** because splitting would punish recruiting. A member who went down receives none, nor does whoever is not in the party, and the Real world gives none to anyone.

- **`PreviewAward(world, experience, recipients)`** computes what each member it names would gain and changes nothing; without the list it is every member. **`Award`** is the same computation, applied. So what a screen announces and what the party receives cannot differ.
- **A recipient outside the party, or named twice, is refused,** and nobody changes. The award lists those who receive it in the party's order, whatever order they were named in.
- **An award cannot fail half way.** A curve is checked whole when it is built, and `PartyState`'s constructor checks that every character's stats can be computed at each world's highest level. A character whose growth overflows there is refused when the game starts, not in the middle of a fight's award.

### After a fight

The whole party fights, with its stats in the world the fight happens in, and **the party is not written while the fight is on**: the screen shows its own copy of the health, and the party is written once, at the end.

1. When the fight is over, the screen builds its `CombatAftermath` and asks it for `PreviewAward`, and shows the result in pages: how it ended, the experience gained, a line for each member who reaches a level, and after a win a line for each who was down and gains nothing. `Combat/CombatResultPages` builds them, engine-free. A loss and a flight give nothing.
2. Once the overlay is gone and the fight's reason to pause removed, `Main.OnCombatFinished` calls the aftermath's `ApplyTo(party)`, which writes each member's health and mana and then gives the experience to those standing; then it takes the items spent out of the inventory with `ApplyTo(inventory)`, and records the fight. **Nothing heals afterwards** (#107): the health and mana a fight leaves, and the items it spends, carry to the next fight, until entering a world gives the health and mana back. After a defeat, the reload then puts back what the world was entered with (see [Defeat and Healing](#defeat-and-healing)).

All three come after unpausing for the reason [Fights](#fights) gives: an exception in a signal handler skips the rest of the handler, and anywhere earlier it would leave the game paused.

### The slot's snapshot

- **`TakeSnapshot`** copies the members and everyone's progress into a `PartySnapshot`: ids and numbers only.
- **`Restore`** puts one back, and raises the events only for what changed. A character and world the snapshot does not mention go back to where they start, as a flag does in the registry.
- **A restore is strict and atomic.** It refuses, and changes nothing, a snapshot the party could never hold: members that break a rule, a character outside the roster, the same character and world twice, a level outside the ones the character can have in that world, experience that already pays for the next level, or health points or mana points outside what the level gives. Loading a save made with other characters or other curves is M9's to decide.
- **`CheckSnapshot` is that check without the restore,** on `PartyState` and on `DecisionState`. Whoever restores both as one step checks both first, as the debug tooling's shelf does: a restore cannot be undone.

## Skills and Items

A skill and an item are data, built in #106: a resource for each, authored as a `.tres` named after its id, and the plain checked value the rules read. Both are a target and a list of effects from a fixed set, because some will have several.

| File | What it is |
|---|---|
| `Skills/EffectData`, `Skills/EffectValues`, `Skills/EffectKind` | One effect: its kind, its amount, how it grows with the level, and its life steal. A sub-resource inside the file of whatever has it. |
| `Skills/SkillData`, `Skills/SkillValues`, `Skills/SkillTarget` | A skill: its id, its name, its mana cost, its target and its effects. |
| `Enemy/EnemySkill`, `Enemy/EnemySkillValues` | One of an enemy's skills, with how often it chooses it. |
| `Items/ItemData`, `Items/ItemValues` | An item: its id, its name, its target and its effects. |
| `Items/ItemCatalogue`, `Items/ItemCatalogueValues`, `Items/items.tres` | Every item the game has. |
| `Items/StartingInventory`, `Items/ItemStack`, `Items/starting_inventory.tres` | What the three inventories start with. |
| `Items/InventoryState`, `Items/InventorySnapshot` | How many of each item each world holds, and what a save slot keeps of it. |
| `Autoloads/Inventory` | The node around the inventory. |
| `Combat/EffectAmounts` | How much an effect comes to: the base damage it hands the pipeline, a heal, a life steal. |

### Effects

| `Kind` | `Amount` | Grows with the level | Can steal life |
|---|---|---|---|
| `AttackDamage` | A percentage of the user's attack: 150 is 1.5 times | no | yes |
| `FixedDamage` | The damage at level 1 | yes | yes |
| `HealthShare` | A percentage of the target's most health, `HealMinimum` at least | no | no |
| `FixedHealth` | The health at level 1 | yes | no |

- **The amount is 1 or more,** and `None`, the kind's default, is refused: an effect nobody filled in is not taken for one.
- **A fixed amount grows by a percentage of itself per level after the first,** `amount * (100 + PerLevelPercent * (level - 1)) / 100`. The level is the user's in the world of the fight (an age in the Real one), and an enemy's is 1. The other two kinds need a `PerLevelPercent` of 0.
- **Life steal (`DrainPercent`) goes on a damage effect:** after each hit, the user gets back that share of the health its target lost, rounded down, with no minimum and never past their most. Damage past what the target had left gives nothing back (decided 2026-12-23): finishing off an enemy with 3 health left steals from 3, however large the hit. A heal needs it at 0. It is on the effect, not a separate one aimed at the user, so it works the same on a skill aimed at every enemy: each hit steals its own.
- **Damage is left unrounded** for the pipeline, which rounds once. A focus raises `AttackDamage`, because the pipeline is handed the stats with the focus in them, and not the base of a `FixedDamage`. A critical's damage reads the attack, though, so a focused member's critical is stronger with either kind, as an attack's is: while the focus lasts, everything that reads their attack reads it raised (decided 2026-11-29). A heal is rounded down once and not capped by `EffectAmounts`: the runner stops it at the target's most.
- **Heals roll nothing** and do not go through the pipeline. Damage goes through it as `ActionKind.Skill`, for a skill and for an item.

### Skills

- **`Id`** is a lowercase word, unique among the skills, the file is named after it, and **`NameKey`** is `skill.<Id>`, in `Localization/skill.*.po`.
- **`ManaCost`** is 0 or more.
- **`Target`** is named from the user's side, so one file serves a member and an enemy: `OneFoe`, one on the other side; `OneAlly`, one on the user's own side, the user included; `AllFoes`, everyone standing on the other side. `None`, the default, is refused.
- **The effects agree with the target** (`EffectValues.CheckList`, shared with the items): one aimed at the other side only does damage, one aimed at an ally only heals. All of them go to every target, in order.
- `SkillDataTests` reads every file in `Skills/` as text, rebuilds it, and refuses a property the resource does not have.

**A character has a list of skills per world** (see [A character's file](#a-characters-file)). Focusing and meditating are not skills: the menu puts them first in the list, and the core keeps their orders of their own.

**An enemy has a list of skills too,** each an `EnemySkill` with a skill and a `Weight` of 1 or more, and an `AttackWeight`. An enemy with no skills only attacks, and its `AttackWeight` must be 0: it chooses nothing, and rolls nothing for it, so no fight from before #106 rolls differently. One with skills needs an `AttackWeight` of 1 or more, so it always has something to choose, and the mana for each of them, since it comes into a fight at full. The weights of an enemy must fit an `int` together. Unlike a character's, an enemy's skills are the same in every world, and nothing keeps one that heals out of the Real world.

### Items

- **`Id`** and **`NameKey`** (`item.<Id>`, in `Localization/item.*.po`) follow the skills' rules, and so do the target and the effects. An item has no mana cost: what it costs is itself.
- **An item does not grow with the level:** every effect's `PerLevelPercent` must be 0, so a potion heals the same whoever drinks it.
- **The catalogue, `Items/items.tres`, lists every item once,** in order, as the roster does the characters; it is how the inventory knows which ids exist. `ItemDataTests` requires every file in `Items/` to be in it.
- **The starting inventory, `Items/starting_inventory.tres`,** is three lists of `ItemStack` (an item and a count), one per world. Its `ToValues()` is an `InventorySnapshot`, checked as any. **It gives nothing that heals in the Real world,** and `ItemDataTests` holds it there.

### The inventory

**Each world has an inventory of its own,** with the same rules in all three. `InventoryState`, engine-free, keeps a count of every item of the catalogue in each world, from 0 to `MaximumCount` (99):

- `CountOf(world, id)`; `Add(world, id, count)`, which stops at the most and answers how many went in; and `Spend(world, id, count)`, which throws `InvalidOperationException` and changes nothing when there are fewer. An unknown item or world throws `ArgumentException` everywhere, and a negative count is refused.
- **`ItemsChanged(world)` fires only on a real change,** once everything the call changes has its value.
- **The snapshot goes by world** (`InventorySnapshot`, a list of `WorldInventory`), because a defeat gives back one: `Main` keeps a world's inventory as it was on entering it (see [Defeat and Healing](#defeat-and-healing)), and M9 will save the Nightmare's apart from the others. `TakeSnapshot()` takes the three, `TakeSnapshot(world)` one. **`Restore` replaces only the worlds the snapshot carries,** an item it leaves out going to 0, and is strict and atomic, as the party's is: `CheckSnapshot` refuses the whole snapshot before anything changes, and the event fires once for each world that changed, in the worlds' order.

The `Inventory` autoload builds it in `_EnterTree` from the catalogue and the starting inventory, and re-emits the event as the signal `ItemsChanged(World world)`. It is registered after `Party` and before `DebugTools`, which reaches it for its snapshots. Outside code uses `Inventory.Instance.State`. Items come from the starting inventory and the debug overlay; from dialogue later. They are only used in a fight, for now.

## Combat Core

`Game/Combat/` holds the rules of combat as engine-free classes: what a fight rolls, how an attack becomes damage, who acts when, the runner that plays a fight a round at a time, who goes into it and what it leaves, and everything the screen shows. `CombatScreen` drives them (see *The combat screen* below), and is the only node.

| File | What it is |
|---|---|
| `ICombatRandom` | Every roll a fight makes: `Percent()`, from 0 up to but not including 100, and `Index(count)`, a pick among a count. |
| `SeededCombatRandom` | The game's dice, over a `System.Random` built from a seed it reports in `Seed`. |
| `CombatTuningValues`, `CombatTuning` | Combat's own tunable numbers, as a plain checked record and as the resource in `combat_tuning.tres`. |
| `AttackResult`, `DamagePipeline` | One attack worked out: missed, evaded or hit, whether it was critical, and the damage. |
| `EffectAmounts` | How much a skill's or an item's effect comes to (see *Skills and Items*). |
| `CombatantId`, `CombatantSetup`, `Combatant` | Who is in a fight: a side and a position, what a combatant brings in, and what it has left while the fight lasts. |
| `TurnOrder` | Who acts when in a round. |
| `CombatOrder`, `CombatEvent` | What a member is told to do, and what happened, each as a record with one subtype per kind. |
| `CarriedItem` | An item a fight carries, and how many. |
| `CombatRunner` | The fight. |
| `CombatLineup`, `CombatAftermath` | From the party to the fight, and back. |
| `OrderEntry`, `CombatantNames`, `CombatLog`, `CombatResultPages` | What the screen shows: the menu's way through a round, the combatants' names, the log's lines and the result. |
| `CombatScreen` | The screen, on `combat_screen.tscn`: timing, input and controls. |

### Rolls

**Combat never reaches for a random number any other way than `ICombatRandom`.** A chance comes up when the roll is below it, `random.Percent() < chance`, so a chance of 100 always comes up and one of 0 never does, with no special case.

- **Which rolls are made, and in which order, is part of each class's contract,** written in its remarks. A seed only repeats a fight while they stay the same, and the tests script them.
- **A stage that is reached always rolls,** even when its chance is 0% or 100%, and a target is rolled for even when one is left. So how many rolls something takes never depends on the stats.
- **No test is statistical.** A test writes its rolls with `ScriptedCombatRandom`, in the test project: `new ScriptedCombatRandom().Percent(10).Index(0)`. It is strict, so a test that scripts its rolls wrongly fails for that reason: asking for the other kind of roll than the next one, for one more than were written, or for an index that does not fit its count all throw. `Index(1, among: 2)` also requires the count it is asked with, and `RequireUsedUp()` that no roll was left over.
- **On the class itself, `Percent` and `Index` script a roll.** Only through `ICombatRandom` do they take one, which is why a test that takes rolls by hand holds it in a variable of that type.

### The damage pipeline

`DamagePipeline.Resolve(attacker, defender, baseDamage, kind, random, defending)` reads the two sides' `BaseStats` and changes nobody's health. The base damage is handed in: an attack's is the attacker's `AttackDamage`, a skill's or an item's what its effect comes to (`EffectAmounts`). `defending` has no default, so no caller can forget it, and a `kind` that is neither `Attack` nor `Skill` is refused before the first roll. Its rolls, in order:

| # | Roll | If it comes up | Otherwise |
|---|---|---|---|
| 1 | `HitChance(attacker)` | goes on | `Missed`, and nothing else is rolled |
| 2 | `EvasionRate(defender, kind)` | `Evaded`, and nothing else is rolled | goes on |
| 3 | `CriticalChance(attacker, kind)` | the hit is critical | it is not |
| 4 | the variation | | |

A miss takes one roll, an evaded attack two, a hit four. The damage of a hit is:

```
factor = 1 + variation / 100 * (roll - 50) / 50
damage = base damage * factor
         * critical damage / 100        (only when critical)
         * (1 - armor reduction / 100)
         * (1 - defend reduction / 100)  (only when defending)
damage = max(minimum damage, round down(damage))
```

- **The variation moves the base damage** from `-variation%` at a roll of 0 up to, but not reaching, `+variation%`. A roll of 50 changes nothing, whatever the variation, which is what a test that is not about it scripts.
- **It is rounded down once, at the end,** and a hit that got this far does at least the minimum. A miss or an evaded attack does 0, not the minimum.
- **Defending is inside the pipeline, after armor,** so it is rounded and given the minimum with the rest, once, and it reduces a skill's damage as much as an attack's. It is outside armor's cap, and rolls nothing.
- **The arithmetic is in `double`, rounded to nine decimals before rounding down.** A result that should be whole can land a hair under: 90 damage against a 30% reduction is `62.99999999999999`. `decimal` does not solve it here as it does for `StatLine`: a reduction is a ratio, and one like 6.666…% has no exact decimal either, so 15 damage against it would come out as 13.99… and not 14. A test holds each of the two cases.

### Tuning

`CombatTuningValues` is apart from `StatTuningValues`: those tune how a stat becomes a percentage, these what a fight does with it.

| Value | What it is | Accepted | Provisional |
|---|---|---|---|
| `MinimumDamage` | The least a hit that lands does | 1 or more | 1 |
| `DamageVariationPercent` | How far the base damage moves either way | 0 to below 100 | 10 |
| `DefendReductionPercent` | How much less damage a member who defends takes, after armor and outside its cap | 0 to 100 | 50 |
| `FocusAttackPercent` | How much a focus raises the attack | 0 or more | 50 |
| `FocusRounds` | How many rounds a focus lasts, from the one after it | 1 or more | 3 |
| `MeditatePercent` | The share of the most mana a meditation gives back, rounded down | 0 to 100 | 25 |
| `MeditateMinimum` | The least mana a meditation gives back | 1 or more | 1 |
| `HealMinimum` | The least a heal of a share of the most health gives | 1 or more | 1 |

They are in `Combat/combat_tuning.tres`, a `CombatTuning` resource whose `ToValues()` builds the record, as `StatTuning` does. A record nobody filled in is all zeros and is refused by the minimum. A value of 0 can be real (a variation of 0 turns it off), so an editor save could drop its line in silence; `CombatTuningTests` requires the file to write every value. The six numbers of the actions and the heals are whole, so the raised attack and the mana got back come out exact. The tests of the rules use `TestTuning.Combat()`, which takes a default for each.

### Combatants and the turn order

A `CombatantSetup` is what comes into a fight: the key of a name, the stats, the health and mana left, each from 0 to the stats' own maximum, the level a fixed amount grows with, and the skills it can use, none twice. `CombatantSetup.ForEnemy` sets an enemy up at full and at level 1, with its skills and how often it chooses each (`AttackWeight`, `Choices`); anyone else chooses nothing. Inside the fight it is a `Combatant` with a `CombatantId`, its side (`Party` or `Enemy`) and its position on that side from 0. A combatant is down at 0 health. Anyone may read one; what changes it is `internal`, for the runner.

`TurnOrder.For` orders everyone standing by agility, highest first. Those who tie are listed the party first and then the enemies, by position, and one is picked among those left until one remains: **a tie of `k` takes `k - 1` index rolls,** over `k`, `k - 1`… down to 2, with ties settled from the highest agility down.

### The runner

`CombatRunner` is passive, like `DialogueRunner`: whoever drives it asks which `Step` it is at and answers that.

| `Step` | It waits for | Continue with |
|---|---|---|
| `AwaitingOrders` | An order for each of `MembersToOrder`, the members standing | `SubmitOrders(orders)` |
| `EnemyAttackPending` | The damage taken from `PendingAttack` | `AnswerEnemyAttack(damageTaken)` |
| `Finished` | Nothing: `Result` is `Won`, `Lost` or `Fled` | |

`Start(party, enemies, items, canFlee, formulas, tuning, random)` begins it. `items` are the items the fight carries, each once and with 1 or more (`CarriedItem`), and `canFlee` has no default either; the screen passes the lineup's items and the group's `!CannotFlee`. A round takes its orders in advance, works out the turn order once, and plays each turn in it:

- **A member** does what they were ordered, on their turn:
  - **attack** the ordered target; if that target went down earlier in the round, the attack moves to another standing enemy by an index roll;
  - **defend:** they are protected from the round's start, not from their turn, so an enemy faster than them is no reason to defend in vain. A `Defended` comes right after `RoundStarted`, for each in the party's order, and their own turn passes with nothing;
  - **focus:** their attack is raised by `FocusAttackPercent`, rounded down, for the `FocusRounds` rounds after this one. The pipeline gets a copy of their stats with the attack raised, so the critical damage sees it too. Focusing again starts the count again, and going down loses it. `FocusRoundsLeft(id)` says how many are left;
  - **meditate:** they get back `MeditatePercent` of their most mana, at least `MeditateMinimum` and never past the most. Only a member below their most can be ordered to (`CanMeditate`): nothing takes mana away during a round, so one ordered at the most would always be wasted;
  - **use a skill** they have in the fight, paying its mana on their turn (`SkillUsed`, with the mana after). They cannot be ordered to without it (`CanUseSkill`): nothing takes mana away during a round. Each target then takes the skill's effects in order: a hit (`AttackResolved`) through the pipeline as `ActionKind.Skill`, followed by its life steal (`Drained`) before the target goes down, so the hit that ends a fight steals too; a heal (`Healed`), which stops at the most, and on someone already there heals 0 and is spent. A target that goes down takes none of the effects left, and the next one takes them. One aimed at an enemy who went down moves to another standing enemy by an index roll, as an attack does; one aimed at an ally who went down moves to the ally most hurt by percentage, compared exactly, the earlier in the party's order on a tie, with no roll;
  - **use an item** the fight carries, spending it on their turn (`ItemUsed`, with how many are left); its effects apply as a skill's. **An item whose target went down before the turn is not used** (`ItemUnused`): it is not spent and does not move. The orders of a round cannot ask for more of an item than there are, so two members cannot both be given the last one. `Items` says what is left of each, and `ItemsSpent` what the fight spent.
- **Fleeing is the whole party's,** a `FleeOrder` that is the round's only order, given from any member's menu, and only where `CanFlee`. The round starts as any other, and before any turn one roll is made against `StatFormulas.EscapeRate`, over those standing on each side. If it comes up the fight ends, `Fled`, and nobody acts; if not, the members' turns pass with nothing, and the enemies act.
- **An enemy** with skills first chooses what to do, by one index roll over the weights of its attack and of the skills it can choose: those it has the mana for, leaving out a heal when everyone standing on its side is at their most. Its attack always stays. An enemy with none attacks, and rolls nothing for the choice. **Attacking,** it picks its target by an index roll among the standing members, the attack is worked out, and the runner stops. **Using a skill,** it pays and aims as a member does, with no ordered target: one member by an index roll, the whole party in its order, or its own side's most hurt. Each damage it does to a member is a stop of its own, one for each effect on each member, answered as an attack is, and its life steal comes from the health the member lost to the damage answered. Its heals apply without stopping. Enemies use no items.
- **Whoever went down before its turn loses it.** The fight ends the moment a whole side is down, and nobody after that acts.

Defending, focusing, meditating and heals roll nothing. Besides the pipeline's own for each hit, a skill or an attack aimed at an enemy who went down rolls for another, an enemy with skills rolls its choice, and an enemy's attack or skill on one member rolls the member. The flee's roll comes after the turn order's and before any turn, so every round starts with the same rolls.

**An enemy's attack is a step, not a result.** The runner stops on every one, the ones that miss included, so the stop is always the same, and on every hit of an enemy's skill on a member. `PendingAttack` carries the attacker, the target, the `AttackResult`, with armor, and the target's defence if they defend, already taken out of its damage, and the skill it comes from (`SkillId`, null for an attack), so a dodging scene knows what comes. A skill stopped this way goes on, after the answer, from where it stopped. The driver answers with the damage that was taken, and that number comes out of the target's health as it is, without going through armor again. Today the answer is `PendingAttack.Result.Damage`. A fight where the player dodges in real time answers with what got through, and nothing in the runner changes for it.

**What happened is a list, not a step.** `TakeEvents()` hands over the events since the last call, in order, and forgets them: `RoundStarted` with the turn order, `Defended`, `EscapeAttempted`, `Focused` with the rounds it lasts, `Meditated` with the mana got back and the mana after, `SkillUsed` with the mana after, `ItemUsed` with how many are left, `ItemUnused`, `AttackResolved` and `Healed` with the target's health after, `Drained` with the user's, `CombatantDowned` and `FightEnded`. The driver takes them whenever the runner stops and shows them at its own pace. On an enemy's attack, `AttackResolved` carries both the pipeline's result and the damage that was answered, which need not match. **Each event that changes a number carries the value it leaves,** so a driver showing them later copies it instead of working it out again.

**Orders that do not fit are refused** with `ArgumentException`, before anything changes or is rolled: one missing, one for somebody who is down or is not a member, two for the same member, a kind the fight does not know, an attack on someone who is not an enemy or is already down, a meditation by someone who cannot, a skill the member does not have or has not the mana for, an item the fight does not carry, a skill's or an item's target that is not of its kind or is down, more of an item than there are, a flee in a fight that cannot be fled, and a flee that does not come alone. With a flee, nobody else needs an order. The core refuses exactly what the menu does not offer. Calling a method at the wrong step throws `InvalidOperationException`.

- **A new action is a new record under `CombatOrder`,** and a new kind of event one under `CombatEvent`, so no signature changes for it.
- **The party has from one to four members and there is at least one enemy,** with someone standing on each side. How many enemies fit on screen is not the runner's to decide.
- **What a fight leaves behind is not here,** but in `CombatAftermath`, below.

### From the party to the fight, and back

**`CombatLineup.For(party, inventory, world, encounter)`** says who goes in: the members in the party's order, with their stats, level and skills in the world and the health and mana they have left, the group's enemies at full, and the items: every one the world's inventory has 1 or more of, in the catalogue's order. **Nothing heals in the Real world,** so a fight there carries no item that heals, life steal included, whatever the inventory holds. **The rule is the party's, not the enemies':** an enemy goes in with every skill it has in any world, those that heal included, because an enemy of the last cycles may break it on purpose (decided 2026-11-29). A member with no health left comes in down. It remembers which character stands in each of the party's positions (`MemberIds`, `MemberAt`), and changes nothing in the party or the inventory.

**`CombatAftermath.Of(lineup, runner)`** reads a finished fight against its lineup, and refuses a fight that is not over or a runner whose sides or items are not the lineup's:

- **A member standing leaves with the health and mana they had left.**
- **A member who went down leaves with 1 health point and 1 mana point,** or 0 mana where their most is 0, whatever they had before: going down drains the mana too. They get none of the experience.
- **After a loss everyone is down,** so everyone leaves that way, and there is no experience.
- **After a flight there is no experience either,** for anyone: if the enemies already down gave some, the way to play a group would be to down its weakest and flee. Who went down before it leaves as any member down.
- `Standing`, `Result`, `Outcome` for the history, `Experience` (the group's after a win, 0 otherwise), and what the fight does to the map: `DefeatsTheEnemy` after a win, `IsTotalDefeat` after a loss, which reloads the world (see [Defeat and Healing](#defeat-and-healing)), neither after a flight.

`ApplyTo(party)` writes it: each member's health and mana first, since a level reached does not heal, then the experience for those standing. `PreviewAward(party)` is that award without writing it, for the screen to announce. The party should not change while a fight is on, and since #107 the debug overlay cannot change it during one. A member no longer in the party still has their health written, and is left out of the award instead of making it fail.

`ApplyTo(inventory)` takes `ItemsSpent` out of the fight's world, **however the fight ended:** spent is spent. An item with fewer left than were spent goes to 0 instead of failing, though since #107 the debug overlay cannot take items away during a fight. `Main` calls it after the party and before the history, which stays last.

### The menu and the text

**`OrderEntry`** walks the menu for one round. `OrderEntry.For(runner)` builds it from a runner waiting for orders: each member's skills with whether `CanUseSkill` lets them, `CanMeditate`, the enemies standing, the items and `CanFlee`.

| Step | The screen shows | `confirm` | `cancel` |
|---|---|---|---|
| `Command` | The five commands, `CombatCommand`: *Attack*, *Skills*, *Items*, *Defend*, *Flee* | `Choose(command)`: *Attack* goes to the target; *Skills* and *Items* open their lists; *Defend* is the member's order, and the next member chooses; *Flee* forgets the orders given and completes the round alone | `Back()`: the member before, whose order is forgotten, on the last step of that order (its target if it had one, its list if it came from one, its command if not); on the first member, nothing |
| `SkillList` | `Skills`: focusing, meditating, then the member's skills | `ChooseSkill(index)`: one aimed at one combatant goes to the target; focusing, meditating and one aimed at every enemy are the order | `Back()`: the same member's command |
| `ItemList` | `Items`: the fight's items, each with what is left once the orders given take theirs | `ChooseItem(index)`, the same way | `Back()`: the same member's command |
| `Target` | `Targets`: the enemies standing (`Foes`), or for an order aimed at an ally the members who need one, the chooser included (`Allies`), as `TargetSide` says | `ChooseTarget(id)`, to the next member's command | `Back()`: the list it came from, or the command for an attack |
| `Complete` | Nothing: `Orders` go to `SubmitOrders` | | |

`CanChoose(command)` offers *Items* only while one can be chosen, and *Flee* only where the runner's `CanFlee`. In the list of skills, meditating can be chosen only by the members the runner's `CanMeditate` lets, and a skill only with its mana; in the list of items, one at 0 cannot. **The items are reserved by the orders given:** what is left is worked out from them, so going back over an order frees its item with no code for it, and the core refuses a round that asks for more anyway. `Choose`, `ChooseSkill` and `ChooseItem` refuse what cannot be chosen. **`ChosenEntry`** is the entry of the list the member's order came from: the one chosen, while its target is chosen and once back on the list, and the one of the order forgotten on going back to the member before; null otherwise. The screen puts the focus back on it, so which entry that is belongs to the order, not to the screen: one number the screen kept for every member landed on the wrong entry after going back over a member who had chosen something else.

**`CombatantNames`** gives each combatant the name it is shown by. Two of one kind on a side are told apart by a letter, A to D, through `ui.combat.name_with_letter`. A kind alone on its side has no letter. The letters are given by position, once, so they do not move when one goes down.

**`CombatLog.LineFor(event, names, translate)`** is the log's line for each event: `ui.combat.log.round`, `.hit`, `.critical`, `.missed`, `.evaded`, `.downed`, `.defends`, `.focuses`, `.meditates` (with the mana got back), `.escape_failed`, `.skill` and `.item` (who uses which), `.item_unused` (whose fall it was), `.healed` and `.drained` (with the health got back). A skill's or an item's hits use the lines of an attack's, after the line that names it, and a life steal has a line only when it gave something back. In English a combatant is *knocked out*; the Spanish keeps *cae*. The damage it gives is the damage taken, which for an enemy is what the screen answered. `FightEnded` has no line, and neither has an escape that got away: the result pages tell both.

**`CombatResultPages`** says how the fight ended, in pages of four lines. A loss is one line, and so is a flight (`ui.combat.player_fled`); nobody gains anything, so a line per member would say nothing.

### The combat screen

`Combat/combat_screen.tscn`, with `CombatScreen.cs`, is the only part of combat that needs the engine. It decides nothing about the fight: what it adds is the timing, the input and the controls.

- **The layout,** at 640x360: the enemies along the top, each a button with its name and health; the log of the last four lines in the middle, where the result's pages take its place; the five commands in a row; and the party along the bottom, each member a button with health, mana and, for a member who focused, a fourth line with the rounds the focus has left (`ui.combat.focused`). The member choosing is marked, and one who is down is dimmed.
- **The commands are walked like the enemies,** with `move_left` and `move_right`, and the row goes round. One the member cannot choose (`OrderEntry.CanChoose`) stays in its place, disabled, and cannot take the focus, so the menu keeps its shape and the focus never lands on a button that does nothing. The focus starts on *Attack*. A column was the first idea, but five buttons take some 171 px of the 360; seven, with focusing and meditating in the row, would not fit across it, which is why they went into the list of skills.
- **A list is a grid where the log and the row are,** two columns and four rows. Each entry gives its name and cost (`ui.combat.skill_entry`) or what is left (`ui.combat.item_entry`); one that cannot be chosen stays in its place, disabled, and the focus passes over it. Where the focus goes is engine-free, in `UI/GridFocus.cs`: `move_left` and `move_right` walk the entries in their order, from the end of a row to the start of the next, and go round the list, so they reach every entry that can be chosen; `move_up` and `move_down` go to the row above or below, round the rows, to the same column or else the nearest one in that row that can be chosen. Walking only round the row or the column, as the grid first did, left an entry on a diagonal out of reach. Coming back to a list, from a target or from the member after, the focus lands on `OrderEntry.ChosenEntry`. A list longer than eight is not shown past the eighth, with a warning: none is yet.
- **A target is chosen by moving the focus** along the targets, with `move_left` and `move_right` calling `FindValidFocusNeighbor`, as the status screen does along its members, and the stick moves it one per push, through `StickPresses`. Each button names its neighbours, so the row goes round. The enemies' buttons, and the members' for an order aimed at an ally, take the focus and the mouse only while a target is being chosen among them; the members' look flat the rest of the time.
- **The log runs on a clock.** Each line waits `LineDelay` (0.6 s) before the next, and `confirm` ends the wait. An enemy's attack is answered when its turn in the log comes, with the damage the pipeline worked out, so its line appears the moment it is answered.
- **The numbers shown follow the log, not the runner.** The runner works out a whole round up to the next enemy's attack at once; the screen keeps its own copy of each combatant's health, each member's mana and each focus, and copies into it the value each event carries as its line appears (`HealthAfter`, `ManaAfter`, `Focused.Rounds`), so the numbers move with the text. A member who goes down shows it with the hit that downs them: the focus line goes, and the mana shows 0, since going down drains it. When the orders begin the log has caught up, and the rounds a focus has left are read from the runner.
- **The result ignores `confirm` for `ResultInputDelay`** (0.4 s) when it appears, so a player hurrying the log does not skip the first page. `confirm` turns the page, and after the last the screen fades out and emits `CombatFinished`.
- **Input is read in `_Input`, and every press the screen uses is marked as handled,** like the status screen, and so is every event Godot's own navigation could act on (#120). With the debug overlay open it acts on nothing, though its stick still sees every release, and its clock stops.
- **Every fight uses a random seed,** printed when it starts, unless the debug tooling fixed one with `--seed` or a preset's `seed` (#107): then every fight uses it, and the log says *(fixed)*.
- **It tells the debug tooling when it has started and when it goes** (`DebugTools.SetFightInProgress`), so the overlay locks what the fight holds a copy of (see [The overlay](#the-overlay)).
- **Run on its own,** `combat_screen.tscn` fights `demo_patrol`, or the group `--fight` names, in the world the game starts in. That fallback applies only when the screen is the scene's root; added anywhere else without a group, it throws.

## Balance Simulator

`tools/BalanceSimulator/` runs the combat core thousands of times, without Godot, and reports what happened: who wins, in how many rounds, what the winners have left and where the damage goes. It exists to see whether the numbers give reasonable fights before anyone plays them.

**It only reports.** It changes no file of the game, and choosing the numbers stays a person's decision. Nothing passes or fails on a share of wins, in CI or in a test: CI builds the tool, tests it and checks its format, and never runs it.

```bash
# Every group, in the Fantasy world, at levels 1 to 3: the protagonist alone, and a full party
dotnet run -c Release --project tools/BalanceSimulator

# One group, with one party, over more levels, into a file
dotnet run -c Release --project tools/BalanceSimulator -- --fight demo_wall --party demo_hero,demo_friend --levels 1-6 > report.md

# One fight, with its log
dotnet run -c Release --project tools/BalanceSimulator -- --fight demo_wall --party demo_hero,demo_friend,demo_newcomer --levels 1 --strategy sensible --seed 760389092
```

`-c Release` is right here: the solution has no such configuration, but the project does, and it takes about two thirds of the time. The first command is 540,000 fights, some 15 seconds.

| Argument | What it is | If left out |
|---|---|---|
| `--fight` | The id of a group of enemies | Every group |
| `--world` | `real`, `fantasy` or `nightmare` | `fantasy` |
| `--party` | The members' ids with commas, the protagonist first | Two parties: the protagonist alone, and the first four of the roster |
| `--levels` | One level, or a range such as `1-6`. Not in the Real world, where a level is an age | `1-3` |
| `--strategy` | `attack`, `sensible` or `random` | The three |
| `--fights` | The fights of each row, up to 10000000 | 10000 |
| `--max-rounds` | The rounds a fight is given before it is cut short | 200 |
| `--run-seed` | The seed every fight's seed is drawn from | 1 |
| `--seed` | The seed of one fight, as in the game. Runs that fight alone and shows its log; `--fight`, `--party`, one level and `--strategy` have to say which | A report is run |

The arguments are strict, as the debug tooling's are: one that is unknown, repeated, without a value or out of range stops the program with exit code 1, before any fight, with the reason on the standard error.

### What is fought

- **A case is a group, a world, the members and one level for all of them** (`FightCase`). It is put together with the game's own classes: `PartyState`, `PartyEdits.WithLevel`, `HealEveryone` as on entering a world, the world's starting inventory and `CombatLineup`. So a rule that changes there changes here.
- **Fights are not chained.** Each one starts from the same party at full, with the same items.
- **Every enemy attack is answered with its whole damage,** because nobody dodges.
- **A fight still going after `--max-rounds` is cut,** and counts as a timeout, neither won nor lost. Nothing in the rules keeps two sides that heal faster than they hurt from fighting for ever.

### The strategies

Someone has to play the party's side. A strategy (`IPartyStrategy`) stands where the combat screen's menu stands in the game, and the runner refuses whatever the menu would not offer.

- **`attack`:** everyone attacks the first enemy standing.
- **`sensible`:** each member, in the party's order, heals the most hurt of those below 45% of their most health whom nobody is healing yet this round, with a skill if they can pay for one and if not with an item; and otherwise uses whatever does the most base damage in all, counting its hits and its targets, the cheapest on a tie. It aims like `attack`, so what tells the two apart is what they do and never whom they do it to. **It never defends, focuses, meditates or flees, so it is a floor for someone who plays well, not a ceiling.**
- **`random`:** walks the game's own menu (`OrderEntry`) and picks any of what can be chosen at each step, each as likely. It never flees.

The distance between them is what says something about a fight. `attack` close to `sensible`: the fight asks for no decision. `attack` far below `sensible`: skills and items matter. `random` close to `sensible`: it hardly matters what one does.

### Reading the report

It is Markdown, in English: one table with the wins of each strategy, and then a section for each group and party.

- **The margin of the win shares** is half of a 95% interval at 50%, where it is widest: 95 times in 100, the share over endless fights is that close or closer.
- **`100.0%` is every fight and `0.0%` is none.** A share that only rounds to either is written `>99.9%` or `<0.1%`, so a row that offers a first loss never says it won them all.
- **Won** is over every fight, those cut short included. **Rounds** is over the fights that ended. **HP left, Items left and Knocked out** are over the fights won, as the party really leaves them (`CombatAftermath`): whoever was knocked out leaves with 1 HP. A dash is an average over no fights.
- **The second table** says where each side's hits were decided, attacks and skills together: the accuracy failed, they were evaded, or they landed, critical or plain. Its damage is per fight, and counts what a blow did past the target's last health point.
- **What it does not say:** how much armor and defending took off, nor whether a hit fell to the minimum damage. `AttackResult` does not carry them, and the core's contract is not enlarged for a report. The overlay's party panel shows the armor's reduction, which is the same in every fight.
- **Fights to look at** points, for each row, at the first fight that did not end as most of them, the longest, and the first timeout, each with the arguments that run it again.

### Seeds

- **The dice are the game's,** one `SeededCombatRandom` per fight, whose seed is drawn from the run's. Not consecutive ones: the first rolls of neighbouring seeds come out related (measured, a correlation of −0.50).
- **Every row fights the same seeds,** and the run's is 1 unless told otherwise. So two reports with the same arguments differ only if a number of the game changed between them.
- **`random` rolls dice of its own,** from a seed worked out from the fight's with a fixed mix (`FightSeeds.ForStrategy`). With the fight's own seed it would get the very rolls the fight makes. One seed still repeats the whole fight.
- **The game plays the same fight from the same seed,** with `--fight` and `--seed` after `--` (see [Presets](#presets)), as long as the party is the same and is given the same orders. Measured: four fights of `attack` on the real combat screen gave the simulator's log line by line.

### Where it lives, and adding to it

- **`tools/GameData/` reads the game's files without the engine,** and the tests and the simulator share it: the readers of each kind of `.tres`, `GameText` for the translation tables, and `LoadedGame`, which reads everything a fight needs and refuses the game if one file is wrong, saying every problem. It is a folder of sources and not a library. A library would bring its own copy of `CharacterValues` and the rest, and to the compiler those would be other types than the ones the tests compile. It names nothing of whoever uses it.
- **`tools/BalanceSimulator/` compiles the engine-free sources it needs,** like the test project and for the same reasons, with a list of its own in `BalanceSimulator.csproj`. **A new engine-free class that a fight uses needs its line there too;** without it the build fails.
- **A new property of a resource** goes into its reader as well: the tests compare each reader's list of properties with the resource's `[Export]`s. The number then has to reach its own parameter there, as in the resource's `ToValues()`.
- **A new order, or a new kind of target,** has to be taught to `SensibleStrategy` if it should use it. `random` finds it by itself, through the menu.
- **`Program.cs` is only the console.** Everything else is `BalanceCommand` and below, which the tests run from the arguments to the text.
