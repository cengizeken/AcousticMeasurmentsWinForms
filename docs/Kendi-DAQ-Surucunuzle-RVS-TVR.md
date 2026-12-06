# Kendi DAQ sürücünüzle RVS / TVR ölçümü — adım adım

Sürüm 26.12.06.1 · kontroller: `ReferenceCalibrationMeasurementControl` · analiz: `AcousticMeasurements.Measurement.RxMeasurement`

Bu rehber, DAQ sürücüsünü **kendisi yazan** bir geliştirici içindir: AO'ya dalga yazabiliyor ve AI'dan örnek okuyabiliyorsanız
gerisi hazırdır. TX ile RX arasında ortak saat / tetik **gerekmez** (RX içindeki pulse'lar sinyalden bulunur).

## 0. Hazırlık (ekranda, bir kez)

| Sekme | Ne yapılır |
|---|---|
| Başlık | **Ölçüm**: RVS ya da TVR · RVS'de **Yöntem** · **Analiz**: reçete (önerilir) ya da Varsayılan (matched-filter) |
| Kalibrasyon Arama/Gözlem | RVS: TX Projektör (bilinen) · TVR: RX Referans Hidrofon (bilinen) · Güç Amfisi · **Filtre / Ön Amfi** (hidrofon DAQ'a doğrudan bağlıysa **0 dB sabit kazanç**; boş bırakılırsa 20 dB varsayılır ve sonuç 20 dB kayar) |
| Signal Editor | Pulse'lar (frekans, PW, PRI, pencere) · **TX Source**: Pulse Amplitude ya da Calculated Tx |
| Tx Vp Hesaplaması | Calculated Tx kullanılıyorsa hedef RX gerilimi; mesafe/sıcaklık/derinlik Havuz / Konum'dan gelir |
| Havuz / Konum | Tank, TX/RX konumları, su → mesafe ve yankısız süre |
| Özellik | `DaqMaxOutputVp` = DAQ'ınızın AO sınırı (varsayılan 10 Vp) |

Hazır olma listesi yeşilse (ya da yalnız uyarılar varsa) ölçüme geçilebilir. Listede **TX çıkışı** kaynaklı iki kalem vardır:

- `DAQ_LIMIT` — dalganın tepesi `DaqMaxOutputVp`'yi aşarsa **Hata**, %95'ini aşarsa Uyarı (Pulse Amp ve Calculated Tx'in ikisinde de).
- `PA_LIMIT` — beklenen PA çıkışı (dilim tepesi × PA kazancı(f)) PA kalibrasyon dosyasındaki `MaxOutputVp`'yi aşarsa **Hata**.

**Reçete** kaynaklı kalemler: seçili reçete bulunamazsa **Hata** (`RECIPE_MISSING`); reçetenin uygunluk kontrolü
(periyot sayısı, profili olmayan frekans, tüm-darbe penceresinde yansıma) **Uyarı**. Reçete seçiliyken "PW > yankısız süre" hata değil
uyarıdır (pencere yansımadan önce kesilebilir). Ayrıntı: [Receteli-Analiz.md](Receteli-Analiz.md).

## 1. Bağlamı al — dalga donmuş hâlde gelir

```csharp
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Recipes;                       // yalnız reçeteyi elle yüklerseniz
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;

var ctx = measurementControl.GetContext();
if (!ctx.CanMeasure) { MessageBox.Show(ctx.Validation.ToText()); return; }

double[] ao = ctx.TxPackage!.Samples;      // VOLT — DAQ çıkışı (= PA girişi). Doğrulanan dalganın KENDİSİ.
double  fs = ctx.TxPackage.SampleRate;     // Sa/s
```

`TxPackage` ve `DaqPlan`, `GetContext()` anında üretilir ve dondurulur: sonradan Signal Editor'de değişiklik yapılsa bile elinizdeki
dalga, DAQ/PA sınırlarıyla doğrulanan dalgadır. (`ctx.DaqPlan.Slots` her pulse'un başlangıç örneğini, uzunluğunu ve frekansını verir.)

## 2. Gönder ve al (sizin sürücünüz)

```csharp
double c       = ctx.Water?.SoundSpeedMps ?? 1480;
double tailSec = ctx.TxRxDistanceM / c + 0.005;               // son pulse'un varışı + pay

myDaq.StartAi(channel: "ai0", rateHz: fs, rangeVolts: 10);   // ÖNCE AI (sessiz ön bölge gürültü tabanı için gerekir)
Thread.Sleep(20);                                             // ~10–50 ms ön kayıt
myDaq.WriteAo(channel: "ao0", samples: ao, rateHz: fs);       // katar
myDaq.WaitAoDone();
Thread.Sleep(TimeSpan.FromSeconds(tailSec));
double[] ai = myDaq.StopAiAndRead();                          // VOLT, kesintisiz
```

Kurallar:

- AI **ilk pulse'tan önce** başlamalı, **son pulse'tan en az d/c sonra** bitmeli. Erken biterse son pulse'lar "geçersiz" çıkar.
- AI hızı AO'dan farklı olabilir — `SampleRateHz`'e AI hızını verin.
- AI aralığını `FullScaleVolts` olarak verin: kırpılmış pulse'lar geçersiz sayılır.

## 3. Analiz

```csharp
var setup = ctx.ToMeasurementSetup(digitalRx: false);   // tür (RVS/TVR) kontrolden; analog zincir: Filtre/Ön Amfi kalibrasyonu
var result = RxMeasurement.Analyze(setup, new RxCapture
{
    Samples        = ai,
    SampleRateHz   = fs,          // AI hızı
    FullScaleVolts = 10,          // AI aralığı
    SensorName     = "DAQ ai0"
});

Console.WriteLine($"Analiz yöntemi: {result.MethodKey}");          // "Id@Sürüm" ya da "default/matched-filter"
foreach (var p in result.Points)
    Console.WriteLine($"{p.FrequencyHz,8:F0} Hz  {(p.IsValid ? $"{p.ValueDb:F2} {result.Unit}  [{p.Quality}]" : "GEÇERSİZ: " + p.Problem)}");
foreach (var w in result.Warnings) Console.WriteLine("Uyarı: " + w);
```

`result.Unit`: RVS → dB re 1 V/µPa · TVR → dB re 1 µPa·m/V. Analiz C:\Repos analizörleriyle (`PulseAnalyzerFactory`) aynı matematiktir.

### Reçeteli analiz (genlik kestiricisi, ölçüm penceresi, kalite)

Kontrolün başlığındaki **Analiz** seçicisinden bir reçete seçildiyse `ToMeasurementSetup()` onu kendiliğinden taşır
(`setup.Recipe`, dosya ve SHA-256 dahil) ve analiz C:\Repos **RecipePulseAnalyzer** ile yapılır — Offline / Workbench ile aynı çekirdek.
Reçete kontrol olmadan da verilebilir:

```csharp
setup.Recipe = MeasurementRecipeRepository.Load(@"C:\Reçeteler\d11-d140h-rvs-tank3m-1m@1.mrecipe");
// ya da kütüphaneden: new RecipeCatalog().Find("d11-d140h-rvs-tank3m-1m@1").Recipe
```

Ayrıntılar ve doğrulama sonuçları: [Receteli-Analiz.md](Receteli-Analiz.md).

Analiz öncesi kontrol için `RxMeasurement.Check(setup, capture)` eksikleri liste olarak döner (istisna atmaz).

## 4. Kaydedin (Workbench / Offline Analysis için)

```csharp
var run = ctx.SaveRun(setup, result, new RxCapture { Samples = ai, SampleRateHz = fs, FullScaleVolts = 10 }, RunAcquisition.Daq);
// → %AppData%\PulseSweep\yyyyMMdd_HHmmss_DAQ-RVS\ (manifest.json, records.jsonl, results.json)
```

Koşu Workbench'in **Kayıtlar** sekmesinde görünür, **Offline Analysis**'te açılır ve başka reçeteyle yeniden analiz edilebilir.
Offline'da hazırlanan reçete kontrolün **Analiz** listesinde görünür; sonraki ölçümler o reçeteyle yapılır. Ayrıntı: [Kosu-Kaydi.md](Kosu-Kaydi.md).

## 5. Yerine koyma (referans hidrofon → test hidrofonu)

Yöntem "Referans hidrofon ile karşılaştırma (yerine koyma)" seçiliyse 1–4. adımlar **aynı kodla** iki kez yapılır. Rol kontrolün
oturumundan gelir; `SaveRun` koşuyu oturuma bağlar:

```csharp
var run = ctx.SaveRun(setup, result, capture, RunAcquisition.Daq);
Console.WriteLine(run.SubstitutionMessage);   // referanstan sonra: "ŞİMDİ: test hidrofonunu AYNI yere takın…"
// … test hidrofonu takılır, GetContext() → ToMeasurementSetup → Analyze → SaveRun tekrarlanır …
var sr = control.GetContext().ComputeSubstitution();   // M_test = M_ref + (L_test − L_ref), C:\Repos çekirdeği
```

- Projektör kalibrasyonu gerekmez. Yüklü değilse `ToMeasurementSetup` birim projektör kullanır; bu durumda `result.Points[i].ValueDb`
  RVS değildir. Koşu satırlarında `LevelDb` = L, `PreviewSensitivityDb` = M_test ön izlemesidir.
- Test hidrofonunun etiketi ve (pasifse) kapasitansları **Yerine Koyma** sekmesinde girilir.

Sonuç penceresi, kalibrasyon dosyası olarak dışa aktarma ve doğrulama: [Yerine-Koyma.md](Yerine-Koyma.md).

## Sınırlar — bilinmesi gerekenler

1. **TX ölçülmez, hesaplanır**: projektöre giden gerilim = DAQ çıkışı × **PA kalibrasyonu** varsayılır. PA kalibrasyonu doğru ve
   güncel olmalı. PA çıkışını bir monitör kanalıyla ölçmek (C:\Repos AO/AI senkron + monitör yolu) W6'da gelecek.
2. **Mesafe geometriden gelir**, ölçülmez: Havuz / Konum doğru girilmeli.
3. **Filtre / Ön Amfi**: `digitalRx: false` iken RX zinciri kazancı bu kalibrasyondan gelir (`RxCapture.InputGainDb` kullanılmaz);
   seçilmemişse 20 dB varsayılır. `digitalRx: true` (sayısal sensör) iken tersine `InputGainDb` kullanılır.
4. `RxMeasurement` ile `DigitalRxMeasurement` aynı şeydir; ilki genel addır.
5. **Reçetesiz** (varsayılan) analiz darbenin tamamını kullanır: PW yankısız süreden uzunsa nokta geçersiz sayılır. Uzun pulse'lar için
   pencereyi yansımadan önce kesen bir reçete kullanın.

## Sık hatalar

| Belirti | Neden |
|---|---|
| Tüm sonuçlar ~20 dB kaymış | Filtre / Ön Amfi seçilmedi (20 dB varsayıldı) — 0 dB sabit seçin |
| Yerine koymada `ValueDb` anlamsız (ör. −50 dB) | Projektör yüklü değil, birim projektörle analiz edildi. Bu beklenen davranıştır; sonuç `ComputeSubstitution()`'dan alınır. |
| Test koşusunda tüm noktalar HATALI "konum farkı" | Havuz / Konum mesafesi referans koşusundakinden > 10 mm farklı — geometriyi referanstakiyle aynı tutun |
| Son birkaç pulse geçersiz | AI erken durduruldu (`tailSec`) |
| "PW > yankısız süre" | Pulse çok uzun ya da TX/RX yüzeye/tabana yakın — Havuz / Konum ▸ Zamanlama |
| İlk pulse bulunamadı | AI, AO'dan sonra başladı (ön kayıt yok) ya da SNR düşük |
| `DAQ_LIMIT` hatası | Pulse genliği / hedef RX gerilimi DAQ sınırını aşıyor |
| Reçeteyle düşük frekanslar geçersiz ("usable cycles below minimum", "steady-state window not found") | Pencereye yeterli periyot sığmıyor — PW'yi uzatın ya da profilde `MinUsableCycles` / `MeasureCycles`'ı düşürün |
| Reçeteyle "Manual-cycle window exceeds pulse" / ManualTime noktaları geçersiz | Pencere (atlanan + ölçülen periyot ya da başlangıç + süre) PW'yi aşıyor — reçete daha uzun PW için yazılmış |
| Reçeteyle "reflection-free criterion failed" | Pencere yansımaya taşıyor — ReflectionFreeAuto / ManualTime kullanın ya da PW'yi kısaltın |
| "recipe … için profil yok" | Reçetede o frekansın profili ve varsayılan profil yok |
| Tüm noktalar geçersiz, `RECIPE_MISSING` | Seçili reçete kütüphanede yok — `RecipeFolder` / dosyayı kontrol edin |
