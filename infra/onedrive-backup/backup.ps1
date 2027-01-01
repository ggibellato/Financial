<#
.SYNOPSIS
    Saves an encrypted copy of the data files on Google Drive in the OneDrive folder of this computer.

.DESCRIPTION
    Windows runs it once a week, from the install folder. set-up.ps1 puts it there. Guide: infra/onedrive-backup/README.md.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'OneDriveBackup.psm1') -Force

$secrets = 'E:\apps\financial\secrets'
$resultPath = Join-Path $PSScriptRoot 'last-run.txt'

function Send-Warning {
    $message = @{
        token  = (Get-Content "$secrets\alert-email\token.txt" -Raw).Trim()
        status = 'firing'
        name   = "OneDrive backup needs attention. Read $resultPath"
    }
    $address = (Get-Content "$secrets\alert-email\address.txt" -Raw).Trim()
    Invoke-RestMethod -Method Post -Uri $address -Body ($message | ConvertTo-Json) -ContentType 'application/json' | Out-Null
}

$problems = @(
    try {
        $backup = @{
            KeyPath  = "$secrets\google-drive\google-drive-key.json"
            Names    = 'data-investment.json.gz', 'data-cashflow.json.gz', 'data-fx-rates.json.gz'
            Folder   = Join-Path $env:OneDriveConsumer 'Financial Backups'
            Password = Import-Clixml "$secrets\onedrive-backup\password.xml"
        }
        Backup-DriveFiles @backup
    }
    catch { "Nothing was backed up. $($_.Exception.Message)" }

    if (-not (Get-Process OneDrive -ErrorAction SilentlyContinue)) {
        'OneDrive is not running, so the copies are only on this computer. Start OneDrive.'
    }
)

$result = if ($problems) { $problems } else { 'All files backed up.' }
@("$(Get-Date -Format 'yyyy-MM-dd HH:mm')") + $result | Tee-Object -FilePath $resultPath

if ($problems) {
    try { Send-Warning }
    catch { "The warning email was not sent: $($_.Exception.GetType().Name)" | Tee-Object -FilePath $resultPath -Append }
    exit 1
}
