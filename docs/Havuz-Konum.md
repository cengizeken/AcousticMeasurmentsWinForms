# Havuz / Konum (3. madde)

Sürüm 26.12.05.3 · proje `src/AcousticMeasurements.WinForms.PoolGeometry` · kontrol `PoolGeometryControl`

## Neden gerekli

RVS ve TVR hesabının iki girdisi doğrudan havuzdan gelir:

| Girdi | Nerede kullanılır |
|---|---|
| TX–RX mesafesi `d` | Küresel yayılım düzeltmesi 20·log(d/1 m); RVS Tx Vp hesabında yayılım kaybı; sayısal sensörde sentetik TX'in RX varışından `d/c` önce konması |
| Ses hızı `c`, su (T, tuzluluk, pH) | Doğrudan yol gecikmesi, emilim |
| Yankısız süre (EFZ) | İlk yansıma gelmeden önce pulse'un bitmesi gerekir. PW > EFZ ise yansıma ölçüme karışır → nokta geçersiz |

Bu yüzden geometri ayrı bir sekme olarak birleşik kontrole eklendi ve diğer sekmelere bağlandı.

## Hesap kaynağı

C:\Repos'taki **TankGeometryCard + EfzPanel** mantığı (`TankGeometryViewModel`, `EfzPanelViewModel`) UI'sız
`Logic/TankGeometryModel`'e birebir taşındı. Hesaplar C:\Repos **Physics** DLL'indedir (değiştirilmedi):
`TankGeometry`, `EchoFreeZoneCalculator` (görüntü kaynağı yöntemi, 6 yüzey), `EfzTimeline`.
Alan adları, varsayılanlar (9 × 6 × 5 m; TX 4.5, 2, 3; RX 5.5, 2, 3; Sol_Yuzey_On; 1480 m/s; 20 °C; 0 ppt; 7.5)
ve Türkçe metinler C:\Repos ile aynıdır.

Koordinat: **X = boy, Y = derinlik (0 = yüzey), Z = en** (tank-mutlak, metre).

**Robot orijini** yalnız kayda/rapora yazılır, hesaplara girmez: TX/RX tank-mutlak girildiği için mesafe, yankısız süre
ve yansımalar orijinden bağımsızdır (8 köşenin hepsiyle doğrulandı; C:\Repos'ta da böyle). Physics'teki
`RobotToTank` / `TankToRobot` dönüşümü, konumların NEOS robotundan okunacağı W8'de kullanılacak.

## Ekran

- **KONUMLAR (m)**: Tank (m), TX · projektör (m), RX · hidrofon (m) × X / boy, Y / derinlik, Z / en
- **ORİJİN + SU**: Robot orijini, c (m/s), T (°C), Tuzluluk (ppt), pH
- Özet: "TX–RX mesafesi … · doğrudan yol gecikmesi … · yankısız süre … (ilk yansıma: …)" + pulse durumu
- Sekmeler:
  - **Kesit**: yan (X–derinlik) / üst (X–Z) görünüş; tank, TX, RX, direkt yol, seçili yansıma yolu
  - **Zamanlama**: Signal Editor planındaki pulse grupları (aynı PW/PRI) — OK / Uyarı / Hata ve neden
  - **Yansımalar**: 6 yüzeyin yol uzunluğu, gecikmesi, fazla gecikmesi; satır seçimi Kesit'teki yolu değiştirir

Sayılar Enter ya da alandan çıkınca işlenir (bölgesel ayar: `CultureInfo.CurrentCulture`). Geçersiz giriş kırmızı ünlemle gösterilir, modele yazılmaz.

## Bağlantılar (birleşik kontrolde)

```
Signal Editor ──(segmentler: f, PW ms, PRI ms → s)──▶ Havuz / Konum (Zamanlama)
Havuz / Konum ──(d, T, ortalama derinlik)──▶ RVS Tx Vp   (üç alan kilitli, mavi zemin, ipucu)
Havuz / Konum ──(GEOMETRY / EFZ_ERROR / EFZ_WARN)──▶ Hazır olma listesi
Havuz / Konum ──(Tank, d, EFZ, su)──▶ GetContext() ──▶ ToMeasurementSetup()
```

Ortalama derinlik = (TX.Y + RX.Y) / 2.

`UsePoolGeometry = false` (kategori **RVS**): eski davranış — RVS Tx Vp'de alanlar elle girilir, hazır olma listesinde geometri kalemi yoktur,
bağlamda geometri alanları boş kalır.

### Hazır olma kalemleri

| Kod | Önem | Ne zaman |
|---|---|---|
| `GEOMETRY` | Bilgi | Geometri geçerli (özet metin) |
| `GEOMETRY` | Eksik | Geometri geçersiz (ör. RX tank dışında) → ölçüm başlatılamaz |
| `EFZ_ERROR` | Hata | En az bir pulse yankısız süreye sığmıyor → ölçüm başlatılamaz |
| `EFZ_WARN` | Uyarı | Pulse yankısız süre sınırında |

Kaleme çift tıklamak **Havuz / Konum** sekmesine götürür.

## `GetContext()` ve `ToMeasurementSetup()`

`RvsCalibrationContext` yeni alanları: `Tank`, `GeometryValid`, `TxRxDistanceM`, `EchoFreeTimeSec`, `Water`.

```csharp
var ctx = referenceCalibrationRvsUserControl1.GetContext();
if (!ctx.CanMeasure) return;

// Analog DAQ zinciri (Filtre/Ön Amfi kalibrasyonu, yoksa sabit 20 dB):
MeasurementSetup setup = ctx.ToMeasurementSetup(AcousticMeasurementKind.Rvs);

// Sayısal sensör (RX kazancı RxCapture.InputGainDb'den; Filtre/Ön Amfi zincire girmez):
MeasurementSetup setupDigital = ctx.ToMeasurementSetup(AcousticMeasurementKind.Rvs, digitalRx: true);
var result = DigitalRxMeasurement.Analyze(setupDigital, capture);
```

- `Plan`: Signal Editor segmentlerinden C:\Repos `PsgDaqPlanMapper.Describe(segments, fs, TX Source)` (DAQ ile gönderilen katarın aynısı)
- `Calibrations`: Projektör, Hidrofon, PA (yoksa sabit 40 dB), RX zinciri (yoksa 20 dB; sayısalda boş)
- `Acoustics`: d, c, EFZ, su — geometri geçersizse d ve EFZ `NaN` (analiz bunu "geçersiz" olarak raporlar)

## Tek başına kullanım

`PoolGeometryControl` Toolbox'ta ayrıca vardır:

```csharp
poolGeometryControl1.SetPlan(segments.Select((s, i) => new EfzSegmentInput
    { SegmentIndex = i, FrequencyHz = s.Frequency, PulseWidthSec = s.PulseWidth / 1000, PriSec = s.PulseRepetitionInterval / 1000 }));
poolGeometryControl1.GeometryChanged += (s, e) => { var d = poolGeometryControl1.TxRxDistanceM; /* … */ };
```

Özellikler (kategori **Görünüm – Havuz / Konum**): `ShowInfo`, `ShowPositions`, `ShowWater`, `ShowSummary`, `ShowSection`,
`ShowTiming`, `ShowReflections`, `InputsPanelWidth`; **Havuz / Konum**: `TxPositionLabel`, `RxPositionLabel`;
**Davranış**: `PersistState`, `StateKey`.

Birleşik kontrolden tasarım anında: `referenceCalibrationRvsUserControl1.PoolGeometry.ShowReflections = false;`,
sekmeyi gizlemek için `ShowPoolGeometryTab = false`.

## Kalıcılık

`%AppData%\AcousticMeasurements.Production\PoolGeometry.{StateKey}.json` (C:\Repos `TankGeometrySettings` alanları).
Her geçerli düzenlemede yazılır; açılışta tasarımcı değerlerinin üzerine yüklenir.

## Bilinen sınırlar

- C:\Repos EFZ "Konum haritası" (`EfzReceiverMap`) taşınmadı (ACIK_ISLER).
- Robot konumu otomatik okunmuyor; TX/RX elle girilir (W8).
- Pulse zamanlaması Signal Editor'de **Üret** sonrası planla güncellenir.
