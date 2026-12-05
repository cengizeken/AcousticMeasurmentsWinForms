# Reçeteli analiz (W5.1)

Sürüm 26.12.05.9 · `ReferenceCalibrationMeasurementControl` (Analiz seçicisi) · `Measurement.Core` (`RxMeasurement`)

## Ne sağlar

Reçete (C:\Repos `.mrecipe`, biçim `AcousticMeasurements.Recipe/1`) her pulse frekansı için analizi tanımlar:

| Profil alanı | Anlamı |
|---|---|
| `Estimator` | Genlik kestiricisi: SineFit3P · SynchronousIQ · EnhancedFLLS · WindowAwareLS |
| `WindowPolicy` | Ölçüm penceresi: ManualCycles · RxSteadyStateAuto · WholePulse · ReflectionFreeAuto · ReferenceWindowAware · ManualTime |
| `SkipCycles`, `MeasureCycles`, `EndGuardCycles`, `AutoMeasureCycles` | Pencere periyotları |
| `RxSteadyTolerancePercent` … | Kararlı rejim ölçütleri |
| `UseDirectPathGate`, `GateHalfWidthSec` | Doğrudan yol kapısı |
| `QualityEnabled`, `MinSnrDb`, `MaxFitResidualPercent`, `MinUsableCycles`… | Kalite kuralları |
| `RequireSteadyStateForValid`, `RequireReflectionFreeForValid` | Geçerlilik zorunlulukları |
| `ManualTimeReference`, `ManualTimeStartOffsetSec`, `ManualTimeDurationSec` | ManualTime penceresi |
| Reçete: `DistancePolicy`, `SystemDelaySec`, `ReflectionDelaySource`, `ApplyAbsorption`, ilk varış kapısı | Mesafe, yansıma, emilim |

Analiz C:\Repos **`RecipePulseAnalyzer`** ile yapılır (`PulseAnalyzerFactory` → `RecipeRvsAnalyzer` / `RecipeTvrAnalyzer`) —
Offline ve Workbench canlı zinciriyle **aynı çekirdek**, kod kopyalanmadı. Reçete seçilmezse C:\Repos varsayılan analizörü
(matched-filter, darbenin tamamı) kullanılır.

## Kontrolde

Başlıkta **Analiz: [Varsayılan (matched-filter) ▾]**. Liste açılırken kütüphane yeniden taranır.

- Kütüphane: `RecipeFolder` (boş = C:\Repos varsayılanı `%AppData%\AcousticMeasurements\Recipes` — Workbench ile ortak).
- Seçim: `RecipeKey` ("Id@Sürüm"; boş = varsayılan). Kalıcı durumda saklanır. `ShowRecipeSelector`.
- `GetContext()`: `ctx.Recipe` (dosya, SHA-256), `ctx.MethodKey`; `ToMeasurementSetup()` reçeteyi taşır
  (`setup.Recipe`, `RecipeFile`, `RecipeSha256`); sonuçta `result.MethodKey`.

### Hazır olma kalemleri (kaynak "Reçete")

| Kod | Önem | Ne zaman |
|---|---|---|
| `RECIPE_DEFAULT` | Bilgi | Reçete yok — varsayılan analizör |
| `RECIPE` | Bilgi | Seçili reçete: ad, sürüm, anahtar, profil sayısı, dosya |
| `RECIPE_MISSING` | **Hata** | Seçili anahtar kütüphanede yok / okunamıyor (C:\Repos kuralı: sessizce varsayılana düşülmez) |
| `RECIPE_TXPOINT` | Uyarı | Reçetenin TX ölçüm noktası CommandReference değil (bu zincirde CommandReference kullanılır) |
| `RECIPE_SUIT_INVALID` | Uyarı | C:\Repos `RecipeSuitability`: bu ayarlarla nokta KESİN geçersiz olur (ör. periyot az, profil yok) |
| `RECIPE_SUIT_WARN` | Uyarı | Olası sorun (ör. pencereye tam periyot sığmayabilir) |
| `RECIPE_EFZ` | Uyarı | Pencere darbenin tamamı (WholePulse / ReferenceWindowAware) ama PW > yankısız süre |

Reçete seçiliyken `EFZ_ERROR` (PW > yankısız süre) **hata değil uyarıdır**: reçetenin penceresi yansımadan önce kesebilir.
Reçetesizken hata olarak kalır.

## Sayısal sensör / kendi DAQ yolunda uyum

| Konu | Bu yolda |
|---|---|
| TX dizisi | Plandan sentezlenen komut dalgası, RX varışından d/c önceye yerleştirilir |
| TX ölçüm noktası | **CommandReference** (komut × PA kazancı). Reçete başka söylerse uyarı, CommandReference kullanılır (C:\Repos DAQ zinciriyle aynı) |
| Kayıt zaman ekseni | t = 0 → TX başlangıcı (`PulseRecord.T0 = −txStart`, C:\Repos DaqBlockSweepEngine ile aynı). ManualTime "Kayıt zamanı" buna dayanır |
| Mesafe | Geometri (TX/RX konumları). Reçete TOF derse TOF da d/c'ye eşit çıkar (TX sentezi geometriye göre) — bağımsız doğrulama değildir |
| Profili olmayan frekans | Nokta geçersiz + uyarı |

## Doğrulama (simülasyon)

Sahne: d = 1 m, ilk yansıma +1.351 ms (genlik 0.35, ters faz), 1–12 kHz, DAQ 1 MS/s, sensör 250 kHz (+80 ppm saat hatası),
Tukey %25, gürültü 2 µV. Beklenen RVS −190 dB, TVR 140 dB. "Hata" = geçerli noktaların sapması.

**PW 2 ms (> yankısız süre):**

| Yöntem | Geçerli | En büyük hata |
|---|---|---|
| Reçetesiz | 0/12 (tasarım gereği: PW > EFZ) | (yansıma ±0.7 dB katıyordu) |
| **Gerçek reçete** d11-d140h-rvs-tank3m-1m@1 (ManualTime/GeometryDirectArrival, SineFit3P) — RVS ve TVR | 11/12 | **0.022 dB** (12 kHz: reçetenin kalite sınırı; hazır olma listesi önceden uyarıyor) |
| SineFit3P / EnhancedFLLS · ReflectionFreeAuto, RxSteadyStateAuto | 9–10/12 | 0.06 dB |
| SineFit3P · ManualTime (MatchedRxStart / GeometryDirectArrival / **RecordTime**) | 10/12 | 0.003 dB |
| SynchronousIQ · ReflectionFreeAuto / RxSteadyStateAuto | 8–9/12 | 0.21 dB (kısa pencerede kestiricinin kendi davranışı) |
| WholePulse + RequireReflectionFree (6j1b) | 0/12 — doğru: yansıma pencerede | — |
| Profili olmayan frekanslar | geçersiz + uyarı | — |

**PW 1.2 ms (< yankısız süre):** reçetesiz 12/12 ≤ 0.007 dB · SineFit3P / EnhancedFLLS ≤ 0.001 dB ·
WindowAwareLS + ReferenceWindowAware 11/12 ≤ 0.005 dB · ManualTime ≤ 0.003 dB · SynchronousIQ ≤ 0.19 dB.
Gerçek d11 reçetesi bu PW'de 2/12: ManualTime penceresi (başlangıç + süre ≈ 1.27 ms) 1.2 ms'lik darbeyi aşıyor — reçete daha uzun PW için yazılmış.

Düşük frekanslarda (1–2 kHz) geçersizlikler pencereye yeterli periyot sığmamasından (`MinUsableCycles`, kararlı rejim) — beklenen.

**Bulunan ve düzeltilen hata:** sentez kayıtta `T0 = 0` idi; ManualTime "Kayıt zamanı" referansı ~−119 dB sonuç veriyordu.
`T0 = −txStart` (DAQ kayıtlarıyla aynı eksen) ile 0.003 dB.

## Sınırlar

- Reçete düzenleme arayüzü yok (C:\Repos Workbench / Offline'da hazırlanır; aynı klasör).
- ManualTime penceresinin PW'yi aşması hazır olma listesinde ayrıca denetlenmiyor (C:\Repos `RecipeSuitability` de denetlemiyor) —
  sonuçta nokta geçersiz ve nedeni yazılı.
