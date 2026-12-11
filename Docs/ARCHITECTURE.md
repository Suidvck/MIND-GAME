# MIND GAME — Technical Architecture Specification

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
| `MindGame.Gameplay` | `Assets/_Project/Scripts/Gameplay/` | Unity 3D Gameplay Dev | `MindGame.Core`, `Unity.InputSystem` |
| `MindGame.World` | `Assets/_Project/Scripts/World/` | Unity 3D World & Tech Art | `MindGame.Core` |
| `MindGame.UI` | `Assets/_Project/Scripts/UI/` | Unity 3D Systems & UI | `MindGame.Core`, `Unity.InputSystem` |
| `MindGame.Editor` | `Assets/_Project/Scripts/Editor/` | Lead + Specialists | `Core`, `Gameplay`, `World`, `UI`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.InputSystem` |
| `MindGame.Tests.EditMode` | `Assets/_Project/Tests/EditMode/` | QA + Gameplay Dev | `Core`, `Gameplay`, `World`, `UI`, `Editor`, NUnit, TestRunner |
| `MindGame.Tests.PlayMode` | `Assets/_Project/Tests/PlayMode/` | Brutal QA | `Core`, `Gameplay`, `World`, `UI`, NUnit, TestRunner |

---

## 3. Core Communication Contracts (`MindGame.Core`)
Cross-assembly code NEVER references concrete sibling classes. All interactions route through:
1. **`ServiceRegistry`:** Runtime lookup for `IGameSessionController`, `INpcActorController`, `INpcVisualController`, `IDoorController`, `ICombatVisualController`, `ICameraRigController`, `IAudioService`, `IBackroomCombatController`.
2. **`GameEvents`:** Strongly-typed static C# event bus (`OnPhaseChanged`, `OnZoneChanged`, `OnNpcSpawned`, `OnNpcStatsChanged`, `OnMindReadLogAdded`, `OnStealAttemptResolved`, `OnHeldShelfItemChanged`, `OnLureMenuRequested`, `OnLureMenuClosed`, `OnLureResolved`, `OnCombatStateUpdated`, `OnCombatBannerMessage`, `OnGameEnded`).
3. **`ScriptableObject` Data Pipeline:** `NpcQueueConfigSO` (`Assets/_Project/Data/Config/NpcQueueConfig.asset`) -> `NpcProfileSO[]` (`Assets/_Project/Data/NPCs/NPC_*.asset`), plus `CombatConfigSO` (`Assets/_Project/Data/Config/CombatConfig.asset`), with `DefaultSampleNpcFactory` runtime fallback.

---

## 4. 3D Coordinate & Scene Layout Contract (`MindGame.unity`)
Right-handed Unity world space (`+Y` Up, `1 unit = 1 meter`).

| Element | World Position `(X, Y, Z)` | Dimensions / Bounds / Notes |
|---|---|---|
| **Checkpoint Floor** | `(0.0, -0.1, 0.0)` | Cube `(14.0, 0.2, 10.0)` -> Top surface `Y = 0.0`, spans `X: [-7, +7], Z: [-5, +5]` |
| **Player Checkpoint Station** | `(0.0, 0.0, -1.6)` | Guard standing behind desk facing `+Z` |
| **Checkpoint Desk** | `(-0.40, 0.50, 0.00)` | Cube `(2.10, 1.00, 1.00)` (spans `X: -1.45..+0.65`) |
| **NPC Spawn Marker** | `(-6.0, 0.0, 1.65)` | Entry point on left side of Checkpoint |
| **NPC Desk Marker** | `(0.0, 0.0, 1.35)` | Active interrogation spot facing `-Z` toward Player |
| **NPC Exit Marker** | `(6.0, 0.0, 1.65)` | Approved border exit on right side |
| **Prop Shelf Base** | `(1.15, 0.60, 0.35)` | Cube `(1.00, 1.20, 0.55)` -> Top surface `Y = 1.20` (spans `X: +0.65..+1.65`) |
| **Shelf Item: Coffee** | `(0.85, 1.34, 0.35)` | Cylinder/Cup placeholder + Collider (`CheckpointShelfItem`), unobstructed in 16:9 viewport |
| **Shelf Item: Cigarette** | `(1.15, 1.28, 0.35)` | Box pack placeholder + Collider (`CheckpointShelfItem`), unobstructed in 16:9 viewport |
| **Shelf Item: Newspaper** | `(1.45, 1.24, 0.35)` | Flat sheet box placeholder + Collider (`CheckpointShelfItem`), unobstructed in 16:9 viewport |
| **Zone Divider Wall** | `(7.0, 1.5, ...)` | Wall panels at `X = 7.0` leaving doorway opening (`Z: -1.2 .. +0.4`, height `2.5m`) |
| **Lockable Door** | `(7.0, 1.25, -0.4)` | Steel door slab `(0.25, 2.5, 1.6)` + Red/Green Lock Indicator Lamp (`LockableDoorController`) |
| **Backroom Floor** | `(13.0, -0.1, 0.0)` | Cube `(12.0, 0.2, 10.0)` -> Top surface `Y = 0.0`, spans `X: [7, 19], Z: [-5, +5]` |
| **Backroom Arena Bounds** | `X: [8.0, 18.0], Z: [-4.0, 4.0]` | Enclosed by outer Backroom walls (Top-front wall open/low enough for camera clarity) |
| **Backroom Player Spawn** | `(10.5, 0.0, 0.0)` | Facing `+X` toward Enemy |
| **Backroom Enemy Spawn** | `(14.5, 0.0, 0.0)` | Facing `-X` toward Player |
| **CameraAnchor_Checkpoint** | `(0.0, 2.15, -3.55)` | Rotation `(14, 0, 0)`, FOV `50` |
| **CameraAnchor_Backroom** | `(13.0, 5.20, -6.20)` | Rotation `(36, 0, 0)`, FOV `48` |

---

## 5. Scene Hierarchy & Editor Builder Contract
Root hierarchy in `Assets/_Project/Scenes/MindGame.unity`:
1. `[Systems]` — `GameSessionController`, `StealMindReadController`, `ManipulationController`, `DecisionLureController`, `BackroomCombatController`, `CheckpointInputInteractor`, `PlaceholderAudioService`
2. `Main Camera` — `CameraRigController`, `UniversalAdditionalCameraData`
3. `[World_Checkpoint]` — `ZoneLightingController`, Floor, Desk, Walls, Shelf + 3 `CheckpointShelfItem`s, `NpcActor` (`NpcActorController`, `NpcVisualRig`), Spawn/Desk/Exit markers, `CameraAnchor_Checkpoint`
4. `[World_Door]` — Divider wall panels, `LockableDoorController` + lock indicator lamp
5. `[World_Backroom]` — Floor, Back/Side/Low-Front Walls, Overhead SpotLight, `PlayerCombatant`, `EnemyCombatant`, `CombatVisualRig`, `BackroomPlayerSpawn`, `BackroomEnemySpawn`, `CameraAnchor_Backroom`
6. `[UI_Canvas]` — `Canvas` (`1920×1080` Scale With Screen Size, `ScreenMatchMode.Expand`, edge/stretch anchors for `16:9`/`16:10`/`4:3`/`21:9`), `MindGameHUDController`, `MindReadLogPanel`, `LureBaitModalView`, `CombatHUDView`, `EndStateOverlayView`, `EventSystem` (`InputSystemUIInputModule`)

### Editor Builder Entry Points
1. `MindGame.Editor.PrototypeAssetGenerator.GenerateDefaultAssets()` — Creates `NPC_Civilian_Ivan.asset`, `NPC_Spy_Viktor.asset`, `NpcQueueConfig.asset`, `CombatConfig.asset`.
2. `MindGame.Editor.WorldSceneBuilder.BuildWorldIntoActiveScene()` — Builds placeholder 3D scene, URP materials, lighting, and wires all Gameplay/World components.
3. `MindGame.Editor.UISceneBuilder.BuildUIIntoActiveScene()` — Builds uGUI Canvas, EventSystem, `PlaceholderAudioService`, and wires all UI views.
4. `MindGame.Editor.PrototypeMasterBuilder.RebuildPrototypeAll()` — Orchestrates AssetGen -> New Scene -> WorldSceneBuilder -> UISceneBuilder -> Saves `Assets/_Project/Scenes/MindGame.unity` -> Registers at `EditorBuildSettings` index `0`.
5. `MindGame.Editor.MindGameBuildPipeline.BuildWindows64()` — Builds `Builds/Windows64/MIND-GAME.exe`.

---

## 6. Performance & Brutal QA Gate Budgets
- **Frame Rate:** ≥ 60 FPS @ `1920×1080`
- **Draw Calls / Batches:** ≤ 80 in `MindGame.unity`
- **Triangle Count:** ≤ 15,000 tris total
- **Per-Frame GC:** **0 bytes/frame** heap allocation inside `Update()`, `FixedUpdate()`, and `LateUpdate()`
- **Hygiene:** 0 compiler errors, 0 warnings in `Assets/_Project/`, 0 missing scripts, 0 null inspector references, 0 magenta/non-URP shaders, 100% EditMode & PlayMode tests PASS, clean `StandaloneWindows64` build.
