# 03 — Decisions Log, Setup Status & Next Steps

*Last Updated: 2026-12-28*

## Locked Decisions

| Date | Decision | Selection | Rationale |
| :--- | :--- | :--- | :--- |
| 2026-12-28 | **Game & Repo Name** | **Echelon** (`echelon`) | Mirrors military command tiers (Division→Squad) and Levels A–E zoom hierarchy. |
| 2026-12-28 | **Development Model** | **100% AI-Agent-Only** (code + assets) | Owner will not read or write code; every workflow must be CLI-driven, statically checked, and self-verifying. |
| 2026-12-28 | **Perspective & Camera** | **Orthographic 3D** (locked isometric angle, no rotation in Build 1) | Eliminates 2D Y-sorting bugs, gives terrain elevation + independent turret rotation + crisp isometric readability. |
| 2026-12-28 | **Game Engine** | **Godot 4.8 (.NET 10 / C#) — Code-First** | Fastest agent compile/test loop (`Echelon.Core` pure C# + `Echelon.Godot` thin renderer), plain-text repo, native glTF 2.0 (`.glb`), MIT license, easy automated screenshot QA. |
| 2026-12-28 | **Asset Methodology** | **Portable Blender 4.5 LTS CLI (`bpy`) + Automated QA** | Installed portably at `%LOCALAPPDATA%\Programs\Blender` (zero UAC). See [`04_AI_ASSET_PIPELINE.md`](./04_AI_ASSET_PIPELINE.md). |
| 2026-12-28 | **Asset Binary Storage** | **Source-Only in Git + Tagged Local Cache (Future 5 TB Google Drive Sync)** | `assets/generated/` tagged `[REBUILDABLE]` (never backed up); `assets/external_sync/` tagged `[EXTERNAL-SYNC-REQUIRED]` with tracked `SYNC_REQUIRED.md` + `manifest.json` targeting owner's 5 TB Google Drive vault. |
| 2026-12-28 | **Renderer & Town Visuals** | **Godot 4.8 `Forward+` (Vulkan) + Fixed 9 Reference Buildings** | Directional shadows (Levels D–E), SSAO, ACES tonemapping, Sky reflections; towns parameterized by 9 Central European PBR `.glb` archetypes (`BuildingArchetype` 0..8) with `BuildingDamageState` (`Intact`/`Damaged`/`Ruined`/`Rubble`) future-proofed for shelling/bombing. Level E combat animations temporarily frozen during visual passes. |
| 2026-12-28 | **Building Conversions & Core Mechanics (M8)** | **7 Composable Conversions (All Unconverted at T=0) + Dynamic Edge Borders + Hourly Clock + Terrain/Size Speeds** | Finalized 7 composable properties (`SniperOverlook`, `AmmoLogisticsDepot`, `ForwardCommandPost`, `ReinforceableShelter`, `CommsAndEwRelay`, `VehicleConcealmentBay`, `FieldMedicalCamp`; civilian sensitivity removed). Borders start strictly at outer map edges at T+0h and expand dynamically as both AI armies advance at unit-, battalion-size-, and surface-dependent speeds (`Rail` → `Highway` → `Bridge` → `MainRoad` → `UrbanStreet` → `Plains` → `Highlands` → `Forest` → `RiverFord`). See [`06_MECHANICS_AND_STRUCTURES.md`](./06_MECHANICS_AND_STRUCTURES.md). |

---

## Step 1: Repository & Infrastructure Status
- [x] Verified GitHub SSH authentication as `lawsford` (`ssh -T git@github.com`)
- [x] Cloned `git@github.com:lawsford/echelon.git` (default branch: `master`) into `C:\repo\lawsford\echelon`
- [x] Wrote strictly agent-only root [`README.md`](../README.md) and `.gitignore`
- [x] Populated `.knowledge/` memory files (`README.md`, `01`–`04`)
- [x] Committed and pushed initial setup to `origin/master`
- [ ] *(Optional — Owner)* Set GitHub repository description on Web UI (SSH cannot modify GitHub repo metadata without GitHub API/`gh` CLI). Suggested description:
  > *Echelon — 2020s modern all-out warfare strategy game spanning seamless regional atlas-to-trench zoom levels (A–E), built with a 100% AI-agent-driven Godot 4 (.NET/C#) Orthographic 3D pipeline.*

---

## Step 2: Pre-Alpha POC Skeleton Status — COMPLETE (2026-12-28)
- [x] **Toolchain Installed**: User-local `.NET 10 SDK (10.0.405)` (`~/.dotnet`) + `Godot 4.8.0 .NET (Mono)` (`winget` package)
- [x] **M0 — Solution & Test Harness**: `Echelon.sln`, `Directory.Build.props`, `src/Echelon.Core` (`.NET 10`), `tests/Echelon.Core.Tests` (xUnit), `src/Echelon.Godot` (`Godot.NET.Sdk/4.8.0`), `tools/verify_poc.ps1`, `tools/launch_poc.ps1`
- [x] **M1 — 64-Bit Camera & 5-Tier Zoom Rig**: Floating-origin `WorldPos2D` (`double` meters, sub-mm accuracy verified at 4,000 km European scale), locked Orthographic 3D camera (no rotation), logarithmic cursor-anchored zoom across Levels A–E
- [x] **M2 — Two-Country Macro Map (Levels A–C)**: Fictional 32 km × 20 km Liechtenstein-scale theater (**Valdoria** vs **Korsenia** across the Vorn River) with borders, elevation shading, 4 Major Cities, 12 Towns/Villages, 24 City Districts, 8 Military Installations (HQ, Airfields, Supply Camps, Depots), highways, and NATO APP-6 markers for Divisions (A), Brigades (B), and Battalions (C) — zero animations
- [x] **M3 — Chunk Streaming & Micro-Detail (Levels D–E)**: Viewport-driven 256 m deterministic `ChunkStreamer` (0 chunks at A–C; streams roads, 500–900+ GPU-instanced buildings with `SniperNest`/`AmmoDepot`/`ForwardBase` traits, and zig-zag border trenches at D–E)
- [x] **M4 — Hierarchical OOB & Stress Test**: 4,112 individual tactical units (4 Divisions → 12 Brigades → 36 Battalions → 72 Columns/Clusters) running 180 simulated combat ticks in ~40–52 ms; visually verified across all 5 levels (`level_A.png`..`level_E.png`) with 6/6 unit tests passing
- [x] **M5 — Start Menu, Procedural Audio & Standalone Windows `.exe`**: Added Start Menu (`Play`, `Settings`, `Exit`), Settings (`Master`/`Music`/`SFX` volume + Windowed resolution persisted to `user://settings.cfg`), 7 deterministic Python/NumPy DSP audio tracks (`menu_theme`, `battle_ambience`, UI, zoom, tank fire, explosion), Godot 4.8 Mono export templates, and verified standalone `builds/windows/Echelon.exe` (default Windowed 1280×720)
- [x] **M6 — Visual Pass 1 & 2 (9 Central European Reference Buildings)**: Switched to `Forward+` (Vulkan shadows, SSAO, ACES, ProceduralSky), generated 12 procedural PBR texture sets (`tools/assets/textures/gen_building_textures.py`), built all 9 reference building `.glb` archetypes (`tools/assets/buildings/gen_buildings_9.py`), updated `Echelon.Core` to non-overlapping 28 m urban block plots with `BuildingDamageState` ready for future shelling, froze Level E combat animations, and exported updated `builds/windows/Echelon.exe`

- [x] **M7 — Visual Pass 3 (Terrain, Water, Roads, Building Clarity)**: Poor map visuals were implementation gaps, not a Godot limit. See "Ground & Water Rendering" in [`05_MAP_AND_OOB_SCHEMA.md`](./05_MAP_AND_OOB_SCHEMA.md). Known gaps: chunk generation runs on the main thread (90–600 ms measured for a full view of 25–110 chunks, so expect hitches on big jumps), military structures are still plain boxes.
- [x] **M7b — Low-Hanging Polish Pass**: Cleared trenches & bunkers off highways and urban streets (+ unit test), fixed core-block snapping so each settlement spawns at most 1 Civic Town Hall & 1 Gothic Church (+ unit test), added draped concrete runways/taxiways/markings to both airbases (Levels C–E), cleared Level A/B HUD & label overlaps, and fixed `.knowledge` decision table formatting.
- [x] **M8 — Core Mechanics Expansion (Dynamic Borders, Hourly Clock, Advance AI, Terrain/Size Speeds & Hierarchy Inspector)**:
  - Implemented `GameClock` (hourly `DAY 1 06:00 (T+0h)` display, pause & `1x`/`4x`/`12x`/`30x` presets), `TerritoryControlGrid` (160×100 dynamic control grid starting strictly along West/East outer map edges and updating GPU `control_tex` as armies advance), `MovementModel` (unit-class base speed × battalion-size penalty × surface multiplier across Trans-Vorn Rail, Highway, Bridge, Main Road, Urban Street, Plains, Highlands, Forest, River Ford), and Basic Advance AI moving both Valdoria & Korsenia toward contact.
  - Expanded OOB down to `CompanyNode` (72) and `PlatoonNode` (216) across 2,088 units with varied battalion sizes (24/54/96) and finalized the 7 `BuildingConversionTrait` flags (all starting `None` at T+0h).
  - Built `InspectorHud` click-to-inspect complete hierarchy tree for both Units/Formations (`Nation → Div → Bde → Bn → Co → Plt → Unit` + live speed breakdown) and Buildings (`Sector → Settlement → District → Block → Structure` + active vs. eligible conversions).
  - Verified with **12/12 `Echelon.Core` unit tests**, fresh `builds/windows/Echelon.exe` export, and 6 automated visual captures.

---

## Step 3: Next Candidate Milestones (Awaiting Owner Direction)
1. **Active Building Conversion & Comms/Supply Mechanics**: Allow engineering/infantry units to convert eligible buildings into any of the 7 finalized roles (e.g., setting up `CommsAndEwRelay` to extend command range, `VehicleConcealmentBay` to mask vehicles from enemy recon, `FieldMedicalCamp` to stabilize casualties).
2. **Player Orders & Tactical Combat Resolution**: Let the player take command of one army (or override AI), issue orders across Levels A–E, and wire combat engagement, cover, and artillery shelling with `BuildingDamageState` transitions.
3. **Asset Pipeline v2 (2020s Vehicles & Infantry)**: Expand Blender Python (`bpy`) procedural `.glb` generators for authentic 2020s MBTs, IFVs, SPGs, and infantry squads replacing POC proxy meshes.
