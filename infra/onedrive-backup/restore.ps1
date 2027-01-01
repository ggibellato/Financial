<#
.SYNOPSIS
    Opens one encrypted copy and writes the .json.gz file it holds. It changes nothing on Google Drive or OneDrive.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][string]$ToFolder
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'OneDriveBackup.psm1') -Force

$source = (Resolve-Path $Path).Path
$target = Join-Path (Resolve-Path $ToFolder).Path ([IO.Path]::GetFileNameWithoutExtension($source))
Restore-Copy -Path $source -Destination $target -Password (Read-Host 'Password of the backup' -AsSecureString)
"Wrote $target"
