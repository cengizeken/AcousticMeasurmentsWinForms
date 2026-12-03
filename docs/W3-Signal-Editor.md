# W3 — Signal Editor (`SignalEditorControl`)

Proje: `src/AcousticMeasurements.WinForms.SignalEditor` (net10.0-windows). Toolbox'tan sürükle-bırak ile kullanılır.

## Yaklaşım: yeniden yazma yok

`C:\Repos`'taki PSG WinForms kontrolleri kullanılır: `PulseSweepEditorControl` + `PulseSegmentEditorControl` (`PulseSignalGenerator.WinForms.dll`, net10.0-windows). Bunlar `lib\core`'dan **birebir** gelir. Workbench ekranındaki özelliklerin hepsi bu kontrollerin içinde:

- SWEEP/PULSE SEGMENTS: Kaydet / Yükle / Doğrula, Üret / Ekle / Kaldır.
- TX Source, Preview, Seçili Bant.
- Görünüm: Time Domain, Frequency Plan, Pulse Envelope, Tx Amplitude Profile.
- Pulse'a Zoom, Seçimde Zoom, Kılavuzlar.
- PA / FILTER / FS / PULSES / VALID çipleri.

`SignalEditorControl` yalnızca `C:\Repos` Avalonia `SignalEditorViewModel`'inin kurduğu bağlantıları kurar:

| Bağlantı | Uygulama |
|---|---|
| Sweep "Üret" → pulse grubu, çift yönlü seçim senkronu | `SweepEditor.PulseSegmentEditor = PulseEditor` + `SelectedPulseChanged → SelectSweep` (PSG SampleApp ile aynı) |
| PA / Filtre-Ön Amfi kazancı ← `CalibrationContext` | `Logic/GainProfileBridge`. Seçim yoksa PA **sabit 40 dB**, Filtre **sabit 20 dB** (Workbench ile aynı varsayılan). Bant dışında kazanç kenara kenetlenir (PSG `GainResponseFactory` Clamp). |
| Calculated Tx ← `CalculatedTxProvider` | RVS Tx Vp kontrolünün `Provider`'ı. `ProviderChanged` → `RefreshCalculatedTx()` |
| Plan → `SignalPlan` | `Logic/PsgTxSignalSource` (`ITxSignalSource`). RVS Tx Vp "Sinyal planı segmentleri" ve ölçüm motoru buradan okur. |
| Signal Editor plan üretir, TX göndermez | `PulseEditor.SignalOutput = NullSignalOutput` (Workbench ile aynı) |

**Doğrulama (bu oturumda):** `GainProfileBridge` gerçek PA kalibrasyon dosyasıyla (KrohnHite 61340, 124 nokta) çalıştırıldı. PSG'nin kendi `GainResponseFactory`'si ile bağlamdaki yanıt bant içinde **0 dB farkla** aynı. Bant dışında PSG kenara kenetler, bu bilinçli bir davranış. Sabit kazanç ve "seçim yok" (20 dB) dönüşümleri de doğru.

## Özellikler

- **Signal Editor** (PSG'ye geçiş): `SampleRate`, `OutputAmplitudeSource`, `TxSourceSelectionEnabled`, `PreviewSource`, `PlotViewMode`, `ZoomOnPulseSelection`, `ShowPulseGuides`.
- **Görünüm – Signal Editor:** `ShowSweepEditor`, `SweepPanelPercent`, `ShowStatusBar`. PSG kontrollerinin kendi araç çubukları ve çipleri PSG'nin içindedir. Bunların tek tek gizlenmesi için `C:\Repos`'ta PSG'ye özellik eklenmesi gerekir (Açık İşler).
- **Davranış:** `PersistSession` (pulse segmentleri `%AppData%\AcousticMeasurements.Production\SignalEditor.{StateKey}.pulses.json`), `StateKey`.
- **Çalışma anı:**
  - `CalibrationContext`, `SignalPlan`, `CalculatedTxProvider`, `RefreshCalculatedTx()`.
  - `TxSource` (ITxSignalSource), `SweepEditor`, `PulseEditor`, `Segments`, `IsValid`.
  - `Start()`, `SaveSession()`, `LogSink`.
- **Olaylar:**
  - `PlanChanged`.
  - `ValidationSummaryChanged`: hata ve uyarı sayısı.
  - `LogMessage`: işlem mesajları; hatalar Hata; doğrulama durumu değişince Uyarı veya Hata.

## Kısıt

PSG WinForms'ta sweep tablosu için dosya yolu alan kaydet/yükle API'si yok, yalnızca dialog'lu `SaveToJsonExternal` var. Bu yüzden `PersistSession` yalnız **pulse segmentlerini** geri yükler; sweep tablosu boş gelir. Workbench'teki "Son oturum geri yüklendi — 1 sweep satırı, 15 pulse" davranışının tamamı için `C:\Repos`'ta PSG'ye `PulseSweepEditorControl.SaveToJson(path)/LoadFromJson(path)` eklenmesi gerekir.

## Başlatma

Kontroller görünmeyen bir sekmedeyse `Load` olayları gecikir. Host bağlantıları kurduktan sonra `Start()`'ı çağırırsa veriler hemen hazır olur. Üç kontrolün (Kalibrasyon Arama, RVS Tx Vp, Signal Editor) üçünde de bu metot var. DevHost bunu yapıyor.
