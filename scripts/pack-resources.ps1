param(
    [Parameter(Mandatory = $true)][string]$ProjectDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$pclcsBin = Join-Path (Split-Path -Parent $ProjectDir) "PCLCS\bin"

$entries = @(
    @{ Key = "PCLCS";                    Src = (Join-Path $pclcsBin "PCLCS.dll") },
    @{ Key = "MeloongCore";              Src = (Join-Path $pclcsBin "MeloongCore.dll") },
    @{ Key = "MeloongCore.Wpf";          Src = (Join-Path $pclcsBin "MeloongCore.Wpf.dll") },
    @{ Key = "Microsoft.Win32.Registry"; Src = (Join-Path $pclcsBin "Microsoft.Win32.Registry.dll") },
    @{ Key = "Newtonsoft.Json";          Src = (Join-Path $ProjectDir "Resources\Newtonsoft.Json.dll") },
    @{ Key = "NAudio";                   Src = (Join-Path $ProjectDir "Resources\NAudio.dll") },
    @{ Key = "libwebp64";                Src = (Join-Path $ProjectDir "Resources\libwebp64.dll") },
    @{ Key = "Ookii.Dialogs.Wpf";        Src = (Join-Path $ProjectDir "Resources\Ookii.Dialogs.Wpf.dll") },
    @{ Key = "ThrottleDebounce";         Src = (Join-Path $ProjectDir "Resources\ThrottleDebounce.dll") },
    @{ Key = "Imazen.WebP";              Src = (Join-Path $ProjectDir "Resources\Imazen.WebP.dll") },
    @{ Key = "en-US.json";               Src = (Join-Path $ProjectDir "Resources\en-US.json") }
)

$rawTotal = 0L
$compTotal = 0L

foreach ($e in $entries) {
    $src = $e.Src
    if (-not (Test-Path $src)) {
        Write-Error "Missing source payload for '$($e.Key)': $src"
        exit 1
    }
    $dst = Join-Path $OutDir ($e.Key + ".deflate")
    $srcItem = Get-Item $src
    $needPack = $true
    if (Test-Path $dst) {
        $dstItem = Get-Item $dst
        if ($dstItem.LastWriteTimeUtc -ge $srcItem.LastWriteTimeUtc -and $dstItem.Length -gt 0) {
            $needPack = $false
        }
    }
    if ($needPack) {
        $inStream = [System.IO.File]::OpenRead($src)
        try {
            $outStream = [System.IO.File]::Create($dst)
            try {
                $deflate = New-Object System.IO.Compression.DeflateStream($outStream, [System.IO.Compression.CompressionLevel]::Optimal, $true)
                try {
                    $inStream.CopyTo($deflate)
                } finally {
                    $deflate.Dispose()
                }
            } finally {
                $outStream.Dispose()
            }
        } finally {
            $inStream.Dispose()
        }
    }
    $rawTotal += $srcItem.Length
    $compTotal += (Get-Item $dst).Length
}

Write-Host ("[pack-resources] {0} payloads: {1:N1} KB -> {2:N1} KB (saved {3:N1} KB)" -f $entries.Count, ($rawTotal / 1024), ($compTotal / 1024), (($rawTotal - $compTotal) / 1024))
