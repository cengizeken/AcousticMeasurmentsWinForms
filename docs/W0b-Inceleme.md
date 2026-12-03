# W0b — Ölçüm akışı ve kalibrasyon bağlamı incelemesi

Tarih: 2026-12-03 · Yöntem: `C:\Repos` yalnız okundu.

## 1. Soru

Mühendislik arayüzündeki DAQ ölçüm akışı, kalibrasyon bağlamı, kayıt ve rapor mantığı Avalonia ekranlarının içinde mi duruyor? Yoksa üretim yazılımı bu mantığı olduğu gibi kullanabilir mi?

## 2. Bulgu

Mantığın neredeyse tamamı **arayüzden bağımsız** yazılmış, yalnızca **Avalonia projelerinin içinde** duruyor. İncelenen dosyalarda `Avalonia.*`, `Dispatcher` ya da fırça (brush) kullanımı yok.

| Dosya(lar) | Bulunduğu proje | İçerik | Bağımlılık |
|---|---|---|---|
| `Services/DaqSweepRunner.cs` (906 satır) | Ui.DaqSweep | **Başsız DAQ koşusu** (6m-1a, `DaqSweepViewModel`'den birebir taşınmış): `Prepare()` → `RunAsync(ct)`, duraklat/sürdür, bilinen projektör + **yerine koyma** (`RvsComparisonSetup`) + **PA çıkışından TX** (`DaqTxMonitorRequest`) | Çekirdek DLL'ler + aşağıdakiler |
| `Services/DaqSweepSettings.cs`, `DaqOwnership.cs`, `PsgDaqPlanMapper.cs` | Ui.DaqSweep | Ayarlar, DAQ sahipliği, PSG → DAQ planı | System.Text.Json, PSG |
| `MeasurementCalibrationContext.cs` | Ui.Shared | Aktif hidrofon/projektör/PA/filtre (+ referans hidrofon) bağlamı | Contracts |
| `Devices/InstrumentSessionContext.cs`, `DeviceRole.cs`, `IDeviceConnector.cs` | Ui.Shared | Bağlı cihaz oturumu | InstrumentDrivers, Motion |
| `Signals/*.cs` | Ui.Shared | TX sinyal kaynağı, sinyal planı bağlamı | PSG Domain |
| `ViewModelBase.cs` | Ui.Shared | `ObservableObject` tabanı | CommunityToolkit.Mvvm (UI çatısından bağımsız) |
| `Services/*.cs` (7 dosya) | Ui.SweepCommon | **Manifest**, **kayıt deposu**, reçete koşu desteği, yeniden analiz, yerine koyma desteği + iş akışı, koşu gözlem okuyucu | Çekirdek DLL'ler |
| `ViewModels/CalibrationReadiness.cs`, `ReadinessItem.cs`, `MeasurementModeProfile.cs`, `SweepResultRow.cs` | Ui.SweepCommon | Hazır olma denetimi, ölçüm profili, sonuç satırı | CommunityToolkit.Mvvm |
| `Calibration/CalibrationResponses.cs` | TvrDashboard.App | **`CalibrationFileAdapter`**: kalibrasyon dosyası → `IHydrophoneSensitivity` / `IProjectorResponse` / `IGainResponse`, sabit kazanç | Calibration, Contracts, Newtonsoft |

Arayüze bağlı olan ve üretimde WinForms ile **yeniden yazılacak** kısımlar şunlar: `DaqSweepViewModel` (durum, tablo ve grafik bağlama), `CalibrationRoleTabViewModel` (fırçalar, görünüm durumu), `DeviceConnectionCard`, `RecipeSelectorViewModel` ve `RvsMethodCardViewModel` (ince sarmalayıcılar), Avalonia görünümleri.

## 3. Karar (uygulandı)

**`AcousticMeasurements.Production.Engine`** (net10.0, UI'sız) projesi açıldı:

- `Sync-CoreLibs.ps1`, yukarıdaki klasörleri **yalnız kaynak olarak** `_snapshot\` altına da kopyalar. Bu klasörler derlenmez.
- Engine projesi bu dosyaları `<Compile Include="$(SnapshotDir)…" Link="Linked\…"/>` ile **bağlayarak** derler. Kaynak tek kalır: `C:\Repos` (yalnız okunur) → `_snapshot` → Engine.
- Ad alanları korunur (`AcousticMeasurements.Ui.DaqSweep.Services` vb.). Mantık değişmez.
- Bağlanan dosyalar bu repoda **düzenlenmez**. Değişiklik gerekirse `C:\Repos`'ta yapılır ve betik yeniden çalıştırılır.

Sonuç: üretim yazılımı mühendislik arayüzüyle **aynı ölçüm, analiz ve kayıt kodunu** çalıştırır. "Ölçüm matematiği değişmez" ilkesi korunur.

## 4. Uzun vadeli öneri (kullanıcının kararı, `C:\Repos` tarafında)

Bu UI'sız dosyalar `C:\Repos`'ta Avalonia'sız bir kütüphaneye taşınabilir (örn. `AcousticMeasurements.Measurement.Runtime`). Taşınırsa:

- Mühendislik arayüzü de daha temiz katmanlanır.
- Bu repoda bağlantılı kaynak kalmaz. Betik o kütüphaneyi doğrudan derleyip DLL olarak alır.

Bu taşıma `C:\Repos`'ta yapılacak bir iştir. Biz yapmayız, yalnızca öneriyoruz.

## 5. Riskler

- `_snapshot`'taki bağlantılı dosyalar `C:\Repos`'ta yeni bir arayüz bağımlılığı kazanırsa Engine derlemesi kırılır. Kırılırsa hata satırı hangi dosyanın değiştiğini gösterir.
- Engine, `C:\Repos` csproj'larındaki NuGet sürümlerini (CommunityToolkit.Mvvm 8.3.2, Newtonsoft.Json 13.0.3, MathNet.Numerics 5.0.0, System.IO.Ports 10.0.13) elle takip eder. Sürüm farkı olursa uyarı veya derleme hatası alınır.
