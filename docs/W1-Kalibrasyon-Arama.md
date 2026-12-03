# W1 — Kalibrasyon Arama / Gözlemleme (`CalibrationBrowserControl`)

Proje: `src/AcousticMeasurements.WinForms.Calibration` (net10.0-windows). Toolbox'tan sürükle-bırak ile kullanılır.

## Mantığın kaynağı ("mantığı taşı, sunumu yeniden yaz")

| Parça | Kaynak |
|---|---|
| Katalog, belge okuma, dosya adı, geçerlilik, tanılar, birimler | `Calibration.Catalog` DLL (birebir) |
| Rol bilgisi ve klasör kuralı, seçim sözleşmesi, kurulum anlık görüntüsü, grafik verisi | `_snapshot` → Production.Engine (birebir bağlı) |
| Rol sekmesi mantığı (`CalibrationRoleTabViewModel`) | `Logic/CalibrationRoleBrowser.cs` (satır satır taşındı) |
| Dosya → bağlam (`CalibrationLibraryViewModel` sink) | `Logic/ContextCalibrationSink.cs` (taşındı, aynı `CalibrationFileAdapter`) |
| Özet şeridi, kalıcılık, kurulum dışa/içe aktarma (`CalibrationBrowserViewModel`) | `CalibrationBrowserControl.cs` (taşındı) |

**Doğrulama (bu oturumda):** Mantık katmanı `C:\Repos\KalibrasyonDosyalari`'nın kopyasıyla çalıştırıldı. Sonuçlar mühendislik arayüzünün ekran görüntüsüyle aynı çıktı:

- Geçerlilik metinleri, 97 nokta ve ilk satır değerleri aynı.
- "Aktif (uyarılı): … (+5 tane daha)" uyarısı aynı.
- Hatalı dosya (`measurement.recipe.json`) ve frekansı artmayan filtre dosyası aktif yapılmıyor.
- Sabit kazanç modu ve Engelle politikası çalışıyor.

## Bölgeler ve göster / gizle özellikleri (Properties ▸ "Görünüm – Kalibrasyon Arama")

| # (görsel) | Bölge | Özellik |
|---|---|---|
| 1 | Özet şeridi | `ShowSummaryBanner`, `HideUnloadedOptionalSummary` |
| 2 | Klasör çubuğu / dosya sayıları | `ShowFolderBar`, `ShowFolderStatus` |
| 3 | Rol sekmeleri | `ShowProjectorTab`, `ShowHydrophoneTab`, `ShowPowerAmplifierTab`, `ShowFilterPreAmplifierTab`, `ShowReferenceHydrophoneTab` |
| 3 | Arama satırı / düğme / kazanç kaynağı / dosya tablosu | `ShowSearchBar`, `ShowSetActiveButton`, `ShowGainModeBar`, `ShowCatalogGrid`, `CatalogGridPercent` |
| 4 | Grafik / grafik seçenekleri | `ShowChart`, `ShowChartOptions` |
| 5 | Eğri veri tablosu | `ShowDataGrid` |
| — | Durum satırı ("Aktif (uyarılı): …") | `ShowStatusLine` |
| 6 | Dosya ayrıntıları | `ShowDetails`, `DetailsExpanded` |

## Diğer özellikler

- **Kalibrasyon Klasörleri:**
  - `RootFolder`, `DefaultRootFolder`.
  - Rol başına klasör: `ProjectorFolder`, `HydrophoneFolder`, `PowerAmplifierFolder`, `FilterPreAmplifierFolder`, `ReferenceHydrophoneFolder`. Değer mutlak yol ya da köke göre göreli olabilir; boşsa mevcut alt klasör kuralı kullanılır.
- **Davranış:**
  - `AutoScanOnLoad`, `PersistState`, `StateKey`.
  - `ExpiredCalibrationPolicy`: `Warn` aktif yapar ve uyarır; `Block` aktif yapmaz.
  - `PowerAmplifierDefaultGainDb` (40), `FilterPreAmplifierDefaultGainDb` (0).
- **Çalışma anı:**
  - `Context` (`MeasurementCalibrationContext`). Host kendi bağlamını verebilir; ölçüm motoru aynı bağlamı kullanır.
  - `LogSink`.
  - `GetActiveEntry(role)`, `GetRoleBrowser(role)`.
  - `Rescan()`, `Start()` (`AutoScanOnLoad` kapalıyken).
  - `ExportSnapshot()` / `ApplySnapshot()`: reçete ve ölçüm kurulumu için. Biçim `C:\Repos`'unkiyle aynı.

## Olaylar

| Olay | Ne zaman |
|---|---|
| `CalibrationApplied` | Rol için dosya veya sabit kazanç aktif yapıldığında (`IsRestore` alanı geri yüklemeyi belirtir) |
| `CalibrationFolderScanned` | Klasör tarandığında (rol başına dosya sayıları) |
| `CalibrationContextChanged` | Aktif bağlam değiştiğinde |
| `LogMessage` | Tarama, aktif yapma, süresi geçmiş veya yaklaşan kalibrasyon, hatalı dosya, geri yüklenemeyen seçim |

## Kontrolü kullanan projeye not

`lib\core` DLL'leri HintPath ile bağlanır ve projeler arasında **geçişli değildir**. Host proje `CalibrationAppliedEventArgs.Entry` (`CatalogEntry`) gibi katalog türlerini kullanıyorsa kendi csproj'una şu referansı eklemelidir:

```xml
<Reference Include="AcousticMeasurements.Calibration.Catalog">
  <HintPath>$(CoreLibDir)AcousticMeasurements.Calibration.Catalog.dll</HintPath>
</Reference>
```

Paketleme fazında (NuGet) bu bağımlılık paketle birlikte gelecek.

## Kalıcı durum

Durum `%AppData%\AcousticMeasurements.Production\CalibrationBrowser.{StateKey}.json` dosyasında tutulur. Bu dosya mühendislik arayüzünün ayar dosyasından **ayrıdır**; iki uygulama birbirinin seçimini bozmaz.
