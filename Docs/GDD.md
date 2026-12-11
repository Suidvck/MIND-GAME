# MIND GAME — Game Design Document (3-Day Jam Prototype)

## 1. High Concept
- **Title:** MIND GAME
- **Genre:** Cold War Counter-Intelligence / Social Manipulation & 1v1 Tactical CQC
- **Platform & Stack:** Unity 3D (`6000.3.29f1`, URP `17.3.0`), C#, Unity Input System (`activeInputHandler = 2`), uGUI (`LegacyRuntime.ttf`).
- **Visuals Constraint:** Strictly **placeholder geometry & basic UI only** (colored boxes, capsules, cylinders, solid URP Lit materials, simple panels/sliders/buttons). Zero custom art assets, textures, or skeletal animations.

---

## 2. Single Scene Layout (2 Zones)
Scene path: `Assets/_Project/Scenes/MindGame.unity`

1. **Checkpoint Zone (Public):**
   - Guard desk (`-0.40, 0.50, 0.00`) where incoming NPCs arrive one by one in a queue.
   - Small prop shelf (`1.15, 0.60, 0.35`) holding 3 pickable items: **Coffee**, **Cigarette**, **Newspaper**.
   - Public combat here is strictly forbidden — any attack attempt triggers immediate **LOSE (`PublicCombatViolation`)**.
2. **Backroom Zone (Private Arena):**
   - Enclosed room (`X: 7..19, Z: -5..+5`) behind a lockable heavy steel door at `X = 7.0`.
   - Accessible only when a Lure attempt succeeds; door unlocks, Player and NPC relocate inside, door closes and locks, initiating 1v1 combat.

---

## 3. Core Systems Specification

### 3.1 NPC & Data System (Data-Driven `ScriptableObject` + JSON-Serializable DTOs)
- Roles: `NpcRole.Civilian` and `NpcRole.Spy`.
- Runtime Stats:
  - `Suspicion` (`0–100`)
  - `Trust` (`0–100`)
  - `AttentionState` (`LookingAtPlayer`, `LookingAway`, `Distracted`)
- Each NPC carries 3 stealable personal items (`StealableItemData`):
  - **Tier 1 (Surface):** Reveals an immediate craving matching one `ShelfItemType`.
  - **Tier 2 (Personal):** Reveals true identity/secret (confirms Civilian or Spy + cover hint for Lure).
  - **Tier 3 (Core):** Reveals combat weapon, preferred `AttackSide`, and tactical weakness label.

#### Sample NPC #1 — Ivan Petrov (`npc_civilian_ivan`)
- **Role:** `NpcRole.Civilian`
- **Cover Identity:** `"Turbine Mechanic — Sector 4"`
- **Coat Color:** `#4A6B8A` (Blue-Gray)
- **Initial Stats:** `Suspicion = 10`, `Trust = 15`
- **Craving Item:** `ShelfItemType.Coffee`
- **Stealable Items:**
  - **Tier 1 (`Frostbitten Thermos Lid`):** `"Freezing out here... my hands are shaking, I desperately need hot coffee."`
  - **Tier 2 (`Folded Family Photo`):** `"Just a tired turbine mechanic from Sector 4. My daughter's medicine is waiting on the east side — no politics, no secrets."`
  - **Tier 3 (`Heavy Steel Wrench`):** `"Carries an old wrench in left coat pocket for self-defense; swings clumsily from the left."` (`AttackSide.Left`, Weakness: `"Clumsy Left Wrench Swing"`)
- **Lure Baits (3 Options):**
  0. **[MATCH]** `"Your Sector 4 factory pass has a discrepancy — step into the backroom."`
  1. `"Border command flagged your diplomatic pouch — come with me."`
  2. `"You match an informant from the radio tower — backroom, now."`
- **Combat Profile:** `maxHp = 75`, `lightDamage = 10`, `heavyDamage = 18`, `primaryAttackSide = AttackSide.Left`.

#### Sample NPC #2 — Viktor Volkov (`npc_spy_viktor`)
- **Role:** `NpcRole.Spy`
- **Cover Identity:** `"Envoy — Ministry of Timber"`
- **Coat Color:** `#5A2D32` (Dark Charcoal/Crimson)
- **Initial Stats:** `Suspicion = 20`, `Trust = 10`
- **Craving Item:** `ShelfItemType.Cigarette`
- **Stealable Items:**
  - **Tier 1 (`Empty Matchbook`):** `"Nerves are frayed... I'm shaking, I desperately need a cigarette to steady my hands."`
  - **Tier 2 (`Ciphered Microfilm Tin`):** `"CONFIRMED SPY — Fake 'Ministry of Timber' envoy! Real mission: smuggle encrypted rail blueprints to the safehouse behind the Old Foundry."`
  - **Tier 3 (`Hidden Boot Sheath`):** `"Knife hidden in right boot — always lunges and strikes from the RIGHT side after a brief shoulder drop."` (`AttackSide.Right`, Weakness: `"Right-Side Boot Knife"`)
- **Lure Baits (3 Options):**
  0. `"Your Sector 4 factory quota is overdue — step inside."`
  1. **[MATCH]** `"Ministry of Timber? Your Old Foundry transit seal needs private inspection in the backroom."`
  2. `"We found unpaid train tickets under your name — follow me."`
- **Combat Profile:** `maxHp = 100`, `lightDamage = 14`, `heavyDamage = 26`, `primaryAttackSide = AttackSide.Right`.

---

### 3.2 Steal & Mind-Read Mechanic
- **Attention Cycle:** NPC alternates between `LookingAtPlayer` (`3.5s–5.0s`) and `LookingAway` (`2.5s–3.5s`). Giving a matching craving item forces `Distracted` (`7.0s`).
- **Access Requirements:**
  - **Tier 1:** Always accessible (`Trust >= 0`).
  - **Tier 2:** Requires `Trust >= 30` **OR** `AttentionState == Distracted`.
  - **Tier 3:** Requires `Trust >= 60` **OR** (`AttentionState == Distracted` **AND** `Trust >= 40`).
- **Resolution:**
  - If `AttentionState == LookingAtPlayer`: Steal **FAILS (Caught)** and spikes Suspicion (`+25` Tier 1, `+30` Tier 2, `+35` Tier 3).
  - If `AttentionState == LookingAway` or `Distracted` AND tier access requirement is met: Steal **SUCCEEDS**, records the item & quote in the **Mind-Read Log UI**. Stealing Tier 3 activates `HasTier3CombatBuff = true`.

---

### 3.3 Manipulation / Build Trust System
- Player selects or clicks a shelf item (`Coffee`, `Cigarette`, `Newspaper`) and gives it to the current NPC.
- **Craving Match:** `Suspicion -20` (clamped `0..100`), `Trust +35` (clamped `0..100`), NPC enters `Distracted` for `7.0s`.
- **Wrong Item:** `Suspicion +10`, NPC rejects item, no distraction granted.

---

### 3.4 Decision & Lure Phase
- **Approve (Let Pass):**
  - If `Civilian`: NPC walks toward exit border, spawns next NPC in queue. If queue complete with all threats neutralized -> **WIN**.
  - If `Spy`: Immediate **LOSE (`SpyAllowedToPass`)**.
- **Lure to Backroom:**
  - Opens 3-option Bait dialogue modal populated from the current NPC's `lureBaits`.
  - **Matching Bait:** Lockable door opens, Player and NPC relocate to Backroom arena spawns, door closes and locks, game enters `GamePhase.BackroomCombat` in `GameZone.Backroom`.
  - **Wrong Bait:** `Suspicion +30` (triggers `SuspicionMaxed` Lose if `Suspicion >= 100`).

---

### 3.5 Backroom 1v1 Combat System
- **Arena Bounds:** `X: [8.0, 18.0]`, `Z: [-4.0, 4.0]`.
- **Player Controls:**
  - Movement: `WASD` / Arrow Keys (auto-faces enemy during combat).
  - `Light Attack` (`J` / Left Mouse Button / HUD button): `16` dmg, fast startup (`0.12s`), active (`0.15s`), recovery (`0.22s`), range `2.3m`.
  - `Heavy Attack` (`K` / Right Mouse Button / HUD button): `32` dmg, slower startup (`0.34s`), active (`0.20s`), recovery (`0.42s`), range `2.5m`.
  - `Parry / Block` (`Space` / `LeftShift` / HUD button):
    - **Perfect Parry** (pressed within `0.28s` before impact): Negates 100% damage and **Staggers** enemy for `1.6s` (staggered enemy takes `1.5×` damage).
    - **Block Hold** (held outside parry window): Reduces incoming damage by `75%` (`0.25×` multiplier).
- **Enemy AI:** Approaches within `2.2m`, enters Telegraph wind-up (`0.55s` base) signaling `primaryAttackSide`, executes Active strike (`0.18s`), followed by Recovery (`0.70s`).
- **Tier 3 Mind-Read Combat Buff:**
  - Extends enemy telegraph duration by `+0.45s` (`0.55s -> 1.00s`).
  - Doubles directional telegraph visual indicator size (`2×`) with high-visibility cyan/yellow flash + HUD parry warning naming the Tier 3 weakness.
  - Player's **first landed attack** deals `2.0×` damage (`tier3FirstHitDamageMultiplier = 2.0`).

---

### 3.6 Win & Lose Conditions
| Outcome | Reason Enum | Trigger |
|---|---|---|
| **WIN** | `AllThreatsNeutralized` | Queue completed: every Civilian approved and every Spy defeated in Backroom |
| **LOSE** | `KilledCivilian` | Player kills a Civilian in Backroom combat |
| **LOSE** | `PublicCombatViolation` | Player initiates attack (`Light`/`Heavy`/HUD button) while in `GameZone.Checkpoint` |
| **LOSE** | `SpyAllowedToPass` | Player clicks `Approve (Let Pass)` on a Spy |
| **LOSE** | `SuspicionMaxed` | Current NPC `Suspicion >= 100` (Spy flees / opens fire) |
| **LOSE** | `PlayerDefeated` | Player HP reaches `0` in Backroom combat |
