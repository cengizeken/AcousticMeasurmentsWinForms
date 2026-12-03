# W4 — Referans kalibrasyonlu RVS (`ReferenceCalibrationRvsUserControl`)

Proje: `src/AcousticMeasurements.WinForms.ReferenceCalibrationRvs` (net10.0-windows). Kontrol Toolbox'tan sürükle-bırak ile kullanılır.
Tasarım kaynağı: `ReferenceKalibrasyonluRvsNet48UserControlDesign.md` (bkz. `docs/tasarim/`).

## Ne yapar

```
┌ Yöntem: [Bilinen projektör ▾]  (Adım: [Referans koşusu ▾])  [ UYARILARLA HAZIR ]  özet…   [Ayrıntılar ▴] [Ölçümü Başlat ▶] ┐
├ Hazır olma listesi:  ✓/!/✕/⛔ · Kaynak · Kalem · Açıklama   (çift tık → ilgili sekme)                                    ┤
├ [RVS Tx Vp Hesaplaması] [Kalibrasyon Arama/Gözlem] [Signal Editor]                                                          ┤
│     W2 RvsTxVpControl          W1 CalibrationBrowserControl      W3 SignalEditorControl                                       │
├ Log (tüm sekmelerden)                                                                                                       ┤
└─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

Üç sekme DevHost'taki kablolamayla birbirine bağlıdır:
- Kalibrasyon Arama `Context` → RVS Tx Vp ve Signal Editor (PA/Filtre)
- Signal Editor `SignalPlanContext` → RVS Tx Vp
- RVS Tx Vp `Provider` → Signal Editor Calculated Tx

Bağlamlar kontrolün içindedir, `CalibrationContext` ve `SignalPlan` ile dışarı verilir.

## İki yöntem (S#2 Calibration Library)

| Yöntem | Zorunlu | Gerekmez / bilgi | Kural kaynağı |
|---|---|---|---|
| **Bilinen projektör** (varsayılan) | Referans projektör S(f) | Hidrofon (ölçülen cihaz) | `CalibrationReadiness.Apply(MeasurementModeProfile.Rvs, …)` |
| **Yerine koyma — referans koşusu** | RVS karşılaştırma referans hidrofonu M_ref(f) | Projektör (yüklüyse bilgi sütunu) | `CalibrationReadiness.ApplyComparison(referenceRole: true, …)` |
| **Yerine koyma — test koşusu** | — (sonuç referans koşusundan hesaplanır) | Referans hidrofon yalnız ön izleme için | `ApplyComparison(referenceRole: false, …)` |

PA ve Filtre/Ön Amfi iki yöntemde de zincirdedir. Seçilmemişlerse C:\Repos metniyle uyarı verilir: "sabit 40 dB / 20 dB kullanılır".
Kalibrasyon kalemlerinin başlıkları ve açıklamaları C:\Repos `CalibrationReadiness`'tan **birebir** gelir. Kod `_snapshot`'tan bağlıdır ve kopya değildir.

## Birleşik hazır olma (`ValidationReport`)

| Kod | Seviye | Ne zaman |
|---|---|---|
| `CAL_PROJECTOR` / `CAL_HYDROPHONE` | Eksik | Yönteme göre zorunlu kalibrasyon yüklenmemiş |
| `CAL_POWER_AMP` / `CAL_FILTER` | Uyarı | Kazanç seçilmemiş (varsayılan sabit kullanılır) |
| `CAL_*_EXPIRED` | Uyarı / **Hata** | Sonuca giren kalibrasyonun süresi geçmiş. `ExpiredCalibrationPolicy` Warn ise uyarı, Block ise hata |
| `CAL_*_DUE_SOON` | Uyarı | Kalibrasyon tarihi yaklaşıyor |
| `CAL_*_INFO_VALIDITY` | Bilgi | Sonuca girmeyen kalibrasyonun (ör. yerine koymada projektör) tarihi geçmiş. Uyarı sayılmaz |
| `BAND_OUTSIDE` | **Hata** | Pulse frekansı, bilinen tarafın kalibrasyon bandı dışında. Bağlam bant dışında hata fırlatır |
| `SIG_NO_PULSE` | Eksik | Signal Editor'de pulse yok |
| `SIG_ERRORS` / `SIG_WARNINGS` | Hata / Uyarı | PSG sweep + pulse doğrulaması |
| `TXVP_NOT_READY` | Eksik | Çıkış genliği **Calculated Tx** iken RVS Tx Vp hesabı hazır değil |
| `TXVP_WARN` | Uyarı | Calculated Tx kullanılıyor, düşük marjin var veya hedefe ulaşılamıyor |
| `TXVP_UNUSED` | Bilgi | Çıkış genliği Pulse Amplitude, Tx Vp yalnız bilgi |

Durum şu sırayla belirlenir:
1. Hata varsa **GEÇERSİZ**.
2. Hata yok, eksik varsa **EKSİK**.
3. Yalnız uyarı varsa **UYARILARLA HAZIR**.
4. Hiçbiri yoksa **HAZIR**.

`CanMeasure` HAZIR ve UYARILARLA HAZIR durumlarında doğrudur. Değerlendirme her değişiklikte 150 ms gecikmeyle kendiliğinden yapılır; `EvaluateNow()` ile hemen de yapılabilir. Kalibrasyon, Tx Vp hesabı, plan, doğrulama ve yöntem değişiklikleri bu değerlendirmeyi tetikler.
Yeni çıkan her eksik, uyarı ve hata log'a kendi seviyesiyle yazılır. Durum değişince bir özet satırı da eklenir.

## `GetContext()` → `RvsCalibrationContext`

- **Yöntem:** `Method`, `Step`, `MethodDisplayName`, `MeasurementCode` ("RVS").
- **Kalibrasyon:**
  - `Calibration` (canlı)
  - `ActiveFiles` (rol, dosya, S/N, geçerlilik)
  - `ProjectorSource`, `ReferenceHydrophoneSource` vb.
- **RVS Tx Vp:** `TxVpRows`, `TxVpReady`, `TxVpSummary`.
- **Signal Editor:** `Segments` (kopya), `SampleRate`, `OutputAmplitudeSource`, `SignalPlan` (canlı).
- **Doğrulama:** `Validation`, `State`, `CanMeasure`.

"Ölçümü Başlat ▶" yalnız `CanMeasure` doğruysa etkindir. Uyarı varsa önce onay sorulur (`ConfirmWarningsBeforeStart`). Onaydan sonra `MeasurementRequested(Context)` yayınlanır. Ölçümün kendisi W6'da (DAQ, `DaqSweepRunner`) bu olaya bağlanacak.

## Özellikler (Properties penceresi)

- **RVS:** `Method`, `Step`, `ConfirmWarningsBeforeStart`
- **Kalibrasyon:** `CalibrationRootFolder`, `ExpiredCalibrationPolicy`
- **Davranış:** `PersistState`, `StateKey`. Bu ikisi alt kontrollere de aynen verilir.
- **Görünüm:**
  - `ShowHeader`, `ShowMethodSelector`, `ShowReadinessBadge`, `ShowStartButton`
  - `ShowReadinessPanel`, `ReadinessPanelExpanded`, `ReadinessPanelHeight`, `ReadinessShowInfoItems`
  - `ShowTxVpTab`, `ShowCalibrationTab`, `ShowSignalEditorTab`, `SelectedTab`
  - `ShowLog`, `LogHeight`
- **Alt Kontroller (açılır):** `CalibrationBrowser`, `RvsTxVp`, `SignalEditor`, `LogView`. Alt kontrollerin bütün `Show*` özellikleri burada düzenlenir. Örnekler:
  - RVS Tx Vp grafiği: `RvsTxVp.ShowChart`
  - Veri tablosu: `RvsTxVp.ShowResultsGrid`
  - Hesaplama izi: `RvsTxVp.ShowCalculationTrace`
  - Metin rapor: `RvsTxVp.ShowTextReport`
  - Kalibrasyon Arama'nın 6 bölgesi: `CalibrationBrowser.Show*`

**Olaylar:**
- `ReadinessChanged` (varsayılan olay)
- `MethodChanged`
- `MeasurementRequested`
- `CalibrationContextChanged`
- `TxVpCalculated`
- `SignalPlanChanged`
- `LogMessage`

**Kalıcılık:** Yöntem, adım ve seçili sekme `%AppData%\AcousticMeasurements.Production\ReferenceCalibrationRvs.{StateKey}.json` dosyasına yazılır. Kalıcı durum açıksa açılışta bu dosya, tasarımcıda verilen `Method`/`Step` değerlerinin **üzerine yazar**. Alt kontroller kendi dosyalarını aynı `StateKey` ile tutar.

## Doğrulama (bu oturumda, çevrimdışı)

Mantık katmanı, yani `Logic/*` ile C:\Repos `CalibrationReadiness` ve `MeasurementModeProfile`, gerçek kalibrasyon dosyalarıyla derlendi ve çalıştırıldı. Kullanılan dosyalar: D11 58999 projektör (süresi 432 gün geçmiş, bandı 1–30 kHz), D140H 61347 hidrofon (1–115 kHz) ve KrohnHite 61340 PA.

| Senaryo | Sonuç |
|---|---|
| Boş bağlam, bilinen projektör | EKSİK — 2 eksik (projektör, pulse), 2 uyarı (PA/Filtre varsayılan) |
| Projektör (süresi geçmiş) + PA + 3 pulse, Warn | UYARILARLA HAZIR — 2 uyarı |
| Aynısı, Block | GEÇERSİZ — 1 hata |
| Calculated Tx + Tx Vp hazır değil + 900 kHz pulse | GEÇERSİZ — 1 hata (bant), 1 eksik (Tx Vp) |
| Yerine koyma referans, referans hidrofon yok | EKSİK — 1 eksik |
| Yerine koyma referans, referans hidrofon yüklü | UYARILARLA HAZIR (yalnız filtre varsayılan uyarısı; projektörün tarihi bilgi) |
| Yerine koyma test | UYARILARLA HAZIR |

WinForms katmanı burada derlenemedi (NuGet erişimi yok). Derleme Visual Studio'da yapılacak.

## Bilinen sınırlar

- PSG `PulseSegmentEditorControl`'de "TX Source" açılır listesinden Calculated Tx ↔ Pulse Amplitude değişince olay yayınlanıyor mu, belli değil. Yayınlanmıyorsa değerlendirme bir sonraki plan/kalibrasyon değişikliğinde güncellenir. Sağ tık ▸ "Yeniden değerlendir" ile anında güncellenebilir.
- Kazanç (PA/Filtre) bant kapsamı kontrol edilmez. Signal Editor bant dışında kenara kenetler; ölçüm motorundaki davranış W6'da ele alınacak.
- Alt kontroller `DesignerSerializationVisibility.Content` ile açılır. Tasarımcı bu yüzden alt kontrolün `Size`/`Location` gibi özelliklerini de `.Designer.cs`'e yazabilir. Bu zararsızdır, çünkü alt kontroller `Dock = Fill` olduğundan bu değerler kullanılmaz.
