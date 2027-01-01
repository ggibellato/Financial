Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$readOnlyScope = 'https://www.googleapis.com/auth/drive.readonly'
$tokenLifetimeSeconds = 3600
$triesPerRequest = 4

$opensslHeader = [Text.Encoding]::ASCII.GetBytes('Salted__')
$saltLength = 8
$keyLength = 32
$ivLength = 16
$keyIterations = 600000

$dataExtension = '.json.gz'
$copyExtension = '.json.gz.enc'
$suspectMark = '_SUSPECT'
$smallestNormalSizeRatio = 0.8
$weeklyCopiesToKeep = 12
$monthlyCopiesToKeep = 12

function Invoke-WithRetry([scriptblock]$Request, [int]$SecondsBetweenTries) {
    for ($try = 1; ; $try++) {
        try { return & $Request }
        catch {
            if ($try -eq $triesPerRequest) { throw }
            Start-Sleep -Seconds $SecondsBetweenTries
        }
    }
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function Get-DriveToken([string]$KeyPath) {
    $key = Get-Content -Path $KeyPath -Raw | ConvertFrom-Json
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $claims = @{ iss = $key.client_email; scope = $readOnlyScope; aud = $key.token_uri; iat = $now; exp = $now + $tokenLifetimeSeconds }
    $unsigned = (@{ alg = 'RS256'; typ = 'JWT' }, $claims |
        ForEach-Object { ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes(($_ | ConvertTo-Json -Compress))) }) -join '.'

    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $rsa.ImportFromPem($key.private_key)
        $signature = $rsa.SignData([Text.Encoding]::ASCII.GetBytes($unsigned),
            [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
    finally { $rsa.Dispose() }

    $body = @{ grant_type = 'urn:ietf:params:oauth:grant-type:jwt-bearer'; assertion = "$unsigned.$(ConvertTo-Base64Url $signature)" }
    (Invoke-RestMethod -Method Post -Uri $key.token_uri -Body $body).access_token
}

function Read-DriveFile([string]$Name, [string]$Token, [string]$DriveUrl) {
    $headers = @{ Authorization = "Bearer $Token" }
    $query = [Uri]::EscapeDataString("name = '$Name' and trashed = false")
    $found = @((Invoke-RestMethod -Uri "$DriveUrl/files?q=$query&fields=files(id)" -Headers $headers).files)
    if ($found.Count -ne 1) { throw "expected one file with this name on Google Drive, found $($found.Count)." }

    $response = Invoke-WebRequest -Uri "$DriveUrl/files/$($found[0].id)?alt=media" -Headers $headers
    , $response.RawContentStream.ToArray()
}

function Test-HoldsJsonData([byte[]]$Bytes) {
    try {
        $gzip = [IO.Compression.GZipStream]::new([IO.MemoryStream]::new($Bytes), [IO.Compression.CompressionMode]::Decompress)
        $json = [Text.Json.JsonDocument]::Parse($gzip)
        try { return @($json.RootElement.EnumerateObject()).Count -gt 0 }
        finally { $json.Dispose(); $gzip.Dispose() }
    }
    catch { return $false }
}

function Get-Cipher([securestring]$Password, [byte[]]$Salt) {
    $plainPassword = [Net.NetworkCredential]::new('', $Password).Password
    $derived = [Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2(
        $plainPassword, $Salt, $keyIterations, [Security.Cryptography.HashAlgorithmName]::SHA256, $keyLength + $ivLength)
    $cipher = [Security.Cryptography.Aes]::Create()
    $cipher.Key = [byte[]]$derived[0..($keyLength - 1)]
    $cipher.IV = [byte[]]$derived[$keyLength..($keyLength + $ivLength - 1)]
    $cipher
}

function Protect-Bytes([byte[]]$Bytes, [securestring]$Password) {
    $salt = [Security.Cryptography.RandomNumberGenerator]::GetBytes($saltLength)
    $cipher = Get-Cipher $Password $salt
    try { , [byte[]]($opensslHeader + $salt + $cipher.EncryptCbc($Bytes, $cipher.IV)) }
    finally { $cipher.Dispose() }
}

function Unprotect-Bytes([byte[]]$Bytes, [securestring]$Password) {
    $start = $opensslHeader.Length + $saltLength
    $salt = [byte[]]$Bytes[$opensslHeader.Length..($start - 1)]
    $cipher = Get-Cipher $Password $salt
    try { , $cipher.DecryptCbc([ArraySegment[byte]]::new($Bytes, $start, $Bytes.Length - $start).ToArray(), $cipher.IV) }
    finally { $cipher.Dispose() }
}

function Get-GoodCopies([string]$Folder, [string]$BaseName) {
    $pattern = "^$([regex]::Escape($BaseName))_\d{4}-\d{2}-\d{2}_\d{4}$([regex]::Escape($copyExtension))$"
    @(Get-ChildItem -Path $Folder -File | Where-Object Name -Match $pattern | Sort-Object Name -Descending)
}

function Select-CopiesToDelete([object[]]$CopiesNewestFirst, [string]$BaseName) {
    $weekly = $CopiesNewestFirst | Select-Object -First $weeklyCopiesToKeep
    $monthly = $CopiesNewestFirst |
        Group-Object { $_.Name.Substring($BaseName.Length + 1, 'yyyy-MM'.Length) } |
        Sort-Object Name -Descending |
        Select-Object -First $monthlyCopiesToKeep |
        ForEach-Object { $_.Group[-1] }
    $kept = @($weekly) + @($monthly) | ForEach-Object Name
    @($CopiesNewestFirst | Where-Object Name -NotIn $kept)
}

function Save-Copy([string]$Path, [byte[]]$Bytes, [securestring]$Password) {
    $unfinished = "$Path.unfinished"
    [IO.File]::WriteAllBytes($unfinished, (Protect-Bytes $Bytes $Password))
    $readBack = Unprotect-Bytes ([IO.File]::ReadAllBytes($unfinished)) $Password
    if (-not [Linq.Enumerable]::SequenceEqual($Bytes, $readBack)) { throw 'the saved copy does not open to the same content.' }
    Move-Item -Path $unfinished -Destination $Path -Force
}

function Backup-DataFile([string]$Name, [byte[]]$Bytes, [string]$Folder, [securestring]$Password, [datetime]$Now) {
    $baseName = $Name.Substring(0, $Name.Length - $dataExtension.Length)
    $previous = Get-GoodCopies $Folder $baseName | Select-Object -First 1
    $problem = if (-not (Test-HoldsJsonData $Bytes)) { 'the file on Google Drive is empty or cannot be read.' }
    elseif ($previous -and $Bytes.Length -lt $previous.Length * $smallestNormalSizeRatio) {
        "the file on Google Drive shrank from about $($previous.Length) to $($Bytes.Length) bytes."
    }

    $mark = if ($problem) { $suspectMark }
    Save-Copy (Join-Path $Folder "${baseName}_$($Now.ToString('yyyy-MM-dd_HHmm'))$mark$copyExtension") $Bytes $Password

    if ($problem) { return "$problem The copy is marked $suspectMark and no older copy was deleted." }
    Select-CopiesToDelete (Get-GoodCopies $Folder $baseName) $baseName | Remove-Item
}

function Backup-DriveFiles {
    param(
        [Parameter(Mandatory)][string]$KeyPath,
        [Parameter(Mandatory)][string[]]$Names,
        [Parameter(Mandatory)][string]$Folder,
        [Parameter(Mandatory)][securestring]$Password,
        [datetime]$Now = (Get-Date),
        [string]$DriveUrl = 'https://www.googleapis.com/drive/v3',
        [int]$SecondsBetweenTries = 30
    )

    $token = Invoke-WithRetry { Get-DriveToken $KeyPath } $SecondsBetweenTries
    foreach ($name in $Names) {
        try {
            $bytes = Invoke-WithRetry { Read-DriveFile $name $token $DriveUrl } $SecondsBetweenTries
            $problem = Backup-DataFile $name $bytes $Folder $Password $Now
            if ($problem) { "${name}: $problem" }
        }
        catch { "${name}: not backed up. $($_.Exception.Message)" }
    }
}

function Restore-Copy {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Destination,
        [Parameter(Mandatory)][securestring]$Password
    )

    if (Test-Path $Destination) { throw "$Destination already exists; move it away first." }
    $encrypted = [IO.File]::ReadAllBytes($Path)
    $content = try { Unprotect-Bytes $encrypted $Password } catch { [byte[]]@() }
    if (-not (Test-HoldsJsonData $content)) { throw 'The copy does not open: wrong password, or a damaged file.' }
    [IO.File]::WriteAllBytes($Destination, $content)
}

Export-ModuleMember -Function Backup-DriveFiles, Restore-Copy
