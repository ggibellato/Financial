param([switch]$MadeUp)

$ErrorActionPreference = 'Stop'
$private = Join-Path $PSScriptRoot 'private'
if (Test-Path $private) { throw "$private already exists. Delete it first to start again." }

$answers = if ($MadeUp) {
    @{ AdminEmail = 'admin@example.com'; ViewerEmail = 'viewer@example.com'; ClientId = 'made-up.apps.googleusercontent.com'; ClientSecret = 'made-up-secret' }
} else {
    @{ ViewerEmail = (Read-Host 'Email of the viewer (another Google account of yours, for the test)').Trim() }
}
& "$PSScriptRoot/../production/new-sign-in-files.ps1" -Folder $private -LocalAddress 'http://localhost:8482' @answers

New-Item -ItemType Directory -Path "$private/data", "$private/grafana" | Out-Null
$adminPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))
Set-Content "$private/grafana/admin-password" $adminPassword -NoNewline

$testData = Join-Path $PSScriptRoot '../../src/Tests/Financial.Api.Tests/TestData'
Copy-Item "$testData/data.test.json" "$private/data/data-investment.json"
Copy-Item "$testData/data-cashflow.test.json" "$private/data/data-cashflow.json"

'Git ignores this folder.'
