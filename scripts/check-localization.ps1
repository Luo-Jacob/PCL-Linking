param(
    [switch]$Strict
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$appRoot = Join-Path $repoRoot "Plain Craft Launcher 2"
$jsonPath = Join-Path $appRoot "Resources\en-US.json"

if (-not (Test-Path $jsonPath)) {
    Write-Error "Cannot find en-US.json at $jsonPath"
    exit 1
}

$rawJson = Get-Content -Raw -Encoding UTF8 $jsonPath
$dict = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
Add-Type -AssemblyName System.Web.Extensions
$serializer = New-Object System.Web.Script.Serialization.JavaScriptSerializer
$serializer.MaxJsonLength = 67108864
$parsed = $serializer.DeserializeObject($rawJson)
foreach ($k in $parsed.Keys) {
    $norm = ($k -replace "`r`n", "`n") -replace "`r", "`n"
    [void]$dict.Add($norm)
    $val = $parsed[$k]
    if ([string]::IsNullOrWhiteSpace([string]$val)) {
        Write-Warning "Blank translation value for key: $k"
    }
}

$cjkRegex = [regex]'[\u4e00-\u9fff]'
$dynamicPatterns = @(
    '^PCL Linking修改版\s+v\s*[\w.\-]+\s*·\s*基于\s*PCL\s*2\.14\.0\.0\s*开源版二次开发$',
    '^版本设置\s*-\s*.+$',
    '^好友\s*\([^)]+\)$',
    '^\d+\s*好友$'
)

function Is-Covered([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return $true }
    if (-not $cjkRegex.IsMatch($text)) { return $true }
    $norm = (($text -replace "&#x[aA];|&#10;", "`n") -replace "`r`n", "`n") -replace "`r", "`n"
    if ($dict.Contains($norm) -or $dict.Contains($norm.Trim())) { return $true }
    foreach ($pat in $dynamicPatterns) {
        if ($norm -match $pat) { return $true }
    }
    return $false
}

$targetAttrs = @("Text", "Title", "Info", "HintText", "ToolTip", "Content", "Header")
$missing = New-Object 'System.Collections.Generic.SortedDictionary[string, System.Collections.Generic.List[string]]'

Get-ChildItem $appRoot -Recurse -Include *.xaml | ForEach-Object {
    $file = $_
    $rel = $file.FullName.Substring($appRoot.Length + 1)
    if ($rel -ieq "Resources\Custom.xaml") { return }
    try {
        [xml]$xml = Get-Content -Raw -Encoding UTF8 $file.FullName
    } catch {
        Write-Warning "Failed to parse XAML: $rel"
        return
    }
    $nodes = $xml.SelectNodes("//*")
    foreach ($node in $nodes) {
        foreach ($attr in $node.Attributes) {
            if ($targetAttrs -contains $attr.LocalName) {
                $val = $attr.Value
                if ($val.StartsWith("{")) { continue }
                if (-not (Is-Covered $val)) {
                    $norm = (($val -replace "&#x[aA];|&#10;", "`n") -replace "`r`n", "`n") -replace "`r", "`n"
                    if (-not $missing.ContainsKey($norm)) {
                        $missing[$norm] = New-Object 'System.Collections.Generic.List[string]'
                    }
                    if (-not $missing[$norm].Contains($rel)) {
                        $missing[$norm].Add($rel)
                    }
                }
            }
        }
    }
}

Write-Output ("Dictionary entries: {0}" -f $dict.Count)
Write-Output ("Missing XAML CJK strings: {0}" -f $missing.Count)
foreach ($entry in $missing.GetEnumerator()) {
    $files = ($entry.Value | Select-Object -First 3) -join ", "
    $display = $entry.Key -replace "`n", "\n"
    Write-Output ("  MISSING [{0}]: {1}" -f $files, $display)
}

if ($Strict -and $missing.Count -gt 0) {
    exit 1
}
exit 0
