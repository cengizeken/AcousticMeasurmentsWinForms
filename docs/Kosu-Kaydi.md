# Koşu kaydı — C:\Repos biçimi (yerine koyma öncesi 1. adım)

Sürüm 26.12.06.1 · `AcousticMeasurements.Measurement.Runs.MeasurementRunWriter` · kontrolden: `GetContext().SaveRun(...)`

## Ne sağlar

Ekibin yaptığı her ölçüm (sayısal sensör ya da kendi DAQ sürücüsü) C:\Repos'un **koşu klasörü** biçiminde diske yazılır.
Böylece aynı klasör C:\Repos tarafında değişiklik olmadan açılır:

| C:\Repos tarafı | Ne yapar |
|---|---|
| Workbench ▸ **Kayıtlar** | Koşuyu listeler (`MeasurementRunStore.Scan`) |
| **Offline Analysis** | manifest + records'u açar, pulse'ları inceler, kendi analizörüyle yeniden hesaplar (reçete hazırlamak için) |
| **Yeniden analiz** (`RunReanalyzer`) | Koşuyu başka bir reçeteyle yeniden analiz eder → `results-<id@sürüm>.json` |
| **Yerine koyma** (`RvsRunObservationReader`) | Koşuyu referans / test gözlemi olarak okur (2. adımda kullanılacak) |

Yazıcı sınıflar C:\Repos'un kendileridir (`MeasurementManifestBuilder`, `MeasurementRunStore`, `JsonRecordSink`,
`RecipeRunSupport`, `RvsComparisonSupport`; Production.Engine'e _snapshot'tan bağlı) — biçim kopyalanmadı.

## Klasör

```
%AppData%\PulseSweep\20261206_143015_DIG-RVS\     (sayısal sensör)     · …_DAQ-RVS\ (kendi DAQ sürücünüz)
  manifest.json   koşu parametreleri, segmentler, kalibrasyon dosyaları, Acquisition / Geometry / Water / Recipe / Locator
  records.jsonl   pulse başına PulseRecord (float): sentez TX + RX dilimi, t = 0 → TX başlangıcı
  results.json    nokta başına: f, seviye, V_drive, V_hyd, gecikme, mesafe, kalite (OK / HATALI + Ölçüm / Yöntem), SNR
  recipe.json     reçeteli analizde reçetenin bayt bayt kopyası
```

Kök: kontrolün `RunRoot` özelliği (boş = C:\Repos varsayılanı `%AppData%\PulseSweep`, Workbench ile ortak) ya da `SaveRun(..., root: …)`.

## Kullanım

```csharp
var ctx   = measurementControl.GetContext();
var setup = ctx.ToMeasurementSetup(digitalRx: true);           // analizde kullanılan kurulum
var result = RxMeasurement.Analyze(setup, capture);
MeasurementRunInfo run = ctx.SaveRun(setup, result, capture);  // sayısal sensör
// kendi DAQ sürücünüzle:  ctx.SaveRun(setup, result, capture, RunAcquisition.Daq);
Console.WriteLine($"{run.Folder}: {run.OkCount} OK / {run.FaultyCount} HATALI");
```

Ek bilgi (cihaz, kanallar, durum, simülasyon, ek manifest blokları) için isteği doldurup yazın:

```csharp
var req = ctx.CreateRunRequest(setup, result, capture, RunAcquisition.Daq);
req.DeviceModel = "USB-6366"; req.TxChannel = "ao0"; req.RxChannel = "ai0";
req.Extra = new Dictionary<string, object?> { ["Dut"] = new { Model = "D70", SerialNumber = "777" } };
var run = MeasurementRunWriter.Write(req);
```

## Uyum ayrıntıları

| Konu | Davranış |
|---|---|
| `AcquisitionChain` | `DigitalSensor` (sayısal) · `Daq` (kendi DAQ) |
| `TxMeasurementPoint` | `CommandReference` (sentez komut dalgası × PA kazancı) |
| Manifest `Segments` | Signal Editor segmentleri; **PowerAmpliferGain** = kullanılan PA kazancı (dB, frekansta), **FilterPreamplifierGain** = kullanılan RX zinciri kazancı (sayısalda `RxCapture.InputGainDb`). Offline Analysis'te kalibrasyon yüklenmezse bunlar kullanılır |
| records ↔ results | 1:1 (yeniden analiz sırası buna dayanır). Bulunamayan pulse'un kaydı, diğer pulse'ların gecikmesinin medyanıyla **tahmini** konumdan kesilir; sonucu HATALI / Ölçüm |
| Kalite | `OK` · `HATALI` + `FaultSource`: **Ölçüm** (pulse yok, kırpılma — yeniden ölçün) / **Yöntem** (reçete kalitesi, reçetesizde PW > yankısız süre — yeniden analiz edilebilir) |
| Simülasyon | `Simulated = true` ise `SimulatedDelaySec` = d/c yazılır (Offline doğrulaması ister) |

## Doğrulama (bu ortamda, C:\Repos okuyucularıyla)

Benzetim (3 × 3 × 3 m havuz, d = 1 m, 2–12 kHz, sensör 250 kHz + 80 ppm, ilk yansıma +1.35 ms) yazıldı ve geri okundu:

| Okuyucu | Sonuç |
|---|---|
| `MeasurementRunStore.Scan` (Kayıtlar) | `… · 6 segment · 6 kayıt · 6 nokta · simülasyon`, zincir `DigitalSensor`, durum Tamamlandı |
| Offline `RealMeasurementFileReader` | manifest **VALID**, 6 kayıt, Tx / Rx örnekleri, d, EFZ, PA 40 dB, RX zinciri 0 dB okundu |
| Offline `RealMeasurementAnalyzer` (MatchedFilter / WholePulseToneFit) | canlı sonuçla aynı (fark ≤ 0.008 dB) |
| `RunReanalyzer` (varsayılan) | canlı sonuçla **birebir** (fark 0.0000 dB) |
| `RunReanalyzer` (reçete) | çalıştı; `results-<id@sürüm>.json` |
| `RvsRunObservationReader` | 6 gözlem: V_hyd, V_drive, d, su sıcaklığı |
| TVR · kendi DAQ · son pulse eksik kayıt | 6 kayıt (biri tahmini), 5 OK + 1 HATALI/Ölçüm; yeniden analizde HATALI korundu |

**Offline Analysis notu (C:\Repos davranışı):** Offline analizörü RVS'de de hidrofon eğrisi ister; kalibrasyon sekmesinde bir hidrofon
yüklü değilse manifest'teki hidrofon değeri (RVS'de 0) kullanılır ve hata verir. C:\Repos'un kendi DAQ RVS koşularında da aynıdır.

## Sınırlar

- Yerine koyma oturumu (referans → test, sonuç, kalibrasyon dosyası) 2. adımda gelecek; yazıcı `Comparison` alanını şimdiden taşıyor.
- Kontrolde "Kayıtlar" listesi yok — kayıtlar Workbench'te görünür.
