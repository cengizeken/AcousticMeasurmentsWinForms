<#
.SYNOPSIS
    C:\Repos'taki çekirdek kütüphanelerin KAYNAK kopyasını bu repoya alır, BURADA derler ve
    çıktıyı lib\core\ klasörüne koyar.

.DESCRIPTION
    C:\Repos'a KESİNLİKLE DOKUNULMAZ: oradan yalnız okunur (robocopy kaynağı / csproj okuma).
    Orada derleme yapılmaz, bin/obj oluşmaz, hiçbir dosya yazılmaz.

    Akış:
      1. Kök projelerden başlayıp ProjectReference zincirini C:\Repos'ta OKUYARAK izler
         ve gereken proje klasörlerini bulur.
      2. Bu klasörleri (bin/obj/.vs/.git hariç) <repo>\_snapshot\ altına AYNI göreli yapıyla kopyalar
         (C:\Repos\Directory.Build.props dahil).
      3. _snapshot içinde 'dotnet build -c Release' çalıştırır (tüm derleme çıktısı _snapshot'ta kalır).
      4. Çekirdek DLL/PDB/XML'leri lib\core\ altına toplar, lib\MANIFEST.md üretir.

    Kullanım (repo kökünde, örn. C:\ReposNet48\AcousticMeasurmentsWinForms):
        powershell -ExecutionPolicy Bypass -File tools\Sync-CoreLibs.ps1

    Gereken: .NET 10 SDK, robocopy (Windows'ta yerleşik). Windows PowerShell 5.1 ve PowerShell 7 ile çalışır.

.PARAMETER SourceRoot
    Mühendislik reposunun kökü (SALT-OKUNUR). Varsayılan: C:\Repos

.PARAMETER SkipCopy
    Kaynak kopyalamayı atla, mevcut _snapshot'ı derle.

.PARAMETER SkipBuild
    Derlemeyi atla, mevcut _snapshot çıktısından lib\core'u yeniden topla.
#>
[CmdletBinding()]
param(
    [string]$SourceRoot = 'C:\Repos',
    [switch]$SkipCopy,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$Configuration = 'Release'

$repoRoot  = Split-Path -Parent $PSScriptRoot
$snapshot  = Join-Path $repoRoot '_snapshot'
$target    = Join-Path $repoRoot 'lib\core'
$manifest  = Join-Path $repoRoot 'lib\MANIFEST.md'
$SourceRoot = (Resolve-Path -LiteralPath $SourceRoot).Path.TrimEnd('\')

# Güvenlik: hedeflerin hiçbiri C:\Repos altında olamaz.
foreach ($p in @($snapshot, $target, $manifest)) {
    if ($p.StartsWith($SourceRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Güvenlik: '$p' kaynak kök ($SourceRoot) altında. Bu repo C:\Repos dışında olmalı."
    }
}

# Kök projeler (göreli, SourceRoot'a göre). Bağımlılıkları otomatik izlenir.
$rootProjects = @(
    'AcousticMeasurements.DaqSweep\AcousticMeasurements.DaqSweep.csproj',
    'AcousticMeasurements.AwgScopeSweep.App\AcousticMeasurements.AwgScopeSweep.App.csproj',
    'AcousticMeasurements.Tvr.Core\AcousticMeasurements.Tvr.Core.csproj',
    'AcousticMeasurements.Rvs.Methods\AcousticMeasurements.Rvs.Methods.csproj',
    'AcousticMeasurements.Recipes\AcousticMeasurements.Recipes.csproj',
    'NoiseRecorder\InstrumentDrivers.DAQ.NI\InstrumentDrivers.DAQ.NI.csproj',
    'RvsTxSignalCalculator\src\AcousticMeasurements.Calibration.Catalog\AcousticMeasurements.Calibration.Catalog.csproj',
    'RvsTxSignalCalculator\src\AcousticMeasurements.SignalChain\AcousticMeasurements.SignalChain.csproj',
    'PulseSignalGenerator\src\WinForms\PulseSignalGenerator.WinForms.csproj',
    'AcousticMeasurements.Directivity\AcousticMeasurements.Directivity.csproj',
    'AcousticMeasurements.Motion.Neos\AcousticMeasurements.Motion.Neos.csproj'
)

# YALNIZ KAYNAK olarak kopyalanan klasörler (DERLENMEZ). Avalonia projelerinin içinde duran ama
# UI'dan bağımsız servis dosyaları buradan bu reponun AcousticMeasurements.Production.Engine
# projesine <Compile Include Link> ile bağlanır (bkz. docs/W0b-Inceleme.md).
$sourceOnlyFolders = @(
    'AcousticMeasurements.Ui.Shared',
    'AcousticMeasurements.Ui.SweepCommon',
    'AcousticMeasurements.Ui.DaqSweep',
    'AcousticMeasurements.Ui.CalibrationBrowser',
    'AcousticMeasurements.Ui.RvsTxCalc',
    'TvrDashBoardAvalonia\src\TvrDashboard.App\Calibration'
)

# C:\Repos kökünden alınacak MSBuild dosyaları (varsa).
$rootBuildFiles = @('Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props', 'NuGet.config', 'nuget.config', 'global.json')

$includePatterns = @('AcousticMeasurements.*', 'InstrumentDrivers.*', 'PulseSignalGenerator.*', 'TvrDashboard.Core.*')
$excludePatterns = @('AcousticMeasurements.Ui.*')
$extensions      = @('.dll', '.pdb', '.xml')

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

function Get-RelativePath([string]$full) {
    return $full.Substring($SourceRoot.Length).TrimStart('\')
}

# ── 1. Bağımlılık zincirini OKU ───────────────────────────────────────────────
Write-Host "1/4 Bağımlılıklar okunuyor (salt-okunur): $SourceRoot" -ForegroundColor Cyan
$projects = @{}   # göreli csproj yolu → $true
$queue = New-Object System.Collections.Queue
foreach ($r in $rootProjects) { $queue.Enqueue((Join-Path $SourceRoot $r)) }
$missingProjects = @()

while ($queue.Count -gt 0) {
    $full = [System.IO.Path]::GetFullPath([string]$queue.Dequeue())
    if (-not $full.StartsWith($SourceRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        Write-Warning "Kaynak kök dışında proje atlandı: $full"; continue
    }
    $rel = Get-RelativePath $full
    if ($projects.ContainsKey($rel.ToLowerInvariant())) { continue }
    if (-not (Test-Path -LiteralPath $full)) { $missingProjects += $rel; continue }
    $projects[$rel.ToLowerInvariant()] = $rel

    [xml]$xml = Get-Content -Raw -LiteralPath $full
    $dir = Split-Path -Parent $full
    foreach ($pr in $xml.SelectNodes('//*[local-name()="ProjectReference"]')) {
        $inc = $pr.GetAttribute('Include')
        if ($inc) { $queue.Enqueue((Join-Path $dir $inc)) }
    }
}
Write-Host ("   {0} proje bulundu." -f $projects.Count)
if ($missingProjects) { Write-Warning "Bulunamayan projeler: $($missingProjects -join ', ')" }

# ── 2. Kaynak kopyası ────────────────────────────────────────────────────────
if (-not $SkipCopy) {
    Write-Host "2/4 Kaynaklar kopyalanıyor → $snapshot" -ForegroundColor Cyan
    if (-not (Test-Path $snapshot)) { New-Item -ItemType Directory -Path $snapshot | Out-Null }

    foreach ($f in $rootBuildFiles) {
        $src = Join-Path $SourceRoot $f
        if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $snapshot $f) -Force }
    }
    # Kaynakta Directory.Build.targets yoksa boş bir tane koy: üstteki (bu reponun) targets dosyası
    # snapshot projelerine sızmasın.
    $snapTargets = Join-Path $snapshot 'Directory.Build.targets'
    if (-not (Test-Path -LiteralPath (Join-Path $SourceRoot 'Directory.Build.targets'))) {
        Set-Content -LiteralPath $snapTargets -Value '<Project><!-- Sync-CoreLibs: yalıtım için boş --></Project>' -Encoding UTF8
    }

    foreach ($rel in ($projects.Values | Sort-Object)) {
        $srcDir = Split-Path -Parent (Join-Path $SourceRoot $rel)
        $dstDir = Split-Path -Parent (Join-Path $snapshot $rel)
        # /MIR yalnız HEDEFİ (snapshot) eşitler; kaynağa yazmaz. bin/obj/.vs/.git alınmaz.
        & robocopy $srcDir $dstDir /MIR /XD bin obj .vs .git .idea publish /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy hatası ($LASTEXITCODE): $srcDir" }
    }
    foreach ($rel in $sourceOnlyFolders) {
        $srcDir = Join-Path $SourceRoot $rel
        if (-not (Test-Path -LiteralPath $srcDir)) { Write-Warning "Kaynak klasör yok: $rel"; continue }
        $dstDir = Join-Path $snapshot $rel
        & robocopy $srcDir $dstDir /MIR /XD bin obj .vs .git .idea publish /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy hatası ($LASTEXITCODE): $srcDir" }
    }
    Write-Host ("   {0} proje + {1} yalnız-kaynak klasör kopyalandı." -f $projects.Count, $sourceOnlyFolders.Count)
    $global:LASTEXITCODE = 0
} else {
    Write-Host "2/4 Kopyalama atlandı (-SkipCopy)" -ForegroundColor DarkGray
}

# Kaynak sürüm (snapshot'taki Directory.Build.props).
$sourceVersion = '(bilinmiyor)'
$propsPath = Join-Path $snapshot 'Directory.Build.props'
if (Test-Path $propsPath) {
    [xml]$props = Get-Content -Raw -LiteralPath $propsPath
    $v = $props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1
    if ($v) { $sourceVersion = $v }
}

# ── 3. Derleme (yalnız _snapshot içinde) ──────────────────────────────────────
if (-not $SkipBuild) {
    Write-Host "3/4 Derleniyor ($Configuration) — _snapshot içinde" -ForegroundColor Cyan
    $failed = @()
    foreach ($r in $rootProjects) {
        $p = Join-Path $snapshot $r
        if (-not (Test-Path -LiteralPath $p)) { $failed += "$r (yok)"; continue }
        Write-Host "   dotnet build $r"
        & dotnet build $p -c $Configuration -nologo -v:minimal
        if ($LASTEXITCODE -ne 0) { $failed += $r }
    }
    if ($failed) { Write-Warning "Derlenemeyen projeler: $($failed -join ', ')" }
} else {
    Write-Host "3/4 Derleme atlandı (-SkipBuild)" -ForegroundColor DarkGray
}

# ── 4. lib\core topla + manifest ─────────────────────────────────────────────
Write-Host "4/4 lib\core toplanıyor" -ForegroundColor Cyan
$picked = @{}
Get-ChildItem -LiteralPath $snapshot -Recurse -File |
    Where-Object { $_.FullName -match '\\bin\\Release\\net10\.0(-windows)?\\[^\\]+$' } |
    Where-Object { ($extensions -contains $_.Extension.ToLowerInvariant()) -and (Test-NameMatch $_.Name) } |
    ForEach-Object {
        $key = $_.Name.ToLowerInvariant()
        if (-not $picked.ContainsKey($key) -or $_.LastWriteTimeUtc -gt $picked[$key].LastWriteTimeUtc) { $picked[$key] = $_ }
    }

if ($picked.Count -eq 0) { throw "Hiç çıktı bulunamadı. Derleme başarılı oldu mu?" }

if (Test-Path $target) { Remove-Item -LiteralPath $target -Recurse -Force }
New-Item -ItemType Directory -Path $target | Out-Null
foreach ($f in $picked.Values) { Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $target $f.Name) }

$rows = @()
foreach ($f in ($picked.Values | Where-Object { $_.Extension -eq '.dll' } | Sort-Object Name)) {
    $copied = Join-Path $target $f.Name
    $asmVer = ''
    try { $asmVer = [System.Reflection.AssemblyName]::GetAssemblyName($copied).Version.ToString() } catch { $asmVer = '?' }
    $hash = (Get-FileHash -LiteralPath $copied -Algorithm SHA256).Hash.Substring(0, 16)
    $src  = $f.DirectoryName.Substring($snapshot.Length).TrimStart('\')
    $rows += "| $($f.Name) | $asmVer | $hash | ``$src`` |"
}

$present = $picked.Keys | Where-Object { $_.EndsWith('.dll') } | ForEach-Object { $_.Substring(0, $_.Length - 4) }
$missing = $expected | Where-Object { $present -notcontains $_.ToLowerInvariant() }

$lines = @(
    '# lib/core — çekirdek kütüphane manifesti',
    '',
    '> `tools/Sync-CoreLibs.ps1` üretir. Elle düzenlemeyin.',
    '',
    "- Kaynak (salt-okunur): ``$SourceRoot`` → kopya: ``_snapshot\`` ($Configuration, bu repoda derlendi)",
    "- Kaynak sürüm (Directory.Build.props): **$sourceVersion**",
    "- Senkron zamanı: $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))",
    "- Proje sayısı: $($projects.Count) · Dosya sayısı: $($picked.Count)",
    ''
)
if ($missing)         { $lines += "**Eksik beklenen assembly'ler:** $($missing -join ', ')"; $lines += '' }
if ($missingProjects) { $lines += "**Bulunamayan projeler:** $($missingProjects -join ', ')"; $lines += '' }
$lines += '| Dosya | Assembly sürümü | SHA-256 (ilk 16) | Derlendiği yer (_snapshot\) |'
$lines += '|---|---|---|---|'
$lines += $rows
$lines += ''
$lines += '## Kopyalanan projeler'
$lines += ''
$lines += ($projects.Values | Sort-Object | ForEach-Object { "- ``$_``" })
$lines += ''
$lines += '## Yalnız kaynak olarak kopyalananlar (derlenmez; Production.Engine bağlar)'
$lines += ''
$lines += ($sourceOnlyFolders | ForEach-Object { "- ``$_``" })

Set-Content -LiteralPath $manifest -Value $lines -Encoding UTF8

Write-Host ""
Write-Host "Tamam: $($picked.Count) dosya → $target" -ForegroundColor Green
Write-Host "Kaynak sürüm: $sourceVersion   (C:\Repos'a yazılmadı)"
if ($missing) { Write-Warning "Eksik beklenen assembly'ler: $($missing -join ', ')" }
