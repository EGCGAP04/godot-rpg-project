# Project Structure

Every file in the repository. The [README](../README.md#project-structure) has the short version: the folders, with a line on each.

**A pull request that adds, removes or renames a file updates this tree.** The README's short tree changes only when a folder appears or goes.

```text
godot-rpg-project/
│
├── .github/                    # Issue/PR templates, CI, Dependabot
│   ├── ISSUE_TEMPLATE/
│   │   ├── bug.yml
│   │   ├── chore.yml
│   │   ├── config.yml
│   │   ├── docs.yml
│   │   ├── feature.yml
│   │   └── refactor.yml
│   │
│   ├── workflows/
│   │   └── build.yml           # restore → build → test → format
│   │
│   ├── dependabot.yml
│   └── pull_request_template.md
│
├── Game/                       # res:// — the Godot project
│   ├── Autoloads/
│   │   ├── DecisionRegistry.cs (+.uid) # global singleton: loads the decision registry, starts each cycle
│   │   ├── GameState.cs (+.uid)        # global singleton: current world and cycle
│   │   ├── Inventory.cs (+.uid)        # global singleton: loads the catalogue, holds the inventory per world
│   │   ├── Party.cs (+.uid)            # global singleton: loads the roster, holds the party's state
│   │   └── Pause.cs (+.uid)            # global singleton, the first: the only code that pauses the tree
│   │
│   ├── Characters/                    # the characters, as resources
│   │   ├── CharacterData.cs (+.uid)       # [GlobalClass] Resource: id, name key, age, and a growth and skills per world
│   │   ├── CharacterRoster.cs (+.uid)     # [GlobalClass] Resource: the protagonist and everyone else
│   │   ├── CharacterRosterValues.cs (+.uid) # engine-free: the roster as plain, checked values
│   │   ├── CharacterValues.cs (+.uid)     # engine-free: a character as plain, checked values
│   │   ├── demo_friend.tres               # placeholder: the first recruit, who mends
│   │   ├── demo_hero.tres                 # placeholder: the protagonist, 20 HP and 4 atk in the Fantasy world, spark and wave
│   │   ├── demo_newcomer.tres             # placeholder: the one who takes a place in the party, flurry and leech
│   │   └── roster.tres                    # every character the game has, the protagonist named
│   │
│   ├── Combat/                         # combat: its engine-free rules and the screen that shows them
│   │   ├── AttackResult.cs (+.uid)     # engine-free: one attack worked out
│   │   ├── CarriedItem.cs (+.uid)      # engine-free: an item a fight carries, and how many
│   │   ├── CombatAftermath.cs (+.uid)  # engine-free: what a finished fight leaves, and writing it to the party and the inventory
│   │   ├── CombatEvent.cs (+.uid)      # engine-free: what happened in a fight
│   │   ├── CombatLineup.cs (+.uid)     # engine-free: who goes into a fight, from the party, the inventory and a group
│   │   ├── CombatLog.cs (+.uid)        # engine-free: the log's line for each event
│   │   ├── CombatOrder.cs (+.uid)      # engine-free: what a member is told to do
│   │   ├── CombatResultPages.cs (+.uid) # engine-free: what the screen says when a fight ends, in pages
│   │   ├── CombatRunner.cs (+.uid)     # engine-free: a fight, a round at a time
│   │   ├── CombatScreen.cs (+.uid)     # the screen: timing, input and controls
│   │   ├── CombatTuning.cs (+.uid)     # Resource: combat's tuning, editable in the Inspector
│   │   ├── CombatTuningValues.cs (+.uid) # engine-free: combat's tunable numbers
│   │   ├── Combatant.cs (+.uid)        # engine-free: one side's member while a fight lasts
│   │   ├── CombatantId.cs (+.uid)      # engine-free: a side and a position
│   │   ├── CombatantNames.cs (+.uid)   # engine-free: the name each combatant is shown by, with a letter for repeats
│   │   ├── CombatantSetup.cs (+.uid)   # engine-free: what a combatant brings into a fight
│   │   ├── DamagePipeline.cs (+.uid)   # engine-free: accuracy, evasion, critical, armor, defence
│   │   ├── DefeatRules.cs (+.uid)      # engine-free: what a defeat does in each world, and what of the party goes back
│   │   ├── EffectAmounts.cs (+.uid)    # engine-free: a skill's or an item's damage, heal and life steal
│   │   ├── ICombatRandom.cs (+.uid)    # engine-free: every roll a fight makes
│   │   ├── OrderEntry.cs (+.uid)       # engine-free: the menu's way through a round, its lists and targets
│   │   ├── SeededCombatRandom.cs (+.uid) # engine-free: the game's dice, from a seed
│   │   ├── TurnOrder.cs (+.uid)        # engine-free: who acts when in a round
│   │   ├── combat_screen.tscn          # overlay scene, not a scene swap
│   │   └── combat_tuning.tres          # combat's tuning; every number is provisional
│   │
│   ├── Debug/                         # debug builds only (#75)
│   │   ├── Presets/
│   │   │   ├── fight_patrol.json          # the party of three against the patrol, won with a member knocked out
│   │   │   ├── lose_to_the_wall.json      # the hero alone and hurt against the wall, lost in any world
│   │   │   ├── no_fantasy.json            # starts with the Fantasy world closed tonight
│   │   │   └── with_friend.json           # starts in the Fantasy world with the friend recruited
│   │   │
│   │   ├── DebugArguments.cs (+.uid)      # engine-free: reads the arguments after -- on the command line
│   │   ├── DebugOverlay.cs (+.uid)        # the overlay: jump, language, party, items, flags, snapshots and fights
│   │   ├── DebugPreset.cs (+.uid)         # engine-free: reads a preset, checks it, applies it
│   │   ├── DebugTools.cs (+.uid)          # global singleton: the startup preset, and F3 opens the overlay
│   │   ├── DerivedStatsTable.cs (+.uid)   # engine-free: the derived stats the overlay shows
│   │   ├── InventoryPanel.cs (+.uid)      # the overlay's items section
│   │   ├── PartyEdits.cs (+.uid)          # engine-free: a party snapshot with a level forced
│   │   ├── PartyPanel.cs (+.uid)          # the overlay's party section
│   │   ├── SnapshotShelf.cs (+.uid)       # engine-free: named snapshots of the registry, the party and the inventory
│   │   └── debug_overlay.tscn             # opened and closed with F3
│   │
│   ├── Decisions/
│   │   ├── CombatRecord.cs (+.uid)        # engine-free: one fight in the history
│   │   ├── DecisionState.cs (+.uid)       # engine-free: every flag's value, the fights, the lifetimes
│   │   ├── FlagCatalogue.cs (+.uid)       # engine-free: reads the catalogue of flags
│   │   ├── SlotSnapshot.cs (+.uid)        # engine-free: what one save slot keeps
│   │   ├── WorldAccess.cs (+.uid)         # engine-free: reads world_access.json, computes the unlocks
│   │   ├── flags.json                     # every flag, with its type and lifetime
│   │   └── world_access.json              # the condition that opens each optional world
│   │
│   ├── Dialogue/
│   │   ├── Conversations/                 # one JSON file per conversation, its text beside it
│   │   │   ├── demo_evening.en.po
│   │   │   ├── demo_evening.es.po
│   │   │   ├── demo_evening.json          # M6's demo: talking to the neighbor, a voluntary conversation
│   │   │   ├── demo_morning.en.po
│   │   │   ├── demo_morning.es.po
│   │   │   ├── demo_morning.json          # the next morning, forced: it remembers the answer
│   │   │   ├── demo_recruit.en.po
│   │   │   ├── demo_recruit.es.po
│   │   │   ├── demo_recruit.json          # M7's demo: a friend who joins the party if asked
│   │   │   ├── demo_replace.en.po
│   │   │   ├── demo_replace.es.po
│   │   │   ├── demo_replace.json          # a newcomer who takes the friend's place
│   │   │   ├── example_first_meeting.en.po # its text, one table per language
│   │   │   ├── example_first_meeting.es.po
│   │   │   ├── example_first_meeting.json # the format's reference example, in two parts
│   │   │   ├── example_second_meeting.en.po
│   │   │   ├── example_second_meeting.es.po
│   │   │   └── example_second_meeting.json
│   │   │
│   │   ├── Conversation.cs (+.uid)        # engine-free: a conversation's nodes, lines and options
│   │   ├── ConversationLoader.cs (+.uid)  # reads a conversation by its id, through FileAccess
│   │   ├── ConversationReader.cs (+.uid)  # engine-free: a conversation's JSON → Conversation
│   │   ├── ConversationRules.cs (+.uid)   # engine-free: what each kind of conversation allows
│   │   ├── DialogueContext.cs (+.uid)     # engine-free: the flags and the party, as conditions and effects see them
│   │   ├── DialogueNames.cs (+.uid)       # the format's naming rules and special names
│   │   ├── DialogueRunner.cs (+.uid)      # engine-free: walks a conversation, line by line and choice by choice
│   │   ├── DialogueValidator.cs (+.uid)   # engine-free: checks every conversation against the catalogue, the roster and its text
│   │   ├── FlagCondition.cs (+.uid)       # engine-free: a condition as a tree, and its evaluation
│   │   ├── FlagConditionParser.cs (+.uid) # engine-free: condition text → tree, by recursive descent
│   │   ├── FlagEffect.cs (+.uid)          # engine-free: set, clear or add a flag; recruit or dismiss a character
│   │   ├── FlagEffectParser.cs (+.uid)    # engine-free: effect text → effect
│   │   ├── FlagSyntaxException.cs (+.uid) # a malformed condition or effect, and its column
│   │   ├── FlagTokenizer.cs (+.uid)       # engine-free: splits condition and effect text into tokens
│   │   ├── FlagUses.cs (+.uid)            # engine-free: the flags a condition reads or an effect writes
│   │   ├── IFlagStore.cs (+.uid)          # where conditions read flags and effects write them
│   │   ├── IPartyStore.cs (+.uid)         # where conditions ask about the party and effects change it
│   │   └── PartyUses.cs (+.uid)           # engine-free: the characters a condition or an effect names
│   │
│   ├── Enemy/
│   │   ├── Encounters/                 # groups of enemies, each file named after its id
│   │   │   ├── demo_patrol.tres        # weak + demo_clumsy, on the map — the protagonist alone wins
│   │   │   ├── demo_showcase.tres      # demo_armored + demo_nimble + demo_lucky, who mend and spark — a party of three wins
│   │   │   └── demo_wall.tres          # strong + strong, on the map — cannot be fled; three win it with skills and items, and lose it only attacking
│   │   │
│   │   ├── EncounterData.cs (+.uid)    # [GlobalClass] Resource: a group's id, its enemies and whether it can be fled
│   │   ├── EncounterValues.cs (+.uid)  # engine-free: a group, checked, and its experience
│   │   ├── Enemy.cs (+.uid)            # the enemy on the map, carrying a group
│   │   ├── EnemyData.cs (+.uid)        # [GlobalClass] Resource holding the id, the seven stats, experience, the name's key and the skills
│   │   ├── EnemySkill.cs (+.uid)       # [GlobalClass] Resource: one of an enemy's skills, and its weight
│   │   ├── EnemySkillValues.cs (+.uid) # engine-free: the same, checked
│   │   ├── EnemyValues.cs (+.uid)      # engine-free: an enemy, checked
│   │   ├── demo_armored_enemy.tres     # high armor; mends its group
│   │   ├── demo_clumsy_enemy.tres      # a low hit rate
│   │   ├── demo_lucky_enemy.tres       # high luck
│   │   ├── demo_nimble_enemy.tres      # high agility, so it evades; sparks
│   │   ├── enemy.tscn
│   │   ├── strong_enemy.tres           # 40 HP, 7 attack
│   │   └── weak_enemy.tres             # 10 HP, 3 attack
│   │
│   ├── Items/                             # items and the inventory per world; engine-free but for the resources
│   │   ├── InventorySnapshot.cs (+.uid)   # what one save slot keeps of the inventories, by world
│   │   ├── InventoryState.cs (+.uid)      # how many of each item each world holds
│   │   ├── ItemCatalogue.cs (+.uid)       # [GlobalClass] Resource: every item the game has
│   │   ├── ItemCatalogueValues.cs (+.uid) # the catalogue as plain, checked values
│   │   ├── ItemData.cs (+.uid)            # [GlobalClass] Resource: an item's id, name key, target and effects
│   │   ├── ItemStack.cs (+.uid)           # [GlobalClass] Resource: an item and a count
│   │   ├── ItemValues.cs (+.uid)          # an item as plain, checked values
│   │   ├── StartingInventory.cs (+.uid)   # [GlobalClass] Resource: what each world's inventory starts with
│   │   ├── demo_potion.tres               # placeholder: heals an ally for 15
│   │   ├── items.tres                     # the catalogue
│   │   └── starting_inventory.tres        # 3 potions in the Fantasy world, 1 in the Nightmare, none in the Real one
│   │
│   ├── Localization/                      # the tables of no single conversation, one per kind of key
│   │   ├── LocalizationNames.cs (+.uid)   # the languages and how a table's file is named
│   │   ├── LocalizationValidator.cs (+.uid) # engine-free: checks every table and its registration
│   │   ├── TextTemplate.cs (+.uid)        # engine-free: fills a text's {named} placeholders
│   │   ├── TranslationTable.cs (+.uid)    # engine-free: one table's keys and texts
│   │   ├── TranslationTableReader.cs (+.uid) # engine-free: a .po file → TranslationTable
│   │   ├── enemy.en.po                    # enemies' names
│   │   ├── enemy.es.po
│   │   ├── item.en.po                     # items' names
│   │   ├── item.es.po
│   │   ├── skill.en.po                    # skills' names
│   │   ├── skill.es.po
│   │   ├── speaker.en.po                  # the names of who speaks in conversations
│   │   ├── speaker.es.po
│   │   ├── ui.en.po                       # the interface's text
│   │   ├── ui.es.po
│   │   ├── world.en.po                    # the worlds' names
│   │   └── world.es.po
│   │
│   ├── Party/                             # the party's state; engine-free
│   │   ├── CharacterProgress.cs (+.uid)   # what one character keeps in one world
│   │   ├── ExperienceAward.cs (+.uid)     # what an award of experience does to each member
│   │   ├── PartySnapshot.cs (+.uid)       # what one save slot keeps of the party
│   │   ├── PartyState.cs (+.uid)          # members, progress per world, experience, snapshots
│   │   └── StatusSheet.cs (+.uid)         # what the status screen shows of one character in one world
│   │
│   ├── Player/
│   │   ├── Direction.cs (+.uid)
│   │   ├── DirectionResolver.cs (+.uid) # engine-free: strongest direction wins, last pressed breaks ties
│   │   ├── Facing.cs (+.uid)            # engine-free: whether the player is facing something
│   │   ├── Player.cs (+.uid)
│   │   └── player.tscn
│   │
│   ├── Shared/
│   │   ├── Fonts/                         # .gitkeep only so far
│   │   ├── Scripts/
│   │   │   ├── DataFileException.cs (+.uid) # a malformed data file: which, where and what
│   │   │   ├── PauseReasons.cs (+.uid)      # engine-free: every reason the tree is paused for
│   │   │   └── StrictJson.cs (+.uid)        # strict JSON reading shared by the data files
│   │   │
│   │   └── Theme/                         # .gitkeep only so far
│   │
│   ├── Skills/                            # skills and their effects; engine-free but for the resources
│   │   ├── EffectData.cs (+.uid)          # [GlobalClass] Resource: one effect of a skill or an item
│   │   ├── EffectKind.cs (+.uid)          # damage from the attack or fixed, a share of the most health or a fixed heal
│   │   ├── EffectValues.cs (+.uid)        # an effect as plain, checked values, and the rule on targets
│   │   ├── SkillData.cs (+.uid)           # [GlobalClass] Resource: a skill's id, name key, cost, target and effects
│   │   ├── SkillTarget.cs (+.uid)         # one foe, one ally or every foe
│   │   ├── SkillValues.cs (+.uid)         # a skill as plain, checked values
│   │   ├── demo_flurry.tres               # placeholder: two hits of 70% of the attack on one foe
│   │   ├── demo_leech.tres                # placeholder: a hit that steals half of it back
│   │   ├── demo_mend.tres                 # placeholder: heals an ally 30% of their most health
│   │   ├── demo_spark.tres                # placeholder: 150% of the attack on one foe
│   │   └── demo_wave.tres                 # placeholder: a fixed hit on every foe, growing with the level
│   │
│   ├── Stats/                             # stat formulas, growth and experience; engine-free but for the resources
│   │   ├── ActionKind.cs (+.uid)          # attack or skill
│   │   ├── BaseStats.cs (+.uid)           # the seven base stats of one combatant
│   │   ├── ByAction.cs (+.uid)            # a tuning number with a value per kind of action
│   │   ├── DiminishingReturns.cs (+.uid)  # cap * stat / (stat + K)
│   │   ├── ExperienceCurve.cs (+.uid)     # what each level costs in one world, and adding experience
│   │   ├── ExperienceCurves.cs (+.uid)    # the curve of each world; the Real world has none
│   │   ├── LevelProgress.cs (+.uid)       # a level and the experience towards the next
│   │   ├── StatFormulas.cs (+.uid)        # reduction, critical, hit, evasion and escape
│   │   ├── StatGrowth.cs (+.uid)          # Resource: base and growth of the seven stats in one world
│   │   ├── StatGrowthValues.cs (+.uid)    # the seven stats at a level, from their lines
│   │   ├── StatLine.cs (+.uid)            # one stat: base + growth * (level - 1), rounded down
│   │   ├── StatTuning.cs (+.uid)          # Resource: the tuning, editable in the Inspector
│   │   ├── StatTuningValues.cs (+.uid)    # the tuning as plain, checked values
│   │   └── stat_tuning.tres               # the game's tuning; every number is provisional
│   │
│   ├── UI/
│   │   ├── DialogueBox.cs (+.uid)      # shows a conversation and reads its input
│   │   ├── GridFocus.cs (+.uid)        # engine-free: where the focus goes in a grid of entries
│   │   ├── MenuInput.cs (+.uid)        # a menu's press, and the events a menu keeps from Godot's navigation
│   │   ├── MenuRules.cs (+.uid)        # engine-free: when the player's menu can open
│   │   ├── ScreenFade.cs (+.uid)       # shared fade, used by combat and transitions
│   │   ├── StatusScreen.cs (+.uid)     # the status screen: one party member at a time
│   │   ├── StatusText.cs (+.uid)       # engine-free: the status screen's lines
│   │   ├── StickPresses.cs (+.uid)     # engine-free: one press per push of the stick
│   │   ├── dialogue_box.tscn
│   │   ├── screen_fade.tscn
│   │   └── status_screen.tscn          # opened with open_menu, closed with it or cancel
│   │
│   ├── World/
│   │   ├── CyclePosition.cs (+.uid)    # engine-free: a world plus its cycle number
│   │   ├── CycleProgression.cs (+.uid) # engine-free: which world comes next
│   │   ├── Interactable.cs (+.uid)     # Area2D the player talks to by facing it
│   │   ├── World.cs (+.uid)            # the Real / Fantasy / Nightmare enum
│   │   ├── WorldExit.cs (+.uid)        # Area2D that ends a world on contact
│   │   ├── WorldScene.cs (+.uid)       # base class the three world scenes share
│   │   ├── WorldUnlocks.cs (+.uid)     # engine-free: which worlds are reachable
│   │   ├── floor_placeholder.png (+.import)
│   │   ├── wall_placeholder.png (+.import)
│   │   ├── tileset.tres
│   │   ├── fantasy_world.tscn          # the old test room, tinted; the three enemies and the newcomer
│   │   ├── interactable.tscn           # something to talk to, with a body of its own
│   │   ├── nightmare_world.tscn        # placeholder room, dark tint, no enemies yet
│   │   ├── real_world.tscn             # placeholder room, holds the bed, the neighbor and the friend
│   │   └── world_exit.tscn             # reusable bed / exit trigger
│   │
│   ├── Godot RPG Project.csproj
│   ├── Godot RPG Project.sln   # also covers Game.Tests and BalanceSimulator
│   ├── Main.cs (+.uid)         # coordinates worlds, the player and combat
│   ├── icon.svg (+.import)
│   ├── main.tscn               # entry point scene
│   └── project.godot           # autoloads, input map, rendering, translation tables
│
├── docs/
│   ├── CONVENTIONS.md
│   └── PROJECT_STRUCTURE.md    # this file
│
├── tests/                      # outside res:// on purpose — see CONVENTIONS.md
│   └── Game.Tests/
│       ├── AttackStrategyTests.cs
│       ├── BalanceCommandTests.cs  # the simulator from its arguments to its text, over the game's files
│       ├── BalanceReportTests.cs
│       ├── BaseStatsTests.cs
│       ├── CharacterDataTests.cs   # every character's file makes a character the rules accept
│       ├── CharacterRosterTests.cs # the roster lists every character once, and makes a party
│       ├── CharacterRosterValuesTests.cs
│       ├── CharacterValuesTests.cs
│       ├── CombatAftermathTests.cs
│       ├── CombatLineupTests.cs
│       ├── CombatLogTests.cs
│       ├── CombatRecordTests.cs
│       ├── CombatResultPagesTests.cs
│       ├── CombatRunnerEnemySkillsTests.cs # an enemy's choice by weight, and each hit of its skill a step
│       ├── CombatRunnerItemsTests.cs # spending, the item not used, and the reservation over a round
│       ├── CombatRunnerSkillsTests.cs # a member's skills: cost, targets, effects and life steal
│       ├── CombatRunnerTests.cs    # includes a whole fight of four against three
│       ├── CombatTuningTests.cs    # the combat tuning file writes every value
│       ├── CombatTuningValuesTests.cs
│       ├── CombatantNamesTests.cs
│       ├── CombatantTests.cs
│       ├── ConversationReaderTests.cs
│       ├── ConversationRulesTests.cs
│       ├── CycleProgressionTests.cs
│       ├── DamagePipelineTests.cs
│       ├── DebugArgumentsTests.cs
│       ├── DebugPresetTests.cs     # includes the test that applies every preset
│       ├── DecisionStateTests.cs
│       ├── DefeatRulesTests.cs
│       ├── DemoConversationsTests.cs # plays M6's demo against the real registry
│       ├── DemoRecruitmentTests.cs # plays M7's demo against the game's roster and a real party
│       ├── DerivedStatsTableTests.cs
│       ├── DialogueContextTests.cs
│       ├── DialogueNamesTests.cs
│       ├── DialogueRunnerTests.cs
│       ├── DialogueValidatorTests.cs # includes the tests that check every conversation and its text
│       ├── DiminishingReturnsTests.cs
│       ├── DirectionResolverTests.cs
│       ├── EffectAmountsTests.cs
│       ├── EffectValuesTests.cs
│       ├── EncounterDataTests.cs   # every group's file makes a group; every enemy on a map carries one
│       ├── EncounterValuesTests.cs
│       ├── EnemyDataTests.cs       # every enemy's file makes an enemy the rules accept, with an id of its own
│       ├── EnemyValuesTests.cs
│       ├── ExperienceCurveTests.cs
│       ├── ExperienceCurvesTests.cs
│       ├── FacingTests.cs
│       ├── FightCaseTests.cs
│       ├── FightLogTests.cs
│       ├── FightOutcomesTests.cs   # every way a fight ends, through every place that tells them apart
│       ├── FightSeedsTests.cs
│       ├── FightSimulatorTests.cs  # includes a fight driven by hand, as the combat screen does
│       ├── FightTallyTests.cs
│       ├── FlagCatalogueTests.cs
│       ├── FlagConditionParserTests.cs
│       ├── FlagConditionTests.cs
│       ├── FlagEffectParserTests.cs
│       ├── FlagEffectTests.cs
│       ├── FlagTokenizerTests.cs
│       ├── FlagUsesTests.cs
│       ├── Game.Tests.csproj
│       ├── GameFlagsTests.cs       # every flag the code names is declared
│       ├── GameKeysTests.cs        # every key the game's code and scenes name has its text
│       ├── GameTextTests.cs
│       ├── GridFocusTests.cs
│       ├── InMemoryFlagStore.cs    # stand-in for the decision registry
│       ├── InMemoryPartyStore.cs   # stand-in for the party, in dialogue tests
│       ├── InventoryStateTests.cs
│       ├── ItemDataTests.cs        # every item's file, the catalogue and the starting inventory
│       ├── ItemValuesTests.cs
│       ├── LoadedGameTests.cs      # the whole game read at once, and refused with every problem
│       ├── LocalizationValidatorTests.cs # includes the test that checks every table
│       ├── MarkdownTableTests.cs
│       ├── MenuRulesTests.cs
│       ├── MenusTests.cs           # every menu reads its stick, the overlay's guard and Godot's navigation in order
│       ├── OrderEntryTests.cs
│       ├── PartyEditsTests.cs
│       ├── PartyProgressTests.cs
│       ├── PartySnapshotTests.cs
│       ├── PartyStateTests.cs
│       ├── PartyStoreContractTests.cs # the party and its stand-in behave alike
│       ├── PartyStrategiesTests.cs
│       ├── PartyUsesTests.cs
│       ├── PauseOwnerTests.cs      # no script but the Pause autoload writes the pause, and it is the first autoload
│       ├── PauseReasonsTests.cs
│       ├── PoText.cs               # writes small .po tables for tests
│       ├── ProjectFiles.cs         # finds Game/ and its data files from inside a test run
│       ├── ProjectReferencesTests.cs # every reference between scenes and resources names a file there is, by its own uid
│       ├── RandomStrategyTests.cs
│       ├── ScriptedCombatRandom.cs # the dice of the combat tests: rolls written by hand
│       ├── ScriptedCombatRandomTests.cs
│       ├── SeededCombatRandomTests.cs
│       ├── SensibleStrategyTests.cs
│       ├── SimulatorArgumentsTests.cs
│       ├── SkillDataTests.cs       # every skill's file makes a skill the rules accept
│       ├── SkillValuesTests.cs
│       ├── SnapshotShelfTests.cs
│       ├── SolutionTests.cs        # every project in the solution, and only the game in an export
│       ├── StatFormulasTests.cs
│       ├── StatGrowthValuesTests.cs
│       ├── StatLineTests.cs
│       ├── StatTuningTests.cs      # the tuning file writes every value
│       ├── StatTuningValuesTests.cs
│       ├── StatusSheetTests.cs
│       ├── StatusTextTests.cs
│       ├── StickPressesTests.cs
│       ├── TestFights.cs           # groups and whole scripted fights the combat tests share
│       ├── TestGame.cs             # a whole game with the tests' numbers, for the simulator's
│       ├── TestRoster.cs           # the characters, curves and party the party's tests use
│       ├── TestTuning.cs           # the tuning and the stats the formula and combat tests use
│       ├── TextTemplateTests.cs
│       ├── TranslationTableReaderTests.cs
│       ├── TuningReaderTests.cs    # each number of the tunings reaches its own parameter
│       ├── TurnOrderTests.cs
│       ├── WorldAccessTests.cs
│       ├── WorldUnlocksTests.cs
│       └── WrittenFights.cs        # simulated fights written by hand
│
├── tools/                      # programs that run the game's rules without Godot — see CONVENTIONS.md
│   ├── BalanceSimulator/       # simulates fights and reports how they come out
│   │   ├── AttackStrategy.cs   # everyone attacks the first enemy standing
│   │   ├── BalanceCommand.cs   # the whole program but the console
│   │   ├── BalanceReport.cs    # the report as text
│   │   ├── BalanceSimulator.csproj
│   │   ├── FightCase.cs        # what is fought: a group, a world, the members and their level
│   │   ├── FightLog.cs         # one fight, told with the combat log's lines
│   │   ├── FightSeeds.cs
│   │   ├── FightSimulator.cs   # runs one fight on the combat core
│   │   ├── FightTally.cs       # the numbers of one row of the report
│   │   ├── IPartyStrategy.cs
│   │   ├── MarkdownTable.cs
│   │   ├── PartyStrategies.cs  # the strategies by name
│   │   ├── Program.cs
│   │   ├── RandomStrategy.cs   # walks the game's menu at random, with dice of its own
│   │   ├── SensibleStrategy.cs # heals whoever is badly hurt, and hits as hard as it can
│   │   ├── SimulatedFight.cs
│   │   ├── SimulatorArguments.cs
│   │   └── TargetRule.cs
│   └── GameData/               # reads the game's files without the engine; the tests compile it too
│       ├── CharacterReader.cs
│       ├── EncounterReader.cs
│       ├── EnemyReader.cs
│       ├── GameFiles.cs        # finds Game/ and its files from inside a build's output
│       ├── GameText.cs         # the game's text in one language
│       ├── ItemReader.cs       # an item, the catalogue and the starting inventory
│       ├── LoadedGame.cs       # everything a fight needs, or every reason there is none
│       ├── ResourceText.cs     # the sections of a .tres, its lists and its references
│       ├── RosterReader.cs
│       ├── SkillReader.cs
│       └── TuningReader.cs     # the stat tuning with the experience curves, and the combat tuning
│
├── .editorconfig
├── .gitattributes
├── .gitignore
├── CHANGELOG.md
├── LICENSE
├── README.md
└── SECURITY.md
```

`.cs (+.uid)` means Godot's generated `.cs.uid` file sits next to the script and is committed with it.

For architectural conventions (naming, node communication patterns, scene structure), see [CONVENTIONS.md](CONVENTIONS.md).
