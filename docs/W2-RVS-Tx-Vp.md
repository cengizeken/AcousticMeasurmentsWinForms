# W2 — RVS için TX Vp Hesaplaması (`RvsTxVpControl`)

Proje: `src/AcousticMeasurements.WinForms.RvsTxVp` (net10.0-windows). Toolbox'tan sürükle-bırak ile kullanılır.

## Mantığın kaynağı

| Parça | Kaynak |
|---|---|
| Hesap motoru (`SignalChainCalculator`, `SignalChainConfig`, `VtxResult`, `SignalChainReport`, iz) | `SignalChain` DLL (birebir) |
| Contracts → SignalChain köprüsü (`SignalChainConfigAdapter`), `EngineCalculatedTxProvider`, `RvsTxResultRow` | `_snapshot` → Production.Engine (birebir bağlı) |
| Sayfa mantığı (`RvsTxCalcViewModel`) | `Logic/RvsTxCalculator.cs` (satır satır taşındı) |
| Kalıcılık | `Logic/RvsTxState.cs` — `%AppData%\AcousticMeasurements.Production\RvsTxVp.{StateKey}.json` (mühendislik arayüzünün `RvsTxCalc.json` dosyasından ayrı) |

**Doğrulama (bu oturumda):** Paylaşılan ekran görüntüsündeki senaryo aynı kalibrasyon dosyaları ve parametrelerle çalıştırıldı:

- Kalibrasyon dosyaları: D11 58999 projektör, D140H 61347 (2023) hidrofon, KrohnHite 61340 PA, Filtre sabit 0 dB.
- Zincir parametreleri: Vrx 0.1, mesafe 2.3 m, 20 °C, derinlik 1.4 m, Küresel, DAQ 10/10, PA 200.

1–8 kHz satırlarının **tamamı** ekranla aynı çıktı. Örneğin 1 kHz: `1.1395 · 113.95 · 0.1000 · 0.00 · 103.9 · -157.8 · 7.2 · 18.9 dB · 4.9 dB · Uygun [düşük marjin]`. İz başlığı da aynı: `f = 1000.0 Hz · Hedef Vrx = 0.1000 Vp · 33 adım`.

## Bölgeler ve göster / gizle (Properties ▸ "Görünüm – RVS Tx Vp")

| Bölge | Özellik |
|---|---|
| Sol ayar paneli / daraltma rayı (◀ ▶) | `ShowSettingsPanel`, `SettingsCollapsed`, `AllowSettingsCollapse`, `SettingsPanelWidth` |
| Özet rozeti + Hesapla + durum | `ShowSummaryCard` |
| Kalibrasyon durumu | `ShowCalibrationCard` |
| Zincir parametreleri / frekans kaynağı | `ShowChainParameters`, `ShowFrequencySource` |
| Turuncu uyarı şeridi | `ShowWarningBanner` |
| Calculated Tx grafiği | `ShowChart`, `ChartPercent` |
| Sonuç tablosu | `ShowResultsGrid` |
| Tam hesaplama izi (Panoya kopyala) | `ShowCalculationTrace`, `TraceExpanded` |
| Metin rapor (özet) | `ShowTextReport`, `ReportExpanded` |

## Diğer özellikler, olaylar, çalışma anı

- **Zincir Parametreleri** (ilk değerler; kalıcı durum varsa o kullanılır): `TargetVrxVp`, `DistanceM`, `TemperatureC`, `DepthM`, `Spreading`, `DaqOutVp`, `DaqInVp`, `PaMaxOutVp`, `FilterMaxInVp`, `FilterMaxOutVp` (∞ = sınırsız), `FrequencySource`.
- **Davranış:** `PersistState`, `StateKey`, `AutoCalculateOnLoad`.
- **Çalışma anı:**
  - `Context` (`MeasurementCalibrationContext`). Kalibrasyon Arama kontrolünün `Context`'ini verin; seçimler canlı akar.
  - `SignalPlan` (`SignalPlanContext`, W3 Signal Editor).
  - `Provider`: Signal Editor'e enjekte edilecek Calculated Tx sağlayıcısı.
  - `Calculator`, `Results`, `IsReady`, `Recalculate()`, `LogSink`.
- **Olaylar:**
  - `Calculated`: hazır mı, özet, seviye, uyarı, satır sayısı.
  - `ProviderChanged`: Signal Editor yeniden hesaplamalı.
  - `LogMessage`: yalnız özet değiştiğinde. "HAZIR DEĞİL" → Eksik, "ULAŞILAMIYOR" → Hata, "DÜŞÜK MARJİN" → Uyarı.

## Notlar

- Kontrolü kullanan proje `Spreading` özelliğini tasarımcıda değiştirirse `AcousticMeasurements.SignalChain` referansını da eklemelidir. lib\core referansları geçişli değildir (bkz. W1 notu).
- Grafik, olay yükünden değil **güncel sonuçlardan** çizilir; seçili satır kırmızı noktayla vurgulanır. Mühendislik arayüzü ekran görüntüsünde grafik boş görünüyordu. Bunun olası nedeni, görünüm hesap olayına bağlanmadan önce sonucun yayınlanmasıdır. Bu `C:\Repos` tarafında kontrol edilmeye değer.
