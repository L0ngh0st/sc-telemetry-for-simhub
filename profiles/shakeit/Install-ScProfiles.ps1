# Install-ScProfiles.ps1
# Adds the SC Telemetry default ShakeIt profile (all effects off) to SimHub's
# Bass Shakers settings. Backs up the settings file first. Can undo the last install.
#
# Run from PowerShell (5.1 or 7):
#   powershell -ExecutionPolicy Bypass -File "<folder>\Install-ScProfiles.ps1"
#   powershell -ExecutionPolicy Bypass -File "<folder>\Install-ScProfiles.ps1" -DryRun
#   powershell -ExecutionPolicy Bypass -File "<folder>\Install-ScProfiles.ps1" -Undo
#
# SimHub must be closed: it rewrites its settings on exit and would overwrite the change.

[CmdletBinding()]
param(
    [string]$SimHubDir = 'C:\Program Files (x86)\SimHub',
    [string]$ProfilePath,
    # Only for testing on a copy. When set, the SimHub-running check is skipped.
    [string]$SettingsPath,
    [switch]$DryRun,
    [switch]$Undo
)

$ErrorActionPreference = 'Stop'
$settingsFileName = 'ShakeITBassShakersSettingsV2.json'

function Write-Step([string]$text) { Write-Host "  $text" }

function Write-JsonUtf8([string]$path, $object) {
    $json = $object | ConvertTo-Json -Depth 100
    [System.IO.File]::WriteAllText($path, $json + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding($false)))
}

try {
    Write-Host 'SC Telemetry - ShakeIt profile installer' -ForegroundColor Cyan

    if (-not $ProfilePath) {
        $ProfilePath = Join-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) 'ShakeIt-SC-Telemetry-default.json'
    }
    $testing = [bool]$SettingsPath
    if (-not $SettingsPath) {
        $SettingsPath = Join-Path $SimHubDir "PluginsData\Common\$settingsFileName"
    }
    $backupDir = Join-Path (Split-Path $SettingsPath -Parent) 'SCTelemetryBackups'

    if (-not (Test-Path $SettingsPath)) {
        throw "SimHub settings not found: $SettingsPath. Is SimHub installed in $SimHubDir ?"
    }

    if (-not $testing -and (Get-Process -Name 'SimHubWPF', 'SimHub' -ErrorAction SilentlyContinue)) {
        throw 'SimHub is running. Close SimHub completely (system tray icon included), then run this again.'
    }

    if ($Undo) {
        $last = Get-ChildItem $backupDir -Filter "$settingsFileName.*" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $last) { throw "No backup found in $backupDir. Nothing to undo." }
        Write-Step "Restoring $($last.Name)"
        if ($DryRun) { Write-Step 'Dry run: nothing changed.'; return }
        Copy-Item $last.FullName $SettingsPath -Force
        Write-Host 'Undo done. The settings file is back to the backup.' -ForegroundColor Green
        return
    }

    if (-not (Test-Path $ProfilePath)) { throw "Profile file not found: $ProfilePath" }
    $newProfile = (Get-Content $ProfilePath -Raw | ConvertFrom-Json).Profiles[0]
    $settings = Get-Content $SettingsPath -Raw | ConvertFrom-Json

    $profiles = @($settings.Profiles)
    $index = -1
    for ($i = 0; $i -lt $profiles.Count; $i++) {
        if ($profiles[$i].ProfileId -eq $newProfile.ProfileId) { $index = $i; break }
    }
    if ($index -ge 0) {
        Write-Step "Replacing the existing '$($newProfile.Name)' profile"
        $profiles[$index] = $newProfile
    } else {
        Write-Step "Adding the '$($newProfile.Name)' profile ($(@($newProfile.EffectsContainers).Count) effects, all off)"
        $profiles += $newProfile
    }
    $settings.Profiles = $profiles

    if ($DryRun) { Write-Step 'Dry run: nothing changed.'; return }

    New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $backup = Join-Path $backupDir "$settingsFileName.$stamp.json"
    Copy-Item $SettingsPath $backup
    Write-Step "Backup saved: $backup"

    Write-JsonUtf8 $SettingsPath $settings

    # Check the written file reads back and holds the profile. Restore the backup if not.
    try {
        $check = Get-Content $SettingsPath -Raw | ConvertFrom-Json
        if (-not (@($check.Profiles) | Where-Object { $_.ProfileId -eq $newProfile.ProfileId })) {
            throw 'profile not found after writing'
        }
    } catch {
        Copy-Item $backup $SettingsPath -Force
        throw "The written file did not check out, so the backup was restored. ($($_.Exception.Message))"
    }

    Write-Host "Installed. Open SimHub, go to ShakeIt Bass Shakers, and pick the profile 'SC Telemetry - default (all effects off)'." -ForegroundColor Green
    Write-Host 'Every effect is off. Switch on one at a time after the live-data check.'
    Write-Host "To undo: run this script with -Undo while SimHub is closed."
}
catch {
    Write-Host "Stopped: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
