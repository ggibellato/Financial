<#
.SYNOPSIS
    Publishes the current local state of Financial.Web (API + SPA) to the local `deploy/`
    folder. Manual, local-only tooling - not part of CI/CD.

.DESCRIPTION
    Re-run any time to refresh the deployed copies with whatever is currently on disk.
    The new version is built beside the deployed one, which keeps running until the build
    has succeeded.
    Log level (Debug) and the Google Drive data source are fixed via the checked-in
    appsettings.Production.json file, so nothing needs to be reconfigured between runs.
    GoogleDrive:CredentialsPath, and the Google Calendar integration's ClientId/ClientSecret/
    RedirectUri/CredentialsPath, are machine-specific (the latter three doubling as real
    secrets) and NOT committed to source control - they're read from scripts/deploy.local.json
    (gitignored, created from scripts/deploy.local.example.json on first run) and stamped into
    the deployed appsettings.Production.json after each publish. Leaving the Google
    Calendar values blank in deploy.local.json keeps that integration disabled, same as an
    unconfigured Docker/dev deployment.
    LogDirectory is where the app writes its log files. Leave it blank to keep them in the
    release folder, where every deploy deletes them.
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$deployRoot = Join-Path $repoRoot 'deploy'
$webDeployDir = Join-Path $deployRoot 'Financial.Web'
$stagingDir = Join-Path $deployRoot 'Financial.Web.new'
$previousDir = Join-Path $deployRoot 'Financial.Web.previous'
$stopTimeoutSeconds = 30
$templatesDir = Join-Path $PSScriptRoot 'deploy-templates'
$localSettingsPath = Join-Path $PSScriptRoot 'deploy.local.json'

function Remove-Folder([string]$Path) {
    if (Test-Path $Path) {
        Remove-Item -Path $Path -Recurse -Force
    }
}

function Stop-DeployedApp {
    Get-Process -Name 'Financial.Api' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($deployRoot, [System.StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object {
            Write-Host "Stopping $($_.ProcessName) (PID $($_.Id))"
            Stop-Process -InputObject $_ -Force
            if (-not $_.WaitForExit($stopTimeoutSeconds * 1000)) {
                throw "PID $($_.Id) did not stop within $stopTimeoutSeconds seconds."
            }
        }
}

function Switch-ToNewVersion {
    try {
        if (Test-Path $webDeployDir) {
            Remove-Folder $previousDir
            [System.IO.Directory]::Move($webDeployDir, $previousDir)
        }
        [System.IO.Directory]::Move($stagingDir, $webDeployDir)
    }
    catch {
        if (-not (Test-Path $webDeployDir) -and (Test-Path $previousDir)) {
            [System.IO.Directory]::Move($previousDir, $webDeployDir)
        }
        throw "The new version could not be put in place, so the old one was kept. The app is stopped: start it with $deployRoot\start-web.ps1, or close whatever uses its files and deploy again. $($_.Exception.Message)"
    }
}

Write-Host "== Financial local deploy ==" -ForegroundColor Cyan
Write-Host "Repo root:   $repoRoot"
Write-Host "Deploy root: $deployRoot"

# 1. Load (or seed) the machine-local settings that are never committed to source control.
if (-not (Test-Path $localSettingsPath)) {
    Copy-Item -Path (Join-Path $PSScriptRoot 'deploy.local.example.json') -Destination $localSettingsPath
    Write-Warning "Created $localSettingsPath - edit GoogleDriveCredentialsPath before starting the apps."
}
$localSettings = Get-Content $localSettingsPath -Raw | ConvertFrom-Json

Remove-Folder $stagingDir
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

# 2. Publish the API host (framework-dependent - build machine == run machine).
Write-Host "`n-- Publishing Financial.Api --"
dotnet publish (Join-Path $repoRoot 'Financial.Api\Financial.Api.csproj') -c $Configuration -o $stagingDir
if ($LASTEXITCODE -ne 0) { throw 'Publish of Financial.Api failed.' }

# 3. Deploy appsettings.Production.json ourselves - it's excluded from `dotnet publish`
#    output (CopyToPublishDirectory=Never, same treatment as appsettings.Development.json)
#    so this script is the only thing that puts it in the deploy folder, then stamps in
#    the machine-local Google Drive credentials path.
$settings = Get-Content (Join-Path $repoRoot 'Financial.Api\appsettings.Production.json') -Raw | ConvertFrom-Json
$settings.Investment.GoogleDrive.CredentialsPath = $localSettings.GoogleDriveCredentialsPath
$settings.FxRates.GoogleDrive.CredentialsPath = $localSettings.GoogleDriveCredentialsPath
$settings.CashFlow.GoogleDrive.CredentialsPath = $localSettings.GoogleDriveCredentialsPath
$settings.CashFlow.GoogleCalendar.ClientId = $localSettings.GoogleCalendarClientId
$settings.CashFlow.GoogleCalendar.ClientSecret = $localSettings.GoogleCalendarClientSecret
$settings.CashFlow.GoogleCalendar.RedirectUri = $localSettings.GoogleCalendarRedirectUri
$settings.CashFlow.GoogleCalendar.CredentialsPath = $localSettings.GoogleCalendarCredentialsPath
if (-not [string]::IsNullOrWhiteSpace($localSettings.LogDirectory)) {
    $settings.LogFiles.Directory = $localSettings.LogDirectory
}
$settings | ConvertTo-Json -Depth 10 | Set-Content -Path (Join-Path $stagingDir 'appsettings.Production.json') -Encoding utf8

# 4. Build the React SPA (same API_BASE_URL convention as the Docker image) and drop it into wwwroot.
Write-Host "`n-- Building Financial.Web (SPA) --"
$webSrcDir = Join-Path $repoRoot 'Financial.Web'
Push-Location $webSrcDir
try {
    'API_BASE_URL=/api/v1/financial' | Set-Content -Path (Join-Path $webSrcDir '.env') -Encoding utf8
    npm install --no-save
    if ($LASTEXITCODE -ne 0) { throw 'npm install failed.' }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build failed.' }
}
finally {
    Pop-Location
}

$wwwrootDir = Join-Path $stagingDir 'wwwroot'
New-Item -ItemType Directory -Path $wwwrootDir -Force | Out-Null
Copy-Item -Path (Join-Path $webSrcDir 'dist\*') -Destination $wwwrootDir -Recurse -Force

Write-Host "`n-- Replacing the deployed version --"
Stop-DeployedApp
Switch-ToNewVersion

# 5. Refresh the launcher scripts.
Copy-Item -Path (Join-Path $templatesDir '*.ps1') -Destination $deployRoot -Force

# 6. Record what was deployed.
Push-Location $repoRoot
try {
    $branch = (git branch --show-current 2>$null)
    $commit = (git rev-parse --short HEAD 2>$null)
}
finally {
    Pop-Location
}
@"
Deployed: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
Branch:   $branch
Commit:   $commit
"@ | Set-Content -Path (Join-Path $deployRoot 'deploy-info.txt') -Encoding utf8

try {
    Remove-Folder $previousDir
}
catch {
    Write-Warning "Could not delete $previousDir, the next deploy will try again. $($_.Exception.Message)"
}

# 7. Summary.
Write-Host "`n== Deploy complete ==" -ForegroundColor Green
Write-Host "Financial.Web -> $webDeployDir"

$credentialsPath = $localSettings.GoogleDriveCredentialsPath
if ([string]::IsNullOrWhiteSpace($credentialsPath) -or -not (Test-Path $credentialsPath)) {
    Write-Warning "Google Drive credentials not found at '$credentialsPath'. Edit GoogleDriveCredentialsPath in $localSettingsPath, then re-run this script."
}

Write-Host "Start with: $deployRoot\start-web.ps1"
