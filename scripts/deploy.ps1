<#
.SYNOPSIS
    Builds an image from what is on disk and starts it as the installed app, with its own copy of infra/production.

.DESCRIPTION
    The running version keeps running until the new image is built. If the new version does not
    answer after the switch, the previous image, its settings and its container files are put back.
    The Google Calendar client id and return address come from scripts/deploy.local.json (gitignored,
    created from scripts/deploy.local.example.json on first run), and the one of the sign-in from
    its own files in the install folder. The public address stays open or
    closed, as it was. Setup: docs/baseline/12-deployment.md.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$installDir = 'E:\apps\financial'
$appUrl = 'http://127.0.0.1:8480'
$healthUrl = 'http://127.0.0.1:8481/api/v1/financial/health'
$dataUrl = "$appUrl/api/v1/financial/access"
$startTimeoutSeconds = 90
$crashesBeforeGivingUp = 3
$versionsToKeep = 3

$repoRoot = Split-Path -Parent $PSScriptRoot
$composeProject = 'financial-production'
$repoContainerFiles = Join-Path $repoRoot 'infra\production'
$containerFiles = Join-Path $installDir 'infra'
$previousContainerFiles = "$containerFiles.previous"
$localSettingsPath = Join-Path $PSScriptRoot 'deploy.local.json'
$settingsPath = Join-Path $installDir 'config\appsettings.Production.json'
$previousSettingsPath = "$settingsPath.previous"

function Assert-Succeeded([string]$Action) {
    if ($LASTEXITCODE -ne 0) { throw "$Action failed." }
}

function Assert-ReadyToDeploy {
    docker info --format '{{.ServerVersion}}' | Out-Null
    Assert-Succeeded 'Connecting to Docker (is Docker Desktop running?)'
    $neededSecrets = @(
        'google-drive\google-drive-key.json'
        'google-calendar\client-secret.txt'
        'access\access.json'
        'door-in\secret.yml'
        'oauth2-local\address-and-client.env'
        'oauth2-public\address-and-client.env'
        'tailscale\machine-name.env'
    )
    foreach ($secret in $neededSecrets) {
        $secretPath = Join-Path $installDir "secrets\$secret"
        if (-not (Test-Path $secretPath)) {
            throw "$secretPath is missing. Set up the install folder first: docs/baseline/12-deployment.md."
        }
    }
}

function Get-SignInClientId {
    $clientIds = @('oauth2-local', 'oauth2-public' | ForEach-Object {
        $file = Join-Path $installDir "secrets\$_\address-and-client.env"
        $line = Get-Content $file | Where-Object { $_ -match '^OAUTH2_PROXY_CLIENT_ID=\S' }
        if (-not $line) { throw "$file has no OAUTH2_PROXY_CLIENT_ID." }
        (($line | Select-Object -Last 1) -split '=', 2)[1].Trim()
    } | Select-Object -Unique)
    if ($clientIds.Count -ne 1) { throw 'Both sign-ins must use the same Google client: the app accepts only one.' }
    $clientIds[0]
}

function Write-Settings($LocalSettings, [string]$SignInClientId) {
    $settings = Get-Content (Join-Path $repoRoot 'src\Financial.Api\appsettings.Production.json') -Raw | ConvertFrom-Json
    $settings.CashFlow.GoogleCalendar.ClientId = $LocalSettings.GoogleCalendarClientId
    $settings.CashFlow.GoogleCalendar.RedirectUri = $LocalSettings.GoogleCalendarRedirectUri
    $settings.GoogleSignIn.ClientId = $SignInClientId
    if (Test-Path $settingsPath) { Copy-Item $settingsPath $previousSettingsPath -Force }
    $settings | ConvertTo-Json -Depth 10 | Set-Content -Path $settingsPath -Encoding utf8
}

function Copy-ContainerFiles([string]$From, [string]$To) {
    New-Item -ItemType Directory -Path $To -Force | Out-Null
    Get-ChildItem -Path $From -Exclude '*.md', '*.ps1' | Copy-Item -Destination $To -Recurse -Force
}

function Install-ContainerFiles {
    if (Test-Path $containerFiles) { Copy-ContainerFiles $containerFiles $previousContainerFiles }
    Copy-ContainerFiles $repoContainerFiles $containerFiles
}

function New-ClosedNetwork([string]$Name, [string[]]$Options) {
    if (docker network ls --quiet --filter "name=^$Name$") { return }
    docker network create --internal @Options $Name | Out-Null
    Assert-Succeeded "Creating the $Name network"
}

function Get-AppContainerValue([string]$Format) {
    $container = docker compose -p $composeProject ps --all --quiet app
    if ($container) { docker inspect $container --format $Format }
}

function Start-Version([string]$Version) {
    $env:VERSION = $Version
    docker compose -f (Join-Path $containerFiles 'docker-compose.yml') up --detach --force-recreate --remove-orphans --scale "tailscale=$publicAddressContainers"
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
        throw "The new version does not answer and there is no previous one to put back. See: docker compose -p $composeProject logs app"
    }
    Copy-Item $previousSettingsPath $settingsPath -Force
    if (Test-Path $previousContainerFiles) { Copy-ContainerFiles $previousContainerFiles $containerFiles }
    $state = if (Start-Version $Version) { 'is running again' } else { 'was put back but does not answer either' }
    throw "The new version did not answer, so the previous one ($Version) $state. The log files are in $installDir\logs."
}

function Assert-SignInGuardsTheApp {
    $status = 0
    $deadline = (Get-Date).AddSeconds(30)
    while ($status -eq 0 -and (Get-Date) -lt $deadline) {
        try { $status = (Invoke-WebRequest -Uri $dataUrl -SkipHttpErrorCheck -TimeoutSec 5).StatusCode }
        catch { Start-Sleep -Seconds 1 }
    }
    if ($status -notin 401, 403) {
        throw "The new version runs, but $dataUrl answered $status without a sign-in instead of refusing. Close the public address and look at: docker compose -p $composeProject logs sign-in-local"
    }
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
$signInClientId = Get-SignInClientId
New-ClosedNetwork telemetry
New-ClosedNetwork grafana-sign-in '--subnet', '10.84.94.0/24'

$commit = git -C $repoRoot rev-parse --short HEAD
$newVersion = "$(Get-Date -Format 'yyyyMMdd-HHmmss')-$commit"
$previousVersion = (Get-AppContainerValue '{{.Config.Image}}') -replace '^financial:'

Write-Host "== Building financial:$newVersion ==" -ForegroundColor Cyan
docker build --tag "financial:$newVersion" $repoRoot
Assert-Succeeded 'Building the image'

Write-Host "`n== Switching from '$previousVersion' to '$newVersion' ==" -ForegroundColor Cyan
$publicAddressContainers = @(docker compose -p $composeProject ps --quiet --status running tailscale).Count
Assert-Succeeded 'Checking whether the public address is open'
Write-Settings $localSettings $signInClientId
Install-ContainerFiles
$downSince = Get-Date
if (-not (Start-Version $newVersion)) { Restore-Version $previousVersion }
$seconds = [math]::Round(((Get-Date) - $downSince).TotalSeconds)

docker tag "financial:$newVersion" financial:latest
Remove-OldVersions
Assert-SignInGuardsTheApp

Write-Host "`n== $newVersion answers at $appUrl after $seconds seconds ==" -ForegroundColor Green
