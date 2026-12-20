param(
    [Parameter(Mandatory = $true)][string]$ProjectDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

# Clean any stale individual *.deflate files so only Solid.deflate is embedded
Get-ChildItem -Path $OutDir -Filter "*.deflate" -ErrorAction SilentlyContinue | Remove-Item -Force

$pclcsBin = Join-Path (Split-Path -Parent $ProjectDir) "PCLCS\bin"

# NAudio, Imazen.WebP, and libwebp64 are loaded on demand (SHA-256 pinned) instead of embedded.
$entries = @(
    @{ Key = "PCLCS";                    Src = (Join-Path $pclcsBin "PCLCS.dll") },
    @{ Key = "MeloongCore";              Src = (Join-Path $pclcsBin "MeloongCore.dll") },
    @{ Key = "MeloongCore.Wpf";          Src = (Join-Path $pclcsBin "MeloongCore.Wpf.dll") },
    @{ Key = "Microsoft.Win32.Registry"; Src = (Join-Path $pclcsBin "Microsoft.Win32.Registry.dll") },
    @{ Key = "Newtonsoft.Json";          Src = (Join-Path $ProjectDir "Resources\Newtonsoft.Json.dll") },
    @{ Key = "Ookii.Dialogs.Wpf";        Src = (Join-Path $ProjectDir "Resources\Ookii.Dialogs.Wpf.dll") },
    @{ Key = "ThrottleDebounce";         Src = (Join-Path $ProjectDir "Resources\ThrottleDebounce.dll") },
    @{ Key = "en-US.json";               Src = (Join-Path $ProjectDir "Resources\en-US.json") }
)

$rawTotal = 0L
$solidPath = Join-Path $OutDir "Solid.deflate"

$outStream = [System.IO.File]::Create($solidPath)
try {
    $deflate = New-Object System.IO.Compression.DeflateStream($outStream, [System.IO.Compression.CompressionLevel]::Optimal, $true)
    try {
        $bw = New-Object System.IO.BinaryWriter($deflate, [System.Text.Encoding]::UTF8, $true)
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
        $deflate.Dispose()
    }
} finally {
    $outStream.Dispose()
}

$compTotal = (Get-Item $solidPath).Length
Write-Host ("[pack-resources] Solid bundle ({0} payloads): {1:N1} KB -> {2:N1} KB (saved {3:N1} KB)" -f $entries.Count, ($rawTotal / 1024), ($compTotal / 1024), (($rawTotal - $compTotal) / 1024))
