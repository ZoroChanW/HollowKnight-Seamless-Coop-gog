# Builds HKMP.dll from this source against your own installed game and swaps it in.
# Run Setup-GOG.exe first. Use -Restore to put the official module back (do this before Update or Uninstall).
param([string]$Game, [switch]$Restore)
$ErrorActionPreference = 'Stop'

if (-not $Game) {
    $key = 'HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\1308320804'
    if (Test-Path $key) { $Game = (Get-ItemProperty $key).path }
}
if (-not $Game) { throw 'Pass the game folder: -Game "D:\Games\Hollow Knight"' }

$managed = Join-Path $Game 'Hollow Knight_Data\Managed'
if (-not (Test-Path -LiteralPath $managed)) { $managed = Join-Path $Game 'hollow_knight_Data\Managed' }
$mod = Join-Path $managed 'Mods\SeamlessCoop\HKMP.dll'
$backup = "$mod.official"
if (-not (Test-Path -LiteralPath $mod)) { throw "The mod is not installed here: $mod" }
if (Get-Process -Name 'Hollow Knight', 'hollow_knight' -ErrorAction SilentlyContinue) { throw 'Close the game first.' }

if ($Restore) {
    if (-not (Test-Path -LiteralPath $backup)) { throw 'No backup found. Nothing to restore.' }
    Copy-Item -LiteralPath $backup -Destination $mod -Force
    Write-Host 'Official module restored.'
    return
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install .NET SDK 8.0.428 (x64), the exact version in global.json: https://dotnet.microsoft.com/download/dotnet/8.0'
}
$env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
$env:EnableSourceLink = 'false'
$env:EmbedUntrackedSources = 'false'
$env:DeterministicSourcePaths = 'false'
Push-Location $PSScriptRoot
try {
    dotnet build SeamlessCoop/SeamlessCoop.csproj -c Release -t:Rebuild "-p:GeneratedAssemblyInfoFile=obj\Release\netstandard2.1\HKMP.AssemblyInfo.cs" -p:HollowKnightUnity6=true "-p:References=$managed" -p:RestoreLockedMode=true
    if ($LASTEXITCODE -ne 0) { throw 'Build failed. Send the error lines above.' }
} finally { Pop-Location }

if (-not (Test-Path -LiteralPath $backup)) { Copy-Item -LiteralPath $mod -Destination $backup }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'SeamlessCoop\bin\Release\netstandard2.1\HKMP.dll') -Destination $mod -Force
Write-Host 'Installed your build. Start the game.'
