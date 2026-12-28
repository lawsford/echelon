# Echelon — AI Agent Operating Manual

> **AUDIENCE: AI AGENTS & LLM SESSIONS ONLY.**
> The project owner does **not** intend to read or write a single line of code. Treat this repository as a **100% agent-authored, agent-verified, and agent-maintained** codebase. Every architecture choice, build step, test, asset pipeline, and handoff artifact must be optimized for autonomous CLI/tool execution across different LLM providers.

---

## 1. Mandatory Session Bootstrap Protocol

Before proposing architecture, writing code, or generating assets, every fresh agent session **MUST** read `.knowledge/` in numerical order:

1. [`.knowledge/README.md`](./.knowledge/README.md) — Current phase, live snapshot, and handoff conventions.
2. [`.knowledge/01_GAME_VISION.md`](./.knowledge/01_GAME_VISION.md) — Game premise, 2020s setting, and the 5-tier zoom hierarchy (Levels A–E).
3. [`.knowledge/02_POC_ARCHITECTURE_AND_RISKS.md`](./.knowledge/02_POC_ARCHITECTURE_AND_RISKS.md) — Locked engine choice (**Godot 4 .NET / C# — Code-First Orthographic 3D**), spatial architecture, and technical risks.
4. [`.knowledge/03_DECISIONS_AND_NEXT_STEPS.md`](./.knowledge/03_DECISIONS_AND_NEXT_STEPS.md) — Decision log (do not relitigate locked choices without owner instruction) and active milestones.
5. [`.knowledge/04_AI_ASSET_PIPELINE.md`](./.knowledge/04_AI_ASSET_PIPELINE.md) — 100% AI-agent asset creation, normalization, and QA pipeline.

---

## 2. Core Engineering Rules (Strictly Agent-Optimized)

1. **Zero GUI-Editor Dependency**:
   - All game systems, scenes, cameras, meshes, shaders, and UI layouts must be **code-first** (C# / `.gdshader` / minimal plain-text `.tscn` entry point only).
   - Never rely on manual mouse clicks inside the Godot Editor to wire signals, place entities, or configure imports. Everything must be reproducible from CLI (`dotnet`, `godot`, `python`, `blender`).
2. **Hard Split Between Simulation (`Echelon.Core`) and Renderer (`Echelon.Godot`)**:
   - `src/Echelon.Core`: Pure `.NET 10` C# library with **zero Godot dependencies**. Owns 64-bit world coordinates (`double` meters), quadtree/chunk data, procedural map generation, Order of Battle (OOB) hierarchy, 2020s unit/country JSON schemas, and simulation state.
   - `src/Echelon.Godot`: Thin Orthographic 3D presentation & input shell (`Camera3D` orthogonal, `MultiMeshInstance3D`, shaders, NATO APP-6 overlays, audio playback).
   - `tests/Echelon.Core.Tests`: Fast, deterministic `dotnet test` suite (<2s execution) verifying math, precision, chunk determinism, OOB aggregation, and performance budgets.
3. **Self-Verification Before Reporting Done**:
   - **Logic/Simulation changes**: Must compile cleanly (`dotnet build`) with zero errors and pass all tests (`dotnet test`).
   - **Visual/Rendering/Asset changes**: Must be verified via an automated screenshot/contact-sheet capture harness (inspecting rendered PNGs of Levels A–E via multimodal vision tools) rather than asking the human to inspect raw code.
4. **64-Bit World Precision From Day 1**:
   - Never store canonical world positions in 32-bit `float`. Always use 64-bit `double` meters (or 64-bit fixed-point) in simulation and convert to camera-relative `float32` offsets at render time (Floating Origin).
5. **Deterministic Data & Procedural Overrides**:
   - Maps, chunk geometry, and procedural building traits must be deterministic from explicit seeds, with structured JSON/YAML delta layers for landmarks and runtime battlefield mutations.
6. **100% AI-Agent Assets**:
   - All models (`.glb`), textures, NATO SVGs, shaders, procedural animations, and audio (`.ogg`/`.wav`) are produced by reproducible scripts or agent-orchestrated generative pipelines defined in [`.knowledge/04_AI_ASSET_PIPELINE.md`](./.knowledge/04_AI_ASSET_PIPELINE.md). Keep generator scripts in `tools/assets/` under version control.

---

## 3. Repository Layout & Verification Commands

```text
echelon/
├── README.md                    # This file (AI Agent Operating Manual)
├── Echelon.sln                  # Solution covering Core, Core.Tests, and Godot client
├── .knowledge/                  # Cross-agent, cross-LLM persistent memory & specs
├── assets/
│   ├── generated/               # [REBUILDABLE] gitignored .glb/.svg outputs (build via tools/build_assets.ps1)
│   └── external_sync/           # [EXTERNAL-SYNC-REQUIRED] gitignored AI binaries + tracked manifest.json (sync to Google Drive)
├── tools/
│   ├── build_assets.ps1         # Portable Blender 4.5 CLI asset builder (3D + Audio DSP, SHA-256 cached) + QA validator
│   ├── export_windows.ps1       # Exports standalone windowed builds/windows/Echelon.exe
│   ├── verify_poc.ps1           # Full agent QA: dotnet test + Godot build + Menu & Levels A-E PNG capture
│   └── launch_poc.ps1           # Launches interactive Orthographic 3D POC window
├── src/
│   ├── Echelon.Core/            # Pure C# .NET 10 simulation, 64-bit world, chunking, OOB
│   └── Echelon.Godot/           # Thin Godot 4.8 .NET Orthographic 3D client & visual harness
└── tests/
    └── Echelon.Core.Tests/      # Deterministic headless unit & performance tests
```

### Standard Agent Verification Command
```powershell
powershell -ExecutionPolicy Bypass -File tools\verify_poc.ps1
```
Runs all `Echelon.Core` unit tests, builds `Echelon.Godot`, and writes rendered `level_A.png`..`level_E.png` captures into `artifacts/poc_views/` for multimodal visual inspection.

---

## 4. Cross-Agent Handoff & Commit Protocol

- **Update `.knowledge/` on every milestone or architectural decision**:
  - Record decisions with date (`YYYY-MM-DD`) and rationale in `.knowledge/03_DECISIONS_AND_NEXT_STEPS.md`.
  - Add new numbered specs (e.g., `05_MAP_SCHEMA.md`, `06_OOB_DATA_MODEL.md`) as subsystems are designed and link them in `.knowledge/README.md`.
  - Keep `.knowledge/` concise, factual, and free of stale status notes so any incoming agent (Claude, Gemini, Codex, etc.) can resume in one turn.
- **Git Discipline**:
  - Commit small, atomic, green-build changes on the default branch (`master`) or feature branches as directed.
  - Never commit build artifacts (`bin/`, `obj/`, `.godot/`), raw intermediate caches, or secrets/keys.
- **Communicating With the Owner**:
  - Present outcomes in terms of **capabilities, visual progress, gameplay/scale behavior, architectural trade-offs, and decisions needed**—never dump raw source code for the owner to read or review unless explicitly asked.
