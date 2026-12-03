# R0 — `C:\Repos` Kütüphane Envanteri (ilk tarama)

Tarih: 2026-12-03 · Kaynak sürüm: `Directory.Build.props` → `26.12.02.2` · Yöntem: yalnız okuma (csproj incelemesi)

## 1. Doğrudan DLL olarak kullanılabilecek kütüphaneler (UI'sız)

Tümü `net10.0`. `net10.0-windows` WinForms projesinden sorunsuz referans alınır.

| Kütüphane | Konum (`C:\Repos\…`) | Bağımlılıklar | Üretimde kullanım |
|---|---|---|---|
| AcousticMeasurements.Contracts | `AcousticMeasurements\src\…` | — (net10 + **netstandard2.0**) | Kalibrasyon yanıt arayüzleri, şemalar |
| AcousticMeasurements.Calibration | `AcousticMeasurements\src\…` | Contracts, Newtonsoft.Json | Dosya → `IHydrophoneSensitivity` / `IProjectorResponse` / `IGainResponse` |
| AcousticMeasurements.Calibration.Catalog | `RvsTxSignalCalculator\src\…` | Contracts, Newtonsoft.Json | Kalibrasyon kataloğu, geçerlilik, tanılar, birimler (Kalibrasyon Arama sekmesi) |
| AcousticMeasurements.SignalChain | `RvsTxSignalCalculator\src\…` | — | RVS Tx Vp hesap motoru (SignalChainCalculator, VtxResult, rapor) |
| AcousticMeasurements.Rvs.Methods | `AcousticMeasurements.Rvs.Methods` | Contracts (net10 + **netstandard2.0**) | Yerine koyma yöntemi, belirsizlik, kalibrasyon dosyası dışa aktarma |
| AcousticMeasurements.Recipes | `AcousticMeasurements.Recipes` | PulseSweep.Analysis, SignalAnalysis.Core, Contracts, Physics | Reçete modeli. Bilinen projektör formülü (RvsPhysicsCalculator) burada |
| AcousticMeasurements.Physics | `AcousticMeasurements.Physics` | — | Su / yayılım fiziği |
| AcousticMeasurements.Rvs.Core / Tvr.Core | ilgili klasörler | Physics, MathNet.Numerics | RVS/TVR hesap motorları, havuz/EFZ |
| AcousticMeasurements.SignalAnalysis.Core / .Acoustics | ilgili klasörler | Contracts | Amplitude estimator'lar, sinyal analizi |
| AcousticMeasurements.PulseSweep.Analysis | ilgili klasör | SignalAnalysis.*, Calibration | Darbe bazlı analiz |
| AcousticMeasurements.AwgScopeSweep | ilgili klasör | Recipes, Physics, InstrumentDrivers.* | AWG + osiloskop ölçüm zinciri |
| AcousticMeasurements.DaqSweep | ilgili klasör | AwgScopeSweep, InstrumentDrivers.Core.Daq | DAQ ölçüm zinciri |
| AcousticMeasurements.Motion / .Motion.Neos / .Directivity | ilgili klasörler | Motion | Pozisyoner + yönlülük (ikinci aşama) |
| InstrumentDrivers.Core / .FunctionGenerators / .Oscilloscope (+ .Services) | ilgili klasörler | System.IO.Ports | SCPI sürücüleri (33522A, MDO34, TBS2074B) |
| InstrumentDrivers.Core.Daq | `NoiseRecorder\InstrumentDrivers.Core.Daq` | NI-DAQmx | DAQ sürücüsü |
| PulseSignalGenerator.Domain / .Application / .Infrastructure | `PulseSignalGenerator\src\…` | Contracts, Calibration | Signal Editor domain'i |

## 2. WinForms tarafında doğrudan kullanılabilecek mevcut UI

| Proje | Hedef | Not |
|---|---|---|
| PulseSignalGenerator.WinForms | **net10.0-windows** | Signal Editor kontrolleri hazır. `TvrDashboard.Core`'a bağlı; bu bağımlılık da `lib/`'e alınmalı (R0-2'de doğrulanacak) |

## 3. Kullanılamayacaklar → WinForms'ta yeniden yazılacak ("mantığı taşı, sunumu yeniden yaz")

| Proje | Neden | WinForms karşılığı |
|---|---|---|
| AcousticMeasurements.Ui.Shared | Avalonia + CommunityToolkit.Mvvm. `MeasurementCalibrationContext` burada | WinForms tarafında ince bir `CalibrationContext` (UI'sız, Contracts tabanlı) |
| AcousticMeasurements.Ui.CalibrationBrowser | Avalonia | `CalibrationBrowserControl` (WinForms) — mantık Catalog'dan |
| AcousticMeasurements.Ui.RvsTxCalc | Avalonia | `RvsTxVpControl` (WinForms) — mantık SignalChain'den. `SignalChainConfigAdapter` mantığı taşınır |
| AcousticMeasurements.Ui.DaqSweep / AwgScopeTvr / SweepCommon / Directivity | Avalonia | Üretim ekranları — **orkestrasyonun ne kadarının ViewModel'de kaldığı R0-2'de incelenecek** |

## 4. Eski / kullanılmayacak

| Proje | Durum |
|---|---|
| AcousticMeasurements.Calibration.WinForms (net48) | net10 kataloğa bağlı olduğundan artık derlenmez. Görsel tasarım için referans alınabilir |
| Aselsan.UnderwaterAcoustics.TestAndMeasurement.SignalChain.WinForms (net48) | Hesaplama izi görüntüleme kontrolleri — tasarım referansı |
| Aselsan.UnderwaterAcoustics.TestAndMeasurement.Calibration (net48) | Eski kalibrasyon modelleri, Catalog'a taşınmış |

## 5. R0-2'de yapılacak ayrıntılı inceleme

- [ ] `Ui.DaqSweep` / `Ui.AwgScopeTvr` ViewModel'lerinde kalan ölçüm orkestrasyonu: UI'sız bir "ölçüm çalıştırıcı"ya taşınabilir mi, yoksa WinForms tarafında yeniden mi kurulmalı?
- [ ] `Ui.Shared.MeasurementCalibrationContext` ve `CalibrationFileAdapter` (CalibrationLibraryViewModel) mantığının çıkarılması
- [ ] PSG WinForms → `TvrDashboard.Core` bağımlılığının kapsamı
- [ ] Reçete modelinde üretim için eksik alanlar (limitler, onay, rapor şablonu)
- [ ] Release DLL'lerinin tam listesi ve NuGet bağımlılıkları (Newtonsoft.Json 13.0.1/13.0.3, MathNet.Numerics 5.0.0, System.IO.Ports, NI-DAQmx)
