param([switch]$MadeUp)

$ErrorActionPreference = 'Stop'
$private = Join-Path $PSScriptRoot 'private'
if (Test-Path $private) { throw "$private already exists. Delete it first to start again." }

if ($MadeUp) {
    $adminEmail, $viewerEmail = 'admin@example.com', 'viewer@example.com'
    $clientId, $clientSecret = 'made-up.apps.googleusercontent.com', 'made-up-secret'
} else {
    $adminEmail = (Read-Host 'Email of the admin').Trim()
    $viewerEmail = (Read-Host 'Email of the viewer (another Google account of yours, for the test)').Trim()
    $clientId = (Read-Host 'Google client ID').Trim()
    $clientSecret = (Read-Host 'Google client secret (not shown)' -MaskInput).Trim()
}

$testData = Join-Path $PSScriptRoot '../../src/Tests/Financial.Api.Tests/TestData'
$doorInSecret = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$folders = 'oauth2-local/secrets', 'oauth2-public/secrets', 'tailscale/secrets', 'tailscale/state', 'door-in', 'access', 'data', 'grafana' | ForEach-Object { Join-Path $private $_ }
New-Item -ItemType Directory -Path $folders | Out-Null

$addresses = @{ local = 'http://localhost:8482'; public = 'https://not-yet.example.ts.net' }
foreach ($side in $addresses.Keys) {
    $folder = "$private/oauth2-$side"
    Set-Content "$folder/address-and-client.env" @(
        "OAUTH2_PROXY_REDIRECT_URL=$($addresses[$side])/oauth2/callback"
        "OAUTH2_PROXY_CLIENT_ID=$clientId"
    )
    Set-Content "$folder/secrets/client-secret" $clientSecret -NoNewline
    Set-Content "$folder/secrets/allowed-emails" @($adminEmail, $viewerEmail)
    [IO.File]::WriteAllBytes("$folder/secrets/cookie-secret", [Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
}
Set-Content "$private/tailscale/machine-name.env" 'TS_HOSTNAME=not-yet'

Set-Content "$private/door-in/secret.yml" @"
http:
  middlewares:
    door-in-secret:
      headers:
        customRequestHeaders:
          X-Door-In-Secret: $doorInSecret
"@

@{
    doorInSecret = $doorInSecret
    publicAddressReadOnly = $false
    people = @(
        @{ email = $adminEmail; role = 'admin' }
        @{ email = $viewerEmail; role = 'viewer' }
    )
} | ConvertTo-Json -Depth 3 | Set-Content "$private/access/access.json"

Set-Content "$private/grafana/admin-password" ([Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(16))) -NoNewline

Copy-Item "$testData/data.test.json" "$private/data/data-investment.json"
Copy-Item "$testData/data-cashflow.test.json" "$private/data/data-cashflow.json"

"Written to $private. Git ignores it."
