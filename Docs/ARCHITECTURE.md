# MIND GAME — Technical Architecture Specification (v4: Walk-Along Escort, Post-Pluck Turnaround, Staring Suspicion, Dossier Verdicts & Fake Intel)

## 1. Engine & Toolchain
- **Unity Version:** `6000.3.29f1`
- **Render Pipeline:** Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.3.0`)
- **Input System:** `com.unity.inputsystem` `1.20.1` (`activeInputHandler = 2` Both)
- **UI Typography:** Built-in `UnityEngine.UI` with `LegacyRuntime.ttf` (zero TMP Essentials dependency)
- **Shaders:** `Universal Render Pipeline/Lit` only (zero `Standard` or legacy shaders)
- **Target Build:** `StandaloneWindows64` (`Builds/Windows64/MIND-GAME.exe`, `1920×1080` default)

---

## 2. Assembly Definition (`.asmdef`) Dependency Graph

Strict one-way DAG prevents circular dependencies and enforces ownership:

```
         [MindGame.Tests.EditMode]        [MindGame.Tests.PlayMode]
                    \                                /
                     v                              v
                     [MindGame.Editor] (Editor only)
                    /        |        \
                   v         v         v
     [MindGame.Gameplay] [MindGame.World] [MindGame.UI]
                    \        |        /
                     v       v       v
                      [MindGame.Core]   <-- Zero project refs
```

| Assembly | Path | Owner | References |
|---|---|---|---|
| `MindGame.Core` | `Assets/_Project/Scripts/Core/` | Unity 3D Architect | None (Pure C# + UnityEngine) |
| `MindGame.Gameplay` | `Assets/_Project/Scripts/Gameplay/` | Unity 3D Gameplay Dev | `MindGame.Core`, `Unity.InputSystem`, `UnityEngine.UI` |
| `MindGame.World` | `Assets/_Project/Scripts/World/` | Unity 3D World & Tech Art | `MindGame.Core` |
| `MindGame.UI` | `Assets/_Project/Scripts/UI/` | Unity 3D Systems & UI | `MindGame.Core`, `Unity.InputSystem` |
| `MindGame.Editor` | `Assets/_Project/Scripts/Editor/` | Lead + Specialists | `Core`, `Gameplay`, `World`, `UI`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.InputSystem` |
| `MindGame.Tests.EditMode` | `Assets/_Project/Tests/EditMode/` | QA + Gameplay Dev | `Core`, `Gameplay`, `World`, `UI`, `Editor`, NUnit, TestRunner |
| `MindGame.Tests.PlayMode` | `Assets/_Project/Tests/PlayMode/` | Brutal QA | `Core`, `Gameplay`, `World`, `UI`, NUnit, TestRunner |

---

## 3. Core Communication Contracts (`MindGame.Core`)

Cross-assembly code NEVER references concrete sibling classes. All interactions route through:

1. **`ServiceRegistry`:**
   - **v3 Campaign & Town Contracts:** `ICampaignFlowController`, `ICinematicCameraController`, `ITownSessionController`, `ITownPlayerController`, `ITownCameraController`, `IDoorController`, `ICombatVisualController`, `IAudioService`, `IBackroomCombatController`.
   - **Legacy v1 Compatibility Contracts (preserved additive):** `IGameSessionController`, `INpcActorController`, `INpcVisualController`, `ICameraRigController`.
2. **`GameEvents`:**
   - **v4 Walk-Along Escort, Scrutiny, Casual Bluff & Fake Intel Events:** `OnEscortStatusChanged` (`EscortStatusSnapshot`), `OnPostPluckScrutinyUpdated` (`PostPluckScrutinySnapshot`), `OnPlayerActCasualChanged` (`bool`), `OnFakeIntelStageUpdated` (`FakeIntelStageSnapshot`), `OnIntelVerdictTagged` (`string npcId, IntelVerdictTag verdict`).
   - **v4 Enums & Phases:** `GamePhase.PlantingFakeIntel` (14), `NpcBehaviorState.PostPluckScrutiny` (8), `InteractableKind.FakeIntelDeadDrop` (5), `IntelVerdictTag` (`Unverified`/`Real`/`Fake`), and `AudioCueType` cues `NpcStartledTurn` (24), `ActCasual` (25), `BluffSuccess` (26), `FakeIntelSent` (27) — total **28 synthesized PCM cues**.
   - **v3 Campaign & UI Events:** `OnChapterStarted`, `OnCutsceneUpdated`, `OnMenuStateChanged`, `OnPlayerCrouchChanged`.
   - **v2 Town Events:** `OnMissionStatusChanged`, `OnInteractionPromptChanged`, `OnWhisperMessage`, `OnDialogueOverlayUpdated`, `OnTownNpcUpdated`, `OnStealthActionResolved`, `OnIntelDossierToggleRequested`, plus shared `OnPhaseChanged`, `OnZoneChanged`, `OnMindReadLogAdded`, `OnCombatStateUpdated`, `OnCombatBannerMessage`, `OnGameEnded`.
   - **Legacy v1 Events (preserved additive):** `OnNpcSpawned`, `OnNpcStatsChanged`, `OnStealAttemptResolved`, `OnHeldShelfItemChanged`, `OnLureMenuRequested`, `OnLureMenuClosed`, `OnLureResolved`.
3. **`ScriptableObject` Data Pipeline:**
   - `ChapterCatalogSO` (`Assets/_Project/Data/Config/ChapterCatalog.asset`) -> 3 `ChapterDefinitionData` entries (`ch1_foundry_whisper`, `ch2_winter_courier`, `ch3_berlin_wire`) with `CutsceneBeatData[4]` arrays.
   - `TownDistrictConfigSO` (`NpcQueueConfigSO` at `Assets/_Project/Data/Config/TownDistrictConfig.asset`) -> **6 `NpcProfileSO` assets** (`Ivan`, `Nadia`, `Viktor`, `Boris`, `Elena`, `Dmitri`), wider vision tuning (`10.5m` / `68°`), suspicion decay (`delay = 4.0s`, `rate = 2.5/s`, `floor = 0`), walk-along escort tuning (`npcWalkToAlleySpeed = 3.8`, `escortFollowStopDistance = 1.75`, `escortMaxSeparationDistance = 5.5`, `escortBaseSuspicionRatePerSec = 2.8`, `escortSuspicionAccelPerSec = 0.45`, `escortSeparatedSuspicionMultiplier = 1.85`, `alleyEntryPlayerX = 13.8`, `alleyEntryNpcX = 13.6`), staring suspicion (`stareDetectionRange = 7.5`, `stareGraceSeconds = 2.2`, `stareSuspicionRatePerSec = 5.0`, `stareCrouchMultiplier = 1.6`), and post-pluck turnaround / Act Casual (`postPluckScrutinyDuration = 3.2`, `actCasualReactionGraceSeconds = 1.1`, `postPluckFailSuspicionRatePerSec = 22.0`, `playerCasualWalkSpeed = 2.0`).
   - `CombatConfigSO` (`Assets/_Project/Data/Config/CombatConfig.asset`) containing Backroom + Back Alley arena bounds.
   - Legacy `NpcQueueConfig.asset` (`[Ivan, Viktor]`, `suspicionDecayRatePerSecond = 0`, `stareSuspicionRatePerSec = 0`) preserved for v1 compatibility tests.

### Art & Procedural UI Asset Pipeline
- **Procedural UI Sprites (Auto-Generated):** `Assets/_Project/Art/UI/Procedural/` (9-sliced obsidian-glass frame, radial atmospheric vignette, linear dark gradients, brass accent bar, keycap slot sprite) built automatically by `UISceneBuilder`.
- **Optional Drop-In AI Artwork Hook:** `Assets/_Project/Resources/Art/...` (loaded once via `Resources.Load<Texture2D>(path)` in `Awake`/`Start`, zero runtime `Update` allocations, graceful procedural Noir fallback when absent). Exact paths and AI prompts live in `Docs/AI_ART_PROMPTS.md`.

---

## 4. 3D Coordinate & Scene Layout Contract (`MindGame.unity`)

Right-handed Unity world space (`+Y` Up, `1 unit = 1 meter`).

### 4.1 Town District (`GameZone.TownDistrict`)
| Element | World Position `(X, Y, Z)` | Dimensions / Bounds / Notes |
|---|---|---|
| **Town Ground** | `(-1.0, -0.1, 0.0)` | Cube `(28.0, 0.2, 30.0)` -> Top surface `Y = 0.0`, walkable plaza `X: [-13.8, +11.8], Z: [-13.8, +13.8]` |
| **Player Spawn (South Gate)** | `(0.0, 0.0, -11.5)` | Facing `+Z` (`yaw = 0°`) toward Central Fountain |
| **Central Fountain** | `(0.0, 0.0, 0.0)` | Basin `(3.4, 0.65, 3.4)` + water surface + central pillar; collision obstacle radius `2.2m` |
| **West Kafe Zarya Facade** | `(-14.2, 2.0, 0.5)` | Building facade at `X = -14.2` |
| **Cafe Counter & Coffee Prop** | Counter `(-10.5, 0.55, 0.5)` | `TownProp_Coffee` at `(-10.0, 1.18, 0.5)`; 2 tables `(-8.5, 0, -2.0)` & `(-8.5, 0, 3.0)` |
| **North Newsstand & Newspaper Prop** | Booth `(0.0, 1.2, 12.2)` | `TownProp_Newspaper` at `(0.0, 1.14, 10.4)`; benches `(-5.0, 0, 9.5)` & `(5.0, 0, 9.5)` |
| **SW Tobacco Kiosk & Cigarette Prop** | Booth `(-10.5, 1.1, -10.5)` | `TownProp_Cigarette` at `(-8.3, 1.15, -9.8)` |
| **East Divider & Lockable Iron Gate** | Wall `X = 13.0` | Gap `Z: [-1.4, +1.4]`; `LockableDoorController` at `(13.0, 1.4, 0.0)`; Lamp `(13.0, 3.15, 0.0)`; `EscortGateBeacon` at local `(0, 3.65, 0)` (active only during `LureLeadingToAlley`) |
| **Back Alley Ground & Arena** | Ground `(19.0, -0.1, 0.0)` | Bounds `X: [14.0, 24.0], Z: [-4.2, +4.2]`; Player `(16.2,0,0)`, Enemy `(21.2,0,0)`, Cam `(19.0,5.4,-7.2)` |
| **Back Alley Dead-Drop Crate** | `(23.0, 0.0, 2.8)` | `AlleyDeadDropBox` (`AlleyDeadDropVisual`, non-`TownPropInteractable`) clear of `Z = 0` lane; illuminates only in `GamePhase.PlantingFakeIntel` |

### 4.2 Six Simultaneous Resident Spawn & Patrol Coordinates
| Resident | Coat Color | Spawn `(X, Y, Z)` / Yaw | Patrol Waypoints `(X, Y, Z)` |
|---|---|---|---|
| **Ivan Petrov** (`Civilian`) | `#4A6B8A` | `(-7.2, 0.0, 1.2)` / `90°` | `(-7.2,0,1.2) -> (-6.5,0,-2.2) -> (-7.8,0,3.2)` |
| **Nadia Morozova** (`Civilian`) | `#3E6254` | `(1.8, 0.0, 8.2)` / `180°` | `(1.8,0,8.2) -> (-3.6,0,8.6) -> (4.5,0,8.4)` |
| **Viktor Volkov** (`Spy Ch1 / Civ Ch2`) | `#5A2D32` | `(5.8, 0.0, 0.5)` / `-135°` | `(5.8,0,0.5) -> (3.8,0,-4.0) -> (8.2,0,2.8)` |
| **Boris Kalinin** (`Civilian`) | `#5E4B3C` | `(4.5, 0.0, -8.5)` / `-45°` | `(4.5,0,-8.5) -> (9.2,0,-6.5) -> (2.2,0,-6.0)` |
| **Elena Krylova** (`Civ Ch1 / Spy Ch2`) | `#4F3148` | `(8.6, 0.0, 7.4)` / `-145°` | `(8.6,0,7.4) -> (5.2,0,5.2) -> (10.2,0,4.2)` |
| **Dmitri Sokolov** (`Civilian`) | `#2F3E4E` | `(-4.8, 0.0, -7.8)` / `35°` | `(-4.8,0,-7.8) -> (-7.0,0,-5.5) -> (-2.4,0,-9.2)` |

---

## 5. Scene Hierarchy & Editor Builder Contract

Root hierarchy in `Assets/_Project/Scenes/MindGame.unity`:
1. `[Systems]` — `TownMissionSessionController`, `TownInteractionController`, `StealthExtractionController`, `CutsceneDirectorController`, `BackroomCombatController`, `PlaceholderAudioService`
2. `Main Camera` — `TownCameraController`, `UniversalAdditionalCameraData`
3. `[World_Town]` — `TownLightingController`, Plaza geometry, Kafe Zarya (+ Coffee), Newsstand (+ Newspaper), Tobacco Kiosk (+ Cigarette), `TownPlayer` (`TownPlayerController` + `PlayerVisualRig`), **6 Residents** (`NPC_Ivan`, `NPC_Nadia`, `NPC_Viktor`, `NPC_Boris`, `NPC_Elena`, `NPC_Dmitri`), `PlayerSpawn`
4. `[World_Door]` — East Divider Wall panels, `LockableDoorController` + Gate Lock Indicator Lamp + `EscortGateBeacon` (inactive by default)
5. `[World_BackAlley]` — Alley Ground, Alley Walls, Overhead SpotLight, `AlleyDeadDropBox` (`AlleyDeadDropVisual`), `PlayerCombatant`, `EnemyCombatant`, `CombatVisualRig`, `AlleyPlayerSpawn`, `AlleyEnemySpawn`, `CameraAnchor_Alley`
6. `[UI_Canvas]` — AAA Noir Canvas (`1920×1080` `ScreenMatchMode.Expand`, `< 10%` exploration HUD footprint), `MainMenuView`, `ChapterSelectView`, `IntroCutsceneView`, `MinimalTownHudController` (with Top-Center phase-exclusive `EscortStatusPanel`, `ScrutinyPromptPanel`, `FakeIntelPanel` at anchor `(0.5, 1.0)`, `(0, -16)`, `620×86`, inactive by default — `72px` clear of `MissionBriefBar` across all 4 resolutions), `DialogueInteractionView`, `IntelNotesOverlayView` (with per-resident `REAL`/`FAKE` stamp controls), `CombatHUDView`, `EndStateOverlayView`, `EventSystem` (`InputSystemUIInputModule`), `PlaceholderAudioService` (**28 synthesized PCM cues**)

---

## 6. Performance, Ultra-Minimal UI & Brutal QA Gate Budgets
- **Frame Rate:** `>= 60 FPS @ 1920×1080`
- **Draw Calls / Renderers:** `<= 180` in `MindGame.unity`
- **Triangle Count:** `<= 30,000` tris total
- **Unique World Materials:** `<= 40`, strictly `Universal Render Pipeline/Lit` (0 non-URP/magenta materials), max **1 active directional shadow caster**
- **Per-Frame GC:** **0 bytes/frame** heap allocation inside all `Update()`, `FixedUpdate()`, `LateUpdate()`, and hot tick methods
- **Minimal UI & AAA Layout Gate:** Active exploration HUD area during `TownExploration` MUST be **`< 10%`** of `1920×1080`; all 7 overlay/menu/combat/cutscene views cleanly managed by phase; `0` clipping and `0` overlap across `1920×1080`, `1920×1200`, `1280×960`, `2560×1080`; `LegacyRuntime.ttf` only (`0` TMP)
- **Hygiene:** `0` compiler errors, `0` warnings in `Assets/_Project/`, `0` missing scripts, `0` null serialized references, `100%` EditMode & PlayMode tests PASS, clean `StandaloneWindows64` build.

---

## 7. v5 Theft QTE & Police Pursuit Contracts

### Core ownership
- `TownMissionSessionController` is the authority for the active theft QTE, civilian reports, pursuit state, successful-escape count, and mission end. UI and world visuals are projections of snapshots/events and must not own or mutate those rules.
- Add additive core contracts: `GamePhase.TheftQuickTimeEvent` and `GamePhase.PolicePursuit`; `GameEndReason.MissionFailed`; immutable `TheftQteSnapshot` (active target/action, current beat, expected Input System action, remaining time, result) and `PolicePursuitSnapshot` (active, source resident, officer positions/pressure, escape progress, successful escapes used, escape limit).
- Publish `OnTheftQteUpdated` and `OnPolicePursuitUpdated`; clear both listeners in `GameEvents.ClearAllListeners`. Existing consumers must retain current behavior when the snapshots are inactive.
- Reset the successful-escape counter only when a new mission/chapter session starts or a mission is explicitly restarted. Do not reset it on QTE completion, pause, escape, or ordinary return to exploration.

### Gameplay invariants
- A pickpocket QTE has 3 beats, each with an 0.8 second deadline. Freeze movement, target patrol, and other actions during it; pause deadlines while paused. Success awards one already-authorized pickpocket tier exactly once. Failure awards nothing and reports detection by the source NPC.
- Spy detection resolves directly to `GameEndReason.MissionFailed`, regardless of remaining escapes. Civilian detection starts pursuit while `successfulEscapes < 3`; a fourth report after three successful escapes resolves directly to `MissionFailed`.
- A pursuit escape requires remaining outside all officer detection ranges and lines of sight continuously for 6 seconds. A successful escape increments the counter exactly once, clears only transient pursuit/detection state, preserves mission clues and verdicts, and returns to `TownExploration` at the player's current location.
- Being caught during an active police pursuit resolves to `MissionFailed`. Pause freezes pursuit simulation and escape progress. Menu, cutscene, win, loss, and chapter reset must clean up pursuit actors and QTE state.
- Police visuals may use lightweight procedural characters and existing scene materials; do not exceed current renderer, triangle, material, shadow, or zero-hot-loop-allocation budgets.

### UI and validation
- `TheftQteView` and `PolicePursuitView` subscribe to core events only; all user-facing copy is Thai. Prompts show Input System's effective binding rather than hard-coded keys.
- Communicate the three-escape allowance, remaining count, and escape progress with text and non-color cues. QTE and pursuit overlays must hide correctly on pause, end state, chapter change, and scene rebuild.
- QA must cover correct/incorrect/timeout QTE beats, exactly-once reward, spy-vs-civilian branching, three successful escapes, fourth-report failure, police arrest, pause/resume, reset/cleanup, UI layout, Thai glyph rendering, zero missing references, and build/play verification.
