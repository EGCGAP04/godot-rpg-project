# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- The engine-free core of combat v2, in `Combat/`, covered by unit tests
- `ICombatRandom`, the one way combat rolls: a percent roll and a pick among a count. `SeededCombatRandom` is the game's implementation, which repeats its rolls from a seed it reports
- `DamagePipeline`, which works out one attack in a fixed order of rolls: accuracy, evasion, the critical hit and a variation of the base damage, with armor taken out at the end. A stage that is reached always rolls, the damage is rounded down once, and a hit that lands does at least 1
- `CombatTuningValues`, combat's own provisional numbers: the least damage of a landed hit and the variation of the base damage, 10% either way
- `TurnOrder`: everyone standing acts by agility, highest first, and a tie is settled by a roll
- `CombatRunner`, which plays a fight a round at a time. It takes an order for every standing member, works the round out, and stops on each enemy attack until it is answered with the damage taken, so a fight where the player dodges in real time can answer with another number. An attack whose target went down moves to another standing enemy by a roll, and the fight ends when a whole side is down
- `ScriptedCombatRandom`, in the test project: rolls written by hand, so no combat test is statistical
- A Combat Core section in `docs/CONVENTIONS.md`
- **The combat screen: the whole party fights a whole group from the map.** Each round every member standing is given an order, attack for now, with a target chosen among the enemies standing; `cancel` goes back a step. The round then plays out in a log, a line at a time, with the health on screen falling with the text, and `confirm` hurries it. The result comes in pages
- Groups of enemies: `EncounterData`, a resource in `Enemy/Encounters/` with from one enemy to four, the same kind more than once if wanted. Two of one kind are told apart on screen by a letter, *Strong Enemy A* and *Strong Enemy B*, and a group's experience is the sum of its enemies'
- Four placeholder enemies, each showing one stage of the damage pipeline (armor, evasion, luck and a low hit rate), and three groups for the demo: `demo_patrol` and `demo_wall` where the weak and the strong enemy stood, and `demo_showcase`, in a room of its own on the map
- `CombatTuning`, combat's own numbers as a resource, editable in the Inspector in `Combat/combat_tuning.tres`, with a test that requires the file to write every value
- `CombatLineup` and `CombatAftermath`, engine-free, which take the party into a fight and write back what it left
- `OrderEntry`, `CombatantNames`, `CombatLog` and `CombatResultPages`, engine-free: the menu's way through a round, the combatants' names, the log's lines and the result's pages
- The combat screen's text in English and Spanish
- **Four more commands in a fight: defend, focus, meditate and flee.** A member who defends takes half the damage for the whole round, from its start, so an enemy faster than them does not get in first. One who focuses hits half as hard again for the three rounds after, and the screen shows the rounds left under their name. One who meditates gets back a quarter of their most mana, at least 1. Fleeing is the whole party's, chosen from any member's menu, with one roll against the escape rate before anyone acts: if it fails, the party loses the round. The numbers are provisional, in `Combat/combat_tuning.tres`
- Meditating is offered only to a member below their most mana, and fleeing only in a fight that can be fled; the menu shows the rest disabled, and the focus passes over them
- A fled fight is a third outcome, recorded in the history as `fled` and counted in a new counter, `combat.escapes`. Nobody gains experience from it, the enemy stays on the map and the player where they were
- `EncounterData.CannotFlee`, for a group that cannot be fled; `demo_wall` is one
- A test that puts every outcome of a fight through every place that tells them apart, so a new one cannot pass for an old one
- **Skills with mana, and items, in a fight.** Skills and items are data, in `Skills/` and `Items/`: a target (one foe, one ally or every foe) and a list of effects, from damage drawn from the attack or fixed and growing with the level, to a heal of a share of the most health or a fixed one; a damage effect can steal life, a share of the health its target really lost. Their damage goes through the pipeline as a skill's, and heals roll nothing
- The command row is *Attack*, *Skills*, *Items*, *Defend* and *Flee*: focusing and meditating are the first entries of the list of skills. A list opens as a grid where the log is, and an order can be aimed at an ally, oneself included
- A skill's mana is paid when its turn comes, and an item is spent then; two members cannot be given the last one. An item whose target went down before the turn is not used and not spent; a heal aimed at an ally who went down moves to the ally most hurt
- Enemies use skills too, chosen by weights; each hit of an enemy's skill on a member is answered as an attack is
- An inventory per world, in the new `Inventory` autoload, with a starting inventory: three potions in the Fantasy world and one in the Nightmare. The debug overlay edits it, and its snapshots keep it
- Placeholder content: five skills, a potion, and skills for the three characters and two of the enemies of `demo_showcase`
- A Skills and Items section in `docs/CONVENTIONS.md`
- **Losing a fight reloads the world as it was entered.** When the whole party is knocked out, the world starts again with its enemies back and the player at its spawn, and the party's health and mana and that world's items go back to what they were on entering it. In the Real and Fantasy worlds, a Game Over, the experience and levels earned there since go back too, as loading a save will; the Nightmare keeps them, since it saves all the time (so a character who entered full comes back at the new level's full health and mana). Who is in the party and the flags stay as they are, the defeat stays in the history, and the world's opening conversation runs again. Until saving exists there is no Game Over screen, and the world's start stands in for the last save point
- `DefeatRules`, engine-free: which outcome a defeat has in each world, and what of the party goes back
- **One owner of the pause:** the `Pause` autoload, first under `[autoload]`, holds every reason the tree is paused for (a fight, a forced conversation, the menu and the debug overlay) and is the only code that pauses it. A test refuses any other script that does
- **A fight can start from a debug preset or the command line:** `"fight"` or `--fight <group>` starts it once the game has faded in, in place of the world's opening conversation. `"seed"` or `--seed N` makes every fight of the run use the same seed, so a fight repeats from the seed it printed. The combat screen run on its own fights the group `--fight` names
- A debug preset can set the health and mana of any character, and the items, in the world the run starts in (`"party"` and `"items"`). Nothing is cut to fit: a value out of range stops the game
- Two presets for trying fights: `lose_to_the_wall.json`, which loses in any world, and `fight_patrol.json`, which wins with a member knocked out and the others hurt. Every preset of the project is now applied in a test, not only checked
- The debug overlay sets a character's health and mana
- A Defeat and Healing section and a Pause section in `docs/CONVENTIONS.md`
- **A balance simulator, `tools/BalanceSimulator/`,** which runs the combat core thousands of times without Godot and prints a report: for each group of enemies, party and level, how many fights are won, in how many rounds, with how much health and how many items left, and where each side's hits were decided. `dotnet run -c Release --project tools/BalanceSimulator` runs it over every group. It only reports: choosing the numbers stays a person's decision
- Three ways of playing the party's side to compare: `attack`, which only attacks; `sensible`, which heals whoever is badly hurt and otherwise hits as hard as it can; and `random`, which walks the game's own menu picking anything but fleeing
- A run of the simulator repeats from its seed, and any fight of it from its own: the report names the first odd ending, the longest fight and the first one cut short, and `--seed` runs one alone and shows its log, with the game's own lines. The game plays the same fight from that seed, given the same party and the same orders
- `tools/GameData/`, which reads the game's files without the engine, for the simulator and the tests alike, and refuses a game with one file wrong saying everything that is
- A test that requires every project to be in the solution, and an export to build only the game
- A Balance Simulator section in `docs/CONVENTIONS.md`
- A test that goes over every reference between the project's scenes and resources: the file is there, and the uid is that file's. Godot loads by the uid, so a wrong one loaded another file in silence. No two files may share one, either

### Changed

- The game, tests and balance simulator now target .NET 10, and CI installs the .NET 10 SDK
- `StatLine` turns a resource's numbers into exact ones without relying on the runtime's own conversion, which .NET 11 changed
- Enemies have the seven base stats, fixed, with no level and no growth, instead of a health and an attack
- **A member who goes down leaves the fight with 1 health point and 1 mana point,** or no mana if they have none, and gets no experience from it. Only the members standing at the end of a fight won receive its experience, whole
- **Health and mana last from one fight to the next,** and come back in full on entering a world, for every character of the roster there, in the party or not. Nothing heals after a fight any more, a win or a flight included. Starting a run does not heal either, so what a debug preset sets stands
- **While a fight is in progress, the debug overlay does not change the party or the items, nor restore a snapshot:** the fight holds its own copy of both and writes it back when it ends. The overlay says so, and unlocks when the fight ends, even while it is open
- A fight's log says when its seed was fixed, and a debug preset prints each member's health and mana and the world's items
- The history of fights records the group fought and each of its enemies, and its outcome is `Won`, `Lost` or `Fled` instead of a yes or no. The debug overlay lists a fight as `Fantasy, cycle 1: demo_patrol (weak, demo_clumsy), won`
- `PartyState.PreviewAward` and `Award` can be told which members receive the experience
- **An enemy the player still touches when the cooldown after a fight ends starts its fight then.** Before, a contact refused by the cooldown was never reported again, so a player who fled and stayed on the enemy, or who landed on one at a new world's spawn, stood on it with no fight. Stepping away before the cooldown ends still avoids it
- The combat screen's commands are a row, walked with left and right like the enemies, and the screen moved up a little to fit a fourth line under each member
- An enemy on the map that carries no group no longer starts a fight: `Main` logs the error instead, and the combat screen falls back to `demo_patrol` only when it runs on its own
- The tree of every file in the repository moved from the README to a document of its own, `docs/PROJECT_STRUCTURE.md`. The README keeps a short tree of the folders, with a line on each, and a link to the full one
- The pull request template and the Docs Issue form now name `docs/PROJECT_STRUCTURE.md` as the tree to keep up to date
- **The license changed from MIT to the [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0).** From this change on, the project may be used, modified and shared for noncommercial purposes only, every copy must carry the license's terms and the `Required Notice` line at the top of `LICENSE`, and commercial use needs the maintainer's permission. Everything published before this change, the versions up to `v0.4.0` included, was released under MIT and stays available under it
- The README's *License* section says what the new license allows and how to ask for commercial permission, and a new *Contributing* note says under which terms a contribution is accepted
- In English, a combatant who goes down is now *knocked out*; the Spanish keeps *cae*
- Nothing heals the party in the Real world: its characters cannot have a skill that heals there, its starting inventory gives no item that does, and a fight there leaves out any such item. Enemies are not bound by it
- Test dependencies bumped by Dependabot: `Microsoft.NET.Test.Sdk` 18.11.0 -> 18.13.0 and `xunit.runner.visualstudio` 4.0.1 -> 4.0.2
- The readers the tests rebuild the game's `.tres` files with moved from the test classes to `tools/GameData/`. What the tests check is the same
- The readers in `tools/GameData/` refuse a file with two `[resource]` sections, naming it, instead of stopping the program with an exception, and a group or a roster that names a file by the uid of another
- The balance simulator takes 10,000,000 fights a row at most, refuses a range of levels that goes past the highest one without counting it out first, says what its margin of error means, and writes `>99.9%` or `<0.1%` for a share that only rounds to all or to nothing
- Dependabot watches the test project and no longer `Game/`: it found the solution there and opened a second pull request for each update of the test packages
- The docs, and a few comments, brought up to date where reviews found them behind: what `Autoloads/` holds, how `Main` starts a conversation, where a conversation can live (directly in `Dialogue/Conversations/`, the only folder `ConversationLoader` reads), and which test checks an enemy's id
- Two tests made strict: the one on a stick's strength now fails if `DirectionResolver` stops clamping it, and the one on the roster's references fails on a character referenced without a uid instead of skipping it. A copy of the enemy id test in `GameFlagsTests`, which `EnemyDataTests` already covers whole, is gone
- The experience a fight gives is told apart by its outcome like every other place, so a new outcome cannot give experience in silence, and `EncounterValues` asks every caller whether the group can be fled
- More tests over the fight's endings: a failed flee that ends in a loss, the result's pages at four and five lines, and the counters of fights belonging to a playthrough

### Removed

- Combat v1: `Combat.cs`, `combat.tscn`, `CombatResolver` and `CombatResultText`, with their tests and the `ui.combat.hp` text
- `PartyState.FullHeal`, which nothing in the game used any more: `HealEveryone` heals on entering a world

### Fixed

- **One push of the analog stick moved a menu several steps:** Godot sends a motion every time the stick moves, and every one past the deadzone read as a new press, so the combat screen, the status screen and a conversation's choices ended up on an option more or less at random. A push is now one press, as a key or a D-pad button is: it counts when the stick is pushed past half way, and the stick has to come back below 0.3 before it counts again, so a stick trembling at the threshold does not press twice. Keys, buttons and walking are unchanged
- **A gradual push of the stick still moved a menu two steps, holding an arrow key ran along it, and Space chose a command in a fight:** Godot's own focus navigation read the stick before the menu counted a press, took every repeat of an arrow, and pressed the focused button on Space. Menus now keep those events from it, so the stick, the arrows and WASD move one step per press and Space does nothing in a menu. The debug overlay navigates as before
- A stick let go while the debug overlay was open stayed pushed for the menu behind it, so the first push after closing the overlay did nothing
- Closing the status screen with two keys in the same frame logged an error
- **Two presses of `confirm` in the same frame reopened the conversation they ended,** and its effects applied again: the second one passed through the dialogue box to the character in front of the player
- The damage pipeline accepted a kind of action that does not exist whenever the attack missed; it now refuses one before any roll
- **With the debug overlay open during a fight's fade out, the world ran behind it:** the end of the fight unpaused the tree, and the player could walk. A forced conversation that started with the overlay open was unpaused when it closed, too. Both stay paused now
- **A fight with nobody standing left the game paused on a black screen.** It is refused before anything pauses, with an error in the log, and a combat screen that fails to start is freed instead of pausing the game behind it
- Restoring a snapshot with a missing list of flags, counters or fights failed halfway, or with a `NullReferenceException`; it is refused before anything changes
- The result of a fight announced experience when nobody was left to receive it
- The debug overlay's list of fights did not follow a restored snapshot with the same totals, its lists showed a row twice for a frame, the party panel was rebuilt several times for one press, and its unticked boxes could hardly be told from the panel

## [0.4.0] - 2026-11-16

### Added

- The stat formulas, in a new `Stats/` folder, as engine-free classes covered by unit tests. `StatFormulas` turns a combatant's `BaseStats` into armor's damage reduction, critical chance, hit chance, critical damage, evasion rate and escape rate, each as an unrounded percentage. The debug overlay's party section is their first caller
- `DiminishingReturns`, the curve `cap * stat / (stat + K)` that armor and luck go through, which approaches its cap without reaching it
- `StatTuning`, a resource with every provisional number of the formulas (the caps, the floors, the bases and each curve's `K`), editable in the Inspector in `Stats/stat_tuning.tres`. It hands the formulas a plain `StatTuningValues`, which refuses a value that is missing or makes no sense
- A test that reads `stat_tuning.tres` and requires it to write every value the resource has
- A Stat Formulas section in `docs/CONVENTIONS.md`
- Characters as data: `CharacterData`, a resource in a new `Characters/` folder with an id, the key of its name, its age and a `StatGrowth` for each of the three worlds. `CharacterValues` is the same character as plain, checked values
- Stats computed from the level and never stored: `base + growth * (level - 1)` for each of the seven stats, rounded down once. Growth may be a fraction, and the numbers are `decimal` so that rounding down lands where the design says
- Experience curves, one for the Fantasy world and one for the Nightmare world: a level costs `base * level ^ exponent`, experience is a 64-bit number, and the highest level is data. One award may raise several levels, and the Real world, where a level is an age, earns none. Their six provisional numbers are in `Stats/stat_tuning.tres`
- `EnemyData` says how much experience a win is worth, and both enemies write it: 5 and 20
- Three placeholder characters (`demo_hero`, `demo_friend` and `demo_newcomer`), with names in English and Spanish
- A test that reads every character's file and rebuilds it through the same checks the game applies, refusing a stat name the resource does not have
- A Characters and Levels section in `docs/CONVENTIONS.md`
- The party, as the `Party` autoload around an engine-free `PartyState` in a new `Party/` folder: who is in it, in order, and where every character stands in each of the three worlds. The protagonist never leaves, the party holds four at most, and a change that breaks a rule is refused
- Progress for every character per world: a level with its experience, and the health points and mana points left. A character who leaves the party keeps theirs
- `Characters/roster.tres`, the list of every character the game has, with the protagonist named. A test requires every character's file to be in it, and each character to have a name in both languages
- Experience from fights: a fight won gives its experience, whole, to every member of the party, and the combat screen says how much and who reaches a level with it. The Real world gives none
- Snapshots of the party, strict and atomic like the decision registry's. The debug overlay's snapshots now hold both, and restoring one checks both before changing either
- A section on the party in `docs/CONVENTIONS.md`
- Recruiting through dialogue. The dialogue's language gains four reserved words: the effects `recruit <character>` and `dismiss <character>`, and the conditions `in_party <character>` and `party_full`. A replacement is a `dismiss` and a `recruit` on the same line
- `IPartyStore`, the seam through which the language reaches the party, and `DialogueContext`, which carries it next to `IFlagStore`. `PartyState` implements it with `TryRecruit` and `TryDismiss`, which answer with the reason instead of throwing
- Refused effects: recruiting into a full party, or someone already in it, changes nothing and is logged as an error, and the conversation goes on
- The validator checks every character a conversation names against the roster, and refuses a `recruit` or a `dismiss` of the protagonist. A test requires every character's id to be writable in the language
- Debug presets and `--do` accept `recruit` and `dismiss`. A character that does not exist, or an effect the party refuses, stops the game with exit code 1, and a preset's startup print lists the party's members
- The milestone's demo, with placeholder characters, in English and Spanish: a friend in the Real world who joins the party if asked, and a newcomer in the Fantasy world who takes the friend's place. The preset `with_friend.json` starts with the friend recruited
- A status screen, opened with `open_menu` (Tab, or a gamepad's Back button) while exploring and closed with it or with `cancel`. It shows one member of the party at a time, in the current world: the level, the experience towards the next one and the seven base stats. In the Real world the level shows as an age, with no experience. `move_left` and `move_right` change the member, by moving the keyboard focus along a row of buttons
- `MenuRules`, the engine-free rule for when the menu can open: only while exploring. `GameActivity` gains `MenuOpen`
- `StatusSheet` and `StatusText`, engine-free: what the screen shows of a character in a world, and its lines. The stats' names are keys of their own, `ui.stat.*`, in English and Spanish
- A party section in the debug overlay, built from the roster: it puts a character in or out of the party, sets a level in a world, gives the party experience, and shows the derived stats the design hides from the player, against an attack and against a skill. It is the first use of the stat formulas in the game
- `PartyEdits` and `DerivedStatsTable`, the engine-free halves of that section. A level is forced by editing a snapshot of the party and restoring it, so the party gains no method only the debug tooling would call
- A Status Screen section in `docs/CONVENTIONS.md`

### Changed

- Combat fights with the placeholder protagonist's stats in the current world, read from the party, and shows the protagonist's name beside their HP instead of "Player". The numbers are the same as before: 20 HP and 4 attack in the Fantasy world
- After a fight, the heal comes once the game is unpaused, together with the experience, so a failure there cannot leave the game paused
- Conditions are evaluated against a `DialogueContext` and effects are applied to it, where both took an `IFlagStore`. `DialogueRunner.Start` and `DebugPreset.Apply` take it too
- `world_access.json` may only ask about flags: a condition there that asks about the party is refused when the file is read
- While the menu is open, a fight, a conversation and a world transition are all refused, a debug jump included
- `DebugTools` emits `OverlayClosed` when the overlay closes, and the status screen takes the keyboard focus back on it
- The pull request template opens with a comment giving the title convention, `[Type]: <summary> (Issue #N)`, which every PR with an Issue has followed since #7 without it being written anywhere
- The Issue forms' milestone dropdown no longer offers M7, which closes with this release
- The README's status line reads "core systems phase" instead of "foundation phase", and its Screenshots section says what it waits for: real art

### Removed

- The `PlayerStats` autoload. The party holds what it held, for every character and every world

### Fixed

- `ScreenFade.FadeTo`'s remark said `Main` could park state in a fade callback only because it had two callers, and that a third would strand it. The debug tooling's jump is a third and strands nothing, so the remark now states the rule that keeps it safe: every request that fades `Main`'s instance passes `ConversationRules.CanTransition` first
- The README's Project Structure tree had no separator line between `UI/` and `World/`
- Opening the menu while the game's first fade in was still running lost the world's opening conversation: it was refused with the menu open and never asked for again. The first fade in now counts as a transition, like the fade of every world change, so the menu waits for it
- The debug overlay's text fields have a whole border. The default theme draws a field as a line under it with rounded ends, which made the snapshot's name look like a box with its bottom border cut

## [0.3.0] - 2026-11-05

### Added

- Issue forms for maintenance work (`chore.yml`, `docs.yml` and `refactor.yml`), each applying its own label and title prefix, so a non-feature Issue no longer starts from the feature form and has its label corrected by hand
- The custom JSON dialogue format: conversations in `Dialogue/Conversations/`, made of nodes whose lines are read in order and end in a choice or a jump, with each line's text kept out of the file behind a key
- A small language for dialogue conditions and effects over flags (`not`, `and`, `or`, parentheses and counter comparisons; `set`, `clear` and `add`), read by `FlagTokenizer`, `FlagConditionParser` and `FlagEffectParser`
- `ConversationReader`, which reads a conversation file strictly and says where it is malformed, and `DialogueRunner`, which walks a conversation a line or a choice at a time
- The flag catalogue, `Decisions/flags.json`, read by `FlagCatalogue`, declaring every flag once with its type and lifetime
- `DialogueValidator`, which checks every conversation against the catalogue and against each other (undeclared or mistyped flags, repeated ids, unreachable nodes, and anywhere the player could be left stuck), and a test that runs it over the whole project, so a broken conversation fails CI
- The format's reference example, a conversation in two parts that uses every feature of the format
- `StrictJson` and `DataFileException` in `Shared/Scripts/`, shared by the readers of the game's JSON data files
- A Dialogue Format section in `docs/CONVENTIONS.md`, including why the format is custom JSON rather than Ink or Yarn Spinner
- `SECURITY.md`, which asks for security problems to be reported privately, through GitHub's private vulnerability reporting, rather than in a public Issue
- CodeQL code scanning in GitHub's default setup, which analyses the C# code and the workflows on every pull request into `main`, every push to it and once a week, and reports what it finds as code scanning alerts without failing the build
- A wiki, whose Home page gathers links to every part of the documentation and to the milestones and releases
- Spanish and English localization. Every text the player sees comes from gettext `.po` tables, which sit beside each conversation or in `Localization/`, one per kind of key (`ui`, `world`, `enemy`, `speaker`). The game starts in the system's language when there is a table for it, and in English otherwise
- `TranslationTableReader`, which reads a `.po` table strictly and refuses what the game does not use yet, such as contexts and plurals
- `TextTemplate`, which fills a translated text's named placeholders (`{hp}/{max_hp}`), so each language can order them as it needs
- `LocalizationValidator`, which checks every table together: file names and headers, key prefixes, fuzzy or empty texts, a table or a key missing in one language, mismatched placeholders, and registration in `project.godot`. A test runs it over the whole project, so a missing translation fails CI
- `DialogueValidator.ValidateText`, which checks that every conversation has its table beside it, with a text for each line and option, and that every speaker has a name
- A test that checks every key the game's code, scenes and resources name against the tables
- A Localization section in `docs/CONVENTIONS.md`: the tables, the key convention, placeholders, the runtime switch and pseudolocalization
- The decision registry, in memory: `DecisionState` holds every flag of the catalogue and the history of fights, resets the cycle flags when a new cycle starts, and takes and restores a save slot's snapshot (the cycle and run flags and the fights, never the persistent flags). The `DecisionRegistry` autoload loads it and re-emits each change as a signal
- Every fight is recorded with its world, cycle, enemy and result, and counted in two new counters, `combat.wins` and `combat.losses`
- `Decisions/world_access.json`, which opens each optional world with a condition over flags, read by `WorldAccess`; that the Nightmare world needs the Fantasy world stays in code. Its two flags, `world.fantasy_closed` and `world.nightmare_closed`, start unset, so every world stays reachable until something sets them
- Tests that check every flag the code names against the catalogue, every flag `world_access.json` reads, and that every enemy has an id of its own
- A Decision Registry section in `docs/CONVENTIONS.md`
- The dialogue system. Facing a character and pressing `confirm` starts its conversation in a dialogue box, which shows the speaker, the line and a choice's options, picked with `move_up` / `move_down` and `confirm`. Conversations read and write the decision registry's flags
- Two kinds of conversation: a voluntary one, started by the player, leaves the world running; a forced one, started by the game, pauses it. Both keep the player still and every exit closed, and a fight requested during one starts as soon as it ends instead of being dropped
- A world can open with a forced conversation, started once its fade in has finished
- M6's demo: a neighbor in the Real world asks whether the player is going to bed. Staying up skips that night's dream, and the next morning opens with a line that remembers the answer
- `ConversationRules` and `Facing`, engine-free and tested: what each kind of conversation allows, and whether the player is facing something
- A Dialogue Flow section in `docs/CONVENTIONS.md`
- Debug tooling, in debug builds only. F3 opens an overlay that lists every flag with its value and lifetime and lets them be changed, takes several named snapshots of the save slot's flags and restores them, resets the persistent flags, jumps to any world and cycle through the normal world transition, switches the language, and shows the fights
- Debug presets: a run can start in a chosen world and cycle with chosen flags, from a preset file in `Debug/Presets/` or from `--world`, `--cycle` and `--do` after `--` on the command line. A preset that cannot be applied stops the game with exit code 1, and a test checks every preset in the project
- A Debug Tooling section in `docs/CONVENTIONS.md`

### Changed

- `.gitignore` no longer lists two local planning documents that now live outside the working tree, and no longer lists `.mono/` twice
- `.editorconfig` indents JSON files with tabs
- Dependabot groups its updates into one pull request a week for the test project's packages and one for the workflow actions, instead of one per package: `main` only merges a branch that is up to date with it, so each merge forced every other Dependabot pull request to be updated and rerun
- Releases are immutable from the next one on: once a release is published, its tag can no longer be moved or deleted
- Workflows can only use actions created by GitHub, the only ones CI uses, so adding a third-party action now takes a deliberate change to the repository settings
- Auto-merge is enabled: a pull request can be set to merge itself once its checks pass
- Test dependencies bumped by Dependabot: `Microsoft.NET.Test.Sdk` 18.10.1 -> 18.11.0, `xunit.runner.visualstudio` 4.0.0 -> 4.0.1
- The combat overlay, the world and cycle label and the enemies' names are translated, and switch language at once. `EnemyData.DisplayName` is now `NameKey`, so a new enemy type gets a translated name from its `.tres` and two table entries
- A conversation may not take the name of a table in `Localization/`, which replaces the fixed list of reserved conversation ids
- `.gitignore` lists `override.cfg`, which turns on pseudolocalization for a single run
- `GameState` no longer stores which worlds are unlocked: it asks the decision registry each time the run moves on
- A dialogue counter never goes below 0: subtracting more than it holds leaves it at 0
- Enemies have an `Id`, which the history of fights records, separate from their translated name
- The test of translation keys skips flag names, since `world.` is both a group of flags and the worlds' table
- The player does not move or turn during a conversation
- The dialogue box and the combat overlay ignore input while the debug overlay is open
- The game window opens at 1280x720, twice the base resolution, which stays 640x360. The stretch mode is now `canvas_items` instead of `viewport`: everything is still laid out at 640x360, but drawn at the window's size, so text stays sharp instead of being scaled up pixel by pixel
- The Issue forms' milestone dropdown no longer offers M6, which closes with this release

### Fixed

- README said CI runs on every push; it runs on pull requests into `main` and on pushes to `main`
- The Issue forms' milestone dropdown offered only M0–M4, three of them under names that no longer matched GitHub, so the feature form's required field could not name the milestone being worked on; every form now lists the open milestones under their exact titles
- README's Project Structure described `DirectionResolver` as "last direction pressed wins"; the strongest held direction wins, and the most recent press only breaks ties
- Saving `weak_enemy.tres` in the editor dropped its name and stats from the file, because they equalled `EnemyData`'s defaults. The defaults are now empty and zero, and a test requires every enemy to write its name and HP

## [0.2.0] - 2026-09-22

### Added

- GitHub release badge in the README, linking to the latest release
- `World` enum (Real, Fantasy, Nightmare) naming the three worlds a cycle runs through, in the order they are played
- `CycleProgression`, an engine-free class deciding which world follows the one being played and when the cycle number advances, taking the unlocked worlds as an input so a world can be skipped
- `WorldUnlocks` and `CyclePosition`, the engine-free value types `CycleProgression` reads and returns
- `GameState` Autoload singleton exposing the current world and cycle, advancing them through `CycleProgression`, and emitting `WorldChanged` and `CycleChanged`
- Unit tests covering the full three-world sequence, the cycle wrap, and skipping either or both optional worlds
- `WorldScene`, the base class every world scene is built on, exposing the player spawn position, the `CombatRequested` signal and a `TransitionRequested` signal a world raises when the player reaches its exit
- `WorldExit` (`World/world_exit.tscn`), a reusable trigger that ends the current world on player contact, instanced as the bed in the Real world and as the way out of the other two
- Placeholder rooms for the Real and Nightmare worlds (`real_world.tscn`, `nightmare_world.tscn`), each with its own `PlayerSpawn` marker and exit
- The three world scenes are told apart by a `Modulate` tint on their `TileMapLayer` nodes, so no new art is needed to see which world is being played
- `Direction` enum and `DirectionResolver`, an engine-free class that turns several simultaneously held directions into the one being moved in, and remembers the facing after movement stops
- Gamepad bindings across the whole Input Map: D-pad and left stick for the four movement actions, and face buttons for `confirm`, `cancel` and `open_menu`
- Unit tests covering single and overlapping presses, the fallback on release, re-pressing a held direction, and facing persistence
- `ScreenFade` (`UI/screen_fade.tscn`), the fade to and from black extracted from the combat overlay so world transitions reuse it instead of growing a second copy
- `Main` now coordinates the three worlds and the cycle: it holds whichever world is active, swaps it when `GameState` reports a change, keeps the `Player` alive across the swap and places it at the new world's spawn, and fades through the transition
- Temporary on-screen label showing the current world and cycle
- Combat triggers are ignored while a world transition runs and for a short cooldown after it, so an enemy in the incoming world standing where the player was in the outgoing one cannot start a fight that never happened
- World and cycle coordination documented in `docs/CONVENTIONS.md`, including the measurements showing why the transition guards cannot be replaced by reordering the swap

### Changed

- `main.tscn` no longer authors a world; `Main` builds the first one from `GameState.CurrentWorld`, so which world the run is in has a single source of truth
- Autoloads now assign their static `Instance` in `_EnterTree` instead of `_Ready`: a node's own `_EnterTree` runs before any autoload's `_Ready`, and `Main` needs `GameState` that early to place the player before any `Area2D` registers against a stale transform
- Player movement is now strictly 4-directional, replacing `Input.GetVector(...)`, which allowed diagonals: the strongest held direction wins, ties go to the most recently pressed one, and releasing the winner falls back to whatever is still held instead of stopping the character. Following the stronger direction is what keeps an analog stick from stuttering as it sweeps through a diagonal; digital input always reports full strength, so on a keyboard or D-pad the rule is exactly last-pressed-wins
- `WorldMap` renamed to `WorldScene` and `world_map.tscn` to `fantasy_world.tscn`: the test room is now the Fantasy world placeholder, keeping both enemies, and `Main` talks to the base class instead of one concrete scene
- Test dependency bumped by Dependabot: `Microsoft.NET.Test.Sdk` 18.10.0 -> 18.10.1

### Fixed

- Six scenes carried no `uid`, so every reference to them depended on its path alone: `combat.tscn` and `enemy.tscn` since the combat milestone, `fantasy_world.tscn` since the rename from `world_map.tscn` dropped it, and `screen_fade.tscn`, `real_world.tscn` and `world_exit.tscn` since they were added. All of them, and the references to them, now have one

## [0.1.0] - 2026-09-14

### Added

- Initial repository setup: README, LICENSE (MIT), .gitignore for Godot 4 + C#/.NET
- Branch protection, PR/issue templates, labels, milestones and GitHub Project board
- Godot project initialized (Compatibility renderer, 640x360 base resolution, 16x16 tile size, Nearest texture filter)
- Input Map configured (move_up, move_down, move_left, move_right, confirm, cancel, open_menu)
- CHANGELOG.md and static README badges (license, Godot version)
- English translations for the README and the GitHub issue/PR templates
- Feature-based project folder structure (Player/, Combat/, World/, UI/, Shared/, Autoloads/)
- Entry point scene (main.tscn) and project conventions documentation (docs/CONVENTIONS.md)
- Godot project moved into a dedicated Game/ subfolder, separating it from repository metadata
- CI workflow to validate the build on every push and pull request
- CHANGELOG checklist item added to the PR template
- Basic top-down player movement (CharacterBody2D, 4-direction input via Input Map, normalized diagonal movement)
- Tilemap-based test room with floor and wall collisions (TileSet, FloorLayer, WallsLayer)
- Camera2D with dead-zone drag follow behavior as a child of Player
- `PlayerStats` Autoload singleton (max/current HP) for shared player state across scenes
- Enemy placeholder (`Area2D` with red `ColorRect`, `Hp`/`AttackPower` stats) that detects player contact and emits a `CombatTriggered` signal
- Placeholder combat scene (`Combat/combat.tscn`) and scene switch from the world map on enemy contact
- Turn-based combat loop (`Combat/Combat.cs`): alternating player/enemy turns with fixed damage, win/lose detection, and console output
- `Combat/CombatResolver.cs`: a plain C# class with no Godot dependency holding the fight's HP, attack power and win/lose determination, so the combat math can be exercised without running the engine
- The touched enemy's `Hp`/`AttackPower` are now carried into the combat scene, so different enemies produce different fights
- Second, stronger enemy instance on the test map, making the defeat outcome reachable in normal play
- Minimal combat UI: player and enemy HP labels, an Attack button (disabled during the enemy's turn), and a result message on win/loss
- Short delay before the enemy's attack resolves, so the turn handover is visible instead of instant
- Combat now runs as an overlay on a paused world map instead of replacing the scene, keeping the map and player state alive
- Combat outcome resolution: both outcomes fully heal the player; winning keeps the player's position and removes the defeated enemy, losing returns them to a `PlayerSpawn` marker
- `PlayerSpawn` marker in the test map, now the authoritative player start position
- `EnemyData` Resource (`[GlobalClass]`, with `DisplayName`/`MaxHp`/`AttackPower`) plus `weak_enemy.tres` and `strong_enemy.tres`, so new enemy types are created as resource files instead of per-instance values typed into the scene
- Combat overlay architecture and the stats-as-Resources convention documented in `docs/CONVENTIONS.md`
- Fade to and from black when a combat starts and ends, so the overlay no longer cuts in and out abruptly
- xUnit test project (`tests/Game.Tests/`) covering `CombatResolver`'s damage, HP clamping and win/loss detection, run in CI on every push and pull request, and registered in `Game/Godot RPG Project.sln` so editors and CI see a single solution covering both projects
- CI now fails on any file that does not match `.editorconfig`, via `dotnet format --verify-no-changes` over the whole solution
- Dependabot configuration (`.github/dependabot.yml`) watching the NuGet and GitHub Actions ecosystems weekly

### Changed

- The CI workflow's token is now restricted to `contents: read`, since it only checks out and builds the code
- CI actions bumped to versions running on Node 24 (`actions/checkout` v4 -> v7, `actions/setup-dotnet` v4 -> v6); the v4 majors run on the deprecated Node 20
- `Game/Godot RPG Project.sln` normalized to the format VS Code's C# Dev Kit writes, so the editor stops producing spurious diffs on it
- `Enemy` now holds a single `EnemyData` resource instead of loose `Hp`/`AttackPower` fields, and that resource is passed straight to `Combat` instead of two separate ints
- The player's attack power moved from an export on `Combat` into the `PlayerStats` Autoload, next to the rest of the player's stats
- The combat UI and console output now use the enemy's `DisplayName` instead of a hardcoded "Enemy"
- Wall tiles now live in `WallsLayer` instead of `FloorLayer`, matching the layer names
- `Combat.cs` delegates every damage and outcome decision to `CombatResolver`, keeping only the Godot-specific concerns (nodes, turn state, timers, tween, input and UI)
- `PlayerStats.CurrentHp` became a clamping property that combat writes the fight's result into, replacing `PlayerStats.TakeDamage(int)`, so the damage arithmetic exists in exactly one place
- Test dependencies bumped by Dependabot: `Microsoft.NET.Test.Sdk` 17.11.1 -> 18.10.0, `xunit` 2.9.2 -> 2.9.3, `xunit.runner.visualstudio` 2.8.2 -> 4.0.0
- README's Project Structure section now lists every tracked file in the repository, not just `Game/`'s top-level folders

### Removed

- Obsolete `.gitkeep` files in `Game/Player/` and `Game/World/`; both folders hold real content now, so Git no longer needs a placeholder to track them

### Fixed

- Losing a fight next to an enemy placed on `PlayerSpawn` immediately started another combat on respawn; a short cooldown now ignores triggers right after a fight ends
- The player was spawned in `Main._Ready()`, after its body had already registered with the physics server, so an enemy overlapping the position authored in `main.tscn` reported a phantom contact on the second physics frame and started a combat the player was never in; the player is now spawned in `_EnterTree()`, before that registration
- Combat could be triggered more than once (two overlapping enemies, or a re-trigger before the deferred start ran), leaking an orphaned overlay on a permanently paused tree and crashing when the first fight resolved
- `.editorconfig` declared spaces for C# files while every file in the project is tab-indented, which would have introduced mixed indentation

[Unreleased]: https://github.com/EGCGAP04/godot-rpg-project/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/EGCGAP04/godot-rpg-project/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/EGCGAP04/godot-rpg-project/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/EGCGAP04/godot-rpg-project/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/EGCGAP04/godot-rpg-project/releases/tag/v0.1.0
