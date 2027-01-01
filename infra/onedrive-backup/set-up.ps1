<#
.SYNOPSIS
    Installs the weekly OneDrive backup: its own copy of the scripts, the password and the scheduled task.

.DESCRIPTION
    Run it again after a change to these scripts. It keeps the password it already has, and makes no backup itself.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$installedScripts = 'E:\apps\financial\onedrive-backup'
$passwordPath = 'E:\apps\financial\secrets\onedrive-backup\password.xml'
$taskName = 'Financial OneDrive backup'
$shortestPassword = 16

function Read-NewPassword {
    $password = Read-Host "New password for the copies, at least $shortestPassword characters" -AsSecureString
    $repeated = Read-Host 'The same password again' -AsSecureString
    $typed, $typedAgain = $password, $repeated | ForEach-Object { [Net.NetworkCredential]::new('', $_).Password }
    if ($typed -cne $typedAgain) { throw 'The two passwords are not the same. Nothing was changed.' }
    if ($typed.Length -lt $shortestPassword) { throw "Use at least $shortestPassword characters. Nothing was changed." }
    $password
}

if (-not $env:OneDriveConsumer -or -not (Test-Path $env:OneDriveConsumer)) {
    throw 'This computer has no personal OneDrive folder. Sign in to OneDrive first.'
}

if (-not (Test-Path $passwordPath)) {
    $password = Read-NewPassword
    New-Item -ItemType Directory -Path (Split-Path $passwordPath) -Force | Out-Null
    $password | Export-Clixml -Path $passwordPath
}

New-Item -ItemType Directory -Path $installedScripts -Force | Out-Null
'OneDriveBackup.psm1', 'backup.ps1', 'restore.ps1' |
    ForEach-Object { Copy-Item (Join-Path $PSScriptRoot $_) $installedScripts -Force }

$copies = Join-Path $env:OneDriveConsumer 'Financial Backups'
New-Item -ItemType Directory -Path $copies -Force | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'HOW-TO-OPEN.txt') $copies -Force

$task = @{
    TaskName = $taskName
    Action   = New-ScheduledTaskAction -Execute (Get-Command pwsh).Source -Argument "-NoProfile -WindowStyle Hidden -File `"$installedScripts\backup.ps1`""
    Trigger  = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At '10:00'
    Settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -RunOnlyIfNetworkAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
}
Register-ScheduledTask @task -Force | Out-Null

"Ready: every Sunday at 10:00, or as soon as you are signed in after it. Make the first copy now with:"
"  & '$installedScripts\backup.ps1'"
