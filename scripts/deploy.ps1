<#
.SYNOPSIS
    Builds an image from what is on disk and starts it as the installed app (infra/production).

.DESCRIPTION
    The running version keeps running until the new image is built. If the new version does not
    answer after the switch, the previous image and its settings are put back.
    The Google Calendar values come from scripts/deploy.local.json (gitignored, created from
    scripts/deploy.local.example.json on first run). Setup: docs/baseline/12-deployment.md.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$installDir = 'E:\apps\financial'
$healthUrl = 'http://localhost:8080/api/v1/financial/health'
$startTimeoutSeconds = 90
$crashesBeforeGivingUp = 3
$versionsToKeep = 3

$repoRoot = Split-Path -Parent $PSScriptRoot
$composeFile = Join-Path $repoRoot 'infra\production\docker-compose.yml'
$localSettingsPath = Join-Path $PSScriptRoot 'deploy.local.json'
$settingsPath = Join-Path $installDir 'config\appsettings.Production.json'
$previousSettingsPath = "$settingsPath.previous"

function Assert-Succeeded([string]$Action) {
    if ($LASTEXITCODE -ne 0) { throw "$Action failed." }
}

function Assert-ReadyToDeploy {
    docker info --format '{{.ServerVersion}}' | Out-Null
    Assert-Succeeded 'Connecting to Docker (is Docker Desktop running?)'
    $keyPath = Join-Path $installDir 'secrets\google-drive-key.json'
    if (-not (Test-Path $keyPath)) {
        throw "$keyPath is missing. Set up the install folder first: docs/baseline/12-deployment.md."
    }
    $oldInstall = Get-Process -Name 'Financial.Api' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -like "$repoRoot\deploy\*" }
    if ($oldInstall) {
        throw 'The app is also running from the old deploy folder. Stop it first: two copies would overwrite each other''s data.'
    }
}

function Write-Settings($LocalSettings) {
    $settings = Get-Content (Join-Path $repoRoot 'Financial.Api\appsettings.Production.json') -Raw | ConvertFrom-Json
    $settings.CashFlow.GoogleCalendar.ClientId = $LocalSettings.GoogleCalendarClientId
    $settings.CashFlow.GoogleCalendar.ClientSecret = $LocalSettings.GoogleCalendarClientSecret
    $settings.CashFlow.GoogleCalendar.RedirectUri = $LocalSettings.GoogleCalendarRedirectUri
    if (Test-Path $settingsPath) { Copy-Item $settingsPath $previousSettingsPath -Force }
    $settings | ConvertTo-Json -Depth 10 | Set-Content -Path $settingsPath -Encoding utf8
}

function Get-AppContainerValue([string]$Format) {
    $container = docker compose -f $composeFile ps --all --quiet app
    if ($container) { docker inspect $container --format $Format }
}

function Start-Version([string]$Version) {
    $env:VERSION = $Version
    docker compose -f $composeFile up --detach --force-recreate --remove-orphans
    $started = $LASTEXITCODE -eq 0
    Remove-Item Env:\VERSION
    if (-not $started) { return $false }
    $deadline = (Get-Date).AddSeconds($startTimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            Invoke-WebRequest -Uri $healthUrl -TimeoutSec 5 | Out-Null
            return $true
        }
        catch {
            if ([int](Get-AppContainerValue '{{.RestartCount}}') -ge $crashesBeforeGivingUp) { return $false }
            Start-Sleep -Seconds 1
        }
    }
    $false
}

function Restore-Version([string]$Version) {
    if (-not $Version) {
        throw "The new version does not answer and there is no previous one to put back. See: docker compose -f $composeFile logs app"
    }
    Copy-Item $previousSettingsPath $settingsPath -Force
    $state = if (Start-Version $Version) { 'is running again' } else { 'was put back but does not answer either' }
    throw "The new version did not answer, so the previous one ($Version) $state. The log files are in $installDir\logs."
}

function Remove-OldVersions {
    docker images financial --format '{{.Tag}}' |
        Where-Object { $_ -match '^\d{8}-\d{6}-' } |
        Sort-Object -Descending |
        Select-Object -Skip $versionsToKeep |
        ForEach-Object { docker image rm "financial:$_" | Out-Null }
}

if (-not (Test-Path $localSettingsPath)) {
    Copy-Item (Join-Path $PSScriptRoot 'deploy.local.example.json') $localSettingsPath
    throw "Created $localSettingsPath. Fill it in, then run this script again."
}
$localSettings = Get-Content $localSettingsPath -Raw | ConvertFrom-Json
Assert-ReadyToDeploy
if (-not (docker network ls --quiet --filter 'name=^telemetry$')) {
    docker network create --internal telemetry | Out-Null
    Assert-Succeeded 'Creating the telemetry network'
}

$commit = git -C $repoRoot rev-parse --short HEAD
$newVersion = "$(Get-Date -Format 'yyyyMMdd-HHmmss')-$commit"
$previousVersion = (Get-AppContainerValue '{{.Config.Image}}') -replace '^financial:'

Write-Host "== Building financial:$newVersion ==" -ForegroundColor Cyan
docker build --tag "financial:$newVersion" $repoRoot
Assert-Succeeded 'Building the image'

Write-Host "`n== Switching from '$previousVersion' to '$newVersion' ==" -ForegroundColor Cyan
Write-Settings $localSettings
$downSince = Get-Date
if (-not (Start-Version $newVersion)) { Restore-Version $previousVersion }
$seconds = [math]::Round(((Get-Date) - $downSince).TotalSeconds)

docker tag "financial:$newVersion" financial:latest
Remove-OldVersions

Write-Host "`n== $newVersion answers at http://localhost:8080 after $seconds seconds ==" -ForegroundColor Green
