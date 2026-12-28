# 04 — 100% AI-Agent Asset Pipeline Methodology

*Last Updated: 2026-12-28*

## Core Philosophy: Cohesive by Construction, Not "Prompt Roulette"
When AI agents generate every asset (models, textures, UI, sounds, animations), naive prompting across separate tools produces mismatched scales, lighting, polycounts, and broken topology ("asset-flip soup").

**Echelon's solution**: Adopt a **Stylized Tactical Diorama** art direction (clean, readable faceted low-poly silhouettes, unified NATO/modern military color palette, crisp shading, high-contrast tactical iconography) powered by **Deterministic Code/Script Generators First + Selective Generative AI Second + Automated QA Gate**.

---

## Asset Pipeline by Domain

### 1. Strategic Atlas & UI Graphics (Levels A–C) — *100% Procedural / Code-Generated*
- **Map Terrain, Contours, Borders, Rivers, Roads**: Generated directly from map data via **Godot shaders (`.gdshader`)** and procedural vector geometry—zero external bitmap painting required.
- **Military Symbology**: An agent-authored Python/C# generator produces crisp **NATO APP-6 / MIL-STD-2525D SVGs** for every unit echelon (Division, Brigade, Battalion, Company), branch (Armor, Mech Infantry, Artillery, Air Defense, Recon, Logistics), affiliation (Friendly/Hostile/Neutral), and installation (Airfield, Supply Camp, Command Center).
- **Tactical Overlays (Level E)**: Procedural icons/outlines highlighting building tactical viability (sniper nest, ammo depot, FOB) and trench lines.

### 2. 3D Models (Levels D–E) — *Headless Blender Python (`bpy`) Primary + Optional Image-to-3D*
- **Primary Pipeline — Parametric Blender Python Scripts (`tools/assets/models/*.py`)**:
  - For hard-surface modern warfare assets (**MBTs, IFVs, APCs, SPGs, MLRS, supply trucks, radars, bunkers, city buildings, warehouses, airfields, trenches**), agents write clean, version-controlled Blender Python scripts executed headlessly:
    `blender --background --python tools/assets/models/gen_mbt.py -- --out assets/models/mbt_generic.glb`
  - **Why this is superior for agents**:
    - Guaranteed **exact real-world meter scale** (1 unit = 1 meter, e.g., MBT hull ~7.9 m × 3.7 m).
    - Guaranteed **clean, separate named sub-meshes** (`Hull`, `Turret`, `Barrel`, `TrackL`, `TrackR`) so C# animation code can rotate turrets and recoil barrels immediately without manual rigging.
    - Guaranteed **low-poly GPU-instancing budgets** (e.g., <800–1,500 tris for vehicles, <300 tris for buildings) and auto-generated **wreck/destroyed variants** (`*_wreck.glb`) from the exact same script.
    - 100% reproducible, diffable in Git, and tweakable by any future LLM session in seconds.
- **Secondary Pipeline — Generative 3D APIs (For Organic / Hero Props Only)**:
  - For organic foliage clusters, terrain boulders, or stylized infantry silhouettes if needed beyond parametric shapes:
    1. Generate clean orthographic reference sheet via image-generation tool.
    2. Convert to mesh via Image-to-3D API (e.g., Meshy, Tripo3D, Rodin, or local open-weights Hunyuan3D/TRELLIS).
    3. Run an **automated Blender Python normalizer** (`tools/assets/normalize_glb.py`) that enforces meter scale, ground-plane pivot (`Y=0`), face-count decimation, flat/smooth normals, palette material assignment, and `.glb` export.

### 3. Textures & Materials — *Master Palette + Trim Sheets + Procedural Shaders*
- **No bespoke per-model 4K textures** (they bloat memory, look inconsistent across models, and break GPU instancing).
- Instead, use:
  1. **Master Tactical Palette Texture** (a single small PNG swatch grid of NATO olive, woodland camo, desert tan, urban concrete, brick, asphalt, dark steel, hazard yellow, scorched black) + **shared trim sheet** for building windows/roofs/doors.
  2. **Godot Procedural Detail Shaders**: World-space subtle grime/AO, faction color tinting via `MultiMesh` `INSTANCE_CUSTOM` data (so 1 tank model renders for any country's camo/faction in a single draw call!), and runtime damage/burn overlays.
  3. **AI-Generated Seamless Terrain Textures** (grass, forest canopy noise, farmland patchwork, concrete tarmac, mud/snow) synthesized once via image-generation tools and verified for seamless tiling via Python script.

### 4. Animations & Combat VFX — *100% Procedural / Code-Driven*
- **Vehicles**: Zero hand-keyframed animations needed. Driven in C# / shaders:
  - Chassis terrain-slope alignment + subtle suspension bounce
  - Independent `Turret` yaw tracking + `Barrel` recoil kickback
  - Tread/wheel motion + dust-trail `GPUParticles3D`
- **Projectiles, Explosions & Destruction**:
  - Tracer streaks, artillery ballistic arcs, muzzle flashes, shockwave rings, rising smoke columns, and ground scorch decals built via Godot `GPUParticles3D` + custom shaders.
  - Unit destruction swaps mesh instance to its `*_wreck.glb` variant + triggers fire/smoke emitter.
- **Infantry (Level E)**:
  - At Level E orthographic zoom, individual infantry are small (~1.8 m tall next to 10 m tanks). Use clean, readable articulated low-poly silhouettes with lightweight procedural stance/stride states (`move`, `crouch/trench`, `aim/fire`, `down`) driven by simple bone/part transforms or Blender-scripted 3-clip `.glb` actions.

### 5. Audio (SFX & Ambience) — *Hybrid Python DSP + AI Audio Gen + `ffmpeg` Normalization*
- **Procedural Python DSP (`tools/assets/audio/*.py` using `numpy`/`scipy`)**:
  - UI clicks, zoom whooshes, C4ISR radar/radio pings, command confirmations, low-pass rumble layers. Instant, deterministic, zero external dependencies.
- **Generative AI SFX (For Realistic Warfare Acoustics)**:
  - Diesel armor engines, cannon cracks, distant artillery barrages, small-arms bursts, explosions, radio-chatter ambience generated via AI audio APIs (e.g., ElevenLabs SFX, Stable Audio Open / AudioGen).
- **Automated Post-Processing (`tools/assets/audio/process_audio.py`)**:
  - Uses `ffmpeg` / Python to trim silence, verify seamless loop crossfades for engines/ambience, normalize loudness (LUFS targets per bus: UI / Weapons / Explosions / Ambience), and export uniform `.ogg` (long/loops) and `.wav` (short snappy SFX).

---

## Storage & Git Hygiene Architecture (Locked 2026-12-28)

To keep the Git repository lightweight (< 20 MB permanently), binary assets are split into two explicitly tagged `.gitignore`d directories:

| Directory | Tag | Git Tracked | External Backup Required? | Contents & Workflow |
| :--- | :--- | :--- | :--- | :--- |
| `assets/generated/` | **`[REBUILDABLE]`** | Only `README.md` (binaries ignored) | **NO** | Deterministic `.glb`, `.svg`, `.png`, `.ogg` rebuilt anytime from `tools/assets/` via `tools/build_assets.ps1` (SHA-256 hash-cached). |
| `assets/external_sync/` | **`[EXTERNAL-SYNC-REQUIRED]`** | `SYNC_REQUIRED.md` + `manifest.json` (binaries ignored) | **YES — Google Drive Vault** | Non-deterministic AI-generated SFX, seamless terrain textures, and Image-to-3D hero props. Every approved file MUST be registered in `assets/external_sync/manifest.json` (SHA-256 + origin metadata) and synced to the owner's 5 TB Google Drive vault (`Echelon/external_sync/`) via `rclone` or the Antigravity Google Drive plugin before wiping local cache. |

### Local Headless Toolchain (Zero GUI / Zero UAC)
- **Portable Blender 4.5 LTS CLI**: Installed at `%LOCALAPPDATA%\Programs\Blender` (includes bundled Python + `numpy`).
- **Build & QA Command**: `powershell -ExecutionPolicy Bypass -File tools\build_assets.ps1`

---

## Automated Asset QA Gate (Mandatory for Agent-Only Pipelines)

Every asset entering `assets/` must pass `tools/validate_assets.py`:
1. **Structural Checks**: Valid `.glb` schema, triangle count within tier budget, bounding box within expected real-world meters, pivot at bottom-center `(0, 0, 0)`, required hierarchy nodes present (e.g., `Turret`, `Barrel` for tanks).
2. **Visual Contact-Sheet Check**: A headless Blender/Godot script renders a 4-angle + locked-isometric preview PNG of each new model/building/icon onto a dark grid with a 1 m scale ruler. The agent inspects the contact-sheet PNG via multimodal vision tools before approving and committing the asset.
3. **Audio Checks**: Sample rate (44.1/48 kHz), peak ceiling (no clipping above -1 dBTP), duration and loudness within bus spec.
