param(
    [string]$Folder = 'E:\apps\financial\secrets',
    [string]$LocalAddress = 'http://127.0.0.1:8480',
    [string]$AdminEmail = (Read-Host 'Your Google email').Trim(),
    [string]$ViewerEmail,
    [string]$ClientId = (Read-Host 'Google client ID').Trim(),
    [string]$ClientSecret = (Read-Host 'Google client secret (not shown)' -MaskInput).Trim()
)

$ErrorActionPreference = 'Stop'

if (-not ($AdminEmail -and $ClientId -and $ClientSecret)) { throw 'The email, the client ID and the client secret are all needed. Nothing was written.' }

$folders = 'oauth2-local/secrets', 'oauth2-public/secrets', 'tailscale/secrets', 'tailscale/state', 'door-in', 'access'
$existing = $folders | ForEach-Object { Join-Path $Folder ($_ -split '/')[0] } | Select-Object -Unique | Where-Object { Test-Path $_ }
if ($existing) { throw "Already there, so nothing was written: $($existing -join ', ')" }

New-Item -ItemType Directory -Path ($folders | ForEach-Object { Join-Path $Folder $_ }) | Out-Null

$emails = @($AdminEmail, $ViewerEmail) | Where-Object { $_ }
$addresses = @{ local = $LocalAddress; public = 'https://not-yet.example.ts.net' }
foreach ($side in $addresses.Keys) {
    $sideFolder = "$Folder/oauth2-$side"
    Set-Content "$sideFolder/address-and-client.env" @(
        "OAUTH2_PROXY_REDIRECT_URL=$($addresses[$side])/oauth2/callback"
        "OAUTH2_PROXY_CLIENT_ID=$ClientId"
    )
    Set-Content "$sideFolder/secrets/client-secret" $ClientSecret -NoNewline
    Set-Content "$sideFolder/secrets/allowed-emails" $emails
    [IO.File]::WriteAllBytes("$sideFolder/secrets/cookie-secret", [Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
}
Set-Content "$Folder/tailscale/machine-name.env" 'TS_HOSTNAME=not-yet'

$doorInSecret = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
Set-Content "$Folder/door-in/secret.yml" @"
http:
  middlewares:
    door-in-secret:
      headers:
        customRequestHeaders:
          X-Door-In-Secret: $doorInSecret
"@

$people = @(@{ email = $AdminEmail; role = 'admin' })
if ($ViewerEmail) { $people += @{ email = $ViewerEmail; role = 'viewer' } }
@{ doorInSecret = $doorInSecret; publicAddressReadOnly = $false; people = $people } |
    ConvertTo-Json -Depth 3 | Set-Content "$Folder/access/access.json"

"Written to $Folder."
