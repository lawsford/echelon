# Deterministic AI Asset Pipeline runner for Echelon.
# Builds Class 1 script-generated assets into gitignored assets/generated/ using portable Blender CLI
# with SHA-256 hash caching, renders QA previews, and runs validate_assets.py.
param(
    [switch]$Force,
    [string]$PreviewDir = "$PSScriptRoot\..\artifacts\asset_qa"
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path
$ModelsOut = Join-Path $RepoRoot "assets\generated\models"
$CachePath = Join-Path $RepoRoot "assets\generated\.build_cache.json"

New-Item -ItemType Directory -Force -Path $ModelsOut | Out-Null
New-Item -ItemType Directory -Force -Path $PreviewDir | Out-Null

# Locate portable Blender CLI
$BlenderExe = Get-ChildItem "$env:LOCALAPPDATA\Programs\Blender" -Recurse -Filter "blender.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $BlenderExe) {
    $cmd = Get-Command blender -ErrorAction SilentlyContinue
    if ($cmd) { $BlenderExe = $cmd.Source }
}
if (-not $BlenderExe) {
    throw "Portable Blender CLI not found under $env:LOCALAPPDATA\Programs\Blender or PATH."
}

$BlenderDir = Split-Path $BlenderExe -Parent
$BlenderPython = Get-ChildItem $BlenderDir -Recurse -Filter "python.exe" | Select-Object -First 1 -ExpandProperty FullName

Write-Host "=== Echelon Asset Build Pipeline ==="
Write-Host "Blender CLI: $BlenderExe"

# Load SHA-256 build cache
$Cache = @{}
if ((Test-Path $CachePath) -and (-not $Force)) {
    $raw = Get-Content $CachePath -Raw | ConvertFrom-Json
    foreach ($p in $raw.PSObject.Properties) { $Cache[$p.Name] = $p.Value }
}

$CommonScript = Join-Path $RepoRoot "tools\assets\blender_common.py"
$CommonHash = (Get-FileHash $CommonScript -Algorithm SHA256).Hash

$Generators = Get-ChildItem (Join-Path $RepoRoot "tools\assets\models") -Filter "gen_*.py" | Sort-Object Name
foreach ($gen in $Generators) {
    $ScriptHash = (Get-FileHash $gen.FullName -Algorithm SHA256).Hash
    $CombinedHash = "$CommonHash::$ScriptHash"

    if ((-not $Force) -and ($Cache[$gen.Name] -eq $CombinedHash) -and ((Get-ChildItem $ModelsOut -Filter "*.glb" | Measure-Object).Count -gt 0)) {
        Write-Host "[ASSET-BUILD] UP-TO-DATE (cached): $($gen.Name)"
        continue
    }

    Write-Host "[ASSET-BUILD] Running $($gen.Name)..."
    & $BlenderExe --background --factory-startup --python $gen.FullName -- --out-dir $ModelsOut --preview-dir $PreviewDir
    if ($LASTEXITCODE -ne 0) {
        throw "Blender generator failed: $($gen.Name) (exit $LASTEXITCODE)"
    }
    $Cache[$gen.Name] = $CombinedHash
}

Write-Host "=== Building Procedural POC Audio (Python + NumPy DSP) ==="
$AudioOut = Join-Path $RepoRoot "src\Echelon.Godot\Assets\Audio"
$AudioScript = Join-Path $RepoRoot "tools\assets\audio\gen_poc_audio.py"
$AudioHash = (Get-FileHash $AudioScript -Algorithm SHA256).Hash
if ((-not $Force) -and ($Cache["gen_poc_audio.py"] -eq $AudioHash) -and ((Get-ChildItem $AudioOut -Filter "*.wav" -ErrorAction SilentlyContinue | Measure-Object).Count -ge 7)) {
    Write-Host "[AUDIO-GEN] UP-TO-DATE (cached): gen_poc_audio.py"
} else {
    New-Item -ItemType Directory -Force -Path $AudioOut | Out-Null
    & $BlenderPython $AudioScript --out-dir $AudioOut
    if ($LASTEXITCODE -ne 0) { throw "Audio generator failed (exit $LASTEXITCODE)" }
    $Cache["gen_poc_audio.py"] = $AudioHash
}

$Cache | ConvertTo-Json | Set-Content -Path $CachePath -Encoding UTF8

Write-Host "=== Running Automated Asset QA Validator ==="
& $BlenderPython (Join-Path $RepoRoot "tools\assets\validate_assets.py")
exit $LASTEXITCODE
