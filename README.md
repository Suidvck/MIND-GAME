# MIND GAME — 3-Day Jam Prototype (Unity 3D)

Cold War counter-intelligence 3D prototype combining mind-reading investigation, social manipulation, and 1v1 close-quarters combat in a single two-zone scene (`Checkpoint` + `Backroom`).

---

## 1. Tech Stack & Placeholder Constraints

- **Engine:** Unity `6000.3.29f1` (URP `17.3.0`)
- **Language & Input:** C#, Unity Input System (`com.unity.inputsystem`, `activeInputHandler = 2`)
- **Target Platform:** `StandaloneWindows64` (`Builds/Windows64/MIND-GAME.exe`, `1920x1080` default)
- **Visuals:** Placeholder 3D primitives (cubes, capsules, cylinders, planes) with 29 solid-color `Universal Render Pipeline/Lit` materials (zero custom art, textures, or skeletal animations)
- **UI & Audio:** Built-in uGUI (`UnityEngine.UI.Text` + `LegacyRuntime.ttf`, zero TextMeshPro) and runtime procedural PCM audio tones (`PlaceholderAudioService`)

---

## 2. Project & Assembly Folder Structure

```text
MIND-GAME/
├── Assets/_Project/
│   ├── Data/
│   │   ├── Config/
│   │   │   ├── CombatConfig.asset               # Arena bounds, player/enemy combat & Tier 3 buff tuning
│   │   │   └── NpcQueueConfig.asset             # NPC queue order, attention timings, trust/suspicion deltas
│   │   └── NPCs/
│   │       ├── NPC_Civilian_Ivan.asset          # Sample NPC #1 (Civilian)
│   │       └── NPC_Spy_Viktor.asset             # Sample NPC #2 (Spy)
│   ├── Materials/                               # 29 URP Lit placeholder materials
│   ├── Scenes/
│   │   └── MindGame.unity                       # Single playable scene (Checkpoint + Backroom)
│   ├── Scripts/
│   │   ├── Core/                                # MindGame.Core.asmdef (Contracts, SOs, Events, Registry)
│   │   │   ├── CombatConfigSO.cs
│   │   │   ├── DataModels.cs
│   │   │   ├── DefaultSampleNpcFactory.cs
│   │   │   ├── Enums.cs
│   │   │   ├── GameEvents.cs
│   │   │   ├── Interfaces.cs
│   │   │   ├── NpcProfileSO.cs
│   │   │   ├── NpcQueueConfigSO.cs
│   │   │   └── ServiceRegistry.cs
│   │   ├── Gameplay/                            # MindGame.Gameplay.asmdef (Core Loop, AI, Combat, Input)
│   │   │   ├── BackroomCombatController.cs
│   │   │   ├── CameraRigController.cs
│   │   │   ├── CheckpointInputInteractor.cs
│   │   │   ├── DecisionLureController.cs
│   │   │   ├── EnemyCombatant.cs
│   │   │   ├── GameSessionController.cs
│   │   │   ├── ManipulationController.cs
│   │   │   ├── NpcActorController.cs
│   │   │   ├── PlayerCombatant.cs
│   │   │   └── StealMindReadController.cs
│   │   ├── World/                               # MindGame.World.asmdef (3D Rigs, Door, Shelf, Lighting)
│   │   │   ├── CheckpointShelfItem.cs
│   │   │   ├── CombatVisualRig.cs
│   │   │   ├── LockableDoorController.cs
│   │   │   ├── NpcVisualRig.cs
│   │   │   └── ZoneLightingController.cs
│   │   ├── UI/                                  # MindGame.UI.asmdef (uGUI HUD, Modals, Procedural Audio)
│   │   │   ├── CombatHUDView.cs
│   │   │   ├── EndStateOverlayView.cs
│   │   │   ├── LureBaitModalView.cs
│   │   │   ├── MindGameHUDController.cs
│   │   │   ├── MindReadLogPanel.cs
│   │   │   ├── ParryBlockButtonHandler.cs
│   │   │   └── PlaceholderAudioService.cs
│   │   └── Editor/                              # MindGame.Editor.asmdef (Builders & Build Pipeline)
│   │       ├── MindGameBuildPipeline.cs
│   │       ├── PrototypeAssetGenerator.cs
│   │       ├── PrototypeMasterBuilder.cs
│   │       ├── UISceneBuilder.cs
│   │       └── WorldSceneBuilder.cs
│   └── Tests/
│       ├── EditMode/                            # MindGame.Tests.EditMode.asmdef
│       │   ├── BrutalQASceneAuditTests.cs
│       │   └── CoreRulesEditModeTests.cs
│       └── PlayMode/                            # MindGame.Tests.PlayMode.asmdef
│           └── FullCoreLoopPlayModeTests.cs
├── Builds/Windows64/
│   └── MIND-GAME.exe                            # Standalone Windows 64-bit build
└── Docs/
    ├── ARCHITECTURE.md                          # Assembly DAG, scene coordinates, budgets
    └── GDD.md                                   # Complete game design & tuning specification
```

### Assembly Dependency Graph (Strict One-Way DAG)

- `MindGame.Core` has zero project assembly dependencies.
- `MindGame.Gameplay`, `MindGame.World`, and `MindGame.UI` reference only `MindGame.Core` (plus Unity Input/UI modules) and communicate exclusively via `ServiceRegistry` interfaces and `GameEvents`.
- `MindGame.Editor` and test assemblies sit above runtime layers for scene generation, automated audits, and builds.

---

## 3. Core Systems & Sample NPCs

### Core Systems Implemented

1. **NPC & Data System (`MindGame.Core` / `NpcActorController`):**
   - `NpcProfileSO` + `NpcQueueConfigSO` (`DefaultSampleNpcFactory` runtime fallback).
   - Tracks `Suspicion` (`0–100`), `Trust` (`0–100`), and `AttentionState` (`LookingAtPlayer`, `LookingAway`, `Distracted`).
2. **Steal & Mind-Read (`StealMindReadController` / `MindReadLogPanel`):**
   - Succeeds when `LookingAway` or `Distracted`; fails and spikes `Suspicion` (`+25` / `+30` / `+35`) when `LookingAtPlayer`.
   - Tier 1 requires `Trust >= 0`; Tier 2 requires `Trust >= 30` or `Distracted`; Tier 3 requires `Trust >= 60` or (`Distracted` and `Trust >= 40`).
   - Extracted quotes appear in the scrollable `MIND-READ & INTEL LOG` UI.
3. **Manipulation / Build Trust (`ManipulationController` / `CheckpointShelfItem`):**
   - Pick `Coffee`, `Cigarette`, or `Newspaper` from the 3D shelf (or use HUD give buttons).
   - Matching the NPC's craving drops `Suspicion -20`, boosts `Trust +35`, and forces `Distracted` for `7.0s`. Wrong items add `Suspicion +10`.
4. **Decision & Lure (`DecisionLureController` / `LockableDoorController` / `LureBaitModalView`):**
   - **Approve (Let Pass):** Approving a `Civilian` exits them and spawns the next NPC; approving a `Spy` causes immediate `SpyAllowedToPass` loss.
   - **Lure to Backroom:** Opens a 3-option interrogation bait modal. Matching bait unlocks/opens the steel door, moves Player and NPC into the Backroom, locks the door, transitions the camera, and starts combat. Wrong bait adds `Suspicion +30`.
5. **Backroom 1v1 Combat (`BackroomCombatController` / `PlayerCombatant` / `EnemyCombatant` / `CombatVisualRig` / `CombatHUDView`):**
   - Arena bounds `X: [8.0, 18.0]`, `Z: [-4.0, 4.0]`.
   - `Light Attack` (`16` dmg), `Heavy Attack` (`32` dmg), `Parry / Block` (`0.28s` Perfect Parry negates damage + `1.6s` Stagger at `1.5x` incoming damage; held Block reduces damage by `75%`).
   - **Tier 3 Mind-Read Buff:** Extends enemy telegraph by `+0.45s` (`0.55s -> 1.00s`), doubles directional telegraph scale (`2.0x`) with cyan/yellow warning, and deals `2.0x` damage on your first landed hit.
6. **Game State & Win/Lose Conditions (`GameSessionController` / `EndStateOverlayView`):**
   - **Win (`AllThreatsNeutralized`):** Approve all Civilians and defeat all Spies in the Backroom.
   - **Lose:** `KilledCivilian`, `PublicCombatViolation`, `SpyAllowedToPass`, `SuspicionMaxed` (`Suspicion >= 100`), `PlayerDefeated` (`Player HP <= 0`).

### Hardcoded Sample NPCs (Queue Order)

| # | Name | Role | Cover Story | Initial Stats | Craving | Stealable Tiers (1 / 2 / 3) | Matching Lure Bait |
|---|---|---|---|---|---|---|---|
| 1 | **Ivan Petrov** | `Civilian` | `Turbine Mechanic — Sector 4` | Suspicion `10`, Trust `15` | `Coffee` | **T1:** `Frostbitten Thermos Lid`<br>**T2:** `Folded Family Photo`<br>**T3:** `Heavy Steel Wrench` (`Left`, `Clumsy Left Wrench Swing`) | `"Your Sector 4 factory pass has a discrepancy — step into the backroom."` |
| 2 | **Viktor Volkov** | `Spy` | `Envoy — Ministry of Timber` | Suspicion `20`, Trust `10` | `Cigarette` | **T1:** `Empty Matchbook`<br>**T2:** `Ciphered Microfilm Tin`<br>**T3:** `Hidden Boot Sheath` (`Right`, `Right-Side Boot Knife`) | `"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."` |

---

## 4. Setup & Full Core Loop Testing Guide

### Quick Play (Standalone Windows Build)

Run `Builds\Windows64\MIND-GAME.exe` directly (default `1920x1080`).

### Unity Editor Setup

1. Open `C:\Users\Administrator\OpenBot\Shared\MIND-GAME` in **Unity `6000.3.29f1`**.
2. Open `Assets/_Project/Scenes/MindGame.unity` (registered as `EditorBuildSettings` index `0`).
3. Optional one-click editor utilities in the top menu bar:
   - **`MindGame > Rebuild Prototype Scene`** — Regenerates ScriptableObject assets, 3D world, URP materials, uGUI Canvas, audio service, and audits the scene.
   - **`MindGame > Generate Default Data Assets`** — Recreates `NPC_Civilian_Ivan.asset`, `NPC_Spy_Viktor.asset`, `NpcQueueConfig.asset`, and `CombatConfig.asset`.
   - **`MindGame > Build Windows64`** — Builds `Builds/Windows64/MIND-GAME.exe` using `BuildOptions.StrictMode`.
4. Press **Play**.

### Controls

- **Checkpoint Zone:**
  - Click a 3D item on the prop shelf (`Coffee`, `Cigarette`, `Newspaper`) -> click **`Give Held Shelf Item`** (or use **`Give Coffee`**, **`Give Cigarette`**, **`Give Newspaper`** directly).
  - Click **`Steal Tier 1 (Surface)`**, **`Steal Tier 2 (Personal)`**, or **`Steal Tier 3 (Core)`** when ready.
  - Click **`Approve (Let Pass)`**, **`Lure to Backroom`**, or **`Attack Here (Public Risk)`** (or press `J` / `K`).
- **Backroom Zone (1v1 Combat):**
  - Move: `WASD` or Arrow Keys
  - Light Attack: `J`, Left Mouse Button, or **`Light Attack (J)`**
  - Heavy Attack: `K`, Right Mouse Button, or **`Heavy Attack (K)`**
  - Parry / Block: `Space`, `Left Shift`, or **`Parry / Block (Space)`** (tap within `0.28s` before hit to Perfect Parry + Stagger; hold to Block `-75%` damage)

### Step-by-Step Full Win Loop Test

1. Wait for **Ivan Petrov** (`NPC 1/2`) to walk to the desk. Wait until the Attention badge turns amber (**`LOOKING AWAY`**).
2. Click **`Steal Tier 1 (Surface) [READY]`** -> `MIND-READ & INTEL LOG` reveals he desperately needs hot coffee.
3. Click the **3D Coffee cup** on the right-side shelf -> click **`Give Held Shelf Item`** (or click **`Give Coffee`**). Suspicion drops (`-20`), Trust rises (`+35`), and Ivan enters green **`DISTRACTED`** (`7.0s`).
4. While Distracted, click **`Steal Tier 2 (Personal) [READY]`** -> confirms he is a Civilian mechanic (`Folded Family Photo`).
5. Click **`Approve (Let Pass)`**. Ivan walks to the border exit and **Viktor Volkov** (`NPC 2/2`) arrives.
6. Wait for **`LOOKING AWAY`** -> click **`Steal Tier 1 (Surface) [READY]`** -> reveals he needs a cigarette.
7. Give Viktor a **`Cigarette`** (3D prop + `Give Held Shelf Item`, or **`Give Cigarette`**) -> Suspicion `-20`, Trust `+35` (`45`), **`DISTRACTED`** (`7.0s`).
8. Click **`Steal Tier 2 (Personal) [READY]`** -> reveals **`CONFIRMED SPY`** and the **`Old Foundry`** cover hint.
9. Click **`Steal Tier 3 (Core) [READY]`** (unlocked during distraction since Trust `>= 40`, or give another Cigarette to reach Trust `>= 60`+) -> reveals **`Right-Side Boot Knife`** and activates the **Tier 3 Mind-Read Buff**.
10. Click **`Lure to Backroom`** -> select Bait #2: **`"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."`**
    - The steel door turns green and swings open, Player & Viktor relocate to the Backroom, the door locks behind you, and the camera shifts to `BackroomCombat`.
11. Watch Viktor's extended cyan/yellow directional telegraph (`+0.45s` duration, `2.0x` size), time **`Space`** to **Perfect Parry** + stagger him (`1.5x` damage), and land Light/Heavy hits (first hit deals `2.0x` damage) until his HP reaches `0` -> **WIN (`AllThreatsNeutralized`)**.
12. Click **`Restart Prototype`** on the overlay to verify full state/scene/queue reset.

### Lose Conditions Test Checklist

- **`PublicCombatViolation`:** In Checkpoint, click **`Attack Here (Public Risk)`** or press `J` / `K`.
- **`SpyAllowedToPass`:** On Viktor (`NPC 2/2`), click **`Approve (Let Pass)`**.
- **`SuspicionMaxed`:** Steal repeatedly while **`LOOKING AT PLAYER`** (`+25/+30/+35`) or pick wrong Lure Baits (`+30`) until Suspicion reaches `100`.
- **`KilledCivilian`:** Lure Ivan using Bait #1 (`"Your Sector 4 factory pass has a discrepancy — step into the backroom."`) and defeat him in the Backroom.
- **`PlayerDefeated`:** Let the enemy reduce Player HP to `0` in Backroom combat.

---

## 5. Verification Summary (Unity `6000.3.29f1` Batchmode)

- **Clean Rebuild (`PrototypeMasterBuilder.RebuildPrototypeAll`):** `ExitCode=0`, `0` compiler errors, `0` compiler warnings, `MindGame.unity` enabled at `EditorBuildSettings` index `0`.
- **Scene & Budget Audits (`EditMode`):** `16/16` PASSED (`0` failed, `0` skipped; `Logs/qa_reverify_editmode.xml`)
  - Triangles: `3096 / 15000`, Renderers: `36 / 80`, Unique Materials: `23 / 80` (`Universal Render Pipeline/Lit`), `uiTextCount = 70` (`LegacyRuntime.ttf`, `0` TMP), `0` missing scripts, `0` null serialized refs.
  - Static GC Audit: `16` hot-loop methods checked, `0` violations.
  - Unobstructed 3D Shelf & Cross-Aspect UI Layout (`1920x1080`, `1920x1200`, `1280x960`, `2560x1080`): PASSED.
- **PlayMode Full Core Loop (`FullCoreLoopPlayModeTests`):** `7/7` PASSED (`0` failed, `0` skipped; `Logs/qa_reverify_playmode.xml`).
- **Windows64 Build (`MindGameBuildPipeline.BuildWindows64`):** `ExitCode=0`, `totalErrors=0`, `totalWarnings=0`, output `Builds/Windows64/MIND-GAME.exe` (`667,136` bytes).
