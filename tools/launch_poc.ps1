# Launches the interactive Echelon Pre-Alpha POC window.
$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path

$Dotnet = if (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe") { "$env:USERPROFILE\.dotnet\dotnet.exe" } else { "dotnet" }
$env:PATH = "$(Split-Path $Dotnet -Parent);$env:PATH"
$env:DOTNET_ROOT = Split-Path $Dotnet -Parent

$GodotExe = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono*" -Recurse -Filter "*_win64.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
if (-not $GodotExe) { throw "Godot 4 .NET executable not found." }

& $Dotnet build "$RepoRoot\src\Echelon.Godot\Echelon.Godot.csproj"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Start-Process -FilePath $GodotExe -ArgumentList "--path `"$RepoRoot\src\Echelon.Godot`""
