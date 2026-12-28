# Agent CLI verification script: runs Echelon.Core tests, builds Echelon.Godot, and captures Levels A-E PNGs.
param(
    [string]$CaptureDir = "$PSScriptRoot\..\artifacts\poc_views"
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path

$Dotnet = if (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { "$env:USERPROFILE\.dotnet\dotnet.exe" } else { "dotnet" }
$env:PATH = "$(Split-Path $Dotnet -Parent);$env:PATH"
$env:DOTNET_ROOT = Split-Path $Dotnet -Parent

$GodotExe = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Recurse -Filter "*_console.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $GodotExe) { throw "Godot 4 .NET console executable not found." }

Write-Host "=== 1. Running Echelon.Core Unit Tests ==="
& $Dotnet test "$RepoRoot\tests\Echelon.Core.Tests\Echelon.Core.Tests.csproj" --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 2. Building Echelon.Godot ==="
& $Dotnet build "$RepoRoot\src\Echelon.Godot\Echelon.Godot.csproj"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 3. Importing Assets (so rebuilt models/textures are never verified stale) ==="
& $GodotExe --headless --path "$RepoRoot\src\Echelon.Godot" --import | Out-Null
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 4. Capturing Levels A-E Visual Verification Screenshots ==="
New-Item -ItemType Directory -Force -Path $CaptureDir | Out-Null
& $GodotExe --path "$RepoRoot\src\Echelon.Godot" -- --capture-poc-views="$CaptureDir"
exit $LASTEXITCODE
