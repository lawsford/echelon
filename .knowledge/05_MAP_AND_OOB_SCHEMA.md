# 05 — Map, Chunk Streaming & Order of Battle (OOB) Schema (POC)

*Last Updated: 2026-12-28*

## 1. Coordinate System & Scale
- **World Units**: 1.0 unit = **1.0 meter** in 64-bit double precision (`WorldPos2D(double X, double Z)`).
- **Initial Theater**: `32,000 m × 20,000 m` (640 km² bounding box) containing two fictional Liechtenstein-sized warring nations (~165 km² each) separated by the contested **Vorn River Valley**:
  - **Valdoria** (West, Blue / NATO-doctrine 2020s force): Capital *Alderburg*, secondary city *Vesten*, airfields, supply camps, armored/mechanized divisions.
  - **Korsenia** (East, Red / Modernized Eastern 2020s force): Capital *Krasnovik*, secondary city *Ostrava-East*, airfields, supply camps, tank/motor-rifle divisions.
- **Floating Origin Rendering**:
  - Camera tracks `CameraWorldPos` in `double` meters.
  - Every rendered mesh/instance transforms via `render_pos_f32 = (world_f64 - camera_f64) as float32`, maintaining sub-millimeter stability even if theater scale expands to 4,000 km (all of Europe).

## 2. Zoom Tiers (Orthographic Viewport Width in Meters)

| Tier | Viewport Width (m) | Visible Map Features | Visible Military Entities | Animations |
| :--- | :--- | :--- | :--- | :--- |
| **A** | `14,000 – 45,000` | Country borders, elevation atlas, river, major cities, command centers | **Divisions** (NATO APP-6) | None |
| **B** | `5,000 – 14,000` | Smaller towns & villages appear | **Brigades** (NATO APP-6) | None |
| **C** | `1,800 – 5,000` | City districts, highways, bridges, airfields, supply camps, depots | **Battalions & Installations** (NATO APP-6) | None |
| **D** | `450 – 1,800` | Streamed 256 m chunks: local roads, individual buildings | **Tank columns & infantry clusters** | Limited (movement) |
| **E** | `60 – 450` | Tactical building markers (**Sniper Nest**, **Ammo Depot**, **FOB**), **trenches**, fortifications | **Individual tanks, artillery, infantry squads** | Full (turrets, projectiles, arcs, explosions, wrecks) |

## 3. Chunk Streaming (Levels D–E)
- **Chunk Size**: `256 m × 256 m`.
- **Activation Rule**: Chunks only materialize when `ViewWidthMeters <= 2,000 m` (Level D transition & below). Above 2,000 m, all micro chunks are cleanly unloaded to keep memory and draw calls flat.
- **Deterministic Generation**: Each `(ChunkX, ChunkZ)` derives a deterministic 64-bit seed from `(TheaterSeed, ChunkX, ChunkZ)` and generates:
  - Urban/town streets & building footprints (`Residential`, `HighRise`, `Warehouse`, `Industrial`, `Bunker`, `Hangar`)
  - Tactical building traits (`[Flags] BuildingTacticalTrait`: `SniperNest`, `AmmoDepot`, `ForwardBase`)
  - Zig-zag `TrenchSegment` fortifications along the contested Line of Contact (`X ≈ 15,200..16,800 m`).

### Ground & Water Rendering (2026-12-28)
- **One ground surface**: `TerrainHeightfield` (32 m grid) is both what is drawn and what `SampleVisualY` samples. Never place objects with raw `SampleElevationMeters`; it can differ from the visible triangles.
- **One river**: test "is this dry?" with `GetRiverSignedDistance`, not `GetBorderX` (the river wanders up to 45 m from the border). The bed is always below `RiverWaterLevelMeters`; unit tests enforce this.
- **Shaders** (`src/Echelon.Godot/Shaders/`): `terrain` (natural ground at D–E, atlas at A–B, blended at C), `water`, `road`, `atlas_line`. Textures are generated at startup by `MapMaterials`; there are no terrain image files.
- **Asset imports**: Godot keeps showing old models until `--import` runs with `DOTNET_ROOT` set. `verify_poc.ps1` and `export_windows.ps1` both do this.

## 4. Order of Battle (OOB) Hierarchy (2020s Demo Force)
- **2 Factions** (Valdoria, Korsenia)
- **4 Divisions** (Level A markers) → **12 Brigades** (Level B markers) → **36 Battalions** (Level C markers) → **72 Columns/Clusters** (Level D moving formations) → **~4,320 Individual Tactical Units** (Level E GPU-instanced tanks, self-propelled artillery, IFVs, and infantry squads).
- Contested border sectors run a live Level E tactical showcase (tank direct-fire tracers, ballistic SPG arcs, explosions, and smoking wreck state transitions) whenever viewed at Level E.
