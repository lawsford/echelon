# `[EXTERNAL-SYNC-REQUIRED]` Persistent Binary Assets (Ignored by Git — MUST Sync Externally)

> **CRITICAL FOR ALL AGENTS & CONTRIBUTORS:**
> Binary files stored in this directory are **intentionally excluded from Git** to prevent multi-GB repository bloat, **AND CANNOT BE DETERMINISTICALLY REBUILT** from source scripts (e.g., generative AI SFX, seamless AI terrain textures, or Image-to-3D hero props).
>
> **BEFORE switching machines, cleaning local caches, or archiving work, this directory MUST be pushed/synced to external binary storage (target: Owner's 5 TB Google Drive vault).**

## Tracking Contract
- Every approved binary placed under `assets/external_sync/` **MUST** be registered in [`manifest.json`](./manifest.json) with:
  - Relative `path` (e.g., `audio/sfx/mbt_cannon_01.ogg`)
  - `sha256` checksum
  - `sizeBytes`
  - `category` (`audio`, `texture`, `model_hero`)
  - `origin` (generator/API, prompt summary, date)
  - `syncState` (`local_only` until pushed to Google Drive, then `synced` with remote folder/ID)
- Planned sync target: Google Drive vault (`Echelon/external_sync/`) via `rclone` or the Antigravity Google Drive plugin once connected.
