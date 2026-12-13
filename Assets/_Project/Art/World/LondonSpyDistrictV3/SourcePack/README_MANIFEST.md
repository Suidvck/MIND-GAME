# Cold War 1964 London Spy District — 3D Map Pack (V3 QA-Fixed)

## Technical Specification
- **Format**: glTF 2.0 Binary (`.glb`)
- **Scale**: `1 unit = 1 meter`
- **Coordinate System**: Right-handed, `Y-up` (`+Y` up, `-Z` North, `+X` East)
- **Footprint**: `X [-19.5, +19.5]` (39 m) × `Z [-22.5, +22.5]` (45 m), `Y [-0.58, +16.1]`
- **Ground Elevations**:
  - Roadway tarmac: `Y = 0.00 m`
  - Spy Alleys & Cut-Throughs: `Y = 0.06 m`
  - Pedestrian Sidewalks & Curbs (flush): `Y = 0.16 m`
- **Topology & Shading (V3 Upgrade)**:
  - Vertex welding enabled across all 18 modules & Master GLB (`V/T = 1.88`, down from `3.00`)
  - 100% world-space box-projected `TEXCOORD_0` UVs (`1 UV = 1 m`) on every primitive (`48/48`)
  - Material-merged Master GLB: **`48` draw calls** (down from `317`)
  - Emissive glow factors on streetlamps and warm/amber windows (`3` emissive materials)

## V2 -> V3 Master Metrics
| Metric | V2 (Before QA Fix) | V3 (After QA Fix) | Change |
| :--- | ---: | ---: | ---: |
| **File Size** | 30.92 MB | **15.73 MB** | **-49.1%** |
| **Triangles** | 383,068 | **228,268** | **-40.4%** |
| **Vertices** | 1,149,204 (V/T 3.00) | **428,153 (V/T 1.88)** | **-62.7%** |
| **Draw Calls** | 317 | **48** | **-84.9%** |
| **UV Coverage** | 0% (0/317) | **100% (48/48)** | **+100%** |

## Included Files
- `cold_war_london_spy_map_v3_fixed.glb` — Merged, material-batched master map
- `london_map/` — All 18 individual modular V3 `.glb` assets (buildings 01–10, environment 11–12, gritty details 13–18)
- `updated_characters/` — Height-fixed `03_chef.glb` (`1.853 m`) & `08_wizard_scholar.glb` (`1.880 m`)
- `cold_war_london_map_v3_preview.png` — 4-angle V3 showcase render

## Key QA Fixes Applied in V3
1. **Engine & Topology**: Auto-welded vertices, 100% `TEXCOORD_0` UVs, emissive windows/lamps, material-batched master GLB (`48` draw calls), poly count slashed by `~45%+` across all detail packs (`detail_13..18`).
2. **Navigation & Clearance**: Shifted Routemaster Bus to `(-1.35, 8.2)` freeing North cut-through & centerline; tucked sidewalk café/planters/Embassy portico/K6 booths for `>= 1.05–1.25 m` continuous sidewalk clearance; converted West Alley fire-escape bottom flight to `Y=2.2m` drop-ladder (`1.92 m` clear alley).
3. **Architecture & Grounding**: Fixed Savoy Theatre blade sign (`S A V O Y`), reversed Underground stairs to descend (`Y=0.16 -> -0.50`) with `1.94 m` gate opening, added stone corbels under Brick Archway & steel knee-braces under Warehouse Catwalk, snapped all floating doors/pipes/lids/pallets/lamps/bumper/headlight flush.
4. **Zero Z-Fighting & 1964 Accuracy**: Eliminated 64+ ground coplanar overlaps, flushed curbs to `Y=0.160`, single-layer slate-blue rain puddles, removed all 8 anachronistic AC units (replaced with cast-iron vents/flues) & replaced post-1965 Worboys blue arrow with 1964 pre-Worboys striped pole.
