[CmdletBinding(SupportsShouldProcess)]
param()

if ($PSCmdlet.ShouldProcess("main", "Switch to main and pull")) {
    & "$PSScriptRoot/update-main.ps1"

    if ($LASTEXITCODE -ne 0 -or (git branch --show-current) -ne "main") {
        Write-Error "Could not switch to an up-to-date main; merged branches were not removed."
        exit 1
    }
}

& "$PSScriptRoot/delete-branches.ps1" -WhatIf:$WhatIfPreference
