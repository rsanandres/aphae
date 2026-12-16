# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Which version to work on

Aphae is a game where AI characters with distinct personalities share a place and the player watches what happens between them. This repo holds two versions.

- **Unity, in `unity/`, is the main version.** New features and fixes go there unless the task names Godot.
- **Godot, at the repo root, is the older version** that features are ported from. The web demo and the downloads still run it, so it has to keep working and its tests have to stay green. Work on it needs to be asked for. Do not delete it, and do not port Unity work back to it unless asked.

## Tests

Run these from the repo root, for the version you changed.

| Version | Tests | Command |
|---|---|---|
| Unity | Core, no Unity needed (.NET 10) | `dotnet test unity/CoreTests/Aphae.Tests` |
| Unity | Edit Mode | `"$UNITY" -batchmode -projectPath "$PWD/unity" -runTests -testPlatform EditMode -testResults "$PWD/editmode-results.xml"` |
| Unity | Play Mode | The same, with `PlayMode` and `playmode-results.xml` |
| Godot | Headless suite | `GODOT=/path/to/godot bash tools/run_tests.sh` |
| Godot | Soak (seeded replay check and metrics report) | `GODOT=/path/to/godot bash tools/run_soak.sh` |

- `$UNITY` is the 6000.3.29f1 Editor binary. On a Mac that is `/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity`. These runs need this project's Editor closed. With it open, use the Test Runner window, or `unity command test run --mode editor` for Edit Mode.
- CI runs the Core tests (`unity-core.yml`) and the Godot suite and soak (`ci.yml`). It does not run Edit Mode or Play Mode, and Core does not cover the Game or Editor code, so run those two yourself.

## Unity version (`unity/`)

Unity 6000.3.29f1, URP forward renderer. Play starts in the Studio with five characters. They have needs, conversations, memories, secrets and a confession booth. The older test office has three characters, four looks (toon, flat diorama, pixelated, clay) and no booth. O cycles every playable data set plus the test office, which today means the Studio, Velvet (the piano bar), the Arcade, the Pool, the Story room and the test office. G steps through the gallery (Studio, Velvet, Arcade, Pool, Story room) and then returns to the game. See `unity/README.md` for controls, layout, the rules of each system, how to add a look, and what is not ported yet.

- The sim is in `unity/Assets/Aphae/Core` with no scene objects. It was ported from the Godot scripts and is kept in Godot world pixels. Views in `unity/Assets/Aphae/Game` read it and never drive it.
- The Studio and the gallery sets are Blender models in `unity/Assets/Resources/Gallery`. The test office, the UI and the effects are built from code at runtime. So are the characters, unless `Assets/Settings/VisualLibrary.asset` lists a model for them.
- A gallery room is playable when it has a data file in `unity/Assets/Aphae/Resources/Data/sets`. Without one it can only be looked at. The test office is playable too, but it is built in code and has no file there.
- Colours of things built from code come from `Game/Palette.cs`. The Studio's light colours are in `unity/Assets/Aphae/Resources/Data/sets/studio.json`, and the gallery's are in `Game/SetGallery.cs`.
- Shaders reach builds through `Assets/Settings/StyleAssets.asset`, never `Shader.Find`.
- Each system has a test file in `unity/Assets/Aphae/Tests/EditMode`. Play Mode tests are in `unity/Assets/Aphae/Tests/PlayMode`.
- `unity/Assets/Aphae/Resources/Data/dialogue.json` is generated from the Godot data. After editing `resources/dialogue/conversation.json`, run `python3 unity/Tools/extract_dialogue.py` (CI fails if they differ).
- Looks change shared render assets while playing, and `Editor/StyleStateGuard.cs` restores them. If a build complains, run `Aphae > Set Up 3D Project`.

When building gameplay, feel, audio, shell, or live features in the Unity project under `unity/`, load the `craft-game-floors` skill; if it isn't installed, ask the user whether to run `unity skill install <client>` (ask: never run it without a yes).

## Godot version (repo root)

Everything below is about the Godot version only.

### Project

Aphae — AI Agent Office Simulation. A top-down 2D pixel art game where AI agents with distinct personalities live together in an office. The player observes and rearranges the environment as emergent social behavior unfolds. Built with Godot 4.6 (GDScript) with bundled LLM (GDLlama) + Ollama fallback.

### Build & Development

- **Engine**: Godot 4.6 (GDScript)
- **LLM Backend**: Bundled (GDLlama GDExtension) → Ollama → heuristic fallback
- Open project in Godot editor: `godot --editor project.godot`
- Run from CLI: `godot --path /path/to/aphae`
- Parse check: `godot --headless -e --quit-after 5`
- Test suite and soak: see [Tests](#tests)
- Replay any run: every run prints `[seed] N`; pass `-- --seed=N`. A line-for-line replay also needs `--heuristic` and the engine flag `--fixed-fps 60`

### Architecture

#### Autoloads (27 singletons, load order matters)
- `EventBus` — Global signal bus (~40 signals)
- `TimeManager` — Game clock (1 real sec = 1 game minute at 1x), pause/1x/2x/3x
- `Config` — Constants (need decay rates, speeds, thresholds)
- `SettingsManager` — Persists user settings to `user://settings.cfg` (MUST load before LLMManager/AudioManager)
- `AgentManager` — Agent registry, round-robin think ticks, spawn/remove
- `LLMManager` — Backend abstraction: bundled (GDLlama) → Ollama → heuristic
- `GameManager` — Top-level game state, selected agent tracking
- `ConversationManager` — Active conversations, prevents double-booking
- `DramaDirector` — RimWorld-style storyteller pacing events for narrative satisfaction
- `EventManager` — Random/triggered life events with probabilities and cooldowns
- `ArcManager` — Multi-day personal storylines; a small state machine per agent from `resources/events/arcs.json`
- `GoalManager` — Turns `PersonalityProfile.goals` into pursued `GoalState`s with progress, deadlines, and resolution
- `SecretManager` — M7 secrets & lies: private truths denied on the floor, confided under trust, spread by the RumorMill, admitted to the camera
- `WhodunitDirector` — M5 mole cases: a hidden saboteur, evidence in memories, and the house-meeting vote that ends it
- `ImpactLog` — the "Because of you" log: producer interventions and the ripples attributed to them (view: narrative log's You tab)
- `SynergyManager` — object-to-object synergies: tag pairs within a radius form zones (use bonuses, passive auras, negative combos) from ~20 rules in `resources/synergies.json`
- `SaveManager` — Multi-slot (5) save system with `.bak` backup and corruption recovery
- `GroupManager` — Social group formation and rivalry tracking
- `Narrator` — Storyline tracking and narrative arc management
- `ConfessionalDirector` — Reality-TV confessional cam: first-person "talking head" quips reacting to drama (LLM + heuristic fallback), plus host day recaps
- `PlayerDirector` — Producer controls: nudge (refusable), interview, plant rumour
- `AudioManager` — 3 audio buses (Music/SFX/Ambient), crossfade, procedural fallback sounds
- `AchievementManager` — 39 achievements, persists to `user://achievements.json`, Steam sync
- `TutorialManager` — Contextual hints for new players
- `SteamManager` — GodotSteam wrapper (graceful no-op without Steam)
- `ProducerEconomy` — Seasons, episodes, the Influence balance, and the Catalog
- `AmbientMode` — Keeps the office living while the window is unfocused; builds the away digest

#### Key Directories
- `autoloads/` — Singleton scripts + LLM backend modules
- `scenes/agents/` — Agent scene, needs, brain, memory, relationships
- `scenes/objects/` — InteractableObject base + 9 object types
- `scenes/conversations/` — ConversationInstance (multi-turn LLM dialogues)
- `scenes/events/` — EventManager, EventDefinition
- `scenes/world/` — Office layout with navigation, day/night tinting
- `scenes/ui/` — HUD, main menu, settings, save picker, achievements, hints, toasts
- `scenes/main/` — Root game scene
- `scripts/enums/` — AgentState, NeedType, ActionType, LifeStage
- `scripts/data/` — MemoryEntry, PersonalityProfile, RelationshipEntry, HealthState
- `scripts/utils/` — SpriteFactory, Palette, PromptBuilder, AudioGenerator, EpisodeRecap, SimSeed (the run seed, applied in `EventBus._init`), SoakReport (repeat rate, conclusion rate, stance spread, fingerprint)
- `resources/` — Personalities (JSON), prompts (TXT), events (JSON), achievements (JSON)

#### Agent Systems
- **Needs**: energy, hunger, social, productivity, health — decay over game time
- **Brain**: LLM-powered with heuristic fallback (200+ diverse dialogue lines)
- **Memory**: Scored retrieval, emotional metadata, narrative threads, life summaries (max 300). Agents also remember their own confessionals as REFLECTIONs (`agent.gd::_on_confessional_recorded`), so what they said on camera feeds back into later decisions
- **Relationships**: Per-pair affinity/trust/familiarity/romantic_interest, personality compatibility
- **Secrets** (M7): ~35% of agents hold a private truth (`SecretManager`), backed by a protected `secret_<id>`-thread memory. They deny it in conversation (prompt `{secret_line}`), confide it only under trust, and the RumorMill spreads it from the confidant onward — three ears and it is exposed. The booth is the truth channel: admissions are player-only dramatic irony
- **Goals**: `personality.goals` prose becomes `GoalState`s (`GoalManager`). Kind is inferred from the text once; progress accrues only from real events (objects used, new conversation partners, confessions, days ended whole). Landing or losing one runs a `ConsequenceEngine` payload and clears the confessional's importance-6 bar
- **Health**: Aging through life stages (young→adult→senior→dying→dead), conditions, grief
- **Mood**: Visible emoji indicators (happy, tired, hungry, angry, sick, romantic)
- **State machine**: IDLE → DECIDING → WALKING → INTERACTING / TALKING → IDLE
- **Sprites**: 6-frame procedural pixel art (2 idle + 4 walk cycle)

#### Objects (113 placeable types)
13 bespoke scripts (desk, couch, coffee_machine, water_cooler, whiteboard, bookshelf, plant, radio, bed, karaoke_machine, arcade_cabinet, meditation_pod, aquarium) + **100 data-defined objects** in `resources/objects.json` across 8 categories (food, comfort, work, fun, decor, wellness, tech, weird). One generic class (`scenes/objects/data_object.gd`) serves the whole catalog; sprites come from `SpriteFactory.create_archetype_sprite` (9 parameterized archetypes + per-id seeded accents). `ObjectFactory.create(id)` prefers a bespoke script when one exists. Decor entries (occupants 0) are passive auras, never used directly. Heuristic brains use catalog objects via `_find_need_satisfying` — any nearby available object restoring the urgent need ≥5. Objects carry `tags`; `SynergyManager` matches tag pairs (bespoke tags live in its `BESPOKE_TAGS`) — rules match in file order, specific before generic.

#### Keyboard Shortcuts
Space=pause, 1/2/3=speed, Tab=god mode, F5=save, F9=load, F12=screenshot, L=narrative log, R=relationships, C=confessional cam, E=episode recap, Esc=close overlays

#### Save/Load
5 save slots at `user://saves/slot_N.json` with `.bak` backup. Auto-save every 5 game-days. Every episode wrap also banks a snapshot to `user://saves/history/slot_N_SxEy.json` (capped at 6 per slot; `SaveManager.list_snapshots`/`load_snapshot`, "Rewind..." in the load picker) — a season history beside the slot, which itself only holds the present. Legacy migration from single-file save. Save v4 adds confessionals, v6 goals, v7 secrets, v8 the mole case, v9 the impact log and the episode star; these restores sit outside the version gate, so older saves still load — a pre-v6 save simply has no goal block and agents re-derive theirs from personality on spawn.

#### Episode Recap
`EpisodeRecap` (`scripts/utils/`) assembles a shareable Markdown recap from Narrator storylines + ConfessionalDirector quips. Pure synchronous read — storylines already carry LLM summaries, so it needs no LLM call. Viewable with **E**, exports to `user://recaps/`, and shown on the game-over overlay.

#### Audio
Procedural fallback (AudioGenerator) when WAV/OGG files missing. File-based audio takes priority when present. Music crossfade between tracks.
