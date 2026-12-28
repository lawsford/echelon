# Builds assets, imports resources into Godot, and exports a standalone Windows executable (builds/windows/Echelon.exe).
$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path

$Dotnet = if (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { "$env:USERPROFILE\.dotnet\dotnet.exe" } else { "dotnet" }
$env:PATH = "$(Split-Path $Dotnet -Parent);$env:PATH"
$env:DOTNET_ROOT = Split-Path $Dotnet -Parent
$env:MSBUILDDISABLENODEREUSE = "1"
$env:UseSharedCompilation = "false"

$GodotExe = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Recurse -Filter "*_console.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $GodotExe) { throw "Godot 4.8 .NET console executable not found." }

Write-Host "=== 1. Ensuring Procedural Assets (3D + Audio) Are Built ==="
& powershell -ExecutionPolicy Bypass -File (Join-Path $RepoRoot "tools\build_assets.ps1")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 2. Building .NET 10 Solution ==="
& $Dotnet build (Join-Path $RepoRoot "src\Echelon.Godot\Echelon.Godot.csproj") -c ExportRelease
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== 3. Importing Assets in Headless Godot ==="
& $GodotExe --headless --path (Join-Path $RepoRoot "src\Echelon.Godot") --import
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$OutDir = Join-Path $RepoRoot "builds\windows"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutExe = Join-Path $OutDir "Echelon.exe"

Write-Host "=== 4. Exporting Standalone Windows Desktop Build ==="
& $GodotExe --headless --path (Join-Path $RepoRoot "src\Echelon.Godot") --export-release "Windows Desktop" $OutExe
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== Export Complete: $OutExe ==="
Get-ChildItem $OutDir | Select-Object Name, Length
