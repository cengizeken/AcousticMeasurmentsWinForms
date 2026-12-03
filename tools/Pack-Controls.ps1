<#
.SYNOPSIS
  Tüm WinForms kontrollerini tek NuGet paketi olarak üretir: AcousticMeasurements.WinForms.Controls.<sürüm>.nupkg

.DESCRIPTION
  1) lib\core var mı bakar (yoksa önce tools\Sync-CoreLibs.ps1 çalıştırılmalı).
  2) pack\AcousticMeasurements.WinForms.Controls projesini Release derleyip paketler.
  3) Paketi -Output klasörüne yazar (varsayılan: <repo>\artifacts\nuget).
     -Feed verilirse (ör. \\sunucu\paylasim\nuget) paketi oraya da kopyalar.
  Sürüm, Directory.Build.props içindeki <Version>'dır. Aynı sürüm iki kez yayımlanmamalı:
  yeni dağıtımdan önce <Version>'ı artırın (NuGet önbelleği aynı sürümü yeniden indirmez).

.EXAMPLE
  .\tools\Pack-Controls.ps1
  .\tools\Pack-Controls.ps1 -Feed \\sunucu\paylasim\nuget
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Output = "",
    [string]$Feed = ""
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($Output)) { $Output = Join-Path $repo "artifacts\nuget" }

# C:\Repos salt-okunur kuralı: çıktı oraya yazılmaz.
foreach ($p in @($Output, $Feed)) {
    if (-not [string]::IsNullOrWhiteSpace($p) -and ([IO.Path]::GetFullPath($p)).StartsWith("C:\Repos\", [StringComparison]::OrdinalIgnoreCase)) {
        throw "Çıktı C:\Repos altına yazılamaz: $p"
    }
}

$contracts = Join-Path $repo "lib\core\AcousticMeasurements.Contracts.dll"
if (-not (Test-Path $contracts)) {
    throw "lib\core boş. Önce .\tools\Sync-CoreLibs.ps1 çalıştırın."
}

$proj = Join-Path $repo "pack\AcousticMeasurements.WinForms.Controls\AcousticMeasurements.WinForms.Controls.csproj"
New-Item -ItemType Directory -Force -Path $Output | Out-Null

Write-Host "Paketleniyor ($Configuration) → $Output" -ForegroundColor Cyan
& dotnet pack $proj -c $Configuration -o $Output --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet pack başarısız (çıkış kodu $LASTEXITCODE)." }

$pkg = Get-ChildItem $Output -Filter "AcousticMeasurements.WinForms.Controls.*.nupkg" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
Write-Host "Paket: $($pkg.FullName)" -ForegroundColor Green

# İçerik özeti
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($pkg.FullName)
try {
    $dlls = $zip.Entries | Where-Object { $_.FullName -like "lib/*.dll" }
    Write-Host ("  {0} DLL:" -f $dlls.Count)
    $dlls | ForEach-Object { Write-Host ("    " + $_.Name) }
} finally { $zip.Dispose() }

if (-not [string]::IsNullOrWhiteSpace($Feed)) {
    New-Item -ItemType Directory -Force -Path $Feed | Out-Null
    Copy-Item $pkg.FullName -Destination $Feed -Force
    Write-Host "Besleme klasörüne kopyalandı: $Feed" -ForegroundColor Green
}
