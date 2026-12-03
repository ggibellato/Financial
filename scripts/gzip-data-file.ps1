param(
    [Parameter(Mandatory)][string]$Path,
    [switch]$Expand
)

$ErrorActionPreference = 'Stop'

$source = (Resolve-Path $Path).Path
if ($Expand) {
    if (-not $source.EndsWith('.gz')) { throw "$Path does not end in .gz." }
    $target = $source.Substring(0, $source.Length - 3)
} else {
    $target = "$source.gz"
}
if (Test-Path $target) { throw "$target already exists; move it away first." }

$sourceStream = [System.IO.File]::OpenRead($source)
$targetStream = [System.IO.File]::Create($target)
try {
    if ($Expand) {
        $gzip = [System.IO.Compression.GZipStream]::new($sourceStream, [System.IO.Compression.CompressionMode]::Decompress)
        $gzip.CopyTo($targetStream)
    } else {
        $gzip = [System.IO.Compression.GZipStream]::new($targetStream, [System.IO.Compression.CompressionLevel]::Optimal)
        $sourceStream.CopyTo($gzip)
    }
} finally {
    if ($gzip) { $gzip.Dispose() }
    $sourceStream.Dispose()
    $targetStream.Dispose()
}

"Wrote $target"
