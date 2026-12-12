# MIND GAME — Game Design Document (v3: Campaign, Bustling Town Crowd, Wider Vision, Suspicion Decay & AAA Noir Minimal UI)

## 1. High Concept
- **Title:** MIND GAME
- **Genre:** Semi-Open-World Cold War Counter-Intelligence / Diegetic Social Stealth & 1v1 Tactical CQC
- **Setting:** Walkable Cold War Town District (`42m × 34m` public plaza + secluded `Old Foundry` Back Alley).
- **Campaign & Core Loop:**
  1. Boot into an **AAA Noir Title Screen (`MainMenu`)** overlooking the live 3D Town Square (`START OPERATION`, `RESUME OPERATION` when paused mid-run, `SELECT CHAPTER`, `QUIT`).
  2. Choose a mission dossier in **Chapter Select (`ChapterSelect`)** (`Ch. 01 — The Foundry Whisper`, `Ch. 02 — Winter Courier`, `Ch. 03 — The Berlin Wire [CLASSIFIED]`).
  3. Watch a 4-beat live-3D **Intro Story Cutscene (`IntroCutscene`)** setting the Cold War intelligence briefing with 2.39:1 letterbox framing (`[Space]`/`Click` advance, `[Esc]` skip).
  4. Roam the bustling **Town District** populated by **6 simultaneous residents**, converse to observe tells, evade **wider vision cones** (`10.5m` / `±68°` -> `136°` total arc), wait out **suspicion decay over time** if spotted, sneak behind targets to **Pluck Hair (`[F]`)** and **Pickpocket (`[R]`)**, gather physical props (`Coffee`, `Newspaper`, `Cigarette`), lure the true Spy into the secluded **Back Alley**, and neutralize them in 1v1 combat.
- **Platform & Stack:** Unity 3D (`6000.3.29f1`, URP `17.3.0`), C#, Unity Input System (`activeInputHandler = 2`), uGUI (`LegacyRuntime.ttf`, zero TMP).
- **Visuals & UI Philosophy:**
  - World geometry uses clean 3D primitives & solid-color `Universal Render Pipeline/Lit` materials (`<= 40` unique materials).
  - **AAA Cold War Noir Minimal UI:** Obsidian-glass frames (`#0B0F15`), brushed brass accents (`#C8A253`), chamfered procedural 9-slice sprites, and optional drop-in AI artwork via `Assets/_Project/Resources/Art/...` (documented in `Docs/AI_ART_PROMPTS.md`). During default `TownExploration`, HUD coverage remains strictly **`< 10%`** of `1920×1080`.

---

## 2. Campaign Flow & Chapters

### 2.1 Chapters (`ChapterCatalog.asset`)
| Chapter ID | Title & Header | Unlocked | Vision Tuning | Active Spy |
|---|---|---|---|---|
| `ch1_foundry_whisper` | **Ch. 01 — THE FOUNDRY WHISPER**<br>`SECTOR 9 · EAST DISTRICT SQUARE · 21:40` | Yes | `10.5m` / `±68°` (`136°`) | **Viktor Volkov** |
| `ch2_winter_courier` | **Ch. 02 — WINTER COURIER**<br>`SECTOR 9 · EAST DISTRICT SQUARE · 01:15` | Yes | `11.5m` / `±72°` (`144°`) | **Elena Krylova** *(Viktor cleared Civilian)* |
| `ch3_berlin_wire` | **Ch. 03 — THE BERLIN WIRE**<br>`CHECKPOINT CHARLIE · SECTOR 1 · CLASSIFIED` | No (`CLASSIFIED`) | Locked preview | Sealed dossier |

### 2.2 Intro Story Cutscene (`IntroCutscene`)
- 4 choreographed live-3D camera beats over the active Town District & Back Alley with 2.39:1 letterbox bars, Cold War date/location stamp, dramatic briefing lines, beat progress pips, `[Space / Click]` next beat, and `[Esc]` skip, swooping seamlessly down behind the player at South Gate into `TownExploration`.

---

## 3. Single Scene Layout (2 Zones)
Scene path: `Assets/_Project/Scenes/MindGame.unity`

1. **Town District (`GameZone.TownDistrict`, Public):**
   - Open cobblestone plaza (`X: [-13.8, +11.8], Z: [-13.8, +13.8]`, top `Y = 0.0`) with Central Fountain (`(0,0,0)`), **West Kafe Zarya** (Coffee), **North Newsstand** (Newspaper), **South-West Tobacco Kiosk** (Cigarette), park benches, and perimeter Cold War facades.
   - **6 simultaneous patrolling/scanning residents** occupy distinct plaza zones.
   - Public combat here (`J` / `K`) triggers immediate **LOSE (`PublicCombatViolation`)**.
2. **Secluded Back Alley (`GameZone.BackAlley`, Private Arena):**
   - Enclosed courtyard (`X: [13.0, 25.0], Z: [-5.5, +5.5]`, combat arena `X: [14.0, 24.0], Z: [-4.2, +4.2]`) behind the lockable Iron Gate at `X = 13.0`.
   - Accessible only when a Lure attempt succeeds; the gate unlocks and opens, Player and target NPC relocate inside, the gate closes and locks, and 1v1 combat begins.

---

## 4. Simultaneous Town Residents (`6` NPCs)

All six residents spawn simultaneously in `TownDistrict` (`TownDistrictConfig.asset` / `DefaultSampleNpcFactory.CreateDefaultTownNpcList()`):

1. **Ivan Petrov (`npc_civilian_ivan`) — Civilian (`Turbine Mechanic — Sector 4`):**
   - **Patrol:** West Kafe Zarya Patio (`(-7.2,0,1.2) -> (-6.5,0,-2.2) -> (-7.8,0,3.2)`), Coat `#4A6B8A`.
   - **Craving:** `Coffee`. **Hair (`[F]`):** `Frostbitten Hair Strand`. **Pickpocket (`[R]`):** `Folded Family Photo` (`CONFIRMED CIVILIAN`) -> `Heavy Steel Wrench` (`Left`, `Clumsy Left Wrench Swing`).
   - **Matching Bait [0]:** `"Your Sector 4 factory pass has a discrepancy — step into the backroom."`

2. **Nadia Morozova (`npc_civilian_nadia`) — Civilian (`City Archivist — North District`):**
   - **Patrol:** North Newsstand & Park Bench (`(1.8,0,8.2) -> (-3.6,0,8.6) -> (4.5,0,8.4)`), Coat `#3E6254`.
   - **Craving:** `Newspaper`. **Hair (`[F]`):** `Ink-Scented Hair Strand`. **Pickpocket (`[R]`):** `Municipal Archive Badge` (`CONFIRMED CIVILIAN`) -> `Brass Security Whistle` (`Left`, `Wild Left Whistle Swing`).
   - **Matching Bait [2]:** `"There is an uncataloged archive crate behind the Old Foundry alley — verify your ledger."`

3. **Viktor Volkov (`npc_spy_viktor`) — Spy in Ch. 01 / Civilian in Ch. 02 (`Envoy — Ministry of Timber`):**
   - **Patrol:** East Central Fountain & Alley Archway (`(5.8,0,0.5) -> (3.8,0,-4.0) -> (8.2,0,2.8)`), Coat `#5A2D32`.
   - **Craving:** `Cigarette`. **Hair (`[F]`):** `Smoke-Tainted Hair Strand`. **Pickpocket (`[R]`):** Ch.01 `Ciphered Microfilm Tin` (`CONFIRMED SPY`) / Ch.02 `Timber Clearance Audit Slip` (`CONFIRMED CIVILIAN`) -> `Hidden Boot Sheath` (`Right`, `Right-Side Boot Knife` -> activates **Tier 3 Mind-Read Combat Buff**).
   - **Matching Bait [1]:** `"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."`

4. **Boris Kalinin (`npc_civilian_boris`) — Civilian (`Night Watchman — District Grid`):**
   - **Patrol:** South-East Promenade (`(4.5,0,-8.5) -> (9.2,0,-6.5) -> (2.2,0,-6.0)`), Coat `#5E4B3C`.
   - **Craving:** `Coffee`. **Hair (`[F]`):** `Soot-Dusted Hair Strand`. **Pickpocket (`[R]`):** `Municipal Watch Punchcard` (`CONFIRMED CIVILIAN`) -> `Iron Lantern Baton` (`Left`, `Wide Left Lantern Swing`).
   - **Matching Bait [0]:** `"The power relay box behind the Old Foundry alley tripped — come check the seal."`

5. **Elena Krylova (`npc_civilian_elena`) — Civilian in Ch. 01 / Spy in Ch. 02 (`Diplomatic Courier — Press Attaché`):**
   - **Patrol:** North-East Plaza (`(8.6,0,7.4) -> (5.2,0,5.2) -> (10.2,0,4.2)`), Coat `#4F3148`.
   - **Craving:** `Newspaper`. **Hair (`[F]`):** `Perfumed Hair Strand`. **Pickpocket (`[R]`):** Ch.01 `Press Accreditation Folio` (`CONFIRMED CIVILIAN`) / Ch.02 `Encrypted Cipher Ribbon` (`CONFIRMED SPY`) -> `Concealed Stiletto Pin` (`Right`, `Fast Right Stiletto Lunge`).
   - **Matching Bait [2]:** `"Your diplomatic courier pouch needs customs verification inside the Old Foundry alley."`

6. **Dmitri Sokolov (`npc_civilian_dmitri`) — Civilian (`Night Tram Conductor — Line 7`):**
   - **Patrol:** South-West Plaza (`(-4.8,0,-7.8) -> (-7.0,0,-5.5) -> (-2.4,0,-9.2)`), Coat `#2F3E4E`.
   - **Craving:** `Cigarette`. **Hair (`[F]`):** `Grease-Tinted Hair Strand`. **Pickpocket (`[R]`):** `Tram Line 7 Ticket Roll` (`CONFIRMED CIVILIAN`) -> `Brass Ticket Punch` (`Left`, `Short Left Punch Hook`).
   - **Matching Bait [1]:** `"Line 7 night-depot manifest is missing — verify your logbook behind the Old Foundry gate."`

---

## 5. Wider Vision Cones, Behind-the-Back Stealth & Suspicion Decay

### 5.1 Wider Vision & Behind Arc (`TownDistrictConfig.asset`)
- **Vision Range:** `npcVisionRange = 10.5m` (up from `7.5m`; Ch. 02 escalates to `11.5m`).
- **Vision Half-Angle:** `npcVisionHalfAngleDeg = 68°` (`136°` total horizontal cone, up from `52°`; Ch. 02 escalates to `72°` / `144°`).
- **Distracted Vision:** Shrinks to `distractedVisionRange = 2.8m`, `distractedVisionHalfAngleDeg = 38°` for `10.0s` when given matching prop.
- **Crouch Stealth (`C` / `LeftCtrl`):** Scales effective vision detection distance by `crouchVisionRangeMultiplier = 0.68` (`10.5m -> 7.14m`), lowers player posture, and tints subtle crouch corner vignette.
- **Behind-the-Back Extraction Reach:** `stealthReachRange = 2.25m`, `behindArcMaxDot = -0.25f` (~`104.5°` behind NPC facing).
- **`[F]` Pluck Hair (Tier 1):** Behind back -> succeeds & reveals craving. In front / vision cone -> CAUGHT (`+25` Suspicion, NPC alerts & turns).
- **`[R]` Pickpocket (Tier 2 -> Tier 3):** Behind back -> extracts Tier 2 (`Trust >= 30` or `Distracted`), then Tier 3 (`Trust >= 60` or `Distracted && Trust >= 40`). In front -> CAUGHT (`+35` Suspicion).

### 5.2 Suspicion Decay Over Time
- Each resident maintains an internal floating-point suspicion accumulator (`suspicionFloat`) plus a decay cooldown timer (`suspicionDecayCooldown`).
- Any suspicion spike (`+25` caught hair pluck, `+35` caught pickpocket, `+10` wrong prop, `+30` wrong lure bait) resets the cooldown to `suspicionDecayDelaySeconds = 4.0s`.
- While in `GamePhase.TownExploration`, once cooldown `<= 0` AND the resident is not actively `Alerted` with the player inside their vision cone, Suspicion cools down smoothly at `suspicionDecayRatePerSecond = 2.5` points/sec down to `suspicionMinFloor = 0`.
- Reaching `Suspicion >= 100` before cooldown triggers immediate **LOSE (`SuspicionMaxed`)**.

---

## 6. Controls & Ultra-Minimal AAA UI

| Context | Key / Input | Action |
|---|---|---|
| **Menus / Cutscene** | Mouse Click / `Space` / `Esc` | Navigate Title (`MainMenu`), pick Chapter (`ChapterSelect`), advance/skip `IntroCutscene`, or pause via `[Esc]` in `TownExploration` |
| **Town Roam** | `WASD` / Arrows, `C`/`LeftCtrl`, `LeftShift`, Mouse/`Q`/`X` | Walk (`4.6 m/s`), Crouch (`2.4 m/s`), Sprint (`6.4 m/s`), Camera Orbit |
| **Stealth & World** | `E`, `G`, `F`, `R`, `Tab` | Pick up Prop / Talk (`E`), Quick Give (`G`), Pluck Hair (`F`), Pickpocket (`R`), Toggle Intel Dossier (`Tab`) |
| **Dialogue / Lure** | `1`, `2`, `3`, `Esc` / Click | Observe & Talk / Give Item / Lure to Back Alley (`[1][2][3]` bait choices) |
| **Back Alley 1v1** | `WASD`, `J`/LMB, `K`/RMB, `Space`/`LeftShift` | Move, Light (`16`), Heavy (`32`), Parry (`0.28s` -> `1.6s` Stagger `1.5×`) / Block (`-75%` dmg) |

### UI Screen Coverage Contract
- **Exploration Default (`TownExploration`):** Only `MissionBriefBar` (`OBJECTIVE` + tiny key strip) is visible -> strictly **`< 10%`** of `1920×1080`.
- **Hidden Until Triggered:** `HeldPropChip`, `WorldPromptPill`, `WhisperSubtitleBar`, `DialogueInteractionView`, `IntelNotesOverlayView`, `CombatHUDView`, `EndStateOverlayView`, `MainMenuView`, `ChapterSelectView`, `IntroCutsceneView`.

---

## 7. Win & Lose Conditions

| Outcome | Reason Enum | Trigger |
|---|---|---|
| **WIN** | `AllThreatsNeutralized` | Active chapter's Spy (`Viktor` in Ch.01, `Elena` in Ch.02) is lured into Back Alley and defeated |
| **LOSE** | `KilledCivilian` | Player defeats an innocent resident in Back Alley combat |
| **LOSE** | `PublicCombatViolation` | Player triggers `Light`/`Heavy` attack (`J`/`K`) while in `GameZone.TownDistrict` |
| **LOSE** | `SuspicionMaxed` | Any resident reaches `Suspicion >= 100` |
| **LOSE** | `PlayerDefeated` | Player HP reaches `0` in Back Alley combat |
