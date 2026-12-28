# `[REBUILDABLE]` Generated Assets Cache (Ignored by Git — Do Not Back Up)

- **Classification**: **Class 1 — Deterministic Script-Generated Outputs**
- **Git Status**: Binaries here (`.glb`, `.svg`, `.png`, `.ogg`, `.wav`, `.cache.json`) are intentionally `.gitignore`d.
- **External Backup Required?**: **NO** — Every file here is 100% deterministically rebuilt from version-controlled scripts in [`tools/assets/`](../../tools/assets/) by running:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build_assets.ps1
```

Never hand-edit files in this folder; edit the corresponding generator script in `tools/assets/` instead.
