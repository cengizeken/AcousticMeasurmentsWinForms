# Sayısal sensör ile RVS / TVR ölçümü — veri sözleşmesi

**Kütüphane:** `AcousticMeasurements.Measurement.Core` (net10.0; kullanıcı arayüzü ve Windows bağımlılığı yok)
**Okuyucu:** RX verisini Ethernet / FTDI gibi sayısal arayüzlerden alan yazılım geliştiricileri.

## Kısaca

TX her zaman bizim DAQ'tan gider. RX'i sizin sayısal sensörünüz alır. Sizden yalnız **alınan verinin volt dizisi ve örnekleme hızı** istenir. RVS/TVR hesabı, analog (DAQ) ölçümle **aynı C:\Repos matematiğiyle** yapılır.

```csharp
using AcousticMeasurements.Measurement;

// 1) Sensörde almayı başlatın → 2) biz DAQ'tan katarı göndeririz → 3) katar bitince almayı durdurun
var capture = new RxCapture
{
    Samples = volts,             // double[]: byte katarından SİZİN dönüşümünüzle volt
    SampleRateHz = 250_000,      // sensörün örnekleme hızı
    InputGainDb = 0,             // hidrofon çıkışı → Samples arası kazanç (sensör içi analog kazanç), yoksa 0
    FullScaleVolts = 2.5,        // ADC tam ölçek (V tepe) — kırpma denetimi; bilinmiyorsa null
    SensorName = "XYZ-100", SerialNumber = "SN123"
};

var result = DigitalRxMeasurement.Analyze(setup, capture);   // setup: biz veririz (aşağıda)
foreach (var p in result.Points)
    Console.WriteLine($"{p.FrequencyHz} Hz  {p.ValueDb:F2} {result.Unit}  {(p.IsValid ? "" : p.Problem)}");
```

**Kontrolle birlikte kullanıyorsanız** `RxCapture`'ı elle kurmanız gerekmez. Kütüphanedeki `ExternalRxSource`
(`AcousticMeasurements.Measurement.Acquisition`) sensörünüzden gelen `double[]` volt dizisini `RxCapture`'a koyar ve doğrular;
`RvsMeasurementFlow` (ReferenceCalibrationRvs) gönder / al, analiz ve kayıt adımlarını yürütür. Ayrıntı ve tam örnek:
[Kendi-DAQ-Surucunuzle-RVS-TVR.md §8](Kendi-DAQ-Surucunuzle-RVS-TVR.md).

## Sizden istenenler (`RxCapture`)

| Alan | Zorunlu | Açıklama |
|---|---|---|
| `Samples` | ✓ | **Tüm katar boyunca kesintisiz** örnekler, **volt**. Almayı katardan **önce** başlatıp katar **bittikten sonra** durdurun. Arada boşluk ya da tekrar olmamalı. |
| `SampleRateHz` | ✓ | Sensörün örnekleme hızı. Küçük saat sapmaları (ppm) sorun değil; izleniyor. En yüksek pulse frekansının 2 katından büyük olmalı. |
| `InputGainDb` | — | Hidrofon çıkışı ile `Samples` arasındaki kazanç (dB). RVS **hidrofon çıkışı** gerilimine göre tanımlıdır. Sensörün içinde bir ön yükselteç varsa ya burada verin ya da örnekleri hidrofon çıkışına indirgeyin. |
| `FullScaleVolts` | — | Verilirse direkt pulse bölgesinde kırpma denetlenir; kırpılan nokta geçersiz sayılır. |
| `SensorName`, `SerialNumber`, `StartedUtc`, `StoppedUtc` | — | Yalnız rapor/izlenebilirlik için; hesapta kullanılmaz. |

`capture.Validate()` sözleşme denetimini yapar: boş dizi, NaN, geçersiz örnekleme hızı.

## Ortak zaman tabanı neden gerekmiyor?

DAQ ile sensörün ortak bir saati ya da tetiği yok. Gerek de yok:

1. **Pulse'ları bulmak:** Gönderilen pulse planı (her pulse'un frekansı, genişliği, katardaki yeri) bilindiği için `RxPulseLocator` her pulse'u kaydın içinde frekansıyla arar.
   - İlk pulse tüm kayıtta aranır. Gürültünün belirgin üzerine çıkan **ilk** bölge direkt varıştır; yansımalar daha sonra gelir.
   - Sonraki pulse'lar plandaki aralıklarla aranır. Her bulunan pulse bir sonrakinin tahminini düzeltir; sensör ile DAQ saatleri arasındaki kayma böylece izlenir.
2. **Kesin varış:** Her pulse'un kesin varışı C:\Repos'taki matched filter ile ölçülür.
3. **TX'i yerleştirmek:** TX dalgası plandan (şekil + komut genliği Vp) **sentezlenir**. Varıştan "geometrik mesafe / ses hızı" kadar önceye yerleştirilir. Böylece TX ve RX aynı zaman eksenine oturur.
4. **Hesap:** Bu kayıt (`PulseRecord`) C:\Repos analizörüne (`PulseAnalyzerFactory.CreateRvs/CreateTvr`) verilir. Analog DAQ yolunun kullandığı analizör aynıdır.

**Sınır:** Mesafe ve gecikme ölçülmez, **havuz geometrisinden** verilir. Geometri yanlışsa sonuç da yanlış olur; analizörün "TOF mesafesi" burada bağımsız bir doğrulama değildir. Yansımasız pencere ise varışa göre kurulduğu için doğrudur.

## Bizim verdiğimiz (`MeasurementSetup`)

Bu nesne `ReferenceCalibrationMeasurementControl` ve havuz geometrisinden üretilecek. Sayısal arayüz geliştiricisinin bunu doldurması gerekmez; isterseniz bir JSON dosyası olarak da verilebilir.

| Alan | İçerik |
|---|---|
| `Kind` | `Rvs` (bilinen projektör) / `Tvr` (referans hidrofon) |
| `Plan` | Pulse katarı (C:\Repos `DaqPulsePlan`), Signal Editor'den |
| `Calibrations` | Projektör S(f), hidrofon M(f), güç amfisi kazancı; RX zinciri (sayısal sensörde `InputGainDb`) |
| `Acoustics` | TX–RX mesafesi, ses hızı, yansımasız süre, su (`AcousticSetup.FromTank(TankGeometry)`) |
| `Recipe` | İsteğe bağlı reçete (null = varsayılan analizör) |

## Sonuç (`DigitalMeasurementResult`)

- **`Points`:** Frekans başına değer (`ValueDb`, birim `Unit`), sürüş gerilimi, hidrofon gerilimi, basınç, kalite, `IsValid` ve `Problem`.
- **`Located`:** Her pulse'un bulunduğu yer, düzeyi (SNR) ve bulunamadıysa nedeni.
- **`Records`:** Analize giren `PulseRecord`'lar. C:\Repos `records.jsonl` ile aynı tip; yeniden analiz ve kayıt için kullanılır.
- **`Warnings`:** Genel uyarılar: yansımasız süre bilinmiyor, PW > yansımasız süre, sessiz bölüm yok, bulunamayan pulse.

## Benzetim doğrulaması (2026-12-05)

Test kurulumu:

| Değer | Benzetimdeki ayar |
|---|---|
| Pulse planı | 6 pulse, 5–30 kHz, PW 1 ms, PRI 50 ms, DAQ 1 MS/s |
| Sensör | 250 kHz, DAQ saatine göre **+80 ppm** kayık |
| Alma başlangıcı | Katardan 0,37 s önce |
| Yansıma | 1,6 ms sonra gelen yüzey yansıması |
| Gerçek değerler | Mesafe 1,20 m, RVS = −190 dB, TVR = 140 dB |

| Senaryo | Sonuç |
|---|---|
| Normal (SNR ≈ 115 dB) | RVS −189,995 dB, TVR 140,005 dB (6/6), mesafe 1,2000 m |
| Gürültülü (SNR ≈ 47 dB) | −189,93 … −190,09 dB (6/6) |
| Alma katar bitmeden durdu | 5/6; son pulse "kayıt dışında" diye işaretlendi |
| PW 2 ms > yansımasız 1,6 ms | Hesap 5,5 dB hatalı çıkar → **0/6 geçerli**, neden yazılı |
| Katardan önce sessiz bölüm yok | Sonuç doğru; uyarı verildi |

## Açık konular

- Sensörün kendi gecikmesi ve iç filtresi: varış sinyalden bulunduğu için gecikme hesabı etkilemez. Sensör içi filtrenin genlik etkisi ise `InputGainDb` ya da frekansa bağlı bir RX zinciri kalibrasyonuyla (`CalibrationSet.RxChain`) verilmelidir.
- Çok kanallı sensörler: her kanal ayrı bir `RxCapture` olarak verilir.
