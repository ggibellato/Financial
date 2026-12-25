[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Topic,
    [Parameter(Mandatory)][string]$Branch,
    [string]$StartPoint = 'origin/main',
    [int]$ApiPort = 5191,
    [int]$WebPort = 5176,
    [switch]$SkipNpmInstall
)

$ErrorActionPreference = 'Stop'

$includeFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.worktreeinclude'

$mainRoot = (git -C $PSScriptRoot worktree list --porcelain | Select-Object -First 1) -replace '^worktree ', ''
$worktree = Join-Path (Split-Path -Parent $mainRoot) "financial-wt-$Topic"

if (Test-Path $worktree) { throw "$worktree already exists." }

foreach ($port in $ApiPort, $WebPort) {
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        Write-Warning "Port $port is already in use; pass a different -ApiPort or -WebPort to run the app from this worktree."
    }
}

git -C $mainRoot fetch origin
if ($LASTEXITCODE) { throw 'git fetch failed.' }
git -C $mainRoot worktree add --no-track $worktree -b $Branch $StartPoint
if ($LASTEXITCODE) { throw 'git worktree add failed.' }

foreach ($relativePath in git -C $mainRoot ls-files --others --ignored --exclude-from=$includeFile) {
    $destination = Join-Path $worktree $relativePath
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath (Join-Path $mainRoot $relativePath) -Destination $destination -Force
    Write-Host "Copied $relativePath"
}

$webEnv = Join-Path $worktree 'src/Financial.Web/.env'
$webEnvLines = @(if (Test-Path $webEnv) { Get-Content $webEnv | Where-Object { $_ -notmatch '^\s*API_PROXY_TARGET=' } })
Set-Content -Path $webEnv -Value ($webEnvLines + "API_PROXY_TARGET=http://localhost:$ApiPort")

if (-not $SkipNpmInstall) {
    npm --prefix (Join-Path $worktree 'src/Financial.Web') ci --no-audit --no-fund
    if ($LASTEXITCODE) { throw 'npm ci failed.' }
}

Write-Host ''
Write-Host "Worktree ready: $worktree ($Branch)" -ForegroundColor Green
Write-Host 'Run from the worktree folder:'
Write-Host "  API: dotnet run --project src/Financial.Api --launch-profile http --urls http://localhost:$ApiPort"
Write-Host "  Web: npm --prefix src/Financial.Web run dev -- --port $WebPort --strictPort"
Write-Host "Then open http://localhost:$WebPort"
