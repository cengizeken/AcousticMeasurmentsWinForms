<#
.SYNOPSIS
    C:\Repos'ta derlenmiş çekirdek kütüphaneleri (Release) bu reponun lib\core\ klasörüne kopyalar.

.DESCRIPTION
    C:\Repos SALT-OKUNURDUR: bu betik oradan yalnız OKUR (Get-ChildItem / Copy-Item kaynağı).
    Oraya hiçbir dosya yazmaz, orada derleme yapmaz.

    Akış:
      1. C:\Repos'ta AcousticMeasurements.sln'i Release derleyin (kendi olağan işiniz).
      2. Bu reponun kökünde:  powershell -ExecutionPolicy Bypass -File tools\Sync-CoreLibs.ps1
      3. Bu reponun çözümünü Visual Studio'da derleyin.

    Çıktı: lib\core\*.dll/.pdb/.xml  +  lib\MANIFEST.md (kaynak sürüm, tarih, SHA-256, assembly sürümü).
    Windows PowerShell 5.1 ve PowerShell 7 ile çalışır.

.PARAMETER SourceRoot
    Mühendislik reposunun kökü. Varsayılan: C:\Repos

.PARAMETER Configuration
    Kaynak derleme yapılandırması. Varsayılan: Release
#>
[CmdletBinding()]
param(
    [string]$SourceRoot = 'C:\Repos',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$target   = Join-Path $repoRoot 'lib\core'
$manifest = Join-Path $repoRoot 'lib\MANIFEST.md'

# Çıktı klasörleri taranacak projeler (her biri kendi bağımlılıklarını da bin'ine kopyalar).
$sourceDirs = @(
    "AcousticMeasurements.DaqSweep\bin\$Configuration\net10.0",
    "AcousticMeasurements.AwgScopeSweep.App\bin\$Configuration\net10.0",
    "AcousticMeasurements.Tvr.Core\bin\$Configuration\net10.0",
    "AcousticMeasurements.Rvs.Methods\bin\$Configuration\net10.0",
    "NoiseRecorder\InstrumentDrivers.DAQ.NI\bin\$Configuration\net10.0",
    "RvsTxSignalCalculator\src\AcousticMeasurements.Calibration.Catalog\bin\$Configuration\net10.0",
    "RvsTxSignalCalculator\src\AcousticMeasurements.SignalChain\bin\$Configuration\net10.0",
    "PulseSignalGenerator\src\WinForms\bin\$Configuration\net10.0-windows",
    "AcousticMeasurements.Directivity\bin\$Configuration\net10.0",
    "AcousticMeasurements.Motion.Neos\bin\$Configuration\net10.0"
)

# Yalnız bu adlar alınır. NuGet bağımlılıkları (Newtonsoft.Json, MathNet.Numerics, ScottPlot …)
# bu reponun projelerinde PackageReference olarak durur; Avalonia'lı Ui.* projeleri ALINMAZ.
$includePatterns = @('AcousticMeasurements.*', 'InstrumentDrivers.*', 'PulseSignalGenerator.*', 'TvrDashboard.Core.*')
$excludePatterns = @('AcousticMeasurements.Ui.*')
$extensions      = @('.dll', '.pdb', '.xml')

# Bu repodaki projelerin beklediği asgari set (eksikse uyarı).
$expected = @(
    'AcousticMeasurements.Contracts', 'AcousticMeasurements.Calibration', 'AcousticMeasurements.Calibration.Catalog',
    'AcousticMeasurements.SignalChain', 'AcousticMeasurements.Rvs.Methods', 'AcousticMeasurements.Recipes',
    'AcousticMeasurements.Physics', 'AcousticMeasurements.Rvs.Core', 'AcousticMeasurements.Tvr.Core',
    'AcousticMeasurements.SignalAnalysis.Core', 'AcousticMeasurements.SignalAnalysis.Acoustics',
    'AcousticMeasurements.PulseSweep.Analysis', 'AcousticMeasurements.AwgScopeSweep', 'AcousticMeasurements.AwgScopeSweep.App',
    'AcousticMeasurements.DaqSweep', 'InstrumentDrivers.Core', 'InstrumentDrivers.Core.Daq', 'InstrumentDrivers.DAQ.NI',
    'PulseSignalGenerator.Domain', 'PulseSignalGenerator.Application', 'PulseSignalGenerator.Infrastructure',
    'PulseSignalGenerator.WinForms', 'TvrDashboard.Core'
)

function Test-NameMatch([string]$name) {
    foreach ($p in $excludePatterns) { if ($name -like $p) { return $false } }
    foreach ($p in $includePatterns) { if ($name -like $p) { return $true } }
    return $false
}

if (-not (Test-Path $SourceRoot)) { throw "Kaynak bulunamadı: $SourceRoot" }

# Kaynak sürüm (Directory.Build.props <Version>) — yalnız okunur.
$sourceVersion = '(bilinmiyor)'
$propsPath = Join-Path $SourceRoot 'Directory.Build.props'
if (Test-Path $propsPath) {
    [xml]$props = Get-Content -Raw -LiteralPath $propsPath
    $v = $props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1
    if ($v) { $sourceVersion = $v }
}

# Toplama: aynı ad birden çok klasörde olabilir → en yeni yazılmış olan alınır.
$picked = @{}
$missingDirs = @()
foreach ($rel in $sourceDirs) {
    $dir = Join-Path $SourceRoot $rel
    if (-not (Test-Path $dir)) { $missingDirs += $rel; continue }
    Get-ChildItem -LiteralPath $dir -File | Where-Object {
        ($extensions -contains $_.Extension.ToLowerInvariant()) -and (Test-NameMatch $_.Name)
    } | ForEach-Object {
        $key = $_.Name.ToLowerInvariant()
        if (-not $picked.ContainsKey($key) -or $_.LastWriteTimeUtc -gt $picked[$key].LastWriteTimeUtc) {
            $picked[$key] = $_
        }
    }
}

if ($picked.Count -eq 0) { throw "Hiç dosya bulunamadı. C:\Repos'ta $Configuration derlemesi yapıldı mı?" }

# Hedefi temizle ve kopyala (yalnız bu reponun lib\core klasörü).
if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force }
New-Item -ItemType Directory -Path $target | Out-Null
foreach ($f in $picked.Values) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $target $f.Name) }

# Manifest
$rows = @()
foreach ($f in ($picked.Values | Where-Object { $_.Extension -eq '.dll' } | Sort-Object Name)) {
    $copied = Join-Path $target $f.Name
    $asmVer = ''
    try { $asmVer = [System.Reflection.AssemblyName]::GetAssemblyName($copied).Version.ToString() } catch { $asmVer = '?' }
    $hash = (Get-FileHash -LiteralPath $copied -Algorithm SHA256).Hash.Substring(0, 16)
    $src  = $f.DirectoryName.Substring($SourceRoot.TrimEnd('\').Length).TrimStart('\')
    $rows += "| $($f.Name) | $asmVer | $($f.LastWriteTime.ToString('yyyy-MM-dd HH:mm')) | $hash | ``$src`` |"
}

$present = $picked.Keys | Where-Object { $_.EndsWith('.dll') } | ForEach-Object { $_.Substring(0, $_.Length - 4) }
$missing = $expected | Where-Object { $present -notcontains $_.ToLowerInvariant() }

$lines = @(
    '# lib/core — çekirdek kütüphane manifesti',
    '',
    '> Bu dosya `tools/Sync-CoreLibs.ps1` tarafından üretilir. Elle düzenlemeyin.',
    '',
    "- Kaynak kök: ``$SourceRoot``  ($Configuration)",
    "- Kaynak sürüm (Directory.Build.props): **$sourceVersion**",
    "- Senkron zamanı: $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))",
    "- Dosya sayısı: $($picked.Count)",
    ''
)
if ($missing)     { $lines += "**Eksik beklenen assembly'ler:** $($missing -join ', ')"; $lines += '' }
if ($missingDirs) { $lines += "**Bulunamayan kaynak klasörler:** $($missingDirs -join ', ')"; $lines += '' }
$lines += '| Dosya | Assembly sürümü | Yazılma | SHA-256 (ilk 16) | Kaynak |'
$lines += '|---|---|---|---|---|'
$lines += $rows

Set-Content -LiteralPath $manifest -Value $lines -Encoding UTF8

Write-Host "Kopyalandı: $($picked.Count) dosya → $target" -ForegroundColor Green
Write-Host "Kaynak sürüm: $sourceVersion"
if ($missingDirs) { Write-Warning "Bulunamayan kaynak klasörler: $($missingDirs -join ', ')" }
if ($missing)     { Write-Warning "Eksik beklenen assembly'ler: $($missing -join ', ')" }
