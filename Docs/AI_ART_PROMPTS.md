# MIND GAME — AI Image Generation Prompt List & Unity Drop-In Paths

All generated images automatically load into the game when placed at the exact `Assets/_Project/Resources/...` path below (PNG format recommended). No code edits required — leave any slot empty and the built-in AAA Noir procedural UI renders cleanly as fallback.

## Art Direction Lock (Apply Consistently Across All Prompts)
- **Style:** Painterly Cold War espionage noir concept art (`Dishonored` × `Hitman` × 1960s Eastern European cinema).
- **Color Palette:** Obsidian charcoal (`#0B0F15`), brushed warm brass (`#C8A253`), cold slate mist (`#384A5E`), muted crimson accents (`#9E2A2B`), subtle cyan mind-read glow (`#48CAE4`).
- **Shared Negative Prompt (Paste into Negative Field):**
  `text, watermark, signature, logo, ui elements, buttons, neon cyberpunk, bright saturated colors, anime, chibi, cartoon, modern smartphones, blurry, lowres, deformed hands, extra fingers`

---

## Quick Drop-In Asset Table

| # | Asset Slot | Unity Drop-In Path (`PNG`) | Aspect / Size | Priority |
|---|---|---|---|---|
| 1 | Main Menu Key Art | `Assets/_Project/Resources/Art/Menu/TitleKeyArt.png` | `16:9` (`1920×1080`) | High |
| 2 | Chapter 1 Banner | `Assets/_Project/Resources/Art/Chapters/Ch1_FoundryWhisper.png` | `16:9` (`1280×720`) | High |
| 3 | Chapter 2 Banner | `Assets/_Project/Resources/Art/Chapters/Ch2_WinterCourier.png` | `16:9` (`1280×720`) | High |
| 4 | Chapter 3 Classified Banner | `Assets/_Project/Resources/Art/Chapters/Ch3_BerlinWire.png` | `16:9` (`1280×720`) | Medium |
| 5 | Cutscene Beat 1 (Square) | `Assets/_Project/Resources/Art/Cutscene/Cutscene_01_Square.png` | `16:9` (`1920×1080`) | High |
| 6 | Cutscene Beat 2 (Crowd) | `Assets/_Project/Resources/Art/Cutscene/Cutscene_02_Crowd.png` | `16:9` (`1920×1080`) | High |
| 7 | Cutscene Beat 3 (Alley Gate) | `Assets/_Project/Resources/Art/Cutscene/Cutscene_03_AlleyGate.png` | `16:9` (`1920×1080`) | High |
| 8 | Portrait: Ivan Petrov | `Assets/_Project/Resources/Art/Portraits/Portrait_Ivan.png` | `3:4` (`768×1024`) | High |
| 9 | Portrait: Nadia Morozova | `Assets/_Project/Resources/Art/Portraits/Portrait_Nadia.png` | `3:4` (`768×1024`) | High |
| 10 | Portrait: Viktor Volkov | `Assets/_Project/Resources/Art/Portraits/Portrait_Viktor.png` | `3:4` (`768×1024`) | High |
| 11 | Portrait: Boris Kalinin | `Assets/_Project/Resources/Art/Portraits/Portrait_Boris.png` | `3:4` (`768×1024`) | Medium |
| 12 | Portrait: Elena Krylova | `Assets/_Project/Resources/Art/Portraits/Portrait_Elena.png` | `3:4` (`768×1024`) | High |
| 13 | Portrait: Dmitri Sokolov | `Assets/_Project/Resources/Art/Portraits/Portrait_Dmitri.png` | `3:4` (`768×1024`) | Medium |
| 14 | Icon: Coffee | `Assets/_Project/Resources/Art/Icons/Icon_Coffee.png` | `1:1` (`512×512`) | Optional |
| 15 | Icon: Cigarette | `Assets/_Project/Resources/Art/Icons/Icon_Cigarette.png` | `1:1` (`512×512`) | Optional |
| 16 | Icon: Newspaper | `Assets/_Project/Resources/Art/Icons/Icon_Newspaper.png` | `1:1` (`512×512`) | Optional |
| 17 | Icon: Pluck Hair | `Assets/_Project/Resources/Art/Icons/Icon_PluckHair.png` | `1:1` (`512×512`) | Optional |
| 18 | Icon: Pickpocket | `Assets/_Project/Resources/Art/Icons/Icon_Pickpocket.png` | `1:1` (`512×512`) | Optional |

---

## 1. Main Menu Key Art

- **Path:** `Assets/_Project/Resources/Art/Menu/TitleKeyArt.png` (`16:9`, `1920×1080`)
- **Prompt:**
  > Painterly Cold War espionage noir key art, wide 16:9 composition with negative space on the left third for title menu UI, a lone counter-intelligence operative in a dark wool trenchcoat and tilted fedora standing in misty shadows on the right half overlooking a wet cobblestone 1968 Eastern European town square, warm amber gas streetlamps cutting through slate-blue fog, distant silhouettes near a stone fountain and iron alleyway gate, subtle faint cyan mind-reading wisp around a gloved hand, oil-on-canvas painterly realism, Dishonored and classic film noir mood, deep obsidian shadows, muted brass highlights, no text

---

## 2. Chapter Select Banners (`16:9`, `1280×720`)

### Ch. 01 — The Foundry Whisper
- **Path:** `Assets/_Project/Resources/Art/Chapters/Ch1_FoundryWhisper.png`
- **Prompt:**
  > Painterly Cold War noir scene of an eerie 1960s Eastern European cobblestone plaza at dusk, warm amber light spilling from a small corner cafe window onto wet stone, a tall shadowy figure in a dark crimson-lined overcoat smoking near a stone fountain and an iron-gated factory alleyway, fog drifting low, rich painterly brushwork, obsidian and warm brass palette, cinematic wide angle, no text

### Ch. 02 — Winter Courier
- **Path:** `Assets/_Project/Resources/Art/Chapters/Ch2_WinterCourier.png`
- **Prompt:**
  > Painterly Cold War noir illustration of a snowy 1968 Soviet-era square past midnight, frost around iron streetlamps, a poised woman in a plum wool coat and fur collar walking briskly past a wooden newsstand carrying a leather diplomatic satchel, crisp crimson warning tint in the fog, moody slate shadows and brass light glints, Dishonored painterly style, no text

### Ch. 03 — The Berlin Wire (Classified Preview)
- **Path:** `Assets/_Project/Resources/Art/Chapters/Ch3_BerlinWire.png`
- **Prompt:**
  > Desaturated monochrome Cold War reconnaissance illustration of a fog-drenched concrete border crossing at night, barbed wire silhouettes, searchlight cones piercing mist, shadowy guard booth, high-contrast charcoal ink and aged silver-halide film texture, ominous classified dossier mood, no text

---

## 3. Intro Cutscene Keyframes (`16:9`, `1920×1080`)

### Cutscene Beat 1 — East District Square
- **Path:** `Assets/_Project/Resources/Art/Cutscene/Cutscene_01_Square.png`
- **Prompt:**
  > Dramatic high-angle cinematic establishing painting of a 1968 Cold War Eastern European town plaza at night, wet cobblestones reflecting warm brass streetlamps, central stone fountain surrounded by cafe patio, corner newsstand, and tobacco kiosk, moody blue-slate fog and deep charcoal shadows, painterly concept art, ultra-wide cinema lens feel, no text

### Cutscene Beat 2 — Blending Into the Crowd
- **Path:** `Assets/_Project/Resources/Art/Cutscene/Cutscene_02_Crowd.png`
- **Prompt:**
  > Atmospheric Cold War stealth concept painting at street level, six pedestrians in dark 1960s overcoats and hats conversing and walking near misty streetlamps, foreground operative crouched slightly in shadow behind a stone pillar reaching silently toward a suspect's shoulder with faint cyan mind-read aura, tense surveillance mood, Dishonored painterly realism, no text

### Cutscene Beat 3 — Behind the Iron Gate
- **Path:** `Assets/_Project/Resources/Art/Cutscene/Cutscene_03_AlleyGate.png`
- **Prompt:**
  > Moody Cold War noir painting looking through a half-open wrought-iron alleyway gate under a single harsh overhead tungsten lamp into a narrow wet brick courtyard of an old foundry, deep dramatic shadows, subtle glint of steel, cold obsidian and warm brass contrast, cinematic tension, no text

---

## 4. Resident Dossier Portraits (`3:4`, `768×1024`)

### Resident #1 — Ivan Petrov (Turbine Mechanic)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Ivan.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of a tired working-class Slavic turbine mechanic in his late 40s, weathered kind face, stubble, blue-gray heavy wool work coat and flat cap, warm side key light against dark charcoal studio backdrop, painterly realism, classic espionage file photo mood, no text

### Resident #2 — Nadia Morozova (City Archivist)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Nadia.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of an observant Eastern European female city archivist in her 30s, dark hair tied back, wire-rim glasses, muted forest-green wool coat and scarf, sharp intelligent gaze, moody painterly rim light on obsidian dark background, Dishonored painterly style, no text

### Resident #3 — Viktor Volkov (Ministry of Timber Envoy)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Viktor.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of a tall, cold-eyed Eastern European intelligence operative posing as a trade envoy in his early 40s, sharp cheekbones, swept-back hair, dark burgundy-charcoal trenchcoat with upturned collar, half-lit face in chiaroscuro shadow, suspicious calculating expression, painterly noir realism, no text

### Resident #4 — Boris Kalinin (Night Watchman)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Boris.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of a burly veteran night watchman in his 50s, thick mustache, heavy brown leather-trimmed greatcoat and peaked watchman cap, stoic dutiful eyes, warm amber lantern light on one cheek against dark charcoal background, painterly realism, no text

### Resident #5 — Elena Krylova (Diplomatic Courier)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Elena.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of an enigmatic poised female diplomatic courier in her late 20s, structured dark plum wool coat, subtle pearl pin, composed unreadable half-smile, dramatic chiaroscuro tungsten lighting against obsidian background, painterly espionage noir art, no text

### Resident #6 — Dmitri Sokolov (Night Tram Conductor)
- **Path:** `Assets/_Project/Resources/Art/Portraits/Portrait_Dmitri.png`
- **Prompt:**
  > 1968 Cold War dossier head-and-shoulders portrait of a lean young Eastern European night tram conductor in his late 20s, dark navy conductor coat with brass buttons and visored cap, slightly restless expression, cool slate rim light against deep charcoal backdrop, painterly realism, no text

---

## 5. Diegetic Prop & Stealth Action Icons (`1:1`, `512×512`)

### Icon: Coffee
- **Path:** `Assets/_Project/Resources/Art/Icons/Icon_Coffee.png`
- **Prompt:**
  > Minimalist high-end AAA game HUD icon on solid dark obsidian `#0B0F15` circular badge, vintage steaming enamel coffee cup in brushed gold-brass `#C8A253` and crisp cream highlights, clean vector-painterly emblem style, sharp silhouette, centered, no text

### Icon: Cigarette
- **Path:** `Assets/_Project/Resources/Art/Icons/Icon_Cigarette.png`
- **Prompt:**
  > Minimalist high-end AAA game HUD icon on solid dark obsidian `#0B0F15` circular badge, vintage 1960s flip-top cigarette pack with thin curling smoke wisp in brushed brass `#C8A253` and pale ivory highlights, clean espionage UI emblem, centered, no text

### Icon: Newspaper
- **Path:** `Assets/_Project/Resources/Art/Icons/Icon_Newspaper.png`
- **Prompt:**
  > Minimalist high-end AAA game HUD icon on solid dark obsidian `#0B0F15` circular badge, folded broadsheet newspaper in warm aged parchment and brushed brass `#C8A253` linework, crisp UI silhouette, centered, no text

### Icon: Pluck Hair (Mind-Read)
- **Path:** `Assets/_Project/Resources/Art/Icons/Icon_PluckHair.png`
- **Prompt:**
  > Minimalist high-end AAA game HUD icon on solid dark obsidian `#0B0F15` circular badge, delicate single hair strand held by fine silver tweezers emitting subtle glowing cyan `#48CAE4` mind-read ripples, sharp espionage emblem, centered, no text

### Icon: Pickpocket
- **Path:** `Assets/_Project/Resources/Art/Icons/Icon_Pickpocket.png`
- **Prompt:**
  > Minimalist high-end AAA game HUD icon on solid dark obsidian `#0B0F15` circular badge, gloved stealth hand lifting a concealed metal dossier tin from a coat pocket in brushed brass `#C8A253` and slate highlights, clean iconic silhouette, centered, no text

---

## 6. Optional Seamless Environment Textures (`1:1`, `1024×1024`, PBR Albedo)
*(Optional material upgrades if you want textured plaza floors/walls in Unity Inspector)*
- **Town Cobblestone (`Tex_Cobblestone_Albedo.png`):** `Seamless tileable top-down PBR albedo texture of damp 1960s dark gray European cobblestones with subtle mortar joints, even flat overcast lighting, no harsh shadows, 4k photoreal game texture`
- **Cold War Concrete Plaster (`Tex_Masonry_Albedo.png`):** `Seamless tileable PBR albedo texture of weathered 1960s Eastern European gray plaster masonry wall with subtle soot stains, even flat diffuse lighting, no shadows, photoreal game texture`
- **Wet Back Alley Brick (`Tex_AlleyBrick_Albedo.png`):** `Seamless tileable PBR albedo texture of aged dark red-brown industrial foundry brick wall with damp grime, flat diffuse lighting, no shadows, photoreal game texture`
- **Brushed Iron Gate (`Tex_SteelGate_Albedo.png`):** `Seamless tileable PBR albedo texture of dark oxidized brushed iron metal with subtle rivets and scratches, flat lighting, photoreal game texture`
