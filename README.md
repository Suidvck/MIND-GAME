# MIND GAME — Semi-Open-World Cold War Social Stealth & CQC Prototype (Unity 3D)

Semi-open-world Cold War counter-intelligence 3D prototype combining free-roam town observation, diegetic behind-the-back stealth extraction (**Pluck Hair** & **Pickpocket**), physical prop distraction, ultra-minimal UI (`1.78%` default screen footprint), and secluded Back Alley 1v1 combat in a single two-zone scene (`TownDistrict` + `BackAlley`).

---

## 1. Tech Stack & Design Constraints

- **Engine:** Unity `6000.3.29f1` (URP `17.3.0`)
- **Language & Input:** C#, Unity Input System (`com.unity.inputsystem`, `activeInputHandler = 2`)
- **Target Platform:** `StandaloneWindows64` (`Builds/Windows64/MIND-GAME.exe`, `1920x1080` default)
- **Visuals:** Placeholder 3D primitives (cubes, capsules, cylinders, planes, vision-cone wedges) with `29` unique solid-color `Universal Render Pipeline/Lit` materials (zero custom art, textures, or skeletal animations)
- **UI & Audio:** Ultra-minimal built-in uGUI (`UnityEngine.UI.Text` + `LegacyRuntime.ttf`, zero TextMeshPro) with diegetic 3D world cues (ground vision cones, behind-back stealth rings, world head status markers, carried props, visual crouch) and runtime procedural PCM audio tones (`PlaceholderAudioService`, `21` cues)

---

## 2. Project & Assembly Folder Structure

```text
MIND-GAME/
├── Assets/_Project/
│   ├── Data/
│   │   ├── Config/
│   │   │   ├── CombatConfig.asset               # Backroom & Back Alley bounds, combat & Tier 3 buff tuning
│   │   │   ├── TownDistrictConfig.asset         # 3 simultaneous residents, stealth reach/cone, speed tuning
│   │   │   └── NpcQueueConfig.asset             # Legacy v1 queue configuration (EditMode test compatibility)
│   │   └── NPCs/
│   │       ├── NPC_Civilian_Ivan.asset          # Resident #1 — Ivan Petrov (Civilian)
│   │       ├── NPC_Civilian_Nadia.asset         # Resident #2 — Nadia Morozova (Civilian)
│   │       └── NPC_Spy_Viktor.asset             # Resident #3 — Viktor Volkov (Spy)
│   ├── Materials/                               # URP Lit placeholder materials
│   ├── Scenes/
│   │   └── MindGame.unity                       # Single playable scene (TownDistrict + BackAlley)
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
│   │   ├── Gameplay/                            # MindGame.Gameplay.asmdef (Town Roam, Stealth, AI, Combat)
│   │   │   ├── TownPlayerController.cs
│   │   │   ├── TownCameraController.cs
│   │   │   ├── TownNpcAgent.cs
│   │   │   ├── StealthExtractionController.cs
│   │   │   ├── TownInteractionController.cs
│   │   │   ├── TownMissionSessionController.cs
│   │   │   ├── BackroomCombatController.cs
│   │   │   ├── PlayerCombatant.cs
│   │   │   ├── EnemyCombatant.cs
│   │   │   └── (legacy v1 checkpoint scripts retained for v1 CoreRulesEditModeTests)
│   │   ├── World/                               # MindGame.World.asmdef (Diegetic 3D Rigs, Props, Door, Lighting)
│   │   │   ├── TownPropInteractable.cs
│   │   │   ├── TownNpcVisualRig.cs
│   │   │   ├── PlayerVisualRig.cs
│   │   │   ├── TownLightingController.cs
│   │   │   ├── LockableDoorController.cs
│   │   │   ├── CombatVisualRig.cs
│   │   │   └── (legacy v1 world scripts retained for compatibility)
│   │   ├── UI/                                  # MindGame.UI.asmdef (Ultra-Minimal HUD, Dialogue, Notes, Audio)
│   │   │   ├── MinimalTownHudController.cs
│   │   │   ├── DialogueInteractionView.cs
│   │   │   ├── IntelNotesOverlayView.cs
│   │   │   ├── CombatHUDView.cs
│   │   │   ├── EndStateOverlayView.cs
│   │   │   ├── PlaceholderAudioService.cs
│   │   │   └── (legacy v1 UI scripts retained for compatibility)
│   │   └── Editor/                              # MindGame.Editor.asmdef (Builders & Build Pipeline)
│   │       ├── MindGameBuildPipeline.cs
│   │       ├── PrototypeAssetGenerator.cs
│   │       ├── PrototypeMasterBuilder.cs
│   │       ├── UISceneBuilder.cs
│   │       └── WorldSceneBuilder.cs
│   └── Tests/
│       ├── EditMode/                            # MindGame.Tests.EditMode.asmdef (28 tests)
│       │   ├── BrutalQASceneAuditTests.cs
│       │   ├── CoreRulesEditModeTests.cs
│       │   └── TownCoreRulesEditModeTests.cs
│       └── PlayMode/                            # MindGame.Tests.PlayMode.asmdef (7 full-loop tests)
│           └── FullCoreLoopPlayModeTests.cs
├── Builds/Windows64/
│   └── MIND-GAME.exe                            # Standalone Windows 64-bit build
└── Docs/
    ├── ARCHITECTURE.md                          # Assembly DAG, Town/Alley coordinates, UI/perf budgets
    └── GDD.md                                   # Semi-open-world game design & stealth tuning spec
```

### Assembly Dependency Graph (Strict One-Way DAG)

- `MindGame.Core` has zero project assembly dependencies.
- `MindGame.Gameplay`, `MindGame.World`, and `MindGame.UI` reference only `MindGame.Core` (plus Unity Input/UI modules) and communicate exclusively via `ServiceRegistry` interfaces and `GameEvents`.
- `MindGame.Editor` and test assemblies sit above runtime layers for scene generation, automated audits, and builds.

---

## 3. Core Systems & Simultaneous Town Residents

### Core Systems Implemented

1. **Free-Roam Town Exploration (`TownPlayerController` / `TownCameraController`):**
   - Walkable `42m × 34m` Cold War plaza (`WASD`/Arrows move, `C`/`LeftCtrl` Crouch shrinks NPC detection range by `0.68×`, `LeftShift` Sprint, Mouse/`Q`/`X` camera orbit) with obstacle collision around the Central Fountain, West Kafe Zarya, North Newsstand, South-West Tobacco Kiosk, and Iron Gate.
2. **Simultaneous Patrolling Residents (`TownNpcAgent` / `TownNpcVisualRig`):**
   - All 3 residents patrol their neighborhoods in real time and scan left/right while projecting **diegetic 3D vision cones** (`7.5m`, `±52°`, shrinking to `2.2m` / `±30°` when `Distracted`), behind-the-back cyan stealth rings, and world-space head alert/distracted indicators.
3. **Behind-the-Back Stealth Extraction (`StealthExtractionController`):**
   - Approach within `2.25m` behind an NPC (`dot <= -0.20`):
     - **`[F]` Pluck Hair (Tier 1 Mind-Read):** Extracts a hair strand revealing the resident's craving item in a brief subtitle whisper.
     - **`[R]` Pickpocket (Tier 2 -> Tier 3):** First steals personal identity evidence (`Trust >= 30` or `Distracted`), then steals their concealed weapon/weakness (`Trust >= 60` or `Distracted` + `Trust >= 40`) to unlock the **Tier 3 Mind-Read Combat Buff**.
   - Attempting either action from in front / inside the vision cone gets **CAUGHT** (`+25` / `+35` Suspicion, NPC alerts and turns).
4. **Physical Town Props & Dialogue (`TownPropInteractable` / `DialogueInteractionView` / `TownMissionSessionController`):**
   - Pick up `Coffee` (West Kafe Zarya), `Newspaper` (North Newsstand), or `Cigarette` (SW Tobacco Kiosk) with **`[E]`** into your character's hand, converse with residents (**`[E]` Talk** -> `[1] Observe & Talk`, `[2] Give Held Item`, `[3] Lure to Back Alley`, `[Esc] Leave`), or quick-give with **`[G]`**.
   - Giving a matching craving item grants `Suspicion -20`, `Trust +35`, and `Distracted` (`10.0s`). Wrong items add `Suspicion +10`.
5. **Back Alley Lure & 1v1 Combat (`LockableDoorController` / `BackroomCombatController` / `CombatHUDView`):**
   - Selecting the matching Lure Bait unlocks/opens the eastern Iron Gate, moves the Player and target NPC into the enclosed Back Alley (`X: [14.0, 24.0], Z: [-4.2, +4.2]`), locks the gate, shifts camera framing, and starts 1v1 combat (`Light Attack` `16` dmg, `Heavy Attack` `32` dmg, `Parry / Block` `0.28s` Perfect Parry -> `1.6s` Stagger at `1.5×` damage; held Block `-75%` damage).
   - **Tier 3 Mind-Read Buff:** `+0.45s` telegraph warning (`0.55s -> 1.00s`), `2.0×` scale directional telegraph indicator, and `2.0×` first-hit damage.
6. **Ultra-Minimal UI & Win/Lose Rules (`MinimalTownHudController` / `IntelNotesOverlayView` / `EndStateOverlayView`):**
   - Default exploration UI covers only **`1.78%`** of `1920×1080` (`MissionBriefBar` only; prompts, carried-prop chip, whispers, dialogue strip, `[Tab]` Intel Notes, and Combat HUD stay hidden until needed).
   - **Win (`AllThreatsNeutralized`):** Identify, lure, and defeat **Viktor Volkov** in the Back Alley.
   - **Lose:** `KilledCivilian` (defeat Ivan or Nadia), `PublicCombatViolation` (attack with `J`/`K` in public `TownDistrict`), `SuspicionMaxed` (`Suspicion >= 100`), `PlayerDefeated` (`Player HP <= 0`).

### 3 Simultaneous Town Residents

| # | Name | Role | Neighborhood | Craving (World Location) | Pluck Hair `[F]` / Pickpocket `[R]` #1 & #2 | Matching Lure Bait |
|---|---|---|---|---|---|---|
| 1 | **Ivan Petrov** | `Civilian` (`Turbine Mechanic — Sector 4`) | West Kafe Zarya Patio | `Coffee` (Cafe Counter) | **Hair:** `Frostbitten Hair Strand`<br>**Pocket #1:** `Folded Family Photo`<br>**Pocket #2:** `Heavy Steel Wrench` (`Left`) | `"Your Sector 4 factory pass has a discrepancy — step into the backroom."` |
| 2 | **Nadia Morozova** | `Civilian` (`City Archivist — North District`) | North Newsstand & Bench | `Newspaper` (Newsstand Counter) | **Hair:** `Ink-Scented Hair Strand`<br>**Pocket #1:** `Municipal Archive Badge`<br>**Pocket #2:** `Brass Security Whistle` (`Left`) | `"There is an uncataloged archive crate behind the Old Foundry alley — verify your ledger."` |
| 3 | **Viktor Volkov** | `Spy` (`Envoy — Ministry of Timber`) | East Fountain & Alley Gate | `Cigarette` (SW Tobacco Kiosk) | **Hair:** `Smoke-Tainted Hair Strand`<br>**Pocket #1:** `Ciphered Microfilm Tin` (**CONFIRMED SPY**)<br>**Pocket #2:** `Hidden Boot Sheath` (`Right`) | `"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."` |

---

## 4. Setup & Full Core Loop Testing Guide

### Quick Play (Standalone Windows Build)

Run `Builds\Windows64\MIND-GAME.exe` directly (default `1920x1080`).

### Unity Editor Setup

1. Open `C:\Users\Administrator\OpenBot\Shared\MIND-GAME` in **Unity `6000.3.29f1`**.
2. Open `Assets/_Project/Scenes/MindGame.unity` (registered as `EditorBuildSettings` index `0`).
3. Optional one-click editor utilities in the top menu bar:
   - **`MindGame > Rebuild Prototype Scene`** — Regenerates ScriptableObject assets, Town & Alley 3D world, URP materials, ultra-minimal uGUI Canvas, audio service, and audits the scene.
   - **`MindGame > Generate Default Data Assets`** — Recreates `NPC_Civilian_Ivan.asset`, `NPC_Civilian_Nadia.asset`, `NPC_Spy_Viktor.asset`, `TownDistrictConfig.asset`, `NpcQueueConfig.asset`, and `CombatConfig.asset`.
   - **`MindGame > Build Windows64`** — Builds `Builds/Windows64/MIND-GAME.exe` using `BuildOptions.StrictMode`.
4. Press **Play**.

### Controls

- **Town Exploration & Stealth:**
  - Move: `WASD` or Arrow Keys
  - Crouch / Sneak: `C` or `Left Ctrl` (lowers posture and shrinks NPC vision range by `0.68×`)
  - Sprint: `Left Shift`
  - Camera Orbit: Mouse look / Right-Mouse drag (or `Q` / `X`)
  - Pick up Prop / Talk to NPC: `E`
  - Quick Give Held Prop: `G`
  - Pluck Hair (behind NPC): `F`
  - Pickpocket (behind NPC): `R`
  - Toggle Intel Notes: `Tab`
  - Dialogue & Lure Choices: `1`, `2`, `3`, `Esc` (or click)
- **Back Alley (1v1 Combat):**
  - Move: `WASD` or Arrow Keys
  - Light Attack: `J` / Left Mouse Button
  - Heavy Attack: `K` / Right Mouse Button
  - Parry / Block: `Space` / `Left Shift` (`0.28s` Perfect Parry -> `1.6s` Stagger at `1.5×` damage; hold to Block `-75%` damage)

### Step-by-Step Win Loop Playtest

1. **Observe & Talk (`[E]`):** Walk from South Gate into the square. Watch the 3 residents' ground vision cones and speak with **Ivan**, **Nadia**, and **Viktor** (`[E]` -> `[1] Observe & Talk`); Nadia hints that the tall envoy near the fountain keeps eyeing the Old Foundry gate.
2. **Sneak & Pluck Hair (`[F]`):** Crouch (`C`) and circle behind **Viktor** near the East Fountain until the cyan behind-back stealth ring lights up and `[F] Pluck Hair` appears -> press `F` (`Smoke-Tainted Hair Strand` reveals he needs a **Cigarette**). *(Optional: pluck Ivan's / Nadia's hair to learn Coffee / Newspaper.)*
3. **Gather Prop & Distract:** Walk to the South-West Tobacco Kiosk, press **`E`** to pick up the **Cigarette** into your hand, return to **Viktor**, and press **`G`** (or `[E]` -> `[2] Give Cigarette`). Viktor drops `Suspicion -20`, gains `Trust +35` (`45`), and becomes `Distracted` (`10.0s`, green head marker & shrunken cone).
4. **Behind-the-Back Pickpocket (`[R]`):** Slip behind distracted **Viktor** and press **`R`** twice:
   - Pickpocket #1 (`Ciphered Microfilm Tin`) confirms **`CONFIRMED SPY`** and reveals the **`Old Foundry`** dead-drop clue.
   - Pickpocket #2 (`Hidden Boot Sheath`) reveals **`Right-Side Boot Knife`** and activates the **Tier 3 Mind-Read Combat Buff**.
5. **Lure to Back Alley:** Press **`E`** near Viktor -> **`[3] Lure to Back Alley`** -> pick Bait #2 (**`"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."`**). The Iron Gate turns green and opens, Player & Viktor move into the Back Alley, the gate locks behind you, and 1v1 combat starts.
6. **1v1 Combat & Win:** Watch Viktor's boosted cyan/yellow directional telegraph (`+0.45s`, `2.0×` scale), time **`Space`** to **Perfect Parry** + stagger him (`1.5×` damage), and strike with **`J` / `K`** (`2.0×` first hit) until his HP hits `0` -> **WIN (`AllThreatsNeutralized`)**. Click **`Restart Prototype`** to reset the full town.

---

## 5. Verification Summary (Unity `6000.3.29f1` Batchmode)

- **Clean Rebuild (`PrototypeMasterBuilder.RebuildPrototypeAll`):** `ExitCode=0`, `0` compiler errors, `0` compiler warnings, `MindGame.unity` enabled at `EditorBuildSettings` index `0` (`Logs/qa_v2_rebuild.log`).
  - Triangles: `7302 / 25000`, Renderers: `99 / 130`, Unique Materials: `29 / 35` (`Universal Render Pipeline/Lit`), Active Directional Shadow Casters: `1`, UI Texts: `55` (`LegacyRuntime.ttf`, `0` TMP), Default Exploration UI Coverage: **`1.78%`** (`< 10%`), `0` missing scripts, `0` null serialized refs.
- **EditMode Audits & Rules (`EditMode`):** **`28/28` PASSED** (`0` failed, `0` skipped; `Logs/qa_v2_editmode.xml`)
  - `BrutalQASceneAuditTests` (`6/6`), `CoreRulesEditModeTests` (`10/10`), `TownCoreRulesEditModeTests` (`12/12`), Static Zero-GC Audit (`43` hot-loop methods, `0` violations), Cross-Aspect UI Layout (`1920x1080`, `1920x1200`, `1280x960`, `2560x1080`) PASSED.
- **PlayMode Full Core Loop (`FullCoreLoopPlayModeTests`):** **`7/7` PASSED** (`0` failed, `0` skipped, `0` Console warnings/errors/exceptions; `Logs/qa_v2_playmode.xml`).
- **Windows64 Build (`MindGameBuildPipeline.BuildWindows64`):** `ExitCode=0`, `totalErrors=0`, `totalWarnings=0`, output `Builds/Windows64/MIND-GAME.exe` (`667,136` bytes, `level0` `140,872` bytes; `Logs/qa_v2_build.log`).
