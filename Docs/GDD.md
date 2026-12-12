# MIND GAME — Game Design Document (v4: Physical Walk-Along Escort, Instant Turnaround Act Casual, Staring Suspicion, Dossier Analysis & Fake Intel)

## 1. High Concept
- **Title:** MIND GAME
- **Genre:** Semi-Open-World Cold War Counter-Intelligence / Diegetic Social Stealth & 1v1 Tactical CQC
- **Setting:** Walkable Cold War Town District (`42m × 34m` public plaza + secluded `Old Foundry` Back Alley).
- **Campaign & 6-Scene Core Loop:**
  1. **Scene 1 — Title & Intro Briefing (`MainMenu` -> `ChapterSelect` -> `IntroCutscene`):** Boot into an **AAA Noir Title Screen** overlooking the live 3D Town Square, pick a dossier (`Ch. 01 — The Foundry Whisper`, `Ch. 02 — Winter Courier`, `Ch. 03 — The Berlin Wire [CLASSIFIED]`), and watch the 4-beat live-3D briefing (`[Space]`/`Click` advance, `[Esc]` skip).
  2. **Scene 2 — Behind-the-Back Extraction (`[F]` Hair Pluck + Instant Turnaround & `[R]` Pickpocket):** Roam the **Town District** (`6 simultaneous residents`), gather physical props (`Coffee`, `Newspaper`, `Cigarette`), sneak unseen behind a target to **Pluck Hair (`[F]`)** (extracting their surface craving mind-read), immediately react to their **180° startled turnaround** by pressing **`[Space]` Act Casual** (`1.1s` reaction grace, `3.2s` scrutiny), and **Pickpocket (`[R]`)** personal proof & weapon intel once trusted or distracted.
  3. **Scene 3 — Counter-Surveillance & Staring/Tailing Suspicion:** Evade **wider vision cones** (`10.5m` / `±68°` -> `136°` total arc). Staring at or tailing a resident inside their vision cone (`<= 7.5m`) for longer than `2.2s` without **Acting Casual (`[Space]`)** builds suspicion continuously (`5.0/s`, `1.6×` if crouched) until they alert the district guard (`100` -> `LOSE`). Stepping outside their vision cone lets suspicion cool after `4.0s` (`-2.5/s`).
  4. **Scene 4 — Dossier Intelligence Analysis (`[Tab]` `REAL` / `FAKE`):** Open the `[Tab]` Intel Dossier to inspect collected Hair/Pocket/Weapon clues and stamp each resident's claim **`REAL`** or **`FAKE`** (`Unverified` / `REAL` / `FAKE`).
  5. **Scene 5 — Physical Walk-Along Escort (`LureLeadingToAlley`, NO Teleport) & 1v1 Alley Combat:** Select a target's matching Lure bait in dialogue to unlock and swing open the Iron Gate (`X = 13.0`). Player movement and camera stay **unlocked** (`LureLeadingToAlley` in `TownDistrict`): the player must **physically walk with the target** into the Back Alley while suspicion **climbs and accelerates over time** (`2.8 + 0.45 * elapsed` pts/sec, `1.85×` if separated `> 5.5m` or crouched). Once both Player (`X >= 13.8`) and Target (`X >= 13.6`) enter the Back Alley, the gate slams shut & locks and 1v1 combat begins.
  6. **Scene 6 — Plant Fake Intel (`PlantingFakeIntel` -> `WIN`):** Defeating the true Spy transitions to `GamePhase.PlantingFakeIntel` inside the Back Alley. Walk up to the **Back Alley Dead-Drop Crate (`(23.0, 0.0, 2.8)`)** and press **`[E]`** (or click **`STAMP & SEND FAKE INTEL`**) to transmit `FAKE` disinformation to enemy command (`GameOverWin`).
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
   - Houses the **Back Alley Dead-Drop Crate (`AlleyDeadDropBox`)** at `(23.0, 0.0, 2.8)` (clear of the `Z = 0` combat lane) for **Scene 6 Fake Intel transmission** after neutralizing the Spy.
   - Accessible when a matching Lure unlocks & opens the Iron Gate (`LureLeadingToAlley`): Player and Target physically walk together across the gate (`Player X >= 13.8`, `Target X >= 13.6`), at which point the gate closes & locks and 1v1 combat begins.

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

## 5. Wider Vision Cones, Instant Turnaround Act Casual, Staring Suspicion & Walk-Along Escort

### 5.1 Wider Vision, Behind Arc & Staring/Tailing Suspicion (`TownDistrictConfig.asset`)
- **Vision Range:** `npcVisionRange = 10.5m` (up from `7.5m`; Ch. 02 escalates to `11.5m`).
- **Vision Half-Angle:** `npcVisionHalfAngleDeg = 68°` (`136°` total horizontal cone, up from `52°`; Ch. 02 escalates to `72°` / `144°`).
- **Distracted Vision:** Shrinks to `distractedVisionRange = 2.8m`, `distractedVisionHalfAngleDeg = 38°` for `10.0s` when given matching prop.
- **Crouch Stealth (`C` / `LeftCtrl`):** Scales effective vision detection distance by `crouchVisionRangeMultiplier = 0.68` (`10.5m -> 7.14m`), lowers player posture, and tints subtle crouch corner vignette.
- **Behind-the-Back Extraction Reach:** `stealthReachRange = 2.25m`, `behindArcMaxDot = -0.25f` (~`104.5°` behind NPC facing).
- **`[F]` Pluck Hair (Tier 1) & Instant 180° Turnaround (`PostPluckScrutiny`):**
  - Behind back -> succeeds, reveals surface craving mind-read, AND triggers **immediate 180° turnaround** (`NpcBehaviorState.PostPluckScrutiny`, `postPluckScrutinyDuration = 3.2s`).
  - Player gets `actCasualReactionGraceSeconds = 1.1s` to press **`[Space]` Act Casual** (auto-stands upright, relaxed walk `playerCasualWalkSpeed = 2.0 m/s`, innocent look-around pose).
  - Holding cover until scrutiny ends yields `+0` suspicion (`"Must have been the wind."`). Failing to act casual (staying crouched, sprinting, not pressing `[Space]` past grace, or cancelling early inside vision cone) spikes suspicion at `postPluckFailSuspicionRatePerSec = 22.0` pts/sec!
  - In front / inside vision cone -> CAUGHT (`+25` Suspicion, NPC alerts & turns).
- **`[R]` Pickpocket (Tier 2 -> Tier 3):** Behind back -> extracts Tier 2 (`Trust >= 30` or `Distracted`), then Tier 3 (`Trust >= 60` or `Distracted && Trust >= 40`). In front -> CAUGHT (`+35` Suspicion).
- **Staring / Tailing Suspicion (`TownExploration`):** Watching or trailing inside an NPC's vision cone within `stareDetectionRange = 7.5m` for longer than `stareGraceSeconds = 2.2s` without **Acting Casual (`[Space]`)** builds suspicion at `stareSuspicionRatePerSec = 5.0` pts/sec (`stareCrouchMultiplier = 1.6×` if crouched).

### 5.2 Suspicion Decay Over Time (Out of Sight)
- Each resident maintains an internal floating-point suspicion accumulator (`suspicionFloat`) plus a decay cooldown timer (`suspicionDecayCooldown`).
- Any suspicion spike (`+25` caught hair pluck, `+35` caught pickpocket, `+10` wrong prop, `+30` wrong lure bait, staring/scrutiny/escort escalation) resets the cooldown to `suspicionDecayDelaySeconds = 4.0s`.
- While in `GamePhase.TownExploration`, once cooldown `<= 0` AND the resident is not actively `Alerted`/`PostPluckScrutiny` with the player inside their vision cone, Suspicion cools down smoothly at `suspicionDecayRatePerSecond = 2.5` points/sec down to `suspicionMinFloor = 0`.
- Reaching `Suspicion >= 100` triggers immediate **LOSE (`SuspicionMaxed`)** — the resident alerts the district guard.

### 5.3 Physical Walk-Along Escort (`LureLeadingToAlley`)
- Matching lure bait unlocks & opens the Iron Gate (`X = 13.0`) and enters `GamePhase.LureLeadingToAlley` (player movement & camera stay **unlocked**, no warp).
- The lured NPC switches to `NpcBehaviorState.WalkingToAlley` (`npcWalkToAlleySpeed = 3.8 m/s`), physically following/walking alongside the player (`escortFollowStopDistance = 1.75m`) around the fountain and through the gate.
- While escorting, suspicion **never decays** and **accelerates with elapsed time**:
  - `rate = escortBaseSuspicionRatePerSec (2.8) + escortSuspicionAccelPerSec (0.45) * elapsedSeconds`
  - Multiplied by `escortSeparatedSuspicionMultiplier = 1.85×` whenever separation exceeds `escortMaxSeparationDistance = 5.5m` or the player crouches.
- When both Player (`X >= alleyEntryPlayerX = 13.8`) and Target (`X >= alleyEntryNpcX = 13.6`) cross into the Back Alley, the gate closes & locks and `AlleyCombat` starts.

---

## 6. Controls & Ultra-Minimal AAA UI

| Context | Key / Input | Action |
|---|---|---|
| **Menus / Cutscene** | Mouse Click / `Space` / `Esc` | Navigate Title (`MainMenu`), pick Chapter (`ChapterSelect`), advance/skip `IntroCutscene`, or pause via `[Esc]` in `TownExploration` / `LureLeadingToAlley` / `PlantingFakeIntel` |
| **Town Roam / Escort** | `WASD` / Arrows, `C`/`LeftCtrl`, `LeftShift`, `Space`, Mouse/`Q`/`X` | Walk (`4.6 m/s`), Crouch (`2.4 m/s`), Sprint (`6.4 m/s`), **Act Casual (`2.0 m/s`)**, Camera Orbit |
| **Stealth & World** | `E`, `G`, `F`, `R`, `Tab` | Pick up Prop / Talk / Plant Fake Intel (`E`), Quick Give (`G`), Pluck Hair (`F`), Pickpocket (`R`), Toggle Intel Dossier & `REAL`/`FAKE` Analysis (`Tab`) |
| **Dialogue / Lure** | `1`, `2`, `3`, `Esc` / Click | Observe & Talk / Give Item / Lure to Back Alley (`[1][2][3]` bait choices) |
| **Back Alley 1v1** | `WASD`, `J`/LMB, `K`/RMB, `Space`/`LeftShift` | Move, Light (`16`), Heavy (`32`), Parry (`0.28s` -> `1.6s` Stagger `1.5×`) / Block (`-75%` dmg) |

### UI Screen Coverage Contract
- **Exploration Default (`TownExploration`):** Only `MissionBriefBar` (`OBJECTIVE` + tiny key strip) is visible -> strictly **`< 10%`** of `1920×1080`.
- **Hidden Until Triggered:** `HeldPropChip`, `WorldPromptPill`, `WhisperSubtitleBar`, `EscortStatusPanel` (Top-Center during `LureLeadingToAlley`), `ScrutinyPromptPanel` (Top-Center during `PostPluckScrutiny`), `FakeIntelPanel` (Top-Center during `PlantingFakeIntel`), `DialogueInteractionView`, `IntelNotesOverlayView` (with `REAL`/`FAKE` stamp buttons), `CombatHUDView`, `EndStateOverlayView`, `MainMenuView`, `ChapterSelectView`, `IntroCutsceneView`.

---

## 7. Win & Lose Conditions

| Outcome | Reason Enum | Trigger |
|---|---|---|
| **WIN** | `AllThreatsNeutralized` | Active chapter's Spy (`Viktor` in Ch.01, `Elena` in Ch.02) is walked into Back Alley, defeated in 1v1 combat, **AND `FAKE` disinformation is planted at the Back Alley Dead-Drop** (`TransmitFakeIntel`) |
| **LOSE** | `KilledCivilian` | Player eliminates an innocent resident in Back Alley combat -> the real enemy spy escapes and transmits intelligence |
| **LOSE** | `PublicCombatViolation` | Player triggers `Light`/`Heavy` attack (`J`/`K`) while in `GameZone.TownDistrict` (including during `LureLeadingToAlley`) |
| **LOSE** | `SuspicionMaxed` | Any resident reaches `Suspicion >= 100` (from caught stealth, prolonged staring/tailing, failed post-pluck bluff, wrong items/baits, or stalling during walk-along escort) and alerts the district guard |
| **LOSE** | `PlayerDefeated` | Player HP reaches `0` in Back Alley combat |

---

## 8. v5 Steal QTE, Police Pursuit & Mission Failure

### 8.1 Pickpocket Quick-Time Event
- A valid `[R]` pickpocket starts a short, three-beat Quick-Time Event before the item is awarded. The prompt shows one direction at a time; press the matching movement direction within `0.8s` per beat. Any wrong input or timeout fails the attempt; all three correct inputs succeed.
- The sequence is generated at the start of the attempt, contains no repeated adjacent direction, and is shown with both an arrow and its current keyboard binding. Use the active Input System binding so the prompt follows remapped controls.
- During the QTE, pause player movement and the target's patrol, keep the camera stable, and ignore other stealth/combat actions. On success grant exactly the item/tier that the existing pickpocket rules allow. On failure grant no item and resolve as being caught by that NPC.
- Juice: brief camera push-in, restrained vignette, heartbeat/tension rise, three distinct timed prompt pulses, a sharp tactile/audio cue on failure, and a quiet confirmation cue plus target reaction on success. Effects must end cleanly on success, failure, pause, or scene reset.

### 8.2 Civilian-Reported Police Pursuit
- If a civilian catches the player through a failed pickpocket or reaches maximum suspicion, start a police pursuit instead of immediately ending the mission. Show a clear alert, pursuit direction/pressure indicator, and escape progress; disable stealing, dialogue, and combat while the chase is active, while keeping movement and camera control available.
- Escape by staying outside every pursuing officer's detection range and line of sight for `6.0s`. A successful escape increments `successfulEscapes` and returns to Town Exploration at the current position. Keep collected clues, verdicts, and chapter progress; clear the active civilian alert and reset pursuit-only state so the player can try again.
- Allow **three successful escapes** per mission. Each civilian report starts a pursuit while an escape remains. A successful escape returns the player to exploration and spends one of the three retries. Once all three escapes are used, the next civilian report ends the mission as `MissionFailed`. Being caught during any pursuit also ends the mission; arrest never silently teleports the player to safety.
- Pursuit and escape timers pause when the game is paused. Re-entering a menu/cutscene or ending the mission clears all pursuit actors, prompts, and timers.

### 8.3 Spy Detection & Failure
- If the active chapter's Spy catches the player (including a failed theft or suspicion reaching the alert threshold), end the mission immediately with `MissionFailed`; do not start a police pursuit or consume civilian escape allowances.
- Keep existing loss rules for public violence, killing a civilian, and combat defeat. The new police rule replaces only the immediate civilian suspicion-loss path.

### 8.4 Player-Facing Feedback
- Display `ภารกิจล้มเหลว` when the Spy catches the player or police arrest them after all three successful escapes.
- During pursuit, display the number of successful escapes used (`0/3` through `3/3`) and a readable escape timer. Use localized Thai text and accessible visual/audio feedback; do not rely on color alone.
