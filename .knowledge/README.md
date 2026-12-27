# `.knowledge` — Cross-Agent & Cross-LLM Project Memory

This directory is the shared, provider-agnostic source of truth for any fresh AI agent or LLM session joining **Echelon**.

## Mandatory Reading Order (Start of Every Session)
1. [`01_GAME_VISION.md`](./01_GAME_VISION.md) — Core premise, 2020s setting, and the 5-level zoom hierarchy (Levels A–E).
2. [`02_POC_ARCHITECTURE_AND_RISKS.md`](./02_POC_ARCHITECTURE_AND_RISKS.md) — Locked engine choice (**Godot 4 .NET / C# — Code-First Orthographic 3D**), spatial/simulation architecture, and POC hurdles.
3. [`03_DECISIONS_AND_NEXT_STEPS.md`](./03_DECISIONS_AND_NEXT_STEPS.md) — Locked decisions log, setup status, and Step 2 POC milestones.
4. [`04_AI_ASSET_PIPELINE.md`](./04_AI_ASSET_PIPELINE.md) — 100% AI-agent asset creation methodology (graphics, 3D models, textures, animations, audio, and automated QA).

## Maintenance Rules
- Keep entries concise, factual, and dated (`YYYY-MM-DD`).
- Never silently contradict a locked decision in `03_DECISIONS_AND_NEXT_STEPS.md`; escalate trade-offs to the owner if a change is genuinely needed.
- Add numbered specs (`05_MAP_SCHEMA.md`, `06_OOB_DATA_MODEL.md`, etc.) as major systems are designed and register them here.

## Current Project Snapshot
- **Game Title**: **Echelon**
- **Repository**: `git@github.com:lawsford/echelon.git` (default branch: `master`)
- **Development Mode**: **100% AI-Agent-Only** (codebase + all assets; owner does not read or write code)
- **Locked Engine & Rendering**: **Godot 4 (.NET / C# 8)** — Code-First, **Orthographic 3D** (locked isometric angle, no rotation in first build)
- **Current Phase**: Step 1 Complete (Repo, SSH, `.knowledge`, Architecture & Asset Strategy locked) → Ready for Step 2 (Pre-Alpha POC Skeleton)
- **Last Updated**: 2026-12-28
