# Ölçüm türü: RVS / TVR (4. madde)

Sürüm 26.12.05.6 · kontrol **`ReferenceCalibrationMeasurementControl`** (eski adı `ReferenceCalibrationRvsUserControl`)

## Ne değişti

Başlık şeridine **Ölçüm: [RVS ▾ / TVR ▾]** seçicisi eklendi (özellik `Kind`, tür `AcousticMeasurementKind` — Measurement.Core).

| | RVS | TVR |
|---|---|---|
| Ölçülen cihaz | hidrofon (RX) | projektör (TX) |
| Bilinen taraf | referans projektör S(f) · ya da yerine koymada referans hidrofon | referans hidrofon M(f) |
| Yöntem | Bilinen projektör · Referans hidrofon ile karşılaştırma (yerine koyma) | Referans hidrofon ile (doğrudan) — tek yöntem, seçici kilitli |
| Zorunlu kalibrasyon | Projektör (bilinen projektör) · RVS Karşılaştırma Referansı (yerine koyma, referans koşusu) | **RX Referans Hidrofon** sekmesindeki hidrofon |
| Bant kontrolü | projektör / referans hidrofon bandı | referans hidrofon bandı |
| TX Source | Pulse Amplitude (Vp) · Calculated Tx (Vp) | **aynı**: Pulse Amplitude (Vp) · Calculated Tx (Vp) |
| Kayıt kodu | `RVS` | `TVR` |
| Sonuç birimi | dB re 1 V/µPa | dB re 1 µPa·m/V |

Kalibrasyon kalemleri C:\Repos `MeasurementModeProfile.Tvr` + `CalibrationReadiness.Apply` kurallarıyla birebir doldurulur
(Workbench'teki TVR hazırlığıyla aynı metinler).

### TVR'de Calculated Tx

Tx Vp hesabı (hedef RX gerilimi için gereken sürüş genliği) projektörün TVR eğrisini ister; ama TVR'de projektör **ölçülen** cihazdır.
Bu yüzden Calculated Tx seçiliyse TX Projektör sekmesinden **yaklaşık** bir eğri seçilir (nominal, veri sayfası ya da önceki kalibrasyon):

- Eğri yoksa: `TVR_DRIVE_ESTIMATE` → **Eksik** (ölçüm başlatılamaz). Çözüm: eğri seçin ya da TX Source = Pulse Amplitude.
- Eğri varsa: bilgi kalemi — yalnız sürüş genliği için, **TVR sonucuna girmez**. Süresi geçmiş olması uyarı sayılmaz.

Pulse Amplitude seçiliyse projektör eğrisi hiç gerekmez.

### Diğer sekmeler

- Tx Vp sekmesinin başlığı: "RVS Tx Vp Hesaplaması" / "TVR Tx Vp Hesaplaması" (hesap aynı).
- Havuz / Konum satır etiketleri (`AutoPositionLabels = true`, varsayılan):
  - RVS bilinen projektör: TX · referans projektör · RX · ölçülen hidrofon
  - RVS yerine koyma: TX · projektör · RX · referans / test hidrofonu
  - TVR: TX · ölçülen projektör · RX · referans hidrofon
  
  Etiketleri kendiniz yazmak isterseniz `AutoPositionLabels = false` yapıp `PoolGeometry.TxPositionLabel` / `RxPositionLabel` verin.
- RVS yöntemi ve adımı TVR'ye geçince **saklanır**; RVS'ye dönünce geri gelir.
- Ölçüm türü kalıcı durumda saklanır (`ReferenceCalibrationRvs.{StateKey}.json`, alan `Kind`; eski dosyalarda yoksa tasarım değeri).

## Kodla

```csharp
// Yalnız TVR yapan bir form:
referenceCalibrationMeasurementControl1.Kind = AcousticMeasurementKind.Tvr;
referenceCalibrationMeasurementControl1.ShowKindSelector = false;

var ctx = referenceCalibrationMeasurementControl1.GetContext();
// ctx.Kind == Tvr, ctx.MeasurementCode == "TVR", ctx.MethodDisplayName == "TVR — referans hidrofon ile (doğrudan)"
MeasurementSetup setup = ctx.ToMeasurementSetup();          // Kind bağlamdan
var result = RxMeasurement.Analyze(ctx.ToMeasurementSetup(digitalRx: true), capture);   // sayısal sensör
// Kendi DAQ sürücünüzle: Kendi-DAQ-Surucunuzle-RVS-TVR.md
```

`ToMeasurementSetup(kind)` parametresi artık isteğe bağlıdır (`null` = bağlamdaki tür). Eskiden `Rvs` varsayılıyordu.

`using AcousticMeasurements.Measurement;` gerekir (`AcousticMeasurementKind`).

## Ad değişikliği ve uyumluluk

- Yeni ad: `ReferenceCalibrationMeasurementControl` — Toolbox'ta bu görünür.
- Eski `ReferenceCalibrationRvsUserControl` **ince alt sınıf** olarak duruyor (`[ToolboxItem(false)]`): mevcut formlar değişmeden
  derlenir; özellikler, olaylar, kalıcı durum dosyaları aynıdır. Varsayılan tür RVS olduğundan davranış değişmez.
- Mevcut formu yeni ada geçirmek için `Form1.Designer.cs`'te iki yerde tür adını değiştirmek yeterli
  (alan bildirimi ve `new …()`); değişken adı aynı kalabilir.
- Proje / DLL / ad alanı (`AcousticMeasurements.WinForms.ReferenceCalibrationRvs`) ve `Rvs*` mantık türleri
  (`RvsCalibrationContext`, `RvsReadinessEvaluator`, `RvsCalibrationMethod`…) kullanıcı kodunu bozmamak için **değişmedi**.
- Properties penceresinde "RVS" kategorisi "Ölçüm" oldu. Hazır olma listesinde kaynak "RVS Tx Vp" → "Tx Vp".

## Sınırlar

- TVR için yerine koyma (referans projektörle karşılaştırma) yöntemi yok (C:\Repos'ta da yok).
