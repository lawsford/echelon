# 03 — Decisions Log, Setup Status & Next Steps

*Last Updated: 2026-12-28*

## Locked Decisions

| Date | Decision | Selection | Rationale |
| :--- | :--- | :--- | :--- |
| 2026-12-28 | **Game & Repo Name** | **Echelon** (`echelon`) | Mirrors military command tiers (Division→Squad) and Levels A–E zoom hierarchy. |
| 2026-12-28 | **Development Model** | **100% AI-Agent-Only** (code + assets) | Owner will not read or write code; every workflow must be CLI-driven, statically checked, and self-verifying. |
| 2026-12-28 | **Perspective & Camera** | **Orthographic 3D** (locked isometric angle, no rotation in Build 1) | Eliminates 2D Y-sorting bugs, gives terrain elevation + independent turret rotation + crisp isometric readability. |
| 2026-12-28 | **Game Engine** | **Godot 4 (.NET / C# 8) — Code-First** | Fastest agent compile/test loop (`Echelon.Core` pure C# + `Echelon.Godot` thin renderer), plain-text repo, native glTF 2.0 (`.glb`), MIT license, easy automated screenshot QA. |
| 2026-12-28 | **Asset Methodology** | **Procedural/Script-First + Selective Generative AI + Unified Shader Palette** | See [`04_AI_ASSET_PIPELINE.md`](./04_AI_ASSET_PIPELINE.md). Guarantees cohesive stylized tactical aesthetic, exact real-world meter scale, and zero broken geometry. |

---

## Step 1: Repository & Infrastructure Status
- [x] Verified GitHub SSH authentication as `lawsford` (`ssh -T git@github.com`)
- [x] Cloned `git@github.com:lawsford/echelon.git` (default branch: `master`) into `C:\Users\muas271959\.gemini\antigravity\scratch\echelon`
- [x] Wrote strictly agent-only root [`README.md`](../README.md) and `.gitignore`
- [x] Populated `.knowledge/` memory files (`README.md`, `01`–`04`)
- [x] Committed and pushed initial setup to `origin/master`
- [ ] *(Optional — Owner)* Set GitHub repository description on Web UI (SSH cannot modify GitHub repo metadata without GitHub API/`gh` CLI). Suggested description:
  > *Echelon — 2020s modern all-out warfare strategy game spanning seamless regional atlas-to-trench zoom levels (A–E), built with a 100% AI-agent-driven Godot 4 (.NET/C#) Orthographic 3D pipeline.*

---

## Step 2: Proposed Pre-Alpha POC Skeleton Milestones (Next Phase)
*(Environment prerequisites to verify/install at start of Step 2: `.NET 8 SDK`, `Godot 4 .NET` CLI binary, and optionally `Python 3` + `Blender` CLI for headless `.glb` generation.)*

1. **M0 — Solution & Test Harness Bootstrap**:
   - Create `Echelon.sln`, `src/Echelon.Core`, `tests/Echelon.Core.Tests`, and `src/Echelon.Godot`.
   - Wire automated CLI screenshot runner (`--capture-poc-views`) so agents can visually verify every milestone.
2. **M1 — 64-Bit Camera & 5-Tier Zoom Rig**:
   - Floating-origin Orthographic 3D camera + logarithmic cursor-anchored zoom spanning 50 km (Level A) down to 50 m (Level E) with debug scale/tier HUD.
3. **M2 — Two-Country Macro Map (Levels A–C)**:
   - Fictional 2-nation Liechtenstein-scale map (~30 km × 20 km) with vector borders, elevation shading, cities/towns/districts, highways, airfields/supply camps, and programmatically generated NATO APP-6 markers for Divisions (A), Brigades (B), and Installations (C).
4. **M3 — Chunk Streaming & Procedural Micro-Detail (Levels D–E)**:
   - Viewport-driven 256 m / 512 m chunk streamer rendering roads, deterministically generated buildings (tagged with tactical viability metadata: sniper nest / ammo depot / FOB), and spline trenches.
5. **M4 — Hierarchical OOB Materialization & Stress Test**:
   - Dummy 2020s Order of Battle (e.g., 2 Divisions → 6 Brigades → 20+ Battalions → ~3,000–5,000 individual units) validating smooth cross-fade from Division icons (A) → Brigade icons (B) → moving tank columns & infantry clusters (D) → GPU-instanced individual tanks/artillery/infantry with placeholder firing/destruction VFX (E) at 60 FPS.
