# Launches the Financial web server (API + SPA) from this deploy folder.
$ErrorActionPreference = 'Stop'

$webDir = Join-Path $PSScriptRoot 'Financial.Web'
$exePath = Join-Path $webDir 'Financial.Api.exe'
$collectorPort = 4317

if (-not (Test-Path $exePath)) {
    Write-Error "Financial.Api.exe not found at '$exePath'. Run scripts/deploy.ps1 first."
    exit 1
}

if (Get-NetTCPConnection -LocalPort $collectorPort -State Listen -ErrorAction SilentlyContinue) {
    Write-Host "Collecting metrics (http://localhost:9090) and traces (http://localhost:16686)"
}
else {
    Write-Warning "Metrics and traces are not being collected; the app runs normally without them. To collect them, run from the repo folder: docker compose -f infra\observability\docker-compose.yml up -d"
}

Start-Process -FilePath $exePath -WorkingDirectory $webDir
Write-Host "Financial web app starting at http://localhost:8080 (also reachable on your LAN IP)"
Write-Host "API docs (Swagger) at http://localhost:8080/swagger"
