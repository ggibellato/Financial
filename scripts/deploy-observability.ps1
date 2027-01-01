<#
.SYNOPSIS
    Starts the monitoring containers from their own copy of infra/observability, in the install folder.

.DESCRIPTION
    Run it after a change to infra/observability. It restarts all the monitoring containers; their
    data stays in Docker volumes, and the installed app keeps running. Setup: infra/observability/README.md.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$composeProject = 'observability'
$repoFiles = Join-Path (Split-Path -Parent $PSScriptRoot) 'infra\observability'
$installedFiles = 'E:\apps\financial\observability'
$secondsToSettle = 15
$firstRobocopyFailure = 8

robocopy $repoFiles $installedFiles /MIR /XF *.md /R:2 /W:1 /NJH /NJS /NP /NDL
if ($LASTEXITCODE -ge $firstRobocopyFailure) { throw "Copying the files to $installedFiles failed." }

docker compose -f (Join-Path $installedFiles 'docker-compose.yml') up --detach --force-recreate --remove-orphans
if ($LASTEXITCODE -ne 0) { throw 'Starting the monitoring containers failed.' }

Write-Host "`n== Checking that they stay up ==" -ForegroundColor Cyan
Start-Sleep -Seconds $secondsToSettle
$containers = docker compose -p $composeProject ps --all --quiet
$failing = docker inspect $containers --format '{{.RestartCount}} {{.State.Running}} {{.Name}}' |
    Where-Object { $_ -notmatch '^0 true ' } |
    ForEach-Object { ($_ -split ' /')[1] }
if ($failing) { throw "These containers do not stay up: $($failing -join ', '). See: docker logs <name>" }

Write-Host "`n== The monitoring runs from $installedFiles ==" -ForegroundColor Green
