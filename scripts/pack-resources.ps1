param(
    [Parameter(Mandatory = $true)][string]$ProjectDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

# Clean any stale solid/individual compressed bundles
Get-ChildItem -Path $OutDir -Include "*.deflate","*.lzma" -File -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem -Path $OutDir -Filter "*.deflate" -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem -Path $OutDir -Filter "*.lzma" -ErrorAction SilentlyContinue | Remove-Item -Force

$rootDir = Split-Path -Parent $ProjectDir
$pclcsBin = Join-Path $rootDir "PCLCS\bin"
$coreBin = Join-Path $rootDir "PCLLK.Core\bin"

# NAudio, Imazen.WebP, and libwebp64 are loaded on demand (SHA-256 pinned) instead of embedded.
# Ookii.Dialogs.Wpf was replaced by pure Win32 COM IFileOpenDialog in MeloongCore.Wpf.
$entries = @(
    @{ Key = "PCLCS";                    Src = (Join-Path $pclcsBin "PCLCS.dll") },
    @{ Key = "PCLLK.Core";               Src = (Join-Path $coreBin "PCLLK.Core.dll") },
    @{ Key = "MeloongCore";              Src = (Join-Path $pclcsBin "MeloongCore.dll") },
    @{ Key = "MeloongCore.Wpf";          Src = (Join-Path $pclcsBin "MeloongCore.Wpf.dll") },
    @{ Key = "Microsoft.Win32.Registry"; Src = (Join-Path $pclcsBin "Microsoft.Win32.Registry.dll") },
    @{ Key = "Newtonsoft.Json";          Src = (Join-Path $ProjectDir "Resources\Newtonsoft.Json.dll") },
    @{ Key = "ThrottleDebounce";         Src = (Join-Path $ProjectDir "Resources\ThrottleDebounce.dll") },
    @{ Key = "en-US.json";               Src = (Join-Path $ProjectDir "Resources\en-US.json") }
)

$rawTotal = 0L
$rawPath = Join-Path $OutDir "Solid.raw.tmp"
$fs = [System.IO.File]::Create($rawPath)
try {
    $bw = New-Object System.IO.BinaryWriter($fs, [System.Text.Encoding]::UTF8, $true)
    try {
        $bw.Write([int]$entries.Count)
        foreach ($e in $entries) {
            $src = $e.Src
            if (-not (Test-Path $src)) {
                Write-Error "Missing source payload for '$($e.Key)': $src"
                exit 1
            }
            $keyBytes = [System.Text.Encoding]::UTF8.GetBytes($e.Key)
            $dataBytes = [System.IO.File]::ReadAllBytes($src)
            $bw.Write([int]$keyBytes.Length)
            $bw.Write($keyBytes)
            $bw.Write([int]$dataBytes.Length)
            $bw.Write($dataBytes)
            $rawTotal += $dataBytes.Length
        }
    } finally {
        $bw.Dispose()
    }
} finally {
    $fs.Dispose()
}

# Prefer LZMA1 (.lzma / FORMAT_ALONE) via Python stdlib lzma for ~20%+ better ratio; fall back to Deflate.
$usedLzma = $false
$lzmaPath = Join-Path $OutDir "Solid.lzma"
$pyCmd = Get-Command python -ErrorAction SilentlyContinue
if ($pyCmd) {
    try {
        & python -c "import lzma, sys; data = open(sys.argv[1],'rb').read(); open(sys.argv[2],'wb').write(lzma.compress(data, format=lzma.FORMAT_ALONE, preset=9))" $rawPath $lzmaPath
        if ($LASTEXITCODE -eq 0 -and (Test-Path $lzmaPath) -and ((Get-Item $lzmaPath).Length -gt 0)) {
            $usedLzma = $true
        }
    } catch {
        $usedLzma = $false
    }
}

if ($usedLzma) {
    Remove-Item $rawPath -Force -ErrorAction SilentlyContinue
    $compTotal = (Get-Item $lzmaPath).Length
    Write-Host ("[pack-resources] Solid LZMA bundle ({0} payloads): {1:N1} KB -> {2:N1} KB (saved {3:N1} KB)" -f $entries.Count, ($rawTotal / 1024), ($compTotal / 1024), (($rawTotal - $compTotal) / 1024))
} else {
    $solidPath = Join-Path $OutDir "Solid.deflate"
    $rawBytes = [System.IO.File]::ReadAllBytes($rawPath)
    Remove-Item $rawPath -Force -ErrorAction SilentlyContinue
    $outStream = [System.IO.File]::Create($solidPath)
    try {
        $deflate = New-Object System.IO.Compression.DeflateStream($outStream, [System.IO.Compression.CompressionLevel]::Optimal, $true)
        try {
            $deflate.Write($rawBytes, 0, $rawBytes.Length)
        } finally {
            $deflate.Dispose()
        }
    } finally {
        $outStream.Dispose()
    }
    $compTotal = (Get-Item $solidPath).Length
    Write-Host ("[pack-resources] Solid Deflate bundle ({0} payloads): {1:N1} KB -> {2:N1} KB (saved {3:N1} KB)" -f $entries.Count, ($rawTotal / 1024), ($compTotal / 1024), (($rawTotal - $compTotal) / 1024))
}
