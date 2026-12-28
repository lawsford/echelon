# `.knowledge` — Cross-Agent & Cross-LLM Project Memory

This directory is the shared, provider-agnostic source of truth for any fresh AI agent or LLM session joining **Echelon**.

## Mandatory Reading Order (Start of Every Session)
1. [`01_GAME_VISION.md`](./01_GAME_VISION.md) — Core premise, 2020s setting, and the 5-level zoom hierarchy (Levels A–E).
2. [`02_POC_ARCHITECTURE_AND_RISKS.md`](./02_POC_ARCHITECTURE_AND_RISKS.md) — Locked engine choice (**Godot 4 .NET / C# — Code-First Orthographic 3D**), spatial/simulation architecture, and POC hurdles.
3. [`03_DECISIONS_AND_NEXT_STEPS.md`](./03_DECISIONS_AND_NEXT_STEPS.md) — Locked decisions log, setup status, and Step 2 POC milestones.
4. [`04_AI_ASSET_PIPELINE.md`](./04_AI_ASSET_PIPELINE.md) — 100% AI-agent asset creation methodology (graphics, 3D models, textures, animations, audio, and automated QA).
5. [`05_MAP_AND_OOB_SCHEMA.md`](./05_MAP_AND_OOB_SCHEMA.md) — 64-bit world coordinate schema, 2-country Liechtenstein-scale theater, chunk streamer, and 2020s OOB hierarchy.
6. [`06_MECHANICS_AND_STRUCTURES.md`](./06_MECHANICS_AND_STRUCTURES.md) — Finalized 7 building conversion properties (all start unconverted), dynamic combat borders, hourly game clock, terrain/size movement speed model, and full hierarchy inspection.

## Maintenance Rules
- Keep entries concise, factual, and dated (`YYYY-MM-DD`).
- Never silently contradict a locked decision in `03_DECISIONS_AND_NEXT_STEPS.md`; escalate trade-offs to the owner if a change is genuinely needed.
- Add numbered specs (`05_MAP_SCHEMA.md`, `06_OOB_DATA_MODEL.md`, etc.) as major systems are designed and register them here.

## Current Project Snapshot
- **Game Title**: **Echelon**
- **Repository**: `git@github.com:lawsford/echelon.git` (default branch: `master`)
- **Development Mode**: **100% AI-Agent-Only** (codebase + all assets; owner does not read or write code)
- **Locked Engine & Rendering**: **Godot 4.8 (.NET 10 / C#)** — Code-First, **Orthographic 3D** (locked isometric angle, no rotation in first build)
- **Current Phase**: Step 3 Active — **M8 Core Mechanics Expansion Complete** (Dynamic edge-start combat borders, hourly game clock, basic AI advance for both armies, terrain/road/rail & formation-size speeds, 7 unconverted building conversion traits, and complete Unit & Building hierarchy inspection; 12/12 tests passing)
- **Last Updated**: 2026-12-28
