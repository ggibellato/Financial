$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'OneDriveBackup.psm1') -Force

$work = Join-Path ([IO.Path]::GetTempPath()) "onedrive-backup-test-$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $work | Out-Null
$name = 'data-cashflow.json.gz'
$passwordText = 'made-up password 123'
$password = ConvertTo-SecureString $passwordText -AsPlainText -Force
$failures = 0
$cases = 0

function Check([string]$case, [bool]$condition, $actual) {
    $script:cases++
    if ($condition) { return }
    $script:failures++
    Write-Host "FAIL: $case. Got: $($actual | Out-String)"
}

function Get-ErrorMessage([scriptblock]$Action) {
    try { & $Action | Out-Null; '' } catch { $_.Exception.Message }
}

function New-GzippedJson([string]$Json) {
    $stream = [IO.MemoryStream]::new()
    $gzip = [IO.Compression.GZipStream]::new($stream, [IO.Compression.CompressionMode]::Compress)
    $gzip.Write([Text.Encoding]::UTF8.GetBytes($Json))
    $gzip.Dispose()
    , $stream.ToArray()
}

function New-Folder {
    (New-Item -ItemType Directory -Path (Join-Path $work ([guid]::NewGuid()))).FullName
}

function Get-Names([string]$Folder) {
    @(Get-ChildItem $Folder | Sort-Object Name | ForEach-Object Name)
}

$rsa = [Security.Cryptography.RSA]::Create(2048)
$portProbe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$portProbe.Start()
$server = "http://localhost:$($portProbe.LocalEndpoint.Port)"
$portProbe.Stop()

$keyPath = Join-Path $work 'key.json'
@{ client_email = 'robot@example.test'; token_uri = "$server/token"; private_key = $rsa.ExportPkcs8PrivateKeyPem() } |
    ConvertTo-Json | Set-Content $keyPath

$drive = [hashtable]::Synchronized(@{ Files = @{}; Requests = [Collections.ArrayList]::Synchronized([Collections.ArrayList]::new()); FailuresLeft = 0 })
$listener = [Net.HttpListener]::new()
$listener.Prefixes.Add("$server/")
$listener.Start()
$serverJob = Start-ThreadJob -ArgumentList $listener, $drive, $rsa {
    param($listener, $drive, $rsa)
    function ConvertFrom-Base64Url($text) { [Convert]::FromBase64String($text.Replace('-', '+').Replace('_', '/').PadRight([math]::Ceiling($text.Length / 4) * 4, '=')) }
    while ($listener.IsListening) {
        $context = $listener.GetContext()
        $request = $context.Request
        $drive.Requests.Add("$($request.HttpMethod) $($request.Url.AbsolutePath)") | Out-Null
        $status = 200
        $bytes = [byte[]]@()
        if ($drive.FailuresLeft -gt 0) { $drive.FailuresLeft--; $status = 503 }
        elseif ($request.Url.AbsolutePath -eq '/token') {
            $form = [IO.StreamReader]::new($request.InputStream).ReadToEnd()
            $parts = [Web.HttpUtility]::ParseQueryString($form)['assertion'] -split '\.'
            $claims = [Text.Encoding]::UTF8.GetString((ConvertFrom-Base64Url $parts[1])) | ConvertFrom-Json
            $signed = $rsa.VerifyData([Text.Encoding]::ASCII.GetBytes("$($parts[0]).$($parts[1])"), (ConvertFrom-Base64Url $parts[2]), 'SHA256', [Security.Cryptography.RSASignaturePadding]::Pkcs1)
            if ($signed -and $claims.scope -eq 'https://www.googleapis.com/auth/drive.readonly') { $bytes = [Text.Encoding]::UTF8.GetBytes('{"access_token":"made-up-token"}') } else { $status = 401 }
        }
        elseif ($request.Headers['Authorization'] -ne 'Bearer made-up-token') { $status = 401 }
        elseif ($request.Url.AbsolutePath -eq '/drive/files') {
            $asked = [regex]::Match($request.QueryString['q'], "^name = '(.+)' and trashed = false$").Groups[1].Value
            $found = @($drive.Files.Keys | Where-Object { ($_ -split '#')[0] -eq $asked } | ForEach-Object { @{ id = [Uri]::EscapeDataString($_) } })
            $bytes = [Text.Encoding]::UTF8.GetBytes((@{ files = $found } | ConvertTo-Json -Depth 3))
            $context.Response.ContentType = 'application/json'
        }
        else {
            $bytes = $drive.Files[[Uri]::UnescapeDataString($request.Url.Segments[-1])]
            $context.Response.ContentType = 'application/gzip'
        }
        $context.Response.StatusCode = $status
        $context.Response.OutputStream.Write($bytes)
        $context.Response.Close()
    }
}

function Invoke-Backup([string]$Folder, [datetime]$Now = '2027-01-10 10:00', [string[]]$Names = @($name)) {
    , @(Backup-DriveFiles -KeyPath $keyPath -Names $Names -Folder $Folder -Password $password -Now $Now -DriveUrl "$server/drive" -SecondsBetweenTries 0)
}

try {
    $data = New-GzippedJson ('{"Accounts":["' + ((1..300 | ForEach-Object { [guid]::NewGuid() }) -join '","') + '"]}')
    $drive.Files = @{ $name = $data }

    $folder = New-Folder
    $problems = Invoke-Backup $folder
    $copy = Join-Path $folder 'data-cashflow_2027-01-10_1000.json.gz.enc'
    Check 'a good file is saved with no problem' ($problems.Count -eq 0 -and (Test-Path $copy)) ($problems + (Get-Names $folder))
    Check 'nothing unfinished stays behind' ((Get-Names $folder).Count -eq 1) (Get-Names $folder)
    Check 'the backup only reads from Drive' (@($drive.Requests | Where-Object { $_ -ne 'POST /token' -and $_ -notlike 'GET *' }).Count -eq 0) $drive.Requests

    $restored = Join-Path $work 'restored.json.gz'
    Restore-Copy -Path $copy -Destination $restored -Password $password
    Check 'a restored copy equals the original' ([Linq.Enumerable]::SequenceEqual([byte[]][IO.File]::ReadAllBytes($restored), $data)) $restored

    $opened = Join-Path $work 'openssl.json.gz'
    $env:BACKUP_TEST_PASSWORD = $passwordText
    openssl enc -d -aes-256-cbc -pbkdf2 -iter 600000 -md sha256 -in $copy -out $opened -pass env:BACKUP_TEST_PASSWORD
    Check 'OpenSSL opens a copy, as HOW-TO-OPEN.txt says' ($LASTEXITCODE -eq 0 -and [Linq.Enumerable]::SequenceEqual([byte[]][IO.File]::ReadAllBytes($opened), $data)) $LASTEXITCODE

    $message = Get-ErrorMessage { Restore-Copy -Path $copy -Destination (Join-Path $work 'wrong.gz') -Password (ConvertTo-SecureString 'another password' -AsPlainText -Force) }
    Check 'a wrong password is refused and writes nothing' ($message -match 'wrong password' -and -not (Test-Path (Join-Path $work 'wrong.gz'))) $message

    $message = Get-ErrorMessage { Restore-Copy -Path (Join-Path $work 'missing.enc') -Destination (Join-Path $work 'missing.gz') -Password $password }
    Check 'a copy that cannot be read does not blame the password' ($message -match 'missing\.enc' -and $message -notmatch 'password') $message

    $message = Get-ErrorMessage { Restore-Copy -Path $copy -Destination $restored -Password $password }
    Check 'a restore never overwrites a file' ($message -match 'already exists') $message

    $drive.Files = @{ $name = New-GzippedJson '{"Accounts":[]}' }
    $problems = Invoke-Backup $folder '2027-01-17 10:00'
    Check 'a file that shrank is saved as suspect' ($problems.Count -eq 1 -and $problems[0] -match 'shrank' -and (Get-Names $folder) -contains 'data-cashflow_2027-01-17_1000_SUSPECT.json.gz.enc') ($problems + (Get-Names $folder))

    $problems = Invoke-Backup $folder '2027-01-24 10:00'
    Check 'a suspect copy never becomes the normal size' ($problems.Count -eq 1 -and $problems[0] -match 'shrank') $problems

    $badFiles = [ordered]@{ 'not gzip' = [byte[]](1, 2, 3); 'an empty file' = [byte[]]@(); 'an empty object' = (New-GzippedJson '{}') }
    foreach ($bad in $badFiles.GetEnumerator()) {
        $drive.Files = @{ $name = $bad.Value }
        $problems = Invoke-Backup (New-Folder)
        Check "$($bad.Key) is reported" ($problems.Count -eq 1 -and $problems[0] -match 'empty or cannot be read') $problems
    }

    $drive.Files = @{ $name = $data; 'data-fx-rates.json.gz#1' = $data; 'data-fx-rates.json.gz#2' = $data }
    $folder = New-Folder
    $problems = Invoke-Backup $folder -Names 'data-investment.json.gz', 'data-fx-rates.json.gz', $name
    Check 'a missing and a repeated file are reported, and the others are still saved' (
        $problems.Count -eq 2 -and $problems[0] -match 'data-investment.*found 0' -and $problems[1] -match 'data-fx-rates.*found 2' -and
        (Get-Names $folder).Count -eq 1) ($problems + (Get-Names $folder))

    $drive.FailuresLeft = 2
    $problems = Invoke-Backup (New-Folder)
    Check 'a short failure of Google is tried again' ($problems.Count -eq 0) $problems

    $drive.FailuresLeft = 100
    $message = Get-ErrorMessage { Invoke-Backup (New-Folder) }
    $drive.FailuresLeft = 0
    Check 'a long failure of Google is an error' ($message -match '503') $message

    $folder = New-Folder
    $firstSunday = [datetime]'2026-01-04 10:00'
    0..69 | ForEach-Object {
        $date = $firstSunday.AddDays(7 * $_).ToString('yyyy-MM-dd_HHmm')
        [IO.File]::WriteAllBytes((Join-Path $folder "data-cashflow_$date.json.gz.enc"), $data)
    }
    Set-Content (Join-Path $folder 'data-cashflow_2026-01-04_1000_SUSPECT.json.gz.enc') 'x'
    Set-Content (Join-Path $folder 'data-investment_2026-01-04_1000.json.gz.enc') 'x'
    Set-Content (Join-Path $folder 'my notes.txt') 'x'
    $problems = Invoke-Backup $folder '2027-05-09 10:00'
    $kept = @(Get-Names $folder | Where-Object { $_ -match '^data-cashflow_[\d_-]+\.json' } | ForEach-Object { $_.Substring(14, 10) })
    $expected = '2026-06-07', '2026-07-05', '2026-08-02', '2026-09-06', '2026-10-04', '2026-11-01', '2026-12-06', '2027-01-03', '2027-02-07',
        '2027-02-21', '2027-02-28', '2027-03-07', '2027-03-14', '2027-03-21', '2027-03-28', '2027-04-04', '2027-04-11', '2027-04-18', '2027-04-25', '2027-05-02', '2027-05-09'
    Check 'keeps 12 weekly copies and the first of each of 12 months' ($problems.Count -eq 0 -and ($kept -join ' ') -eq ($expected -join ' ')) ($problems + $kept)
    Check 'never deletes a suspect copy or a file that is not its own' (
        @(Get-Names $folder | Where-Object { $_ -match 'SUSPECT|investment|notes' }).Count -eq 3) (Get-Names $folder)
}
finally {
    $listener.Stop()
    $serverJob | Remove-Job -Force
    $rsa.Dispose()
    Remove-Item Env:\BACKUP_TEST_PASSWORD -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $work
}

Write-Host "backup.test.ps1: $cases cases, $failures failures"
if ($failures -gt 0) { exit 1 }
