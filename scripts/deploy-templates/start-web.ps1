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
    Write-Warning "Metrics and traces are not being collected; the app runs normally without them. To collect them, run from the repo folder: docker compose -f observability\docker-compose.yml up -d"
}

$env:Observability__Enabled = 'true'
$env:Observability__ExportMetrics = 'true'
$env:Observability__ExportLogs = 'true'
$env:OTEL_RESOURCE_ATTRIBUTES = 'deployment.environment.name=production'
$env:ASPNETCORE_URLS = 'http://0.0.0.0:8080'
Start-Process -FilePath $exePath -WorkingDirectory $webDir
Remove-Item Env:\Observability__Enabled, Env:\Observability__ExportMetrics, Env:\Observability__ExportLogs, Env:\OTEL_RESOURCE_ATTRIBUTES, Env:\ASPNETCORE_URLS
Write-Host "Financial web app starting at http://localhost:8080 (also reachable on your LAN IP)"
Write-Host "API docs (Swagger) at http://localhost:8080/swagger"
