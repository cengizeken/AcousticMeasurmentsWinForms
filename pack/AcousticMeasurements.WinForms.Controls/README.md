# AcousticMeasurements.WinForms.Controls

Akustik ölçüm WinForms kontrolleri (.NET 10, `net10.0-windows`). Paketi eklediğinizde kontroller Visual Studio Toolbox'ında görünür.

| Kontrol | İşlev |
|---|---|
| `ReferenceCalibrationMeasurementControl` | Referans kalibrasyonlu RVS / TVR ölçümü: dört sekme (Tx Vp, Kalibrasyon, Signal Editor, Havuz / Konum), ölçüm türü ve yöntem seçimi, birleşik hazır olma, `GetContext()` (eski adı `ReferenceCalibrationRvsUserControl`, uyumluluk için duruyor) |
| `PoolGeometryControl` | Havuz / Konum: tank, TX/RX konumları, yankısız süre, yansımalar |
| `CalibrationBrowserControl` | Kalibrasyon Arama/Gözlem (TX / RX / PA / Filtre / RVS Ref) |
| `RvsTxVpControl` | RVS için TX Vp hesaplaması |
| `SignalEditorControl` | Sweep + pulse editörü (PSG) |
| `LogView` | Seviye renkli log görünümü |

## Kullanım

1. Projeniz `net10.0-windows` hedeflemeli ve `<UseWindowsForms>true</UseWindowsForms>` içermeli.
2. Paketi ekleyin: NuGet Paket Yöneticisi ▸ `AcousticMeasurements.WinForms.Controls`.
3. Projeyi bir kez derleyin. Kontroller Toolbox'ta paket adının altında görünür; forma sürükleyin.
4. Kalibrasyon klasörünü Properties penceresinden verin: `RootFolder` veya `DefaultRootFolder` (birleşik kontrolde `CalibrationRootFolder`). Kullanıcı aynı klasörü çalışma anında "Gözat…" ile de seçebilir; seçim kalıcı olarak saklanır.

Kalıcı ayarlar her kullanıcının kendi `%AppData%\AcousticMeasurements.Production\` klasörüne yazılır. Bilgisayara ya da proje klasörüne bağlı yol yoktur.
