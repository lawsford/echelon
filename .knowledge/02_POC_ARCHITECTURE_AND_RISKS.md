# 02 — Engine Selection, POC Architecture & Technical Risks

*Last Updated: 2026-12-28*

## 1. Locked Engine Choice: Godot 4.8 (.NET 10 / C#) — Code-First Orthographic 3D

Chosen specifically to optimize for **Orthographic 3D**, **multi-scale performance (Liechtenstein → Europe)**, and **100% autonomous AI-agent development** (zero human code reading/writing, zero GUI-editor clicks).

### Why Godot 4 (.NET / C#) Beats Every Alternative for Agent-Only Development
| Criterion | Godot 4 (.NET / C#) *(CHOSEN)* | Unity (C# + URP) | Bevy (Rust) | Unreal Engine 5 |
| :--- | :--- | :--- | :--- | :--- |
| **Agent Edit-Build-Test Loop** | **Fastest** (`dotnet build` + `dotnet test` in ~1–2s; lightweight CLI) | Slow (heavy Editor domain reloads, license/CLI friction) | Slow Rust/Bevy compile times; high API churn across versions | Very slow C++ compile times |
| **Zero-GUI / Plain-Text Repo** | **Excellent** — Code-first C# + minimal plain-text `.tscn`/`.tres`, zero binary bloat | Poor — `.meta` GUID corruption when agents manipulate files outside Editor | Excellent (pure code) | Poor — binary `.uasset` heavy |
| **Orthographic 3D + Atlas Hybrid** | **Excellent** — Native `Camera3D` orthogonal, `MultiMeshInstance3D`, GLSL-like shaders, crisp 2D/SVG overlays | Very Good | Good (immature UI/VFX tooling) | Heavy overkill for 2D/atlas layers |
| **AI Asset Interop** | **Native glTF 2.0 (`.glb`)**, `.svg`, `.png`, `.ogg` — drop-in CLI workflow | FBX-centric import settings often need GUI tweaks | Good glTF support | Complex import pipelines |
| **64-Bit / Massive Scale** | Pure C# `double` world simulation + Floating Origin (+ optional `precision=double` engine build) | Burst/Jobs strong, but heavier project overhead | Exceptional ECS performance | Built-in LWC, but wrong genre fit |
| **Automated Visual QA** | Trivial CLI `--capture-levels` screenshot runner for multimodal agent visual inspection | Clunky headless capture | Requires custom screenshot plumbing | Heavy |

### Architectural Split (Mandatory)
1. **`src/Echelon.Core` (Pure `.NET 10` C# Class Library — Zero Engine Dependency)**:
   - Owns all 64-bit world coordinates (`double` meters), quadtree/chunk indexing, deterministic procedural map/building generation, Order of Battle (OOB) command tree, 2020s unit/country JSON schemas, and simulation tick loop.
   - 100% unit-testable and benchmarkable via `dotnet test` in ~1 second without launching Godot.
   - Strong static typing acts as an automated compiler guardrail for every LLM agent.
2. **`src/Echelon.Godot` (Thin Godot 4 .NET Presentation Layer — Code-First)**:
   - Minimal root `.tscn` bootstrapping a C# entry node that constructs the scene tree programmatically (no fragile manual editor wiring).
   - Orthographic `Camera3D` locked to a fixed isometric yaw (no rotation in Build 1), with optional gentle pitch blend between Atlas (Levels A–C) and Tactical (Levels D–E).
   - Uses `MultiMeshInstance3D` for GPU-instanced buildings, trenches, vehicles, and infantry clusters.
   - Includes a built-in CLI **Visual Verification Mode** (`--capture-poc-views`) that automatically moves the camera across Levels A–E and saves PNG screenshots so agents can visually inspect every milestone.

---

## 2. Six Major Technical Hurdles for the Pre-Alpha POC Skeleton

### Hurdle 1: World Scale & 64-Bit Coordinate Precision
- **Problem**: Two Liechtenstein-sized countries span ~30–50 km; Europe spans ~4,000 km. Standard `float32` loses sub-meter precision past ~10–16 km, causing sprite/mesh swimming and broken hitboxes at Level E.
- **Solution**: Canonical positions are stored as `double` meters (`f64`) in `Echelon.Core`. Every rendered transform applies **Floating Origin** conversion relative to the camera: `render_pos_f32 = (world_pos_f64 - camera_pos_f64) as f32`.

### Hurdle 2: GIS-Style Multi-Resolution Map Representation
- **Problem**: A single Level E raster/tilemap across 30 km × 30 km at 10 px/m would be 300,000 × 300,000 pixels (~360 GB uncompressed).
- **Solution**: Slippy-map / GIS spatial hierarchy:
  - **Macro Data (Levels A–C)**: Vector polygons (borders, coastlines, rivers, biomes, urban footprints), multi-resolution heightmap tiles, and a lightweight spatial DB of cities, towns, districts, highways, airfields, and supply camps.
  - **Micro Chunks (Levels D–E)**: Streamed in fixed-size chunks (256 m × 256 m or 512 m × 512 m) *only inside the active viewport + 1-chunk margin*, and evicted/pooled immediately when zooming out above Level D.

### Hurdle 3: Atlas vs. Isometric Projection & Hardware Depth Sorting
- **Problem**: Pure 2D isometric Y-sorting breaks on multi-tile buildings, long trenches, bridges, and units moving behind vs. inside buildings; pure 2:1 isometric also squashes Level A continental maps vertically.
- **Solution**: **Orthographic 3D** solves depth sorting automatically via hardware Z-buffering and supports real terrain height. Levels A–C can render via crisp vector/shader atlas layers (optionally with steeper top-down pitch) cross-fading smoothly into the locked isometric Orthographic 3D camera at Levels D–E.

### Hurdle 4: Hierarchical Order of Battle (OOB) vs. Visual Nodes
- **Problem**: Instantiating 20,000+ scene nodes for two armies kills frame rate before combat even exists.
- **Solution**: Flat data-oriented OOB hierarchy in `Echelon.Core`:
  `Country → Division (A) → Brigade (B) → Battalion/Installation (C) → Column/Cluster (D) → Individual Vehicle/Squad (E)`.
  Only formations inside the visible camera frustum at Levels D–E materialize into GPU-instanced `MultiMeshInstance3D` buffers.

### Hurdle 5: Map Authoring at National Scale
- **Problem**: Two Liechtenstein-sized nations (~320 km²) contain tens of thousands of buildings and hundreds of km of roads—impossible to hand-place.
- **Solution**: Macro-authored + deterministically generated micro-detail. Author borders, elevation, rivers, highways, cities/towns, districts, and key bases at Levels A–C; generate secondary streets, individual buildings, and tactical building traits (sniper nest, ammo depot, FOB suitability) deterministically from chunk seeds; layer a JSON delta file for hand-placed landmarks and runtime trenches/craters.

### Hurdle 6: Zoom Ergonomics & Avoiding "Icon Soup"
- **Problem**: Linear zoom feels sluggish at Level A and uncontrollable at Level E; hard zoom cutoffs feel jarring.
- **Solution**: **Logarithmic, cursor-anchored zoom** (`zoom *= factor` per scroll step, pinning world point under mouse) paired with smooth alpha/scale cross-fade bands between adjacent zoom tiers (A↔B↔C↔D↔E).
