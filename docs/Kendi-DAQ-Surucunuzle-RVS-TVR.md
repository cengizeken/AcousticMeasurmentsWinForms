# Kendi yazılımınızda RVS / TVR ölçümü: kendi DAQ sürücünüz, kendi ürün ve sınır yapınızla

Sürüm 26.12.06.21 · paket `AcousticMeasurements.WinForms.Controls` · kontrol `ReferenceCalibrationMeasurementControl`

## Bu rehber kimin için

Aşağıdakilerin hepsi sizde varsa bu rehber sizin içindir:

| Sizde olan | Bu kütüphaneden alacağınız |
|---|---|
| Kendi yazdığınız **DAQ sürücüsü**: AO'ya dalga yazar, AI'dan örnek okur | Gönderilecek **TX dalgası**, doğrulanmış ve DAQ / PA sınırlarına göre denetlenmiş |
| Kendi **ürün / kullanıcı bilgisi** yapınız (parça no, seri no, operatör …) | Ürün bilginizin ölçüm kaydına yazılması |
| Kendi **geçti / kaldı sınırlarınız** | Frekans başına ölçülen değer (dB); sınırı siz uygularsınız |
| Kendi **sonuç kaydınız** (veritabanı, CSV, rapor) | Sonuç satırları ve C:\Repos biçiminde **koşu klasörü** (Workbench "Kayıtlar", Offline Analysis) |
| Kendi WinForms uygulamanız | Kalibrasyon, sinyal, havuz ve hazır olma bilgisini toplayan **tek bir kontrol** |

Üç ölçüm aynı kodla yapılır. Hangisinin yapılacağını kontrolün başlığındaki **Ölçüm** ve **Yöntem** seçicileri belirler:

| Ölçüm | Bilinen taraf (kalibrasyon dosyası) | Ölçülen | Sonuç |
|---|---|---|---|
| **TVR** | Referans hidrofon M(f) | Projektör | TVR, dB re 1 µPa·m/V |
| **RVS, bilinen projektör** | Projektör S(f) | Hidrofon | RVS, dB re 1 V/µPa |
| **RVS, referans hidrofonla karşılaştırma** (yerine koyma) | Referans hidrofon M_ref(f) | Test hidrofonu | M_test, dB re 1 V/µPa; iki koşu sonunda kalibrasyon dosyası |

### Akış

```
 Kontrol (ekranda, bir kez hazırlanır)                  Sizin kodunuz
 ───────────────────────────────────────                ─────────────────────────────────────────────
 Kalibrasyon · Signal Editor · Havuz/Konum
 Hazır olma listesi yeşil  ──"Ölçümü Başlat ▶"──►  MeasurementRequested(ctx)
                                                        │ 1  ctx.TxPackage.Samples  → TX dalgası (volt)
                                                        │ 2  SİZİN DAQ: AI başlat → AO yaz → bekle → AI durdur
                                                        │ 3  RxMeasurement.Analyze(ctx.ToMeasurementSetup(), capture)
                                                        │ 4  ctx.Save(ctx.CreateRunRequest(...) + ürün bilgisi)
                                                        │      → %AppData%\PulseSweep\…_DAQ-TVR\  (Workbench / Offline)
                                                        │ 5  run.Rows → SİZİN sonuç tablonuz + SİZİN sınırlarınız
                                                        ▼
                                                   (yerine koymada) ctx.ComputeSubstitution() → M_test + kalibrasyon dosyası
```

TX ile RX arasında **ortak saat ya da tetik gerekmez**. Her pulse'un RX kaydındaki yeri, bilinen pulse planı kullanılarak sinyalin
kendisinden bulunur. AI'nın AO'dan önce başlaması ve son pulse'tan sonra bitmesi yeterlidir.

RX'i DAQ yerine bir **sayısal sensörden** (Ethernet, FTDI …, dışarıdan `double[]` volt) alıyorsanız akış aynıdır: bölüm 8. Gönderme ve almayı kendi sisteminiz yapıyor, elinize TX ve RX dizileri bir olayla geliyorsa: bölüm 9. Ölçümü n konumda, referans ve test hidrofonu ayrı zamanlarda olacak şekilde bir robotla yapıyorsanız: bölüm 10.

### İçindekiler

1. Kütüphaneler (proje kurulumu)
2. Kontrolü forma koymak
3. Ekranda hazırlık (üç ölçümde ortak)
4. Ortak kod: beş dosya, kopyala-yapıştır
5. TVR ölçümü
6. RVS, bilinen projektör
7. RVS, referans hidrofonla karşılaştırma (yerine koyma)
8. TX DAQ'tan, RX sayısal sensörden: TVR, RVS bilinen projektör, RVS yerine koyma
9. Gönder / al dışarıda: TX ve RX dizileri bir olayla gelir
10. Çok konumlu karşılaştırma: Referans Seti ve HUT serisi (robot / konumlama sistemiyle)
11. Kayıt, Offline Analysis ve reçete döngüsü
12. Hazır olma listesi
13. Sınırlar, sık hatalar, derleme hataları
- Ek A: Yerine koyma, teknik ayrıntı ve doğrulama
- Ek B: Bu rehberin kodunun doğrulanması

---

## 1. Kütüphaneler

### 1.1 Önerilen yol: tek NuGet paketi

Kontroller ve bütün çekirdek DLL'ler **tek pakettir**: `AcousticMeasurements.WinForms.Controls`. Pakette 30'dan fazla DLL vardır;
hepsi projenize derleme referansı olarak eklenir. ScottPlot, SkiaSharp, Newtonsoft.Json, CommunityToolkit.Mvvm, MathNet.Numerics ve
System.IO.Ports bağımlılıkları kendiliğinden gelir. Paketi kuran bilgisayarda repo, `C:\Repos` ya da `lib\core` **gerekmez**.

1. Visual Studio ▸ Tools ▸ Options ▸ NuGet Package Manager ▸ Package Sources ▸ **+** ile kurum beslemesini ekleyin
   (ör. `\\sunucu\paylasim\nuget`; ayrıntı [Dagitim-NuGet.md](Dagitim-NuGet.md)).
2. Yeni bir **Windows Forms App** açın; hedef **.NET 10** olmalı (`net10.0-windows`).
3. `.csproj` dosyanız şöyle olur:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <Nullable>enable</Nullable>
    <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
  </PropertyGroup>
  <ItemGroup>
    <!-- NuGet 26.12.06.21 sürümünü 26.12.6.21 olarak yazar -->
    <PackageReference Include="AcousticMeasurements.WinForms.Controls" Version="26.12.6.21" />
  </ItemGroup>
</Project>
```

> **Paket sürümü:** Yerine koyma (PR #23) **26.12.06.3**, Test Ayarları (§11.1, `ctx.Test`, `run.TestEvaluation`) **26.12.06.4 ve sonrası** paketlerde vardır. Paketi üreten kişi
> `tools\Pack-Controls.ps1` ile yeni sürümü yayımlamalıdır. Eski bir paket kullanılırsa `ctx.Save`, `ComputeSubstitution` ve
> `SubstitutionExport` bulunamaz (CS1061 / CS0246).

### 1.2 Kodunuzda kullanacağınız DLL'ler ve ad alanları

Paket bunların hepsini ekler. Tablo neyin nereden geldiğini anlamanız içindir:

| DLL | Ad alanı (`using`) | Ne için |
|---|---|---|
| `AcousticMeasurements.WinForms.ReferenceCalibrationRvs` | `AcousticMeasurements.WinForms.ReferenceCalibrationRvs` | Kontrol (`ReferenceCalibrationMeasurementControl`), olay argümanları (`MeasurementRequestedEventArgs`) |
| 〃 | `…ReferenceCalibrationRvs.Logic` | `RvsCalibrationContext` (`GetContext()` sonucu), `RvsCalibrationMethod`, `SubstitutionStep`, `ValidationReport` |
| `AcousticMeasurements.Measurement.Core` | `AcousticMeasurements.Measurement` | `RxCapture` (RX verisi), `RxMeasurement` (analiz), `MeasurementSetup`, `AcousticMeasurementKind`, `ConstantGain` |
| 〃 | `AcousticMeasurements.Measurement.Runs` | `RunAcquisition`, `MeasurementRunRequest`, `MeasurementRunInfo` (koşu kaydı) |
| 〃 | `AcousticMeasurements.Measurement.Substitution` | `SubstitutionSession`, `SubstitutionCalculator`, `SubstitutionExport`, `SubstitutionResult` |
| `AcousticMeasurements.Rvs.Methods` | `AcousticMeasurements.Rvs.Methods` | Yerine koyma çekirdeği (C:\Repos): `RvsUncertaintyInputs`, `RvsCalibrationPoint`, `HydrophoneElectricalType` |
| `AcousticMeasurements.Production.Engine` | `AcousticMeasurements.Ui.SweepCommon.*`, `AcousticMeasurements.Ui.Shared` | C:\Repos servisleri: koşu klasörü yazıcıları, `SweepResultRow`, `MeasurementCalibrationContext` |
| `AcousticMeasurements.Production` | `AcousticMeasurements.Production.Logging` | `LogEntry`, `LogLevel` (kontrolün `LogMessage` olayı) |
| `AcousticMeasurements.Contracts` | `AcousticMeasurements.Contracts` | `IHydrophoneSensitivity`, `IProjectorResponse`, `IGainResponse` (kalibrasyon eğrileri) |
| `AcousticMeasurements.Physics` | `AcousticMeasurements.Physics` | `WaterConditions`, `TankGeometry` (`ctx.Water`, `ctx.Tank`) |
| `AcousticMeasurements.DaqSweep` | `AcousticMeasurements.DaqSweep` | `DaqPulsePlan` (`ctx.DaqPlan`: her pulse'un başlangıç örneği ve frekansı) |
| `PulseSignalGenerator.Domain` | `PulseSignalGenerator.Domain.Models` | `PulseSegment`, `TxSignalPackage` (`ctx.Segments`, `ctx.TxPackage`) |
| `AcousticMeasurements.Recipes` | `AcousticMeasurements.Recipes` | Reçeteler (`MeasurementRecipe`, `RecipeCatalog`); yalnız reçeteyi koddan yüklerseniz |
| Diğerleri (`Calibration`, `Calibration.Catalog`, `PulseSweep.Analysis`, `SignalAnalysis.*`, `AwgScopeSweep*`, `SignalChain`, `InstrumentDrivers.Core*`, `WinForms.*`) | — | Kontrolün ve analizin iç bağımlılıkları; doğrudan kullanmazsınız |

### 1.3 Paketsiz: repo içinden (proje referansıyla)

Repo içinde çalışıyorsanız `samples\OwnDaqIntegration\OwnDaqIntegration.csproj` hazır örnektir. Kontrol projelerine
`ProjectReference`, `lib\core` DLL'lerine `HintPath` verir. **HintPath referansları projeden projeye geçmez**: kodunuzda doğrudan
kullandığınız türlerin DLL'ini kendi projenize de eklemelisiniz (`Rvs.Methods`, `Contracts`, `Physics`, `DaqSweep`,
`PulseSignalGenerator.Domain` …). NuGet paketinde bu sorun yoktur.

---

## 2. Kontrolü forma koymak

İki yol var:

- **Tasarımcı:** projeyi bir kez derleyin. Toolbox'ta `ReferenceCalibrationMeasurementControl` görünür; forma sürükleyin, Dock = Fill yapın.
- **Kod:** bölüm 4.5'teki `MainForm` kontrolü kodla oluşturur. Kopyala-yapıştır için bu yol daha güvenlidir.

Ayarlamanız gereken özellikler:

| Özellik | Örnek | Açıklama |
|---|---|---|
| `StateKey` | `"uretim-istasyonu-1"` | Seçimler (kalibrasyon, sinyal, havuz, yerine koyma oturumu) bu anahtarla `%AppData%`'da saklanır. Aynı bilgisayarda birden çok istasyon varsa her birine ayrı anahtar verin. |
| `CalibrationRootFolder` | `@"D:\KalibrasyonDosyalari"` | Kalibrasyon kök klasörü. Boş bırakılırsa son seçilen kullanılır; kullanıcı "Gözat…" ile de seçebilir. |
| `RunRoot` | `""` | Koşu klasörlerinin kökü. Boş = `%AppData%\PulseSweep`; Workbench "Kayıtlar" sekmesi aynı yere bakar. |
| `DaqMaxOutputVp` | `10.0` | DAQ'ınızın AO sınırı (Vp). TX tepesi bunu aşarsa hazır olma **Hata** verir. |
| `Kind` | `AcousticMeasurementKind.Tvr` | Ölçüm türünü koddan sabitlemek için. `ShowKindSelector = false` ile seçici gizlenir. |
| `Method` | `RvsCalibrationMethod.ReferenceSubstitution` | RVS yöntemi. `ShowMethodSelector = false` ile gizlenir. |
| `RecipeKey` / `RecipeFolder` | `"d11-d140h-rvs-tank3m-1m@1"` | Analiz reçetesi. Boş = varsayılan (matched-filter). Bölüm 9. |
| `ConfirmWarningsBeforeStart` | `true` | "Uyarılarla hazır" durumunda başlatmadan önce onay sorulsun. |

Kontrol `OnLoad`'da kendini başlatır (`Start()`: kalibrasyon taraması, kalıcı durum, ilk hazır olma değerlendirmesi). Form
kapanırken durumunu kendisi yazar.

Kullanacağınız olaylar ve yöntemler:

| Üye | Ne zaman |
|---|---|
| `MeasurementRequested` (olay) | Kullanıcı **"Ölçümü Başlat ▶"**a bastı ve bilgi tam. Argümandaki `Context` ölçümün her şeyidir. |
| `GetContext()` | Ölçüm için gereken her şeyin o anki görüntüsü. Kendi "Ölç" düğmeniz varsa bunu çağırın ve `ctx.CanMeasure`'a bakın. |
| `ReadinessChanged` (olay) | Hazır olma durumu değişti (`e.State`, `e.Report`). Kendi düğmelerinizi buna göre açıp kapatabilirsiniz. |
| `MethodChanged` (olay) | Ölçüm türü, yöntem ya da yerine koyma adımı değişti. |
| `LogMessage` (olay) | Kontrolün bütün log satırları; kendi log sisteminize aktarın. |
| `Substitution` | Yerine koyma oturumu (`Start`'tan sonra dolu). |
| `CalibrationBrowser.Rescan()` | Yeni yazılan kalibrasyon dosyasının listede görünmesi için. |

---

## 3. Ekranda hazırlık (üç ölçümde ortak)

| Sekme | Ne yapılır |
|---|---|
| Başlık | **Ölçüm**: RVS / TVR · **Yöntem** (RVS'de) · **Analiz**: reçete ya da Varsayılan |
| Kalibrasyon Arama/Gözlem | Ölçüme göre bilinen taraf (bölüm 5–7), **Güç Amfisi** ve **Filtre / Ön Amfi**. Hidrofon DAQ girişine doğrudan bağlıysa Filtre / Ön Amfi'de **0 dB sabit kazanç** seçin. Boş bırakılırsa **20 dB varsayılır** ve sonuç 20 dB kayar. |
| Signal Editor | Pulse'lar: frekans, PW, PRI, pencere. **TX Source**: Pulse Amplitude (segment genliği) ya da Calculated Tx (hedef RX geriliminden hesaplanır) |
| RVS/TVR Tx Vp Hesaplaması | Yalnız Calculated Tx'te: hedef RX gerilimi. Mesafe, sıcaklık ve derinlik Havuz / Konum'dan gelir. |
| Havuz / Konum | Tank boyutları, TX ve RX konumları, su → TX–RX mesafesi ve yankısız süre |

Hazır olma listesi yeşil ya da yalnız sarı (uyarı) ise "Ölçümü Başlat ▶" açılır. Kırmızı kalemler (eksik / hata) ölçümü engeller.
Kalemlerin anlamı bölüm 12'de.

---

## 4. Ortak kod: beş dosya, kopyala-yapıştır

Ölçüm akışının kendisi **kütüphanededir**; sizin projenize yalnız ince bir katman girer. Aşağıdaki beş dosyayı projenize olduğu gibi
ekleyin; ad alanı `OwnDaqIntegration`, isterseniz değiştirin. Aynı dosyalar repoda `samples\OwnDaqIntegration\` altında da var. Üç
ölçümün hepsi bu dosyalarla yapılır; ölçümler arasındaki fark ekrandaki seçim ve sonucu okuma biçimidir (bölüm 5–7).

**Kütüphanede (paketle gelir, kopyalamazsınız):**

| Ad alanı | Tip | Ne işe yarar |
|---|---|---|
| `AcousticMeasurements.Measurement.Acquisition` (Measurement.Core) | `IDaqTx`, `IDaqAi`, `IMeasurementDaq` | DAQ'ınızın ölçüme açılan yüzü; adaptörünüz bunları uygular (§4.1) |
| 〃 | `IRxSource`, `DaqRxSource`, `ExternalRxSource`, `IDigitalSensor`, `StreamingVoltageBuffer` | RX kaynağı: DAQ AI ya da sayısal sensör (§8) |
| 〃 | `TxSettings`, `TxRxAcquisition` | Gönder / al sırası ve zamanlaması |
| 〃 | `TxRxData` | Dışarıda alınmış TX ve RX dizileri; olay verisi olarak da kullanılır (§9) |
| `AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic` | `RvsMeasurementFlow`, `RvsFlowOptions`, `RvsFlowResult` | Ölçüm akışı: TX → gönder / al → analiz → kayıt → sonuç; yerine koyma sonucu (§4.8) |

Bu tipler yalnız C:\ReposNet48 tarafındadır; C:\Repos'taki kod ve TvrDashboard.App bunlardan etkilenmez.

**Sizin projenizde:**

| Dosya | Sizin değiştireceğiniz | İçerik |
|---|---|---|
| `SimulatedDaq.cs` | Hayır (gerçek DAQ'ta kullanılmaz) | Donanımsız deneme için `SimulatedDaq : IMeasurementDaq`. Kendi adaptörünüzü §4.1'deki gibi yazın. |
| `ProductAndLimits.cs` | **Evet**: kendi veri yapılarınızla değiştirin | Örnek ürün bilgisi, sınır tablosu, sonuç satırı, CSV yazıcı |
| `MeasurementRunner.cs` | Gerekirse | Kanal ayarları (`DaqChannels`); kütüphane akışını çağırır, ürün bilginizi kayda ekler, sonucu sizin satırlarınıza çevirip sınırlarınızı uygular |
| `MainForm.cs` | **Evet**: kendi formunuza taşıyın | Kontrolü gömme, "Ölçümü Başlat" olayı, arka planda ölçüm, sonuç yazma |
| `Program.cs` | Hayır | Uygulama girişi |

### 4.1 Kendi DAQ sürücünüzü bağlamak

`IMeasurementDaq` kütüphanededir (`using AcousticMeasurements.Measurement.Acquisition;`). Beş üyesi vardır; sürücünüzün karşılıkları:

| Üye | Sürücünüzde ne yapmalı |
|---|---|
| `StartAcquisition(ai, hız, aralık)` | AI görevini **sürekli** kipte başlat; örnekleri arka planda bir arabelleğe biriktir |
| `Generate(ao, örnekler, hız)` | AO görevine dalgayı **bir kez** (sonlu) yaz ve başlat; beklemeden dön |
| `WaitGenerationDone(zaman aşımı)` | AO bitene kadar bekle |
| `StopAcquisition()` | AI'yı durdur, biriken **tüm** örnekleri volt olarak döndür |
| `Model`, `SerialNumber` | Kayıtta görünür |

Örnek adaptör iskeleti. `MyDaqDriver` sizin sınıfınızdır; yöntem adlarını kendi sürücünüze göre değiştirin:

```csharp
using AcousticMeasurements.Measurement.Acquisition;

public sealed class MyDaqAdapter : IMeasurementDaq
{
    private readonly MyDaqDriver _drv;                 // SİZİN sürücünüz
    private readonly List<double> _ai = new List<double>();
    public MyDaqAdapter(MyDaqDriver drv)
    {
        _drv = drv;
        _drv.AiDataReady += block => { lock (_ai) _ai.AddRange(block); };   // AI volt blokları (bir kez abone olun)
    }

    public string Model => _drv.ModelName;
    public string SerialNumber => _drv.Serial;

    public void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts)
    {
        lock (_ai) _ai.Clear();
        _drv.ConfigureAi(aiChannel, sampleRateHz, -rangeVolts, rangeVolts, continuous: true);
        _drv.StartAi();
    }
    public void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz)
    {
        _drv.ConfigureAo(aoChannel, sampleRateHz, finiteSamples: samplesVolts.Length);
        _drv.WriteAo(samplesVolts);
        _drv.StartAo();
    }
    public void WaitGenerationDone(TimeSpan timeout) => _drv.WaitAoDone(timeout);
    public double[] StopAcquisition()
    {
        _drv.StopAi();
        lock (_ai) return _ai.ToArray();
    }
}
```

Sonra `MainForm`'da `_daq = new SimulatedDaq(...)` satırını `_daq = new MyDaqAdapter(myDriver)` yapın.

TX ve RX ayrı cihazlardaysa (ör. TX bir DAQ'ta, RX başka bir DAQ'ta ya da sayısal sensörde) `IMeasurementDaq` yerine `IDaqTx` ve `IRxSource` kullanılır (§8).

### 4.2 `SimulatedDaq.cs`

```csharp
using System;
using System.Threading;
using AcousticMeasurements.Measurement.Acquisition;   // IMeasurementDaq (kütüphanede)

namespace OwnDaqIntegration
{
    /// <summary>
    /// DONANIMSIZ DENEME için benzetim DAQ'ı: AI = AO × 10^(AcousticGainDb/20), DelaySec gecikmeli, + gürültü.
    /// Gerçek sürücünüz hazır olana kadar akışı uçtan uca denemek için kullanın; ölçümde KULLANMAYIN.
    ///
    /// Beklenen sonuç (frekanstan bağımsız kazanç verildiği için):
    ///   TVR (dB re 1 µPa·m/V) = AcousticGainDb − PA(dB) − RX zinciri(dB) − M_ref(f) + 20·log10(d)
    ///   RVS (dB re 1 V/µPa)   = AcousticGainDb − PA(dB) − RX zinciri(dB) − S(f)     + 20·log10(d)
    /// </summary>
    public sealed class SimulatedDaq : IMeasurementDaq
    {
        private double[] _ao = Array.Empty<double>();
        private double _aoRate, _aiRate;
        private DateTime _aiStart, _aoStart;
        private readonly Random _rnd = new Random(1);

        /// <summary>DAQ çıkışından DAQ girişine toplam kazanç (dB): PA + akustik yol + hidrofon + RX zinciri.</summary>
        public double AcousticGainDb { get; set; } = -40.0;

        /// <summary>Akustik gecikme (s) — d / c. Havuz / Konum mesafesiyle uyumlu verin (ör. 1 m / 1480 m/s).</summary>
        public double DelaySec { get; set; } = 1.0 / 1480.0;

        /// <summary>Gürültü (V rms).</summary>
        public double NoiseVrms { get; set; } = 1e-5;

        public string Model => "Benzetim DAQ";
        public string SerialNumber => "SIM-0001";

        public void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts)
        {
            _aiRate = sampleRateHz;
            _aiStart = DateTime.UtcNow;
        }

        public void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz)
        {
            _ao = samplesVolts ?? Array.Empty<double>();
            _aoRate = sampleRateHz;
            _aoStart = DateTime.UtcNow;
        }

        public void WaitGenerationDone(TimeSpan timeout)
        {
            double sec = _aoRate > 0 ? _ao.Length / _aoRate : 0;
            Thread.Sleep(TimeSpan.FromSeconds(Math.Min(sec, timeout.TotalSeconds)));
        }

        public double[] StopAcquisition()
        {
            double total = (DateTime.UtcNow - _aiStart).TotalSeconds;
            double aoOffset = (_aoStart - _aiStart).TotalSeconds + DelaySec;     // AO'nun AI kaydındaki başlangıcı + akustik gecikme
            int n = (int)(total * _aiRate);
            var x = new double[n];
            double g = Math.Pow(10, AcousticGainDb / 20.0);
            for (int i = 0; i < n; i++)
            {
                double u1 = 1.0 - _rnd.NextDouble(), u2 = _rnd.NextDouble();
                double noise = NoiseVrms * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
                double tAo = (i / _aiRate - aoOffset) * _aoRate;                  // AO örnek indeksi (kesirli)
                double s = 0;
                if (tAo >= 0 && tAo < _ao.Length - 1)
                {
                    int k = (int)tAo; double a = tAo - k;
                    s = _ao[k] * (1 - a) + _ao[k + 1] * a;
                }
                x[i] = g * s + noise;
            }
            return x;
        }
    }
}
```

### 4.3 `ProductAndLimits.cs`

Bu dosya **sizin** veri yapılarınızın yerini tutar. Ürün bilgisi kayda olduğu gibi (JSON) yazılır. Sınır tablosu ve sonuç satırı
kütüphaneden bağımsızdır; kendi veritabanınıza ya da raporunuza buradan aktarırsınız.

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OwnDaqIntegration
{
    /// <summary>
    /// SİZİN ürün / kullanıcı bilginiz (örnek). Kendi veri yapınızı kullanın; kayda yazmak için yalnız
    /// <see cref="MeasurementRunner"/>'a nesne olarak verilir (manifest "Dut" bloğu, JSON'a olduğu gibi).
    /// </summary>
    public sealed class ProductInfo
    {
        public string PartNumber { get; set; } = "";
        public string SerialNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public string Operator { get; set; } = "";
        public string WorkOrder { get; set; } = "";
    }

    /// <summary>Bir frekanstaki geçti/kaldı sınırı (dB). NaN = o yönde sınır yok.</summary>
    public sealed class LimitRow
    {
        public LimitRow() { }
        public LimitRow(double frequencyHz, double minDb, double maxDb) { FrequencyHz = frequencyHz; MinDb = minDb; MaxDb = maxDb; }
        public double FrequencyHz { get; set; }
        public double MinDb { get; set; } = double.NaN;
        public double MaxDb { get; set; } = double.NaN;
    }

    /// <summary>
    /// SİZİN geçti/kaldı tablonuz (örnek). Kütüphane limit bilmez; ölçülen değerleri (dB) siz karşılaştırırsınız.
    /// Frekans eşleme: ±%0,1 (en az 1 Hz). Tabloda olmayan frekans "sınırsız" sayılır.
    /// </summary>
    public sealed class LimitTable
    {
        public string Name { get; set; } = "";
        public List<LimitRow> Rows { get; } = new List<LimitRow>();

        public LimitRow? Find(double frequencyHz)
        {
            double tol = Math.Max(1.0, Math.Abs(frequencyHz) * 1e-3);
            return Rows.Where(r => Math.Abs(r.FrequencyHz - frequencyHz) <= tol)
                       .OrderBy(r => Math.Abs(r.FrequencyHz - frequencyHz)).FirstOrDefault();
        }

        /// <summary>null = sınır yok · true = geçti · false = kaldı (geçersiz nokta da kaldı sayılır).</summary>
        public bool? Check(double frequencyHz, double valueDb, bool valid)
        {
            var r = Find(frequencyHz);
            if (r == null) return null;
            if (!valid || double.IsNaN(valueDb)) return false;
            if (!double.IsNaN(r.MinDb) && valueDb < r.MinDb) return false;
            if (!double.IsNaN(r.MaxDb) && valueDb > r.MaxDb) return false;
            return true;
        }
    }

    /// <summary>Bir frekansın sonucu — SİZİN sonuç tablonuza / veritabanınıza yazacağınız satır.</summary>
    public sealed class PointResult
    {
        public double FrequencyHz { get; set; }

        /// <summary>TVR (dB re 1 µPa·m/V), RVS (dB re 1 V/µPa) ya da yerine koymada seviye L (dB) / sonuçta M_test.</summary>
        public double ValueDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }

        /// <summary>Geçersizse neden (ör. "Pulse bulunamadı", reçete kalite kuralı).</summary>
        public string Reason { get; set; } = "";

        /// <summary>"Ölçüm" (yeniden ölçün) ya da "Yöntem" (başka reçeteyle yeniden analiz edilebilir); geçerliyse boş.</summary>
        public string FaultSource { get; set; } = "";

        /// <summary>Yerine koymada test koşusunun M_test ön izlemesi (dB re 1 V/µPa); diğerlerinde NaN.</summary>
        public double PreviewDb { get; set; } = double.NaN;

        public double LimitMinDb { get; set; } = double.NaN;
        public double LimitMaxDb { get; set; } = double.NaN;

        /// <summary>null = sınır yok.</summary>
        public bool? Pass { get; set; }
    }

    /// <summary>Bir ölçümün (koşunun) sonucu.</summary>
    public sealed class MeasurementOutcome
    {
        /// <summary>"TVR" · "RVS — bilinen projektör" · "RVS — yerine koyma (referans)" · "… (test)" · "… sonuç".</summary>
        public string What { get; set; } = "";
        public string Unit { get; set; } = "";

        /// <summary>Koşu klasörü (Workbench "Kayıtlar" / Offline Analysis açar). Yerine koyma sonucunda test koşusu.</summary>
        public string RunFolder { get; set; } = "";

        /// <summary>Analiz yöntemi: "default/matched-filter" ya da reçete "Id@Sürüm".</summary>
        public string MethodKey { get; set; } = "";

        public List<PointResult> Points { get; } = new List<PointResult>();
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Yerine koymada sıradaki adım ("✓ Referans ölçümü kaydedildi. ŞİMDİ: …").</summary>
        public string? NextStep { get; set; }

        /// <summary>Yerine koyma sonucunda yazılan kalibrasyon dosyası.</summary>
        public string? CalibrationFile { get; set; }

        /// <summary>null = sınır uygulanmadı · true = tümü geçti · false = en az bir nokta kaldı.</summary>
        public bool? Passed => Points.Any(p => p.Pass.HasValue) ? Points.Where(p => p.Pass.HasValue).All(p => p.Pass == true) : (bool?)null;

        public int ValidCount => Points.Count(p => p.IsValid);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{What} · {ValidCount}/{Points.Count} geçerli · yöntem {MethodKey}" +
                          (Passed.HasValue ? (Passed.Value ? " · GEÇTİ" : " · KALDI") : ""));
            if (!string.IsNullOrEmpty(RunFolder)) sb.AppendLine("Koşu: " + RunFolder);
            foreach (var p in Points)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,9:0.###} kHz  {1}{2}{3}",
                    p.FrequencyHz / 1000.0,
                    p.IsValid ? p.ValueDb.ToString("0.00", CultureInfo.InvariantCulture) + " " + Unit : "HATALI (" + p.FaultSource + "): " + p.Reason,
                    double.IsNaN(p.PreviewDb) ? "" : string.Format(CultureInfo.InvariantCulture, "  · M_test ön izleme {0:0.00} dB", p.PreviewDb),
                    p.Pass.HasValue ? (p.Pass.Value ? "  [GEÇTİ]" : "  [KALDI]") : ""));
            foreach (var w in Warnings) sb.AppendLine("Uyarı: " + w);
            if (NextStep != null) sb.AppendLine(NextStep);
            if (CalibrationFile != null) sb.AppendLine("Kalibrasyon dosyası: " + CalibrationFile);
            return sb.ToString();
        }
    }

    /// <summary>Örnek: sonucu KENDİ biçiminizde yazma (burada CSV). Veritabanı, rapor vb. aynı yerden beslenir.</summary>
    public static class ResultCsv
    {
        public static void Append(string path, ProductInfo product, MeasurementOutcome o)
        {
            bool header = !File.Exists(path);
            using var w = new StreamWriter(path, append: true, new UTF8Encoding(true));
            if (header) w.WriteLine("Zaman;ParçaNo;SeriNo;Ölçüm;FrekansHz;DeğerDb;Birim;Geçerli;Neden;Min;Max;Sonuç;Koşu");
            string F(double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);
            foreach (var p in o.Points)
                w.WriteLine(string.Join(";", DateTime.Now.ToString("s", CultureInfo.InvariantCulture), product.PartNumber, product.SerialNumber,
                    o.What, F(p.FrequencyHz), F(p.ValueDb), o.Unit, p.IsValid ? "1" : "0", p.Reason.Replace(';', ','),
                    F(p.LimitMinDb), F(p.LimitMaxDb), p.Pass.HasValue ? (p.Pass.Value ? "GEÇTİ" : "KALDI") : "", o.RunFolder));
        }
    }
}
```

### 4.4 `MeasurementRunner.cs`

Değiştirmeniz gerekmez. Üç ölçümün ortak akışı burada; ayrıntılı açıklama bölüm 4.7'de.

```csharp
using System;
using System.Collections.Generic;
using System.Threading;
using AcousticMeasurements.Measurement.Acquisition;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace OwnDaqIntegration
{
    /// <summary>Kanal ve zamanlama ayarları (sizin donanımınıza göre).</summary>
    public sealed class DaqChannels
    {
        public string AoChannel { get; set; } = "ao0";
        public string AiChannel { get; set; } = "ai0";

        /// <summary>AI örnekleme hızı (Hz). 0 = AO ile aynı. Farklı olabilir; analiz AI hızını kullanır.</summary>
        public double AiSampleRateHz { get; set; }

        /// <summary>AI aralığı (±V). Analiz kırpılan pulse'ları "HATALI (Ölçüm)" sayar.</summary>
        public double AiRangeVolts { get; set; } = 10.0;

        /// <summary>AO'dan önce sessiz ön kayıt (s) — gürültü tabanı için gerekir (10–50 ms).</summary>
        public double PreRecordSec { get; set; } = 0.05;

        /// <summary>Son pulse'un varışından sonra ek kayıt payı (s).</summary>
        public double TailMarginSec { get; set; } = 0.02;
    }

    /// <summary>
    /// SİZİN uygulamanızla kütüphane arasındaki ince katman. Ölçüm akışının kendisi kütüphanededir
    /// (<see cref="RvsMeasurementFlow"/>: TX → gönder / al → analiz → kayıt → sonuç); bu sınıf yalnız
    ///   • DAQ'ınızı ve kanallarınızı akışa verir,
    ///   • ürün bilginizi kayda ekler ("Dut" bloğu),
    ///   • sonucu SİZİN satır yapınıza çevirir ve SİZİN sınırlarınızı uygular.
    /// Ölçüm türünü / yöntemi kontrol belirler (ctx.Kind, ctx.Comparison); bu sınıf üçünde de aynıdır.
    /// UI iş parçacığı DIŞINDA çağrılabilir (ctx bir anlık görüntüdür).
    /// </summary>
    public static class MeasurementRunner
    {
        public static MeasurementOutcome Run(RvsCalibrationContext ctx, IMeasurementDaq daq, DaqChannels channels,
                                             ProductInfo? product = null, LimitTable? limits = null,
                                             Action<string>? log = null, CancellationToken ct = default)
        {
            if (daq == null) throw new ArgumentNullException(nameof(daq));
            channels ??= new DaqChannels();

            // TX ve RX aynı DAQ'ta: RX kaynağı = DAQ AI (kontrolde DigitalRxSensor = false).
            var rx = new DaqRxSource(daq, channels.AiChannel, channels.AiSampleRateHz, channels.AiRangeVolts);
            var options = new RvsFlowOptions
            {
                Tx = new TxSettings
                {
                    AoChannel = channels.AoChannel,
                    PreRecordSec = channels.PreRecordSec,
                    TailMarginSec = channels.TailMarginSec
                },
                Log = log,
                Extra = new Dictionary<string, object?>
                {
                    ["Dut"] = product,                    // SİZİN ürün bilginiz (manifest'e JSON olarak)
                    ["Limits"] = limits?.Name
                }
            };

            RvsFlowResult r = RvsMeasurementFlow.Run(ctx, daq, rx, options, ct);

            // Sınırlar: yerine koymada koşu satırları L'dir; sınır SONUCA (M_test) uygulanır → FinishSubstitution.
            return ToOutcome(r, r.IsLevel ? null : limits);
        }

        /// <summary>
        /// Yerine koyma SONUCU: oturumun referans koşusu + seçilen test koşusu → M_test(f).
        /// İsteğe bağlı: sınırlar M_test'e uygulanır, sonuç hidrofon kalibrasyon dosyası olarak yazılır.
        /// </summary>
        /// <param name="testIndex">Oturumdaki test koşusu sırası; &lt; 0 = sonuncusu.</param>
        /// <param name="exportFolder">null = dosya yazılmaz. Örn. SubstitutionExport.DefaultFolder(control.CalibrationRootFolder).</param>
        /// <param name="partNumber">Dosya adındaki MS-PE parça numarası (yalnız rakam). Kısa ad ve seri no test etiketinden ("D70 SN777").</param>
        public static MeasurementOutcome FinishSubstitution(RvsCalibrationContext ctx, int testIndex = -1, LimitTable? limits = null,
                                                            RvsUncertaintyInputs? uncertainty = null,
                                                            string? exportFolder = null, string? partNumber = null)
        {
            var r = RvsMeasurementFlow.FinishSubstitution(ctx, new RvsSubstitutionOptions
            {
                TestIndex = testIndex,
                Uncertainty = uncertainty,
                ExportFolder = exportFolder,
                PartNumber = partNumber
            });
            return ToOutcome(r, limits);
        }

        /// <summary>Kütüphanenin sonucunu SİZİN satır yapınıza çevirir.</summary>
        private static MeasurementOutcome ToOutcome(RvsFlowResult r, LimitTable? limits)
        {
            var o = new MeasurementOutcome
            {
                What = r.What,
                Unit = r.Unit,
                RunFolder = r.RunFolder ?? "",
                MethodKey = r.MethodKey ?? "",
                NextStep = r.NextStep,
                CalibrationFile = r.CalibrationFile
            };
            foreach (var p in r.Points)
            {
                var pr = new PointResult
                {
                    FrequencyHz = p.FrequencyHz,
                    ValueDb = p.ValueDb,
                    IsValid = p.IsValid,
                    Reason = p.Reason,
                    FaultSource = p.FaultSource,
                    PreviewDb = p.PreviewDb
                };
                if (limits != null) ApplyLimit(pr, limits);
                o.Points.Add(pr);
            }
            o.Warnings.AddRange(r.Warnings);
            if (r.Evaluation != null) o.Warnings.Add("Test Ayarları: " + r.Evaluation.Summary);
            return o;
        }

        private static void ApplyLimit(PointResult p, LimitTable limits)
        {
            var row = limits.Find(p.FrequencyHz);
            if (row == null) return;
            p.LimitMinDb = row.MinDb;
            p.LimitMaxDb = row.MaxDb;
            p.Pass = limits.Check(p.FrequencyHz, p.ValueDb, p.IsValid);
        }
    }
}
```

### 4.5 `MainForm.cs`

Kontrolü kendi formunuza gömmenin örneği: üstte kontrol, altta sizin alanlarınız. **"Ölçümü Başlat ▶"** kontrolün kendi düğmesidir;
bilgi tamsa `MeasurementRequested` olayı gelir ve ölçüm arka planda yapılır. `_daq` satırını kendi adaptörünüzle değiştirin.

```csharp
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Acquisition;   // IMeasurementDaq
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace OwnDaqIntegration
{
    /// <summary>
    /// Kontrolü kendi yazılımınıza gömme örneği. Üstte kontrol (kalibrasyon, sinyal, havuz, hazır olma, "Ölçümü Başlat ▶"),
    /// altta SİZİN bölümünüz: ürün bilgisi, sonuç metni ve yerine koyma sonucu düğmesi.
    /// </summary>
    public sealed class MainForm : Form
    {
        // ── 1) Kontrol ──────────────────────────────────────────────────────
        private readonly ReferenceCalibrationMeasurementControl _measurement = new ReferenceCalibrationMeasurementControl
        {
            Dock = DockStyle.Fill,
            StateKey = "uretim-istasyonu-1",                       // ayarlar bu anahtarla %AppData%'da saklanır
            CalibrationRootFolder = "",                             // kalibrasyon kök klasörünüz (boş = son seçilen; ör. @"D:\KalibrasyonDosyalari")
            RunRoot = "",                                           // boş = %AppData%\PulseSweep (Workbench "Kayıtlar" ile ortak)
            DaqMaxOutputVp = 10.0,                                  // DAQ'ınızın AO sınırı (Vp)
            ConfirmWarningsBeforeStart = true
        };

        // ── 2) SİZİN DAQ'ınız ───────────────────────────────────────────────
        //    Gerçek sürücünüzün adaptörünü verin: new MyNiDaqAdapter(...) gibi. SimulatedDaq yalnız donanımsız deneme içindir.
        private readonly IMeasurementDaq _daq = new SimulatedDaq { AcousticGainDb = -40, DelaySec = 1.0 / 1480.0 };
        private readonly DaqChannels _channels = new DaqChannels { AoChannel = "ao0", AiChannel = "ai0", AiRangeVolts = 10 };

        // ── 3) SİZİN alanlarınız ────────────────────────────────────────────
        private readonly TextBox _partNo = new TextBox { Width = 110, Text = "70001" };
        private readonly TextBox _serial = new TextBox { Width = 110, Text = "777" };
        private readonly TextBox _model = new TextBox { Width = 110, Text = "D70" };
        private readonly TextBox _operator = new TextBox { Width = 110, Text = Environment.UserName };
        private readonly Button _substitutionResult = new Button { Text = "Yerine koyma sonucu + dosya", AutoSize = true };
        private readonly Button _cancel = new Button { Text = "İptal", AutoSize = true, Enabled = false };
        private readonly TextBox _output = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
            Font = new Font(FontFamily.GenericMonospace, 9f)
        };
        private CancellationTokenSource? _cts;
        private readonly string _csvPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "olcum-sonuclari.csv");

        public MainForm()
        {
            Text = "Akustik ölçüm istasyonu";
            Size = new Size(1400, 950);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            void Field(string caption, Control c)
            {
                bar.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(9, 7, 3, 3) });
                bar.Controls.Add(c);
            }
            Field("Parça no:", _partNo);
            Field("Model:", _model);
            Field("Seri no:", _serial);
            Field("Operatör:", _operator);
            bar.Controls.Add(_substitutionResult);
            bar.Controls.Add(_cancel);

            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            bottom.Controls.Add(bar, 0, 0);
            bottom.Controls.Add(_output, 0, 1);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 650 };
            split.Panel1.Controls.Add(_measurement);
            split.Panel2.Controls.Add(bottom);
            Controls.Add(split);

            // Kontrolün "Ölçümü Başlat ▶" düğmesi: bilgi tamsa (hazır / uyarılarla hazır) bu olay gelir.
            _measurement.MeasurementRequested += OnMeasurementRequested;
            _measurement.LogMessage += (s, e) => { /* kendi log sisteminize: e.Entry.Level, e.Entry.Source, e.Entry.Message */ };
            _substitutionResult.Click += (s, e) => FinishSubstitution();
            _cancel.Click += (s, e) => _cts?.Cancel();
            foreach (var t in new[] { _serial, _model }) t.TextChanged += (s, e) => SyncTestLabel();
            _measurement.MethodChanged += (s, e) => { SyncTestLabel(); UpdateButtons(); };
            Load += (s, e) => { SyncTestLabel(); UpdateButtons(); };   // kontrol OnLoad'da kendini başlatır (Start)
        }

        private ProductInfo ReadProduct() => new ProductInfo
        {
            PartNumber = _partNo.Text.Trim(),
            SerialNumber = _serial.Text.Trim(),
            Description = _model.Text.Trim(),
            Operator = _operator.Text.Trim()
        };

        /// <summary>Yerine koymada test hidrofonunun etiketi SİZİN ürün alanlarınızdan ("D70 SN777"). Yerine Koyma sekmesinden de girilebilir.</summary>
        private void SyncTestLabel()
        {
            var s = _measurement.Substitution;                       // Start'tan önce null
            if (s == null || !_measurement.IsSubstitution) return;
            string label = $"{_model.Text.Trim()} SN{_serial.Text.Trim()}".Trim();
            if (s.TestLabel != label) s.TestLabel = label;
        }

        private void UpdateButtons() => _substitutionResult.Enabled = _measurement.IsSubstitution && _cts == null;

        // ═══════════════════════════════════════════════════════════════════
        //  Ölçüm (TVR · RVS bilinen projektör · RVS yerine koyma — üçü de buradan)
        // ═══════════════════════════════════════════════════════════════════

        private async void OnMeasurementRequested(object? sender, MeasurementRequestedEventArgs e)
        {
            if (_cts != null) return;                                // ölçüm sürüyor
            var ctx = e.Context;                                     // UI iş parçacığında alınmış anlık görüntü
            var product = ReadProduct();
            var limits = LimitsFor(ctx);
            _cts = new CancellationTokenSource();
            _measurement.Enabled = false; _cancel.Enabled = true; UpdateButtons();
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName} · {product.Description} SN{product.SerialNumber}");
            try
            {
                var token = _cts.Token;
                MeasurementOutcome o = await Task.Run(() => MeasurementRunner.Run(ctx, _daq, _channels, product, limits, Write, token));
                Write(o.ToText());
                ResultCsv.Append(_csvPath, product, o);              // SİZİN sonuç kaydınız
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose(); _cts = null;
                _measurement.Enabled = true; _cancel.Enabled = false; UpdateButtons();
            }
        }

        /// <summary>Yerine koyma: oturumun referansı + SON test koşusu → M_test, sınırlar, kalibrasyon dosyası.</summary>
        private void FinishSubstitution()
        {
            try
            {
                var ctx = _measurement.GetContext();
                string folder = SubstitutionExport.DefaultFolder(_measurement.CalibrationRootFolder);
                var o = MeasurementRunner.FinishSubstitution(ctx, testIndex: -1, limits: LimitsFor(ctx, forSubstitutionResult: true),
                                                             exportFolder: Directory.Exists(folder) ? folder : null,
                                                             partNumber: _partNo.Text.Trim());
                Write(o.ToText());
                ResultCsv.Append(_csvPath, ReadProduct(), o);
                if (o.CalibrationFile != null) _measurement.CalibrationBrowser.Rescan();   // yeni dosya listede görünsün
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// SİZİN geçti/kaldı tablonuz. ÖRNEK: Signal Editor frekansları için geniş bantlar — kendi veritabanınızdan doldurun.
        /// Yerine koymada koşu satırları seviye (L) olduğundan sınır yalnız SONUCA (M_test) uygulanır.
        /// </summary>
        private static LimitTable? LimitsFor(RvsCalibrationContext ctx, bool forSubstitutionResult = false)
        {
            if (ctx.IsSubstitution && !forSubstitutionResult) return null;
            var t = new LimitTable { Name = "ÖRNEK sınırlar — kendi tablonuzla değiştirin" };
            foreach (double f in ctx.Segments.Select(s => s.Frequency).Distinct())
                t.Rows.Add(ctx.Kind == AcousticMeasurementKind.Tvr
                    ? new LimitRow(f, 100.0, 200.0)      // TVR dB re 1 µPa·m/V
                    : new LimitRow(f, -230.0, -150.0));  // RVS dB re 1 V/µPa
            return t;
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            _output.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
```

### 4.6 `Program.cs`

```csharp
using System;
using System.Windows.Forms;

namespace OwnDaqIntegration
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
```

### 4.7 Kod ne yapıyor: adım adım

`MeasurementRunner.Run(ctx, daq, channels, product, limits)` kütüphanenin `RvsMeasurementFlow.Run`'ını çağırır; akış üç ölçümde aynıdır:

| Adım | Kod (kütüphane) | Açıklama |
|---|---|---|
| 0 | `ctx.DigitalRx == rx.IsDigital`, `ctx.CanMeasure` | Kontrolün `DigitalRxSensor` ayarı RX kaynağıyla uyuşmalı (DAQ AI → false). Hazır olma listesinde eksik ya da hata varsa ölçüm başlamaz; neden `ctx.Validation.ToText()`'te. |
| 1 | `ctx.TxPackage.Samples`, `.SampleRate` | DAQ çıkış gerilimi (= güç amfisi girişi), volt. `GetContext()` anında **dondurulmuştur**: ekranda sonradan değişiklik yapılsa bile elinizdeki dalga, DAQ / PA sınırlarıyla denetlenmiş dalgadır. |
| 2 | `TxRxAcquisition.Acquire(...)` | AI başlar → sessiz ön kayıt (`PreRecordSec`, 50 ms) → AO yazılır → AO biter → son pulse'un varışı (d/c) + `TailMarginSec` (20 ms) beklenir → AI durur. Hata ya da iptalde AI durdurulur. Sonuç bir `RxCapture`. |
| 3 | `ctx.ToMeasurementSetup()` | Ölçüm türü, pulse planı, kalibrasyonlar (bilinen taraf, PA, Filtre / Ön Amfi), mesafe, ses hızı, yankısız süre ve reçete kontrolden gelir. `DigitalRxSensor = false` iken RX zinciri kazancı = Filtre / Ön Amfi kalibrasyonu. |
| 3 | `RxMeasurement.Check` / `Analyze` | Önce eksikler denetlenir, sonra analiz yapılır. Analiz C:\Repos'un `PulseAnalyzerFactory` analizörleriyle aynı matematiktir; reçete seçiliyse `RecipePulseAnalyzer` kullanılır. |
| 4 | `ctx.CreateRunRequest` + `ctx.Save` | C:\Repos biçiminde koşu klasörü yazılır. `RvsFlowOptions.Extra["Dut"]` ürün bilginizi manifest'e JSON olarak koyar. Yerine koymada `Save` koşuyu oturuma bağlar. |
| 5 | `run.Rows` → `RvsFlowResult.Points` | `results.json`'daki satırların aynısı (Workbench tablosu). `ValueDb` ölçülen değerdir, `IsValid` "OK" mi, `FaultSource` "Ölçüm" ya da "Yöntem". |
| 6 | `MeasurementRunner.ToOutcome` (sizin) | Sonuç sizin `MeasurementOutcome` / `PointResult` yapınıza çevrilir, sınırlarınız uygulanır. |

Geçersiz noktalarda `FaultSource`'un iki değeri vardır:

- **"Ölçüm"**: pulse bulunamadı, kırpıldı ya da SNR düşük. Yeniden **ölçmek** gerekir.
- **"Yöntem"**: reçetenin kalite kuralı ya da reçetesizde "PW > yankısız süre". Kayıt sağlamdır; başka bir reçeteyle **yeniden analiz**
  edilebilir (bölüm 11).

**İş parçacığı:** `GetContext()` UI iş parçacığında çağrılır; `MeasurementRequested` olayı zaten UI'dadır. `MeasurementRunner.Run`
(dolayısıyla `RvsMeasurementFlow.Run`)
arka planda (`Task.Run`) çalışabilir. Yerine koyma oturumunun değişikliklerini kontrol kendisi UI'ya aktarır.

### 4.8 Kütüphanedeki akış: `RvsMeasurementFlow` ve `TxRxAcquisition`

Bu kodu kopyalamazsınız; paketle gelir. Akışın tam olarak ne yaptığını görmeniz ve hata ararken izleyebilmeniz için burada.
Kaynak: `src\AcousticMeasurements.WinForms.ReferenceCalibrationRvs\Logic\RvsMeasurementFlow.cs` ve
`src\AcousticMeasurements.Measurement.Core\Acquisition\TxRxAcquisition.cs`.

**Çağırma biçimleri:**

| Durum | Çağrı |
|---|---|
| TX ve RX aynı DAQ'ta | `RvsMeasurementFlow.Run(ctx, daq, "ai0")` ya da `Run(ctx, daq, new DaqRxSource(daq, "ai0", 0, 10), options)` |
| TX DAQ'ta, RX sayısal sensörde | `RvsMeasurementFlow.Run(ctx, tx, new ExternalRxSource(sensor), options)` (§8) |
| Gönder / al dışarıda yapıldı, elinizde diziler var | `RvsMeasurementFlow.Run(ctx, txVolts, rxVolts, rxFs, rxGainDb, rxFullScale)` ya da `Run(ctx, TxRxData)` (§9) |
| Yerine koyma sonucu | `RvsMeasurementFlow.FinishSubstitution(ctx, new RvsSubstitutionOptions { ExportFolder = …, PartNumber = … })` |

**`RvsFlowOptions`:**

| Özellik | Varsayılan | Ne işe yarar |
|---|---|---|
| `Tx` | `new TxSettings()`: `ao0`, ön kayıt 50 ms, son pay 20 ms | AO kanalı ve zamanlama |
| `Log` | null | İlerleme satırları (arka plan iş parçacığından çağrılır) |
| `Extra` | null | Manifest'e eklenecek bloklar, ör. `["Dut"] = ürün bilginiz` |
| `DeviceModel`, `DeviceSerialNumber` | TX / RX'ten | Kayıttaki cihaz adı. TX ve RX aynı DAQ ise tek ad, değilse "TX + RX". |
| `ConfigureSetup` | null | Analizden hemen önce kurulumu değiştirmek için (ör. frekansa bağlı sensör kazancı, §8.4) |
| `TxCheck`, `TxToleranceDb` | `Strict`, 0,1 dB | Yalnız dış dizilerle: gönderilen TX kontrolün dalgasıyla aynı mı (§9.4) |

`TxRxAcquisition.cs` (Measurement.Core):

```csharp
using System;
using System.Globalization;
using System.Threading;

namespace AcousticMeasurements.Measurement.Acquisition
{
    /// <summary>TX kanalı ve gönder / al zamanlaması.</summary>
    public sealed class TxSettings
    {
        /// <summary>AO kanalı (sürücünüzün adlandırması: "ao0", "Dev1/ao0" …).</summary>
        public string AoChannel { get; set; } = "ao0";

        /// <summary>TX'ten ÖNCE RX'in sessiz kaydettiği süre (s). Gürültü tabanı için gerekir (10–50 ms).</summary>
        public double PreRecordSec { get; set; } = 0.05;

        /// <summary>Son pulse'un varışından (d/c) SONRA ek kayıt payı (s).</summary>
        public double TailMarginSec { get; set; } = 0.02;

        /// <summary>Gönderimin bitmesi için TX süresine eklenen bekleme sınırı (s).</summary>
        public double GenerationTimeoutMarginSec { get; set; } = 5.0;
    }

    /// <summary>
    /// Gönder / al sırası — donanımdan ve ölçüm türünden bağımsız:
    ///
    ///   (a) rx.Start                     RX ÖNCE başlar
    ///   (b) PreRecordSec bekle           sessiz ön kayıt: gürültü tabanı
    ///   (c) tx.Generate → WaitGenerationDone
    ///   (d) d/c + TailMarginSec bekle    son pulse hidrofona varsın
    ///   (e) rx.Stop                      RX SONRA durur → RxCapture
    ///
    /// TX ile RX arasında ortak saat / tetik GEREKMEZ. Hata ya da iptalde RX durdurulur (açık kalmaz).
    /// </summary>
    public static class TxRxAcquisition
    {
        /// <param name="txSamplesVolts">TX dalgası (VOLT, DAQ çıkışı).</param>
        /// <param name="txSampleRateHz">TX örnekleme hızı.</param>
        /// <param name="acousticDelaySec">Projektörden hidrofona yayılma süresi d / c.</param>
        public static RxCapture Acquire(IDaqTx tx, IRxSource rx, double[] txSamplesVolts, double txSampleRateHz,
                                        double acousticDelaySec, TxSettings? settings = null,
                                        Action<string>? log = null, CancellationToken ct = default)
        {
            if (tx == null) throw new ArgumentNullException(nameof(tx));
            if (rx == null) throw new ArgumentNullException(nameof(rx));
            if (txSamplesVolts == null || txSamplesVolts.Length == 0) throw new ArgumentException("TX dalgası boş.", nameof(txSamplesVolts));
            if (!(txSampleRateHz > 0)) throw new ArgumentOutOfRangeException(nameof(txSampleRateHz), "TX örnekleme hızı > 0 olmalı.");
            settings ??= new TxSettings();

            double txSec = txSamplesVolts.Length / txSampleRateHz;
            double pre = Math.Max(0, settings.PreRecordSec);
            double post = Math.Max(0, acousticDelaySec + settings.TailMarginSec);

            rx.Start(new RxStartInfo { ExpectedDurationSec = pre + txSec + post, TxSampleRateHz = txSampleRateHz });   // (a)
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(pre));                                                            // (b)
                ct.ThrowIfCancellationRequested();
                tx.Generate(settings.AoChannel, txSamplesVolts, txSampleRateHz);                                    // (c)
                tx.WaitGenerationDone(TimeSpan.FromSeconds(txSec + Math.Max(0, settings.GenerationTimeoutMarginSec)));
                Thread.Sleep(TimeSpan.FromSeconds(post));                                                           // (d)
            }
            catch
            {
                try { rx.Stop(); } catch { /* asıl hata gösterilsin */ }
                throw;
            }
            RxCapture capture = rx.Stop();                                                                          // (e)
            ct.ThrowIfCancellationRequested();

            log?.Invoke(string.Format(CultureInfo.InvariantCulture,
                "Alındı: {0} örnek · {1:0} Sa/s · {2:0.000} s (TX {3:0.000} s) · RX kazancı {4:0.0} dB · {5}",
                capture.Samples.Length, capture.SampleRateHz,
                capture.SampleRateHz > 0 ? capture.Samples.Length / capture.SampleRateHz : 0,
                txSec, capture.InputGainDb, capture.SensorName));
            return capture;
        }
    }
}
```

`RvsMeasurementFlow.cs` (ReferenceCalibrationRvs; seçenek ve sonuç tipleri kısaltıldı):

```csharp
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Acquisition;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Rvs.Methods;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// Ölçüm akışı — TVR · RVS bilinen projektör · RVS yerine koyma; RX DAQ AI'dan da sayısal sensörden de gelse AYNI:
    ///
    ///   1. TX dalgası   ctx.TxPackage — kontrolün doğruladığı, dondurulmuş dalga (VOLT, DAQ çıkışı)
    ///   2. Gönder / al  TxRxAcquisition.Acquire: rx.Start → tx.Generate → bekle → rx.Stop  (ortak saat GEREKMEZ)
    ///   3. Analiz       ctx.ToMeasurementSetup() + RxMeasurement.Analyze (reçete seçiliyse reçeteyle)
    ///   4. Kayıt        ctx.Save — koşu klasörü …_DAQ-… / …_DIG-… (Workbench "Kayıtlar", Offline Analysis);
    ///                   yerine koymada koşu oturuma bağlanır; Test Ayarları doluysa geçti/kaldı + test-result.json
    ///   5. Sonuç        frekans başına değer (TVR / RVS / yerine koymada L)
    ///
    /// Ölçüm türünü ve yöntemi KONTROL belirler (ctx.Kind, ctx.Comparison); bu sınıf türden bağımsızdır.
    /// Üç giriş biçimi:
    ///   Run(ctx, IDaqTx, IRxSource)      gönder / al akış yapar (TX DAQ AO; RX sayısal sensör ya da DAQ AI)
    ///   Run(ctx, IMeasurementDaq, "ai0") gönder / al akış yapar (TX ve RX aynı DAQ)
    ///   Run(ctx, tx[], rx[], fs) / Run(ctx, TxRxData)
    ///                                    gönder / al DIŞARIDA yapıldı; akış TX'i denetler, adım 3–5'i yapar
    /// UI iş parçacığı DIŞINDA çağrılabilir: ctx bir anlık görüntüdür.
    /// </summary>
    public static class RvsMeasurementFlow
    {
        /// <summary>TX DAQ AO'dan, RX <paramref name="rx"/>'ten (sayısal sensör ya da DAQ AI).</summary>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, IDaqTx tx, IRxSource rx,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (tx == null) throw new ArgumentNullException(nameof(tx));
            if (rx == null) throw new ArgumentNullException(nameof(rx));
            options ??= new RvsFlowOptions();
            var tset = options.Tx ?? new TxSettings();
            var log = options.Log;

            // Kontrolün ayarı ile RX kaynağı uyuşmalı: hazır olma listesi ve RX zinciri kazancı buna göre kuruldu.
            if (ctx.DigitalRx != rx.IsDigital)
                throw new InvalidOperationException(rx.IsDigital
                    ? "RX sayısal sensör ama kontrolde DigitalRxSensor = false. Özellikler penceresinde DigitalRxSensor'ı açın."
                    : "RX DAQ AI ama kontrolde DigitalRxSensor = true. DigitalRxSensor'ı kapatın.");
            if (!ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());

            // ── 1. TX dalgası ─────────────────────────────────────────────
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası üretilemedi (Signal Editor / RVS Tx Vp).");

            // ── 2. Gönder / al ─────────────────────────────────────────────
            double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;
            double d = ctx.TxRxDistanceM > 0 ? ctx.TxRxDistanceM : 1.0;
            RxCapture capture = TxRxAcquisition.Acquire(tx, rx, pkg.Samples, pkg.SampleRate, d / c, tset, log, ct);

            // ── 3–5. Analiz · kayıt · sonuç ───────────────────────────────
            bool sameDevice = rx is DaqRxSource dr && ReferenceEquals(dr.Daq, tx);
            var device = new RunDevice
            {
                Model = options.DeviceModel ?? (sameDevice ? tx.Model : tx.Model + " (TX) + " + rx.Name + " (RX)"),
                SerialNumber = options.DeviceSerialNumber ?? (sameDevice ? tx.SerialNumber : tx.SerialNumber + " / " + rx.SerialNumber),
                TxChannel = tset.AoChannel,
                RxChannel = rx is DaqRxSource dch ? dch.Channel : rx.Name
            };
            return AnalyzeAndSave(ctx, capture, device, options, new List<string>());
        }

        /// <summary>TX ve RX aynı DAQ'ta (AO + AI). <paramref name="aiSampleRateHz"/> 0 = TX ile aynı.</summary>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, IMeasurementDaq daq, string aiChannel = "ai0",
                                        double aiSampleRateHz = 0, double aiRangeVolts = 10.0,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
        {
            if (daq == null) throw new ArgumentNullException(nameof(daq));
            return Run(ctx, daq, new DaqRxSource(daq, aiChannel, aiSampleRateHz, aiRangeVolts), options, ct);
        }

        /// <summary>
        /// Gönderme ve alma DIŞARIDA yapıldı; elinizde TX ve RX dizileri var (ör. sürücünüzün olayından).
        /// Akış yalnız adım 3–5'i yapar: TX denetimi → analiz → kayıt → sonuç. Kural: RX kaydı TX'ten ÖNCE başlamış, son
        /// pulse'un varışından SONRA durmuş olmalı; arada kesintisiz.
        /// </summary>
        /// <param name="tx">Gönderilen TX, VOLT (DAQ çıkışı = PA girişi). ctx.TxPackage ile karşılaştırılır; null = denetlenmez.</param>
        /// <param name="rx">RX kaydı, VOLT.</param>
        /// <param name="rxSampleRateHz">RX cihazının GERÇEK örnekleme hızı.</param>
        /// <param name="rxInputGainDb">Hidrofon çıkışı → <paramref name="rx"/> kazancı (dB); yalnız DigitalRxSensor = true iken kullanılır.</param>
        /// <param name="rxFullScaleVolts">RX tam ölçeği (V tepe), kırpma denetimi; null = denetlenmez.</param>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, double[]? tx, double[] rx, double rxSampleRateHz,
                                        double rxInputGainDb = 0, double? rxFullScaleVolts = null,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
            => Run(ctx, new TxRxData(tx, rx, rxSampleRateHz, rxInputGainDb, rxFullScaleVolts), options, ct);

        /// <summary>
        /// <see cref="Run(RvsCalibrationContext, double[], double[], double, double, double?, RvsFlowOptions?, CancellationToken)"/>
        /// ile aynı; veri <see cref="TxRxData"/> olarak (ör. doğrudan bir <c>EventHandler&lt;TxRxData&gt;</c> olayından).
        /// </summary>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, TxRxData data,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (data == null) throw new ArgumentNullException(nameof(data));
            options ??= new RvsFlowOptions();
            if (!ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası üretilemedi (Signal Editor / RVS Tx Vp).");
            ct.ThrowIfCancellationRequested();

            // ── TX denetimi: sonuç ctx'teki sürüş gerilimiyle hesaplanır → gönderilen dalga onunla aynı olmalı.
            var pre = new List<string>();
            string? txProblem = data.Tx == null || data.Tx.Length == 0
                ? null
                : CompareTx(pkg.Samples, pkg.SampleRate, data.Tx, data.TxSampleRateHz > 0 ? data.TxSampleRateHz : pkg.SampleRate, options.TxToleranceDb);
            if (data.Tx == null || data.Tx.Length == 0)
            {
                if (options.TxCheck != TxCheckMode.Off) pre.Add("TX dizisi verilmedi; gönderilen dalganın kontroldeki dalgayla aynı olduğu denetlenmedi.");
            }
            else if (txProblem != null)
            {
                if (options.TxCheck == TxCheckMode.Strict)
                    throw new InvalidOperationException("Gönderilen TX, kontrolün TX dalgasıyla uyuşmuyor: " + txProblem +
                        " Sonuç kontroldeki sürüş gerilimiyle hesaplanacağı için ölçüm kaydedilmedi. (Bilerek farklıysa RvsFlowOptions.TxCheck = Warn.)");
                if (options.TxCheck == TxCheckMode.Warn) pre.Add("Gönderilen TX kontrolün dalgasından farklı: " + txProblem);
            }
            else options.Log?.Invoke("TX denetimi: gönderilen dalga kontroldeki dalgayla aynı.");

            // ── RX → RxCapture
            RxCapture capture = data.ToCapture();
            options.Log?.Invoke(string.Format(CultureInfo.InvariantCulture,
                "Dış veri: RX {0} örnek · {1:0} Sa/s · {2:0.000} s · RX kazancı {3:0.0} dB · {4}",
                capture.Samples.Length, capture.SampleRateHz, capture.Samples.Length / capture.SampleRateHz, capture.InputGainDb, capture.SensorName));
            if (!ctx.DigitalRx && data.RxInputGainDb != 0)
                pre.Add("RxInputGainDb verildi ama kontrolde DigitalRxSensor = false: RX kazancı Filtre / Ön Amfi kalibrasyonundan alındı, RxInputGainDb kullanılmadı.");

            var device = new RunDevice
            {
                Model = options.DeviceModel ?? (data.SourceName ?? "Dış kaynak"),
                SerialNumber = options.DeviceSerialNumber ?? (data.SerialNumber ?? ""),
                TxChannel = options.Tx?.AoChannel ?? "",
                RxChannel = data.SourceName ?? ""
            };
            return AnalyzeAndSave(ctx, capture, device, options, pre);
        }

        // null = aynı; değilse nedeni.
        private static string? CompareTx(double[] expected, double expectedRate, double[] actual, double actualRate, double toleranceDb)
        {
            if (Math.Abs(actualRate - expectedRate) > 1e-6 * expectedRate)
                return string.Format(CultureInfo.InvariantCulture, "örnekleme hızı {0:0} Sa/s, beklenen {1:0} Sa/s.", actualRate, expectedRate);
            double pe = PeakAbs(expected, expected.Length), pa = PeakAbs(actual, actual.Length);
            if (!(pe > 0)) return null;
            if (!(pa > 0)) return "gönderilen TX sıfır.";
            double ddb = 20 * Math.Log10(pa / pe);
            if (Math.Abs(ddb) > toleranceDb)
                return string.Format(CultureInfo.InvariantCulture, "tepe genlik {0:0.###} V, beklenen {1:0.###} V ({2:+0.00;-0.00} dB).", pa, pe, ddb);
            // Biçim: ortak bölüm örnek örnek; fazlası sessiz olmalı (dalga sonuna eklenen sıfırlar kabul).
            int n = Math.Min(expected.Length, actual.Length);
            double maxDiff = 0;
            for (int i = 0; i < n; i++) maxDiff = Math.Max(maxDiff, Math.Abs(actual[i] - expected[i]));
            if (maxDiff > 0.02 * pe)
                return string.Format(CultureInfo.InvariantCulture, "dalga biçimi farklı (en büyük fark tepenin %{0:0.#}'i).", 100 * maxDiff / pe);
            double[] longer = actual.Length > expected.Length ? actual : expected;
            for (int i = n; i < longer.Length; i++)
                if (Math.Abs(longer[i]) > 0.01 * pe)
                    return string.Format(CultureInfo.InvariantCulture, "uzunluk farklı ({0} örnek, beklenen {1}) ve fazla kısım sessiz değil.", actual.Length, expected.Length);
            return null;
        }

        private static double PeakAbs(double[] a, int n)
        {
            double m = 0;
            for (int i = 0; i < n; i++) { double v = Math.Abs(a[i]); if (v > m) m = v; }
            return m;
        }

        /// <summary>Kayıttaki cihaz bilgisi.</summary>
        private sealed class RunDevice
        {
            public string Model = "";
            public string SerialNumber = "";
            public string TxChannel = "";
            public string RxChannel = "";
        }

        // Adım 3–5: üç Run biçiminin ortak sonu (RX kaydı elde; nereden geldiği önemsiz).
        private static RvsFlowResult AnalyzeAndSave(RvsCalibrationContext ctx, RxCapture capture, RunDevice device,
                                                    RvsFlowOptions options, List<string> preWarnings)
        {
            var log = options.Log;
            // ── 3. Analiz ─────────────────────────────────────────────────
            // ctx.DigitalRx = true  → RX zinciri = RxCapture.InputGainDb (Filtre / Ön Amfi zincire GİRMEZ)
            // ctx.DigitalRx = false → RX zinciri = Filtre / Ön Amfi kalibrasyonu (seçilmemişse 20 dB varsayılır)
            var setup = ctx.ToMeasurementSetup();
            options.ConfigureSetup?.Invoke(setup);                       // ör. frekansa bağlı sensör kazancı: setup.Calibrations.RxChain
            var problems = RxMeasurement.Check(setup, capture);
            if (problems.Count > 0) throw new InvalidOperationException("Analiz yapılamaz: " + string.Join(" ", problems));
            var result = RxMeasurement.Analyze(setup, capture);
            log?.Invoke($"Analiz: {result.ValidCount}/{result.Points.Count} geçerli · {result.MethodKey}");
            foreach (var lp in result.Located.Where(l => !l.Found))
                log?.Invoke($"  pulse {lp.SlotIndex} ({lp.FrequencyHz:0} Hz) bulunamadı: {lp.Problem}");

            // ── 4. Kayıt ──────────────────────────────────────────────────
            var req = ctx.CreateRunRequest(setup, result, capture, ctx.Acquisition);   // Daq → …_DAQ-… · DigitalSensor → …_DIG-…
            req.DeviceModel = device.Model;
            req.DeviceSerialNumber = device.SerialNumber;
            req.TxChannel = device.TxChannel;
            req.RxChannel = device.RxChannel;
            req.FinishedAt = DateTime.Now;
            if (options.Extra != null && options.Extra.Count > 0)
                req.Extra = new Dictionary<string, object?>(options.Extra);   // manifest'e JSON olarak (ör. "Dut" = ürün bilginiz)
            var run = ctx.Save(req);                                          // yerine koymada oturuma bağlanır (rol Referans → Test)
            log?.Invoke("Koşu kaydedildi: " + run.Folder);

            // ── 5. Sonuç ──────────────────────────────────────────────────
            bool substitution = ctx.Comparison is { IsComparison: true };
            var o = new RvsFlowResult
            {
                Kind = ctx.Kind,
                IsLevel = substitution,
                RunFolder = run.Folder,
                MethodKey = result.MethodKey,
                NextStep = run.SubstitutionMessage,
                Evaluation = run.TestEvaluation,
                Capture = capture,
                What = ctx.Kind == AcousticMeasurementKind.Tvr ? "TVR"
                     : !substitution ? "RVS — bilinen projektör"
                     : "RVS — yerine koyma (" + ctx.Comparison!.RoleText.ToLowerInvariant() + " koşusu)",
                Unit = ctx.Kind == AcousticMeasurementKind.Tvr ? RvsFlowResult.UnitTvr
                     : substitution ? RvsFlowResult.UnitLevel : RvsFlowResult.UnitRvs
            };
            o.Warnings.AddRange(preWarnings);
            o.Warnings.AddRange(result.Warnings);
            // run.Rows = results.json satırları (Workbench tablosuyla aynı). LevelDb:
            //   TVR → TVR · RVS bilinen projektör → RVS · yerine koyma → L (oran seviyesi; RVS DEĞİL)
            foreach (var r in run.Rows)
            {
                bool ok = r.Quality == "OK";
                o.Points.Add(new RvsFlowPoint
                {
                    FrequencyHz = r.FrequencyHz,
                    ValueDb = r.LevelDb,
                    IsValid = ok,
                    Reason = ok ? "" : r.QualityReason ?? "",
                    FaultSource = ok ? "" : r.FaultSource ?? "",
                    PreviewDb = r.PreviewSensitivityDb
                });
            }
            return o;
        }

        /// <summary>
        /// Yerine koyma SONUCU: oturumun referans koşusu + test koşusu → M_test(f) = M_ref + (L_test − L_ref).
        /// Koşular sayısal sensörle alındıysa her koşunun kendi InputGainDb'si kayıttan okunur.
        /// İsteğe bağlı: Test Ayarları kriteriyle geçti/kaldı (test-result.json) ve hidrofon kalibrasyon dosyası.
        /// </summary>
        public static RvsFlowResult FinishSubstitution(RvsCalibrationContext ctx, RvsSubstitutionOptions? options = null)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            options ??= new RvsSubstitutionOptions();
            SubstitutionResult sr = ctx.ComputeSubstitution(options.TestIndex, null, options.Uncertainty);

            var o = new RvsFlowResult
            {
                Kind = AcousticMeasurementKind.Rvs,
                What = "RVS — yerine koyma sonucu (" + sr.TestLabel + ")",
                Unit = RvsFlowResult.UnitRvs,
                RunFolder = sr.Test.Folder,
                MethodKey = sr.Calibration.MethodKey,
                Substitution = sr
            };
            foreach (var p in sr.Points)
                o.Points.Add(new RvsFlowPoint
                {
                    FrequencyHz = p.FrequencyHz,
                    ValueDb = p.SensitivityDb,          // M_test (dB re 1 V/µPa)
                    IsValid = p.IsValid,
                    Reason = string.Join("; ", p.Reasons)
                });
            o.Warnings.AddRange(sr.Warnings);
            o.Warnings.AddRange(sr.Notes);

            if (options.ExportFolder != null && sr.ValidCount > 0)
            {
                var info = SubstitutionExport.CreateInfo(sr);      // tarih, su sıcaklığı, mesafe, referans dosyası, kısa ad / SN
                if (!string.IsNullOrWhiteSpace(options.PartNumber)) info.PartNumber = options.PartNumber!;
                var file = SubstitutionExport.Write(sr, info, options.ExportFolder, overwrite: true);
                o.CalibrationFile = file.Path;
                if (!file.IsWellFormed) o.Warnings.Add("Dosya adı Calibration Library kuralına uymuyor: " + string.Join("; ", file.Problems));
            }

            if (options.Evaluate)
            {
                try
                {
                    var ev = ctx.EvaluateSubstitution(sr);                  // Test Ayarları kriteri
                    o.Evaluation = ev;
                    if (options.WriteTestResult) ctx.WriteSubstitutionTestResult(sr, o.CalibrationFile, ev);
                }
                catch (Exception ex) { o.Warnings.Add("Geçti/kaldı değerlendirmesi yapılamadı: " + ex.Message); }
            }
            return o;
        }
    }
}
```

---

## 5. TVR ölçümü

TVR'de projektör ölçülür; bilinen taraf **referans hidrofondur**.

```
TVR(f) = 20·log10( p · d / V_sürüş )        dB re 1 µPa·m/V
  p        = V_hyd / M_ref(f)                (µPa)   — referans hidrofonun kalibrasyonu
  V_hyd    = U_ölçülen / G_RX(f)             (V)     — Filtre / Ön Amfi kazancı çıkarılır
  V_sürüş  = U_komut · G_PA(f)               (V)     — TX dalgası × güç amfisi kalibrasyonu
  d        = Havuz / Konum TX–RX mesafesi    (m); sonuç 1 m'ye normalize
```

### 5.1 Ekranda

| Yer | Seçim |
|---|---|
| Başlık | **Ölçüm: TVR**, Yöntem: "Referans hidrofon ile (doğrudan)" |
| Kalibrasyon ▸ **RX Referans Hidrofon** | Referans hidrofonun dosyası. **Zorunlu**, sonucu belirler. |
| Kalibrasyon ▸ Güç Amfisi | PA kalibrasyonu; seçilmezse 40 dB varsayılır (uyarı) |
| Kalibrasyon ▸ Filtre / Ön Amfi | RX zinciri; doğrudan bağlantıda 0 dB sabit |
| Kalibrasyon ▸ TX Projektör | Yalnız **Calculated Tx** kullanılıyorsa, ölçülen projektörün **yaklaşık** TVR eğrisi (veri sayfası ya da önceki kalibrasyon). Yalnız sürüş genliğini hesaplamak için kullanılır, sonuca girmez (`TVR_DRIVE_ESTIMATE`). |
| Havuz / Konum | TX = ölçülen projektör, RX = referans hidrofon (etiketler kendiliğinden böyle yazılır) |

### 5.2 Kod

Bölüm 4'teki kod olduğu gibi çalışır. Ölçüm türünü koddan sabitlemek isterseniz, `MainForm` kurucusuna şunu ekleyin:

```csharp
_measurement.Kind = AcousticMeasurementKind.Tvr;   // AcousticMeasurements.Measurement
_measurement.ShowKindSelector = false;              // operatör değiştiremesin
```

Sonuç: `o.Points[i].ValueDb` TVR'dir (dB re 1 µPa·m/V), `o.Unit` = `RvsFlowResult.UnitTvr`. Sınırlar doğrudan bu değere
uygulanır.

### 5.3 En kısa hali (yardımcı sınıf olmadan)

Ürün bilgisi ve sınır gerekmiyorsa `MeasurementRunner` olmadan, doğrudan kütüphaneyle:

```csharp
using AcousticMeasurements.Measurement.Acquisition;              // IMeasurementDaq
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic; // RvsMeasurementFlow

var ctx = _measurement.GetContext();                              // UI iş parçacığında
var r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, myDaq, "ai0"));   // myDaq: SİZİN IMeasurementDaq adaptörünüz
Console.Write(r.ToText());                                        // frekans, değer, OK / HATALI, kayıt klasörü
```

Akışın içini adım adım görmek isterseniz, aynı iş kütüphane olmadan şöyle yapılır (`RvsMeasurementFlow` bunun hata denetimli
hâlidir, §4.8):

```csharp
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Runs;

var ctx = _measurement.GetContext();                       // UI iş parçacığında
if (!ctx.CanMeasure) { MessageBox.Show(ctx.Validation.ToText()); return; }

double[] ao = ctx.TxPackage!.Samples;                      // volt
double fs = ctx.TxPackage.SampleRate;

myDaq.StartAcquisition("ai0", fs, 10);                     // ÖNCE AI
Thread.Sleep(50);
myDaq.Generate("ao0", ao, fs);
myDaq.WaitGenerationDone(TimeSpan.FromSeconds(10));
Thread.Sleep(TimeSpan.FromSeconds(ctx.TxRxDistanceM / 1480.0 + 0.02));
double[] ai = myDaq.StopAcquisition();

var capture = new RxCapture { Samples = ai, SampleRateHz = fs, FullScaleVolts = 10 };
var setup = ctx.ToMeasurementSetup(digitalRx: false);
var result = RxMeasurement.Analyze(setup, capture);
var run = ctx.SaveRun(setup, result, capture, RunAcquisition.Daq);   // Workbench / Offline için

foreach (var r in run.Rows)
    Console.WriteLine($"{r.FrequencyHz,8:F0} Hz  {(r.Quality == "OK" ? $"{r.LevelDb:F2} dB" : "HATALI: " + r.QualityReason)}");
```

---

## 6. RVS ölçümü: bilinen projektör

Hidrofon ölçülür; bilinen taraf **projektördür**.

```
RVS(f) = 20·log10( V_hyd / p )              dB re 1 V/µPa
  p      = S(f) · V_sürüş / d               (µPa)   — projektörün kalibrasyonu (dB re 1 µPa·m/V)
  V_hyd  = U_ölçülen / G_RX(f)
  V_sürüş= U_komut · G_PA(f)
```

### 6.1 Ekranda

| Yer | Seçim |
|---|---|
| Başlık | **Ölçüm: RVS**, **Yöntem: Bilinen projektör** |
| Kalibrasyon ▸ **TX Projektör** | Projektörün dosyası. **Zorunlu**, sonucu belirler. |
| Kalibrasyon ▸ RX Referans Hidrofon | Gerekmez (bilgi) |
| Güç Amfisi, Filtre / Ön Amfi | TVR'deki gibi |
| Havuz / Konum | TX = referans projektör, RX = ölçülen hidrofon |

### 6.2 Kod

Kod bölüm 4'teki ile aynıdır. Yöntemi koddan sabitlemek için:

```csharp
_measurement.Kind = AcousticMeasurementKind.Rvs;
_measurement.Method = RvsCalibrationMethod.KnownProjector;   // AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
_measurement.ShowMethodSelector = false;
```

Sonuç: `o.Points[i].ValueDb` RVS'dir (dB re 1 V/µPa), `o.Unit` = `RvsFlowResult.UnitRvs`.

---

## 7. RVS ölçümü: referans hidrofonla karşılaştırma (yerine koyma, IEC 60565-1)

> Yöntemin IEC 60565-1:2020'ye göre doğrulaması, örnek hesap ve literatür: [Yerine-Koyma-IEC-60565-1.md](Yerine-Koyma-IEC-60565-1.md).

Projektör kalibrasyonu **gerekmez**. Önce kalibre referans hidrofon, sonra test hidrofonu **aynı yerde** ölçülür:

```
L      = 20·log10( U_uç / V_sürüş ) + ΔL_yük        her frekansta pulse'ların medyanı
U_uç   = U_ölçülen / G_RX                             her koşu kendi kazancıyla
ΔL_yük = 20·log10( (C_h + C_kablo + C_giriş) / C_h )  yalnız pasif hidrofonda
M_test = M_ref + ( L_test − L_ref )                   dB re 1 V/µPa
```

Seviye V_sürüş'e oranlandığından PA ya da genlik iki koşuda farklı olsa da sonuç etkilenmez. Projektörün S(f) eğrisi, mesafe ve
emilim aynı konumda iki koşuda eşit olduğundan sadeleşir.

### 7.1 Ekranda

| Yer | Seçim |
|---|---|
| Başlık | **Ölçüm: RVS**, **Yöntem: Referans hidrofon ile karşılaştırma (yerine koyma)**. Başlıkta **Adım** ve **Yerine Koyma** sekmesi belirir. |
| Kalibrasyon ▸ **RVS Karşılaştırma Referansı** | Referans hidrofonun dosyası (ör. D140H). Referans adımında **zorunlu**; M_ref buradan okunur. |
| Kalibrasyon ▸ TX Projektör | Gerekmez. Yüklüyse satırlarda bilgi amaçlı RVS de görünür. |
| Güç Amfisi, Filtre / Ön Amfi | Her koşu kendi kazancıyla hesaplanır; referans ve testte farklıysa bilgi kalemi çıkar (`SUB_RX_GAIN_DIFF`) |
| Yerine Koyma ▸ Test hidrofonu | **Etiket** (ör. "D70 SN777"), test adımında zorunlu. Pasifse C_h (nF), ek kablo (m × pF/m), giriş kapasitansı (pF). |
| Yerine Koyma ▸ Referans hidrofon | Etiket (boş = dosya adından), dahili preamp'lı ise "Dahili preamp'lı" |
| Havuz / Konum | İki koşuda **aynı** kalmalı. Mesafe 10 mm'den fazla değişirse `SUB_POSITION` uyarısı çıkar, sonuçta tüm noktalar HATALI olur. |

### 7.2 Akış ve kod

| Sıra | Operatör | Kod | Sonuç |
|---|---|---|---|
| 1 | Referans hidrofonu takar, "Ölçümü Başlat ▶" | `MeasurementRunner.Run(...)` (bölüm 4, değişiklik yok) | `o.What` = "… (referans koşusu)", `o.NextStep` = "✓ Referans ölçümü kaydedildi. ŞİMDİ: …". **Adım kendiliğinden Test'e geçer.** |
| 2 | Referansı çıkarır, test hidrofonunu **aynı yere ve yöne** takar, seri noyu girer, "Ölçümü Başlat ▶" | Aynı | `o.Points[i].PreviewDb` = M_test ön izlemesi |
| 2' | (İsteğe bağlı) başka bir test hidrofonu | Aynı | Her biri oturuma eklenir |
| 3 | "Yerine koyma sonucu + dosya" | `MeasurementRunner.FinishSubstitution(ctx, -1, limits, …, exportFolder, partNumber)` | `o.Points[i].ValueDb` = **M_test**, sınırlar uygulanır, kalibrasyon dosyası yazılır |

Dikkat edilecekler:

- Yerine koyma koşularında satır değeri (`ValueDb`) **L**'dir, RVS **değildir**. Projektör yüklü değilse analiz birim projektörle (S = 1)
  yapılır; `result.Points[i].ValueDb` bu yüzden anlamsızdır (ör. −50 dB). Sonuç M_test'tir ve `FinishSubstitution` /
  `ComputeSubstitution` verir. Bu nedenle örnek kod sınırları koşulara değil, sonuca uygular (`LimitsFor(ctx, forSubstitutionResult: true)`).
- **Test etiketi:** `MainForm.SyncTestLabel()` etiketi sizin ürün alanlarınızdan kurar ("D70 SN777"). Etiket dosya adına da girer:
  kısa ad "D70", seri no "777". Seri no dosya adı kuralı gereği **yalnız rakam** olmalıdır.
- **Pasif hidrofon yüklemesi** koddan da verilebilir:

```csharp
var s = _measurement.Substitution!;
s.TestLoading.Type = AcousticMeasurements.Rvs.Methods.HydrophoneElectricalType.Passive;
s.TestLoading.HydrophoneCapacitanceNf = 5.0;     // C_h (nF), sertifika ya da LCR
s.TestLoading.ExtraCableLengthM = 10.0;          // sertifikadaki kablonun ötesine eklenen
s.TestLoading.CablePicoFaradPerMeter = 100.0;    // RG-58 ≈ 100
s.TestLoading.InputCapacitancePf = 100.0;        // preamp / DAQ girişi
s.NotifyChanged();                               // kaydet + hazır olma yenilensin  → +1,73 dB
```

- **Belirsizlik:** `FinishSubstitution(..., uncertainty: new RvsUncertaintyInputs { ReferenceCalibrationExpandedDb = 1.0, PositioningStdDb = 0.2 })`.
  Tekrar pulse'larından gelen Tip A bileşeni kendiliğinden eklenir; Tip B bileşenlerini siz verirsiniz. Genişletilmiş belirsizlik
  (k = 2) `SubstitutionResult.Points[i].Uncertainty.ExpandedDb`'dir ve dosyaya `U` olarak yazılır.
- **Ekrandan da yapılabilir:** Yerine Koyma sekmesindeki "Sonucu hesapla / dışa aktar…" penceresi aynı hesabı tablo, belirsizlik
  girdileri ve dosya alanlarıyla gösterir.
- **Oturum** `StateKey` ile saklanır; uygulama kapanıp açılınca kaldığı adımdan devam eder. "Yeni oturum" rolü Referans'a döndürür.
  Daha önce kaydedilmiş koşular "Referans koşusu seç…" / "Test koşusu ekle…" ile sonradan eşleştirilebilir.

### 7.3 Kontrol olmadan (yalnız kayıtlı koşulardan)

İki koşu klasörünüz ve referans hidrofonun kalibrasyon dosyası varsa sonuç doğrudan hesaplanabilir. Eski TVR ya da bilinen-projektör
RVS koşuları da referans olabilir:

```csharp
using AcousticMeasurements.Calibration;          // TabulatedHydrophoneSensitivity
using AcousticMeasurements.Contracts;            // ExtrapolationPolicy
using AcousticMeasurements.Measurement.Substitution;

string refFile = @"D:\KalibrasyonDosyalari\SensorKalibrasyonDosyalari\HidrofonKalibrasyonDosyalari\D140H_MS-PE-61347_SN50412_CalDate20250918_DueDate20270918.json";
var mRef = TabulatedHydrophoneSensitivity.FromJson(refFile, ExtrapolationPolicy.NaN, "kHz");

var sr = SubstitutionCalculator.Compute(
    referenceRunFolder: @"C:\Users\ben\AppData\Roaming\PulseSweep\20261206_101500_DAQ-RVS",
    testRunFolder:      @"C:\Users\ben\AppData\Roaming\PulseSweep\20261206_103000_DAQ-RVS",
    referenceHydrophone: mRef,
    referenceHydrophoneSource: Path.GetFileName(refFile),
    testLabel: "D70 SN777");

foreach (var p in sr.Points)
    Console.WriteLine($"{p.FrequencyHz,8:F0} Hz  {(p.IsValid ? $"{p.SensitivityDb:F2} dB re 1 V/µPa" : "HATALI: " + string.Join("; ", p.Reasons))}");

var info = SubstitutionExport.CreateInfo(sr);    // tarih, su sıcaklığı, mesafe, referans dosyası, kısa ad / SN
info.PartNumber = "70001";                       // MS-PE parça no (rakam)
var file = SubstitutionExport.Write(sr, info, @"D:\KalibrasyonDosyalari\SensorKalibrasyonDosyalari\HidrofonKalibrasyonDosyalari");
Console.WriteLine(file.Path);                    // D70_MS-PE-70001_SN777_CalDate20261206_DueDate20281206.json
```

> `ConstantGain` adlı bir sınıf hem `AcousticMeasurements.Calibration`'da hem `AcousticMeasurements.Measurement`'ta vardır. İki
> `using` aynı dosyadaysa CS0104 hatası alırsınız; birini tam adla yazın.

---

## 8. TX DAQ'tan, RX sayısal sensörden (Ethernet, FTDI …)

Bu bölüm şu kurulum içindir:

- **TX** sizin DAQ'ınızın analog çıkışından (AO) gider: güç amfisi, oradan projektör.
- **RX**, hidrofona bağlı bir **sayısal sensörden** gelir: Ethernet, FTDI, USB … Sensör sürücünüz alınan veriyi **volt olarak `double[]`** verir.

Bölüm 4'teki örnekte TX ile RX'i aynı DAQ yapıyordu. Burada iki ayrı cihaz var ve **aralarında ortak saat ya da tetik yok**. Kütüphane buna göre çalışır: her pulse, bilinen pulse planı kullanılarak RX kaydının **içinden** bulunur. Sensörün DAQ'tan önce başlaması ve son pulse'tan sonra durması yeterlidir. Sensörün örnekleme hızı DAQ'ınkinden farklı olabilir; saatler arasındaki küçük kayma (ppm) da izlenir.

Akışın kendisi ve RX kaynakları **kütüphanededir** (`RvsMeasurementFlow`, `IRxSource`, `ExternalRxSource` …; §4.8). Sizin yazacağınız yalnız iki adaptördür: DAQ'ınızın AO'su için `IDaqTx`, sensörünüz için `IDigitalSensor`. Örnek uygulama depoda `samples/DaqTxSayisalRx` projesinde; kodu bu bölümde de var.

```mermaid
flowchart LR
    subgraph Kontrol["ReferenceCalibrationMeasurementControl (forma bırakılır)"]
      K1["Kalibrasyon · Signal Editor · Havuz/Konum<br/>DigitalRxSensor = true"] --> K2{{"Ölçümü Başlat ▶"}}
    end
    K2 -- "MeasurementRequested(ctx)" --> F
    subgraph F["RvsMeasurementFlow.Run (kütüphane)"]
      direction TB
      F1["1 · ctx.TxPackage.Samples<br/>TX dalgası, volt"] --> F2["2 · rx.Start → tx.Generate → bekle → rx.Stop"]
      F2 --> F3["3 · RxMeasurement.Analyze(ctx.ToMeasurementSetup(), capture)"]
      F3 --> F4["4 · ctx.Save(ctx.CreateRunRequest(…, ctx.Acquisition))<br/>…_DIG-TVR / …_DIG-RVS"]
      F4 --> F5["5 · run.Rows → sonuç"]
    end
    DAQ["IDaqTx (sizin adaptörünüz)<br/>DAQ AO"] -. "volt" .-> F2
    SEN["ExternalRxSource (kütüphane)<br/>← IDigitalSensor (sizin adaptörünüz): double[] volt"] -. "RxCapture" .-> F2
```

### 8.1 Ne değişir

| | Bölüm 4: TX ve RX aynı DAQ'ta | Bu bölüm: TX DAQ'ta, RX sayısal sensörde |
|---|---|---|
| Kontrolde | `DigitalRxSensor = false` (varsayılan) | **`DigitalRxSensor = true`** |
| RX zinciri kazancı | Filtre / Ön Amfi kalibrasyonu (seçilmezse 20 dB varsayılır) | **`RxCapture.InputGainDb`**: sensörün iç kazancı. Filtre / Ön Amfi zincire girmez. |
| Hazır olma listesi, `CAL_FILTER` | Seçilmemişse uyarı verir | **Bilgi**: "RX sayısal sensörden: Filtre / Ön Amfi kullanılmaz" |
| `ctx.ToMeasurementSetup()` | Analog zincir | Sayısal zincir; kontrolün ayarından gelir |
| Kayıt (`ctx.Acquisition`) | `RunAcquisition.Daq` → `…_DAQ-TVR` | `RunAcquisition.DigitalSensor` → **`…_DIG-TVR`**, `…_DIG-RVS` |
| Örnekleme | AI hızı | Sensörün kendi hızı (DAQ'tan farklı olabilir) |
| Mesafe | Havuz / Konum geometrisinden | Aynı. Ortak zaman tabanı olmadığı için uçuş süresinden (TOF) bağımsız bir mesafe ölçülemez; geometri doğru girilmeli. |

Üç ölçüm (TVR, RVS bilinen projektör, RVS yerine koyma) **aynı akış koduyla** yapılır. Hangisinin yapılacağını kontrolün **Ölçüm** ve **Yöntem** seçicileri belirler; farklar ekrandaki hazırlıktadır (§8.5–8.7).

### 8.2 Kontrolü forma koymak (sürükle-bırak)

1. Paketi projenize ekleyin (§1.1): `AcousticMeasurements.WinForms.Controls` **26.12.6.8** ya da sonrası. `DigitalRxSensor` özelliği bu sürümle geldi.
2. Formu tasarımcıda açın. **Araç kutusu (Toolbox) ▸ ReferenceCalibrationMeasurementControl**'ü forma sürükleyip bırakın.
3. Özellikler (Properties) penceresinde şu ayarları yapın:

   | Özellik | Değer | Neden |
   |---|---|---|
   | **`DigitalRxSensor`** (kategori Ölçüm) | **True** | RX sayısal sensörden |
   | `Dock` | Fill | — |
   | `StateKey` | ör. `dig-rx-istasyon-1` | Ekran ayarları bu anahtarla saklanır |
   | `DaqMaxOutputVp` | DAQ AO sınırınız | TX dalgası buna göre denetlenir |
   | `ConfirmWarningsBeforeStart` | True | Uyarı varken başlatmadan önce sorar |

4. Olaylar (Events, şimşek simgesi) sekmesinde **`MeasurementRequested`** olayına çift tıklayın. Ölçüm kodu bu olayda çalışır (§8.3, `MainForm.cs`).

Tasarımcı bu ayarları `MainForm.Designer.cs`'e yazar. İlgili kısım şöyle görünür:

```csharp
referenceCalibrationMeasurementControl1 = new AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl();
// …
referenceCalibrationMeasurementControl1.Dock = System.Windows.Forms.DockStyle.Fill;
referenceCalibrationMeasurementControl1.StateKey = "dig-rx-istasyon-1";
referenceCalibrationMeasurementControl1.DigitalRxSensor = true;               // ★ RX sayısal sensörden
referenceCalibrationMeasurementControl1.DaqMaxOutputVp = 10D;
referenceCalibrationMeasurementControl1.ConfirmWarningsBeforeStart = true;
```

Örnekte bütün tasarımcı dosyası var: `samples/DaqTxSayisalRx/MainForm.Designer.cs`.

### 8.3 Kod

**Kütüphanede (paketle gelir):**

| Tip | Ad alanı | Ne işe yarar |
|---|---|---|
| `IDaqTx`, `TxSettings` | `AcousticMeasurements.Measurement.Acquisition` | DAQ AO'nun ölçüme açılan yüzü; AO kanalı ve zamanlama |
| `IRxSource`, `IDigitalSensor`, `ExternalRxSource`, `StreamingVoltageBuffer` | 〃 | Sayısal sensörü RX kaynağı yapar (§8.4) |
| `IDaqAi`, `DaqRxSource` | 〃 | RX'i DAQ AI'dan almak için (aynı akış, `DigitalRxSensor = false`) |
| `RvsMeasurementFlow`, `RvsFlowOptions`, `RvsFlowResult` | `AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic` | Ölçüm akışı ve yerine koyma sonucu; kaynak kodu §4.8'de |

**Sizin projenizde** (`samples/DaqTxSayisalRx`):

| Dosya | İçinde |
|---|---|
| `MainForm.cs` | Sizin form kodunuz: donanımı bağlar, `MeasurementRequested`'te ölçümü yürütür |
| `MainForm.Designer.cs` | Tasarımcının yazdığı dosya (§8.2) |
| `Simulation.cs` | `SimulatedWater`, `SimulatedDaqTx`, `SimulatedSensor`: donanımsız deneme. Gerçek donanımda kullanılmaz. |
| *(sizin)* `MyDaqTx.cs`, `MySensorAdapter.cs` | Gerçek donanımda: `IDaqTx` ve `IDigitalSensor` adaptörleriniz (aşağıda ve §8.4) |

#### `IDaqTx` adaptörü (sizin)

```csharp
using AcousticMeasurements.Measurement.Acquisition;

public sealed class MyDaqTx : IDaqTx
{
    private readonly MyDaqDriver _drv;                     // SİZİN sürücünüz
    public MyDaqTx(MyDaqDriver drv) { _drv = drv; }

    public string Model => _drv.ModelName;                 // kayıtta görünür
    public string SerialNumber => _drv.Serial;

    public void Generate(string ao, double[] volts, double rate)
    {
        _drv.ConfigureAo(ao, rate, finiteSamples: volts.Length);   // sonlu üretim, volt
        _drv.WriteAo(volts);
        _drv.StartAo();                                    // beklemeden dön
    }
    public void WaitGenerationDone(TimeSpan timeout) => _drv.WaitAoDone(timeout);
}
```

#### Kütüphanedeki RX kaynakları (`Measurement.Core/Acquisition/RxSources.cs`)

Bunu kopyalamazsınız; `ExternalRxSource`'un sensör verisini nasıl `RxCapture`'a koyduğunu görmeniz için burada. Her kaynak sonunda
kütüphanenin tek veri sözleşmesini üretir: `RxCapture` ([Sayisal-Sensor-Sozlesmesi.md](Sayisal-Sensor-Sozlesmesi.md)).

```csharp
using System;
using System.Collections.Generic;

namespace AcousticMeasurements.Measurement.Acquisition
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  RX KAYNAĞI — ölçüm akışı RX'in nereden geldiğini bilmez; yalnız IRxSource'u görür.
    //
    //    IRxSource ─┬─ ExternalRxSource : sayısal sensör (Ethernet, FTDI, USB …) → dışarıdan double[] VOLT
    //               └─ DaqRxSource      : DAQ analog girişi (AI)
    //
    //  İkisi de sonunda tek veri sözleşmesini üretir: RxCapture.
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary><see cref="IRxSource.Start"/>'a verilen bilgi.</summary>
    public sealed class RxStartInfo
    {
        /// <summary>Beklenen toplam kayıt süresi (s): ön kayıt + TX + akustik gecikme + pay. Arabellek boyutu için ipucu.</summary>
        public double ExpectedDurationSec { get; init; }

        /// <summary>TX dalgasının örnekleme hızı (Hz). RX hızı verilmemiş DAQ AI kaynağı bunu kullanır.</summary>
        public double TxSampleRateHz { get; init; }
    }

    /// <summary>
    /// Alma tarafı. Sözleşme:
    ///  1. <see cref="Start"/>: almayı BAŞLAT (TX'ten önce çağrılır; tam başlama anı önemli değil).
    ///  2. TX katarı gönderilir.
    ///  3. <see cref="Stop"/>: son pulse'un varışından sonra almayı DURDUR ve tüm kaydı <see cref="RxCapture"/> olarak ver.
    /// Arada örnekler KESİNTİSİZ olmalı (boşluk, tekrar yok). Değerler VOLT.
    /// </summary>
    public interface IRxSource
    {
        /// <summary>Rapor ve kayıt için ad (ör. "XYZ-100 kanal 1").</summary>
        string Name { get; }
        string SerialNumber { get; }

        /// <summary>
        /// true: sayısal sensör → ölçüm kontrolünde <c>DigitalRxSensor = true</c> olmalı; RX kazancı <see cref="RxCapture.InputGainDb"/>,
        /// kayıt klasörü …_DIG-…. false: DAQ AI → Filtre / Ön Amfi kalibrasyonu, kayıt klasörü …_DAQ-….
        /// </summary>
        bool IsDigital { get; }

        /// <summary>Almayı başlatır.</summary>
        void Start(RxStartInfo info);

        /// <summary>Almayı durdurur ve başlangıçtan beri alınan TÜM örnekleri döner.</summary>
        RxCapture Stop();
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  Sayısal sensör
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// SİZİN sayısal sensör sürücünüzün açılan yüzü. Byte katarını VOLTA çevirmek sizin işinizdir (ölçek katsayısı, işaret,
    /// bit sayısı); bu arayüz yalnız sonucu (double[] volt) ister.
    /// </summary>
    public interface IDigitalSensor
    {
        string Name { get; }
        string SerialNumber { get; }

        /// <summary>Sensörün GERÇEK örnekleme hızı (Hz). DAQ'ınkinden farklı olabilir; küçük saat sapmaları (ppm) izlenir.</summary>
        double SampleRateHz { get; }

        /// <summary>
        /// Hidrofon çıkışı → <see cref="StopCapture"/> değerleri arası kazanç (dB, V/V). Sensörün içinde ön yükselteç varsa
        /// onun kazancı; volt değerleri zaten hidrofon çıkışı ise 0. Analizde BÖLÜNÜR (RX ön amfisi gibi).
        /// </summary>
        double InputGainDb { get; }

        /// <summary>ADC tam ölçeği (V, tepe). Verilirse kırpılan pulse geçersiz sayılır. null = denetlenmez.</summary>
        double? FullScaleVolts { get; }

        /// <summary>Almayı başlat (sürekli kip).</summary>
        void StartCapture();

        /// <summary>Almayı durdur; başlangıçtan beri alınan TÜM örnekleri VOLT olarak döndür.</summary>
        double[] StopCapture();
    }

    /// <summary>
    /// Sayısal sensörü <see cref="IRxSource"/> yapar: sensörden gelen double[] volt dizisini <see cref="RxCapture"/>'a koyar
    /// ve doğrular. İki kullanım:
    ///  • <c>new ExternalRxSource(sensor)</c> — sürücünüz <see cref="IDigitalSensor"/> uygular.
    ///  • <c>ExternalRxSource.FromDelegates(...)</c> — arayüz yazmadan: başlat / durdur-ve-oku işlevlerinizi verin.
    /// </summary>
    public sealed class ExternalRxSource : IRxSource
    {
        private readonly IDigitalSensor _sensor;
        private DateTime _startedUtc;

        public ExternalRxSource(IDigitalSensor sensor) => _sensor = sensor ?? throw new ArgumentNullException(nameof(sensor));

        public IDigitalSensor Sensor => _sensor;
        public string Name => _sensor.Name;
        public string SerialNumber => _sensor.SerialNumber;
        public bool IsDigital => true;

        public void Start(RxStartInfo info)
        {
            _startedUtc = DateTime.UtcNow;
            _sensor.StartCapture();
        }

        public RxCapture Stop()
        {
            double[] volts = _sensor.StopCapture() ?? Array.Empty<double>();
            var capture = new RxCapture
            {
                Samples = volts,                          // kesintisiz, VOLT
                SampleRateHz = _sensor.SampleRateHz,      // sensörün gerçek hızı
                InputGainDb = _sensor.InputGainDb,        // hidrofon çıkışı → Samples kazancı (dB)
                FullScaleVolts = _sensor.FullScaleVolts,  // kırpma denetimi
                SensorName = _sensor.Name,
                SerialNumber = _sensor.SerialNumber,
                StartedUtc = _startedUtc,                 // yalnız bilgi; hesapta kullanılmaz
                StoppedUtc = DateTime.UtcNow
            };
            var problems = capture.Validate();            // boş dizi, NaN, geçersiz hız …
            if (problems.Length > 0)
                throw new InvalidOperationException("Sensör verisi geçersiz: " + string.Join(" ", problems));
            return capture;
        }

        /// <summary>
        /// Arayüz yazmadan sayısal sensör: <paramref name="start"/> almayı başlatır, <paramref name="stopAndRead"/> durdurup
        /// TÜM örnekleri VOLT olarak döndürür.
        /// </summary>
        public static ExternalRxSource FromDelegates(string name, string serialNumber, double sampleRateHz,
                                                     Action start, Func<double[]> stopAndRead,
                                                     double inputGainDb = 0, double? fullScaleVolts = null)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (stopAndRead == null) throw new ArgumentNullException(nameof(stopAndRead));
            return new ExternalRxSource(new DelegateSensor(name, serialNumber, sampleRateHz, inputGainDb, fullScaleVolts, start, stopAndRead));
        }

        private sealed class DelegateSensor : IDigitalSensor
        {
            private readonly Action _start;
            private readonly Func<double[]> _stop;
            public DelegateSensor(string n, string sn, double fs, double g, double? fsv, Action start, Func<double[]> stop)
            {
                Name = n; SerialNumber = sn; SampleRateHz = fs; InputGainDb = g; FullScaleVolts = fsv; _start = start; _stop = stop;
            }
            public string Name { get; }
            public string SerialNumber { get; }
            public double SampleRateHz { get; }
            public double InputGainDb { get; }
            public double? FullScaleVolts { get; }
            public void StartCapture() => _start();
            public double[] StopCapture() => _stop();
        }
    }

    /// <summary>
    /// Olay (event) ile blok blok veri veren sürücüler için arabellek: sürücünüzün "veri geldi" olayında <see cref="Append"/>
    /// çağırın; <see cref="Begin"/> almayı başlatırken, <see cref="End"/> durdururken. İş parçacığı güvenli.
    /// </summary>
    /// <example>
    /// <code>
    /// var buf = new StreamingVoltageBuffer();
    /// myDriver.DataReceived += bytes => buf.Append(MyConvertToVolts(bytes));   // SİZİN dönüşümünüz
    /// var rx = ExternalRxSource.FromDelegates("XYZ-100", "SN123", 250_000,
    ///     start: () => { buf.Begin(); myDriver.Start(); },
    ///     stopAndRead: () => { myDriver.Stop(); return buf.End(); },
    ///     inputGainDb: 20, fullScaleVolts: 2.5);
    /// </code>
    /// </example>
    public sealed class StreamingVoltageBuffer
    {
        private readonly List<double> _samples = new List<double>();
        private readonly object _lock = new object();
        private bool _active;

        /// <summary>Arabelleği boşaltır ve kabul etmeye başlar.</summary>
        public void Begin() { lock (_lock) { _samples.Clear(); _active = true; } }

        /// <summary>Bir blok VOLT örnek ekler (Begin ile End arasında; dışındaki bloklar yok sayılır).</summary>
        public void Append(double[] voltsBlock)
        {
            if (voltsBlock == null) return;
            lock (_lock) { if (_active) _samples.AddRange(voltsBlock); }
        }

        /// <summary>Kabulü durdurur ve toplanan tüm örnekleri döner.</summary>
        public double[] End() { lock (_lock) { _active = false; return _samples.ToArray(); } }
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  DAQ analog girişi
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// RX = DAQ AI. Analog zincirde RX kazancı Filtre / Ön Amfi kalibrasyonudur (kontrolde <c>DigitalRxSensor = false</c>).
    /// TX ve RX aynı DAQ'taysa: <c>new DaqRxSource(daq, "ai0")</c> (daq: <see cref="IMeasurementDaq"/>).
    /// </summary>
    public sealed class DaqRxSource : IRxSource
    {
        private readonly double _rate;
        private double _effectiveRate;
        private DateTime _startedUtc;

        /// <param name="ai">DAQ'ınızın AI adaptörü.</param>
        /// <param name="aiChannel">AI kanalı (sürücünüzün adlandırması).</param>
        /// <param name="sampleRateHz">AI örnekleme hızı (Hz). 0 = TX ile aynı.</param>
        /// <param name="rangeVolts">AI aralığı (±V); kırpma denetimi için tam ölçek olarak da kullanılır.</param>
        public DaqRxSource(IDaqAi ai, string aiChannel = "ai0", double sampleRateHz = 0, double rangeVolts = 10.0)
        {
            Daq = ai ?? throw new ArgumentNullException(nameof(ai));
            Channel = aiChannel ?? "";
            _rate = sampleRateHz;
            RangeVolts = rangeVolts;
        }

        public IDaqAi Daq { get; }
        public string Channel { get; }
        public double RangeVolts { get; }

        public string Name => Daq.Model + " " + Channel;
        public string SerialNumber => Daq.SerialNumber;
        public bool IsDigital => false;

        public void Start(RxStartInfo info)
        {
            _effectiveRate = _rate > 0 ? _rate : info?.TxSampleRateHz ?? 0;
            if (!(_effectiveRate > 0))
                throw new InvalidOperationException("DaqRxSource: AI örnekleme hızı belirlenemedi (sampleRateHz = 0 ve TX hızı bilinmiyor).");
            _startedUtc = DateTime.UtcNow;
            Daq.StartAcquisition(Channel, _effectiveRate, RangeVolts);
        }

        public RxCapture Stop() => new RxCapture
        {
            Samples = Daq.StopAcquisition() ?? Array.Empty<double>(),
            SampleRateHz = _effectiveRate,     // AI'nın GERÇEK hızı
            FullScaleVolts = RangeVolts,       // kırpma denetimi
            InputGainDb = 0,                   // analog yolda kullanılmaz (Filtre / Ön Amfi kalibrasyonu geçerli)
            SensorName = Name,
            SerialNumber = SerialNumber,
            StartedUtc = _startedUtc,
            StoppedUtc = DateTime.UtcNow
        };
    }
}
```

#### `MainForm.cs`

Kontrol tasarımcıyla bırakıldığı için alanın adı `referenceCalibrationMeasurementControl1`. Gerçek kullanımda yalnız **Donanım** bölümündeki satırları değiştirirsiniz.

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;           // IDaqTx, IRxSource, ExternalRxSource, TxSettings
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;    // RvsMeasurementFlow

namespace DaqTxSayisalRx
{
    /// <summary>
    /// Kontrol (ReferenceCalibrationMeasurementControl) araç kutusundan forma bırakıldı — bkz. MainForm.Designer.cs.
    /// Bu dosya SİZİN kodunuz: donanımı bağlar, "Ölçümü Başlat ▶" olayında ölçümü yürütür, sonucu gösterir.
    /// TVR · RVS bilinen projektör · RVS yerine koyma — üçü de aynı olaydan geçer; türü kontrol seçer.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Donanım ─────────────────────────────────────────────────────────
        // GERÇEK kullanımda yalnız bu satırları değiştirin (arayüzler ve RX kaynakları kütüphanede: Measurement.Acquisition):
        //   _tx = new MyDaqTx(myDaqDriver);                         // SİZİN IDaqTx adaptörünüz
        //   _rx = new ExternalRxSource(new MySensorAdapter(...));   // ya da ExternalRxSource.FromDelegates(...)
        //   RX'i DAQ AI'dan almak için: _rx = new DaqRxSource(myDaqAi, "ai0", 0, 10) ve tasarımcıda DigitalRxSensor = false
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IDaqTx _tx = new SimulatedDaqTx(Water);
        private readonly IRxSource _rx = new ExternalRxSource(new SimulatedSensor(Water) { SampleRateHz = 250_000, SensorGainDb = 20 });
        private readonly TxSettings _txSettings = new TxSettings { AoChannel = "ao0", PreRecordSec = 0.05, TailMarginSec = 0.02 };

        private CancellationTokenSource? _cts;

        public MainForm()
        {
            InitializeComponent();

            // RX sayısal ise kontrol de bunu bilmeli (tasarımcıda DigitalRxSensor = true). Kod ile güvenceye alın:
            referenceCalibrationMeasurementControl1.DigitalRxSensor = _rx.IsDigital;
            labelRx.Text = $"TX: {_tx.Model} · RX: {_rx.Name} ({(_rx.IsDigital ? "sayısal" : "DAQ AI")})";

            // Kontrolün "Ölçümü Başlat ▶" düğmesi: hazır olma listesi izin veriyorsa bu olay gelir.
            referenceCalibrationMeasurementControl1.MeasurementRequested += OnMeasurementRequested;
            referenceCalibrationMeasurementControl1.MethodChanged += (s, e) => UpdateButtons();
            buttonSubstitutionResult.Click += (s, e) => FinishSubstitution();
            buttonCancel.Click += (s, e) => _cts?.Cancel();
            Load += (s, e) => UpdateButtons();
        }

        private void UpdateButtons() =>
            buttonSubstitutionResult.Enabled = referenceCalibrationMeasurementControl1.IsSubstitution && _cts == null;

        private async void OnMeasurementRequested(object? sender, MeasurementRequestedEventArgs e)
        {
            if (_cts != null) return;                                   // ölçüm sürüyor
            var ctx = e.Context;                                        // UI iş parçacığında alınmış anlık görüntü
            _cts = new CancellationTokenSource();
            referenceCalibrationMeasurementControl1.Enabled = false;
            buttonCancel.Enabled = true;
            UpdateButtons();
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName}");
            try
            {
                var token = _cts.Token;
                var options = new RvsFlowOptions { Tx = _txSettings, Log = Write };
                RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, _tx, _rx, options, token));
                Write(r.ToText());
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                referenceCalibrationMeasurementControl1.Enabled = true;
                buttonCancel.Enabled = false;
                UpdateButtons();
            }
        }

        /// <summary>Yerine koyma: oturumun referans koşusu + SON test koşusu → M_test(f).</summary>
        private void FinishSubstitution()
        {
            try
            {
                var r = RvsMeasurementFlow.FinishSubstitution(referenceCalibrationMeasurementControl1.GetContext());
                Write(r.ToText());
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
```

### 8.4 Kendi sensörünüzü bağlamak

Sensör sürücünüzden istenen tek şey, almanın başlatılıp durdurulabilmesi ve durdurulunca **tüm örneklerin volt olarak** alınabilmesidir. Sürücünüzün yapısına göre üç yol var:

**a) Sürücünüz "başlat / durdur ve hepsini ver" şeklindeyse:** `IDigitalSensor`'u uygulayın.

```csharp
using AcousticMeasurements.Measurement.Acquisition;

public sealed class MySensorAdapter : IDigitalSensor
{
    private readonly MySensorDriver _drv;                          // SİZİN sürücünüz
    public MySensorAdapter(MySensorDriver drv) { _drv = drv; }

    public string Name => "XYZ-100 kanal 1";
    public string SerialNumber => _drv.Serial;
    public double SampleRateHz => _drv.SampleRate;                 // sensörün GERÇEK hızı
    public double InputGainDb => _drv.PreampGainDb;                // sensör içi ön yükselteç; yoksa 0
    public double? FullScaleVolts => 2.5;                          // ADC tam ölçeği (V tepe)

    public void StartCapture() => _drv.Start();
    public double[] StopCapture()
    {
        byte[] raw = _drv.StopAndReadAll();
        return ToVolts(raw);                                       // SİZİN dönüşümünüz
    }

    // Örnek: 16 bit işaretli, küçük-endian, tam ölçek ±2,5 V
    private static double[] ToVolts(byte[] raw)
    {
        var v = new double[raw.Length / 2];
        for (int i = 0; i < v.Length; i++)
            v[i] = BitConverter.ToInt16(raw, 2 * i) * (2.5 / 32768.0);
        return v;
    }
}

// MainForm.cs → Donanım:
private readonly IRxSource _rx = new ExternalRxSource(new MySensorAdapter(myDriver));
```

**b) Arayüz yazmak istemiyorsanız:** `ExternalRxSource.FromDelegates` kullanın.

```csharp
private readonly IRxSource _rx = ExternalRxSource.FromDelegates(
    name: "XYZ-100", serialNumber: "SN123", sampleRateHz: 250_000,
    start: () => myDriver.Start(),
    stopAndRead: () => myDriver.StopAndReadVolts(),               // double[] volt
    inputGainDb: 20, fullScaleVolts: 2.5);
```

**c) Sürücünüz veriyi olayla, blok blok veriyorsa:** `StreamingVoltageBuffer` kullanın.

```csharp
var buf = new StreamingVoltageBuffer();
myDriver.DataReceived += bytes => buf.Append(ToVolts(bytes));    // her blok
var rx = ExternalRxSource.FromDelegates("XYZ-100", "SN123", 250_000,
    start: () => { buf.Begin(); myDriver.Start(); },
    stopAndRead: () => { myDriver.Stop(); return buf.End(); },
    inputGainDb: 20, fullScaleVolts: 2.5);
```

**Sensör değerleri neyi anlatmalı:**

| Değer | Ne olmalı | Yanlışsa |
|---|---|---|
| `double[]` örnekler | **Volt**, tüm kayıt boyunca **kesintisiz**. Boşluk, tekrar ya da yeniden sıralama olmamalı. | Pulse'lar yanlış yerde aranır ya da bulunmaz |
| `SampleRateHz` | Sensörün **gerçek** örnekleme hızı. ppm düzeyindeki kayma sorun değil. En yüksek pulse frekansının en az 2 katı olmalı, tercihen 5 katı. | %0,1'lik bir hata bile frekans ve konum hatası demektir; nominal hız yerine sensörün bildirdiği hızı verin |
| `InputGainDb` | Hidrofon çıkışından volt değerlerine kadar olan kazanç (dB). Sensörün içinde ön yükselteç yoksa ve değerler hidrofon gerilimiyse **0**. | Sonuç **birebir** kayar: 3 dB hata, 3 dB yanlış TVR/RVS demektir |
| `FullScaleVolts` | ADC tam ölçeği (V tepe, volt cinsinden) | Bilinmiyorsa `null`; o zaman kırpma denetlenmez |

**Frekansa bağlı sensör kazancı.** Sensörün iç filtresi frekansa bağlıysa tek bir `InputGainDb` yetmez. Bu durumda RX zincirine frekansa bağlı bir kazanç verin: akış, analizden hemen önce `RvsFlowOptions.ConfigureSetup`'ı çağırır. `IGainResponse`, C:\Repos `AcousticMeasurements.Contracts` arayüzüdür; sensörünüzün kalibrasyon tablosuyla doldurun:

```csharp
var options = new RvsFlowOptions
{
    Tx = _txSettings,
    Log = Write,
    ConfigureSetup = setup => setup.Calibrations.RxChain = mySensorGainCurve   // IGainResponse; verilirse InputGainDb yerine bu kullanılır
};
RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, _tx, _rx, options, token));
```

Eğri koşu kaydına da yazılır (manifest'te Filtre / Ön Amfi yerine "Sayısal sensör kazanç eğrisi", segmentlerde frekans başına kazanç). Yerine koyma ve yeniden analiz her koşunun RX kazancını buradan okur.

### 8.5 TVR ölçümü (RX: sayısal sensör)

**Kurulum.** Projektör (ölçülen) DAQ AO → güç amfisi ile sürülür. **Referans hidrofon** (bilinen) sayısal sensöre bağlanır.

**Ekranda:**

| Yer | Ayar |
|---|---|
| Başlık | Ölçüm: **TVR** |
| Kalibrasyon Arama/Gözlem ▸ Hidrofon | Referans hidrofonun kalibrasyon dosyası (M(f)), **zorunlu** |
| Kalibrasyon Arama/Gözlem ▸ Güç Amfisi | PA kalibrasyonu (seçilmezse 40 dB varsayılır) |
| Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi | **Gerekmez.** Hazır olma listesinde bilgi olarak görünür. |
| Signal Editor / RVS Tx Vp / Havuz / Konum | Bölüm 3'teki gibi |

**Kod:** §8.3'teki akış; değişiklik yok. `RvsMeasurementFlow.Run(ctx, _tx, _rx, options)`.

**Sonuç:** `run.Rows[i].LevelDb` = TVR, dB re 1 µPa·m/V. Kayıt `…_DIG-TVR` klasörüne gider.

```
TVR = 20·lg( p·d / V_sürüş )        p = (U_sensör / 10^(InputGainDb/20)) / M_ref(f)
                                     V_sürüş = TX komutu × PA kazancı
```

### 8.6 RVS ölçümü, bilinen projektör (RX: sayısal sensör)

**Kurulum.** Kalibre projektör (bilinen) DAQ AO → güç amfisi ile sürülür. **Ölçülen hidrofon** sayısal sensöre bağlanır.

**Ekranda:**

| Yer | Ayar |
|---|---|
| Başlık | Ölçüm: **RVS**, Yöntem: **Bilinen projektör** |
| Kalibrasyon Arama/Gözlem ▸ Projektör | Projektörün kalibrasyon dosyası (S(f)), **zorunlu** |
| Kalibrasyon Arama/Gözlem ▸ Güç Amfisi | PA kalibrasyonu |
| Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi | **Gerekmez** |

**Kod:** aynı akış.

**Sonuç:** `LevelDb` = RVS, dB re 1 V/µPa. Kayıt `…_DIG-RVS`.

```
RVS = 20·lg( U_hidrofon / p )       U_hidrofon = U_sensör / 10^(InputGainDb/20)
                                     p = S(f) · V_sürüş / d
```

Bu yöntemde mesafe d sonuca doğrudan girer (bkz. [Yerine-Koyma-IEC-60565-1.md](Yerine-Koyma-IEC-60565-1.md) §2). Sayısal sensörde mesafe yalnız geometriden gelir; Havuz / Konum'u doğru girin.

### 8.7 RVS ölçümü, yerine koyma (RX: sayısal sensör)

**Kurulum.** Herhangi bir projektör (kalibrasyonu gerekmez) DAQ AO ile sürülür. Önce **referans hidrofon**, sonra **test hidrofonu** aynı noktada sayısal sensöre bağlanır.

**Ekranda:**

| Yer | Ayar |
|---|---|
| Başlık | Ölçüm: **RVS**, Yöntem: **Referans hidrofonla karşılaştırma** |
| Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı | Referans hidrofonun kalibrasyon dosyası (M_ref(f)), **zorunlu** |
| Kalibrasyon Arama/Gözlem ▸ Güç Amfisi | PA kalibrasyonu (iki koşuda aynı olmalı) |
| Yerine Koyma sekmesi | Referans ve test etiketleri (ör. "D140H SN57771", "DUT SN2") |

**Adımlar:**

1. Referans hidrofonu sensöre bağlayın ve noktaya yerleştirin → **Ölçümü Başlat ▶**. Koşu oturuma **referans** olarak bağlanır. `FlowResult.NextStep` ne yapılacağını söyler.
2. Referansı çıkarın, test hidrofonunu **aynı yere ve aynı yöne** takın. Havuz / Konum'u **değiştirmeyin** → **Ölçümü Başlat ▶**. Koşu **test** olarak eklenir.
3. **Yerine koyma sonucu** (`RvsMeasurementFlow.FinishSubstitution`) → M_test(f). Kalibrasyon dosyası da istenirse: `new RvsSubstitutionOptions { ExportFolder = …, PartNumber = … }`.

```
M_test = M_ref(f) + (L_test − L_ref)        L = 20·lg( U_hidrofon / V_sürüş ),  U_hidrofon = U_sensör / 10^(InputGainDb/20)
```

**Her koşunun kendi `InputGainDb`'si** kayda yazılır ve hesapta o koşunun değeri kullanılır. İki hidrofonun duyarlılığı çok farklıysa sensör kazancını koşular arasında değiştirebilirsiniz. Sonuçta bunu belirten bir uyarı çıkar; bu durumda iki kazanç değerinin de doğru olması gerekir.

Koşu satırlarındaki `LevelDb` değeri **L**'dir, RVS değildir. Geçti/kaldı kriteri **sonuca** (M_test) uygulanır.

### 8.8 Doğrulama (benzetim)

Kod, `Simulation.cs` ile uçtan uca çalıştırıldı. Benzetimde sensörün DAQ'la ortak saati yok ve şu özellikler verildi:

| Benzetim ayarı | Değer |
|---|---|
| Sensör | 250 kHz, DAQ saatine göre **+80 ppm** kayık |
| Sensör iç kazancı | 20 dB |
| ADC | 16 bit, ±2,5 V |
| Gürültü | 20 µV rms |
| TX | DAQ 1 MS/s, 5 / 10 / 20 / 40 kHz, PW 1 ms, PRI 40 ms, 0,5 Vp |
| Zincir | PA 40 dB, mesafe 1 m |
| Toplam kazanç | DAQ AO → hidrofon çıkışı −10 dB |

| Deneme | Beklenen | Sonuç |
|---|---|---|
| TVR, referans hidrofon −190 dB | 140,00 dB | 140,00 / 140,00 / 139,99 / 139,94 · kayıt `…_DIG-TVR`, manifest `DigitalSensor` |
| RVS bilinen projektör, S = 140 dB | −190,00 dB | −190,00 / −190,00 / −190,01 / −190,05 · kayıt `…_DIG-RVS` |
| Sensör iç kazancı 16 dB (`InputGainDb` = 16) | −190,00 dB (değişmemeli) | −190,00 … −190,04 |
| Sensör iç kazancı 26 dB → 3,16 V > 2,5 V tam ölçek | kırpma | 4/4 HATALI: "RX kırpılmış (ADC tam ölçeğe ulaştı)" |
| 10 ardışık TVR koşusu | 10/10 tam ve doğru | 10/10 |
| Yerine koyma: referans −190, test −185, test koşusunda sensör kazancı 14 dB | −185,00 dB | −185,00 / −185,00 / −185,00 / −184,96 · kazanç farkı uyarısı |
| Kontrolde `DigitalRxSensor = false`, RX sayısal | Anlaşılır hata | "RX sayısal sensör ama kontrolde DigitalRxSensor = false …" |
| Sensör son 80 ms'yi vermedi | Son pulse HATALI, öncekiler geçerli | "Beklenen konum kaydın dışında — alma katar bitmeden durdurulmuş olabilir." |
| Frekansa bağlı kazanç: sensör `InputGainDb` = 0, eğri 20 dB `ConfigureSetup` ile | 140,00 dB; kayıtta RX kazancı 20 dB | 140,00 … 139,96 · manifest ve segment kazançları eğriden |
| Hazır olma, `DigitalRx = true` | `CAL_FILTER` bilgi | Bilgi: "RX sayısal sensörden: Filtre / Ön Amfi kullanılmaz …" |

40 kHz'deki 0,05 dB'lik küçük sapma, 250 kHz'de periyot başına yalnız 6,25 örnek düşmesinden gelir. Sensör hızı en yüksek frekansın 10 katı ve üstünde olursa bu fark kaybolur.

**Bu denemede bulunup düzeltilen hata.** Uzun ve sessiz bir ön kayıtta (örnekte 50 ms) **ilk pulse** zaman zaman bir gürültü tepesine kilitleniyordu. Eşik yalnız "gürültü tabanının 12 dB üstü" idi; on binlerce örneklik bir gürültü bölgesinde bu eşik rastgele aşılabiliyor. Yanlış ilk tespitten sonra diğer pulse'lar da yanlış yerde aranıyor ve "bulunamadı" çıkıyordu. Benzetimde kabaca iki koşudan birinde oldu. Artık ilk pulse'un **kayıttaki en güçlü tepenin en çok 20 dB altında** olması da isteniyor (`LocatorOptions.FirstPulseBelowPeakDb = 20`). Direkt varış kaydın en güçlü sinyali olduğundan bu koşul onu kaçırmaz, gürültü tepelerini ise eler. Düzeltmeden sonra 10 ardışık koşunun hepsi doğru çıktı. Bu düzeltme DAQ AI ile yapılan ölçümleri de (bölüm 4) kapsar.

### 8.9 Sık hatalar

| Belirti | Neden | Çözüm |
|---|---|---|
| "RX sayısal sensör ama kontrolde DigitalRxSensor = false" | Kontrol ayarı ile RX kaynağı uyuşmuyor | Özellikler ▸ `DigitalRxSensor = True`. `MainForm` bunu kodla da eşitler. |
| Sonuç sabit bir dB kadar kayık | `InputGainDb` yanlış ya da volt dönüşümü hatalı | Sensörün iç kazancını ve ölçek katsayısını denetleyin. Bilinen bir sinyali sensörle ölçüp volt değerini doğrulayın. |
| Bütün noktalar "RX kırpılmış" | Sensör girişi tam ölçeği aşıyor | Sensör kazancını düşürün ya da TX genliğini azaltın |
| İlk pulse "kayıtta bulunamadı" | Sensör TX'ten sonra başladı ya da hiç veri gelmedi | `rx.Start` TX'ten **önce** çağrılmalı. Sensörün gerçekten veri aldığını denetleyin. |
| Son pulse "kayıt dışında" | Sensör erken durdu ya da son bloğu vermedi | `TxSettings.TailMarginSec`'i artırın. Sürücü durdurulurken arabellekteki son bloğu da vermeli. |
| Pulse'lar "bulunamadı", düzey düşük | SNR yetersiz ya da yanlış frekans/hız | `SampleRateHz` sensörün gerçek hızı mı? Sinyal düzeyi gürültünün 12 dB üstünde mi? |
| Yerine koymada kazanç farkı uyarısı | Koşular arasında `InputGainDb` değişti | Kasıtlıysa sorun değil; iki kazancın da doğru olduğundan emin olun |
| Frekansa göre dalgalanan sapma | Sensörün iç filtresi | Frekansa bağlı kazancı `RvsFlowOptions.ConfigureSetup` ile `RxChain` olarak verin (§8.4) |

Veri sözleşmesinin ayrıntısı (ortak saat neden gerekmiyor, pulse nasıl bulunuyor, sonuç alanları): [Sayisal-Sensor-Sozlesmesi.md](Sayisal-Sensor-Sozlesmesi.md).


---

## 9. Gönder / al dışarıda: TX ve RX dizileri bir olayla gelir

> **Paket sürümü:** `Run(ctx, tx[], rx[], …)`, `Run(ctx, TxRxData)` ve `TxRxData` **26.12.6.9 ve sonrası** paketlerde vardır.

Bölüm 4 ve 8'de pulse katarını göndermek ve RX'i almak **akışın** işiydi: `RvsMeasurementFlow.Run(ctx, tx, rx)` önce
`rx.Start`, sonra `tx.Generate`, sonra `rx.Stop` çağırıyordu. Bu bölüm başka bir durum içindir: gönderme ve almayı **sizin
sisteminiz** yapar (DAQ ve FTDI'yı kendi kodunuz yönetir, ayrı bir süreç ya da ağdaki bir cihaz ölçer …). Ölçüm bitince elinizde
iki dizi olur, TX ve RX, ve bunlar size bir **olayla** gelir. Kütüphaneden yalnız geri kalanı istenir: TX denetimi, analiz, kayıt
ve sonuç.

```mermaid
sequenceDiagram
    participant K as Kontrol
    participant F as MainForm (sizin)
    participant D as Dış sistem (sizin)
    participant L as RvsMeasurementFlow (kütüphane)
    K->>F: MeasurementRequested(ctx)
    F->>D: StartMeasurement(ctx.TxPackage.Samples, fs, d/c)
    Note over D: RX başlar → TX gönderilir → son pulse'tan sonra RX durur
    D-->>F: DataReady(TxRxData: Tx[], Rx[], RX hızı, RX kazancı)
    F->>L: Run(ctx, data)
    Note over L: TX denetimi → analiz → kayıt (…_DIG-… / …_DAQ-…)
    L-->>F: RvsFlowResult
```

Örnek uygulama depoda `samples/DisTxRxOlay` projesinde; kodu bu bölümde de var. Benzetim olarak `DaqTxSayisalRx` örneğinin
`Simulation.cs` dosyasını bağlantıyla kullanır.

### 9.1 Kurallar

Gönder / al artık sizde olduğu için, akışın bölüm 4 ve 8'de sizin yerinize uyguladığı kurallara sizin sisteminiz uymalı:

| Kural | Neden | Uyulmazsa |
|---|---|---|
| RX almayı TX'ten **önce** başlatın (10–50 ms sessiz ön kayıt) | Gürültü tabanı ve ilk pulse'un yeri bu bölgeden bulunur | İlk pulse "bulunamadı" ya da yanlış yerde |
| RX'i son pulse'un varışından (d/c) **sonra** durdurun | Son pulse kayda girmeli | Son pulse "Beklenen konum kaydın dışında" |
| RX örnekleri **kesintisiz** olmalı | Pulse'lar bilinen plana göre aranır | Pulse'lar yanlış yerde aranır |
| Gönderilen TX, **kontrolün ürettiği dalga** olmalı (`ctx.TxPackage`) | Sonuç kontroldeki sürüş gerilimiyle hesaplanır | Sonuç kayar; akış bunu denetler (§9.4) |
| `RxSampleRateHz` RX cihazının **gerçek** hızı olmalı | Frekans ve pulse konumu buna göre | Frekans ve konum hatası |

TX ile RX arasında ortak saat ya da tetik **gerekmez**; bu, bölüm 4 ve 8'de de böyleydi.

### 9.2 İki çağrı biçimi

Elinizde dizi varsa doğrudan:

```csharp
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

RvsFlowResult r = RvsMeasurementFlow.Run(ctx,
    tx: txVolts,                 // gönderilen TX, volt (DAQ çıkışı = PA girişi); null = denetlenmez
    rx: rxVolts,                 // alınan RX, volt, kesintisiz
    rxSampleRateHz: 250_000,     // RX cihazının gerçek hızı
    rxInputGainDb: 20,           // hidrofon çıkışı → rxVolts kazancı (yalnız DigitalRxSensor = true iken)
    rxFullScaleVolts: 2.5);      // kırpma denetimi; bilinmiyorsa null
```

Veri olayla geliyorsa `TxRxData` ile; `TxRxData` `EventArgs`'tan türediği için sürücünüz onu doğrudan olay verisi olarak
yayınlayabilir (`event EventHandler<TxRxData> DataReady`):

```csharp
RvsFlowResult r = RvsMeasurementFlow.Run(ctx, data, new RvsFlowOptions { Log = Write });
```

İkisi de aynı yoldan geçer. Kütüphanedeki kod:

```csharp
        /// <summary>
        /// Gönderme ve alma DIŞARIDA yapıldı; elinizde TX ve RX dizileri var (ör. sürücünüzün olayından).
        /// Akış yalnız adım 3–5'i yapar: TX denetimi → analiz → kayıt → sonuç. Kural: RX kaydı TX'ten ÖNCE başlamış, son
        /// pulse'un varışından SONRA durmuş olmalı; arada kesintisiz.
        /// </summary>
        /// <param name="tx">Gönderilen TX, VOLT (DAQ çıkışı = PA girişi). ctx.TxPackage ile karşılaştırılır; null = denetlenmez.</param>
        /// <param name="rx">RX kaydı, VOLT.</param>
        /// <param name="rxSampleRateHz">RX cihazının GERÇEK örnekleme hızı.</param>
        /// <param name="rxInputGainDb">Hidrofon çıkışı → <paramref name="rx"/> kazancı (dB); yalnız DigitalRxSensor = true iken kullanılır.</param>
        /// <param name="rxFullScaleVolts">RX tam ölçeği (V tepe), kırpma denetimi; null = denetlenmez.</param>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, double[]? tx, double[] rx, double rxSampleRateHz,
                                        double rxInputGainDb = 0, double? rxFullScaleVolts = null,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
            => Run(ctx, new TxRxData(tx, rx, rxSampleRateHz, rxInputGainDb, rxFullScaleVolts), options, ct);

        /// <summary>
        /// <see cref="Run(RvsCalibrationContext, double[], double[], double, double, double?, RvsFlowOptions?, CancellationToken)"/>
        /// ile aynı; veri <see cref="TxRxData"/> olarak (ör. doğrudan bir <c>EventHandler&lt;TxRxData&gt;</c> olayından).
        /// </summary>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, TxRxData data,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (data == null) throw new ArgumentNullException(nameof(data));
            options ??= new RvsFlowOptions();
            if (!ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası üretilemedi (Signal Editor / RVS Tx Vp).");
            ct.ThrowIfCancellationRequested();

            // ── TX denetimi: sonuç ctx'teki sürüş gerilimiyle hesaplanır → gönderilen dalga onunla aynı olmalı.
            var pre = new List<string>();
            string? txProblem = data.Tx == null || data.Tx.Length == 0
                ? null
                : CompareTx(pkg.Samples, pkg.SampleRate, data.Tx, data.TxSampleRateHz > 0 ? data.TxSampleRateHz : pkg.SampleRate, options.TxToleranceDb);
            if (data.Tx == null || data.Tx.Length == 0)
            {
                if (options.TxCheck != TxCheckMode.Off) pre.Add("TX dizisi verilmedi; gönderilen dalganın kontroldeki dalgayla aynı olduğu denetlenmedi.");
            }
            else if (txProblem != null)
            {
                if (options.TxCheck == TxCheckMode.Strict)
                    throw new InvalidOperationException("Gönderilen TX, kontrolün TX dalgasıyla uyuşmuyor: " + txProblem +
                        " Sonuç kontroldeki sürüş gerilimiyle hesaplanacağı için ölçüm kaydedilmedi. (Bilerek farklıysa RvsFlowOptions.TxCheck = Warn.)");
                if (options.TxCheck == TxCheckMode.Warn) pre.Add("Gönderilen TX kontrolün dalgasından farklı: " + txProblem);
            }
            else options.Log?.Invoke("TX denetimi: gönderilen dalga kontroldeki dalgayla aynı.");

            // ── RX → RxCapture
            RxCapture capture = data.ToCapture();
            options.Log?.Invoke(string.Format(CultureInfo.InvariantCulture,
                "Dış veri: RX {0} örnek · {1:0} Sa/s · {2:0.000} s · RX kazancı {3:0.0} dB · {4}",
                capture.Samples.Length, capture.SampleRateHz, capture.Samples.Length / capture.SampleRateHz, capture.InputGainDb, capture.SensorName));
            if (!ctx.DigitalRx && data.RxInputGainDb != 0)
                pre.Add("RxInputGainDb verildi ama kontrolde DigitalRxSensor = false: RX kazancı Filtre / Ön Amfi kalibrasyonundan alındı, RxInputGainDb kullanılmadı.");

            var device = new RunDevice
            {
                Model = options.DeviceModel ?? (data.SourceName ?? "Dış kaynak"),
                SerialNumber = options.DeviceSerialNumber ?? (data.SerialNumber ?? ""),
                TxChannel = options.Tx?.AoChannel ?? "",
                RxChannel = data.SourceName ?? ""
            };
            return AnalyzeAndSave(ctx, capture, device, options, pre);
        }
```

### 9.3 `TxRxData`

| Alan | Zorunlu | Açıklama |
|---|---|---|
| `Tx` | — | Gönderilen TX, **volt**, DAQ çıkışı (= güç amfisi girişi). Verilirse kontrolün dalgasıyla karşılaştırılır (§9.4). null ise uyarı verilir. |
| `TxSampleRateHz` | — | 0 = kontrolün TX hızıyla aynı kabul edilir |
| `Rx` | ✓ | Alınan RX kaydı, **volt**, kesintisiz |
| `RxSampleRateHz` | ✓ | RX cihazının gerçek örnekleme hızı |
| `RxInputGainDb` | — | Hidrofon çıkışı → `Rx` kazancı (dB). Yalnız kontrolde `DigitalRxSensor = true` iken kullanılır; `false` iken RX kazancı Filtre / Ön Amfi kalibrasyonundan gelir ve bu değer verilmişse uyarı çıkar. |
| `RxFullScaleVolts` | — | RX tam ölçeği (V tepe); verilirse kırpılan pulse geçersiz sayılır |
| `SourceName`, `SerialNumber` | — | Kayıtta cihaz adı olarak görünür |
| `StartedUtc`, `StoppedUtc` | — | Yalnız bilgi |

`TxRxData.WaitForAsync(abone ol, abonelikten çık, zaman aşımı, iptal)` bir olayın ilk tetiklenmesini bekler ve verisini döner.
Süre dolarsa `TimeoutException`, iptalde `OperationCanceledException` atar; her durumda abonelikten çıkar.

### 9.4 TX denetimi

Analiz, ölçülen RX'i **kontroldeki** sürüş gerilimiyle (RVS Tx Vp, PA kalibrasyonu) oranlar. Dış sistem başka bir dalga
gönderdiyse sonuç sessizce kayar: örneğin TX %10 düşük gönderilirse TVR 0,92 dB düşük çıkar. Bu yüzden `Tx` verildiğinde akış
onu `ctx.TxPackage` ile karşılaştırır:

| Denetim | Ölçüt |
|---|---|
| Örnekleme hızı | Aynı olmalı |
| Tepe genlik | Fark ≤ `TxToleranceDb` (0,1 dB) |
| Dalga biçimi | Ortak bölümde örnek örnek fark ≤ tepenin %2'si |
| Uzunluk | Farklı olabilir; fazla kısım sessiz olmalı (dalganın sonuna eklenen sıfırlar kabul edilir) |

| `RvsFlowOptions.TxCheck` | Uyuşmazlıkta |
|---|---|
| `Strict` (varsayılan) | Hata; **kayıt yazılmaz** |
| `Warn` | Uyarıyla devam; kayıt yazılır, `RvsFlowResult.Warnings`'te görünür |
| `Off` | Denetlenmez |

### 9.5 Olay: "Ölçümü Başlat ▶" ile başlayan ölçüm (`samples/DisTxRxOlay`)

Önerilen yol: kontrol ölçümü ister, siz dış sisteme kontrolün TX dalgasını verip başlatırsınız, olay gelince akışı çağırırsınız.
Böylece gönderilen dalga her zaman kontroldeki ayarlarla aynıdır.

Dış sisteminizin açılan yüzü (`ExternalSystem.cs`; donanımsız deneme için benzetimi de içinde):

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using AcousticMeasurements.Measurement;               // RxCapture
using AcousticMeasurements.Measurement.Acquisition;   // TxRxData, ExternalRxSource, TxRxAcquisition
using DaqTxSayisalRx;                                 // SimulatedWater, SimulatedDaqTx, SimulatedSensor (Simulation.cs, bağlantılı)

namespace DisTxRxOlay
{
    /// <summary>
    /// SİZİN dış sisteminizin ölçüme açılan yüzü: TX'i gönderen ve RX'i alan şey (DAQ + FTDI sürücünüz, ayrı bir süreç,
    /// ağdaki bir cihaz …). Gönder / al bittiğinde TX ve RX dizilerini <see cref="DataReady"/> olayıyla verir.
    ///
    /// Gerçek sistemde bu arayüzü kendi sınıfınız uygular. Olay herhangi bir iş parçacığından gelebilir.
    /// </summary>
    public interface IExternalTxRxSystem
    {
        /// <summary>Kayıt ve rapor için ad.</summary>
        string Name { get; }

        /// <summary>
        /// Ölçümü başlatır ve HEMEN döner: RX almayı başlat → TX dalgasını gönder → son pulse'tan sonra RX'i durdur.
        /// Bitince <see cref="DataReady"/>, hata olursa <see cref="Failed"/> tetiklenir.
        /// </summary>
        /// <param name="txVolts">Kontrolün ürettiği TX dalgası (ctx.TxPackage.Samples), VOLT.</param>
        /// <param name="txSampleRateHz">ctx.TxPackage.SampleRate.</param>
        /// <param name="acousticDelaySec">Projektör → hidrofon yayılma süresi (d / c): RX en az bu kadar uzun sürmeli.</param>
        void StartMeasurement(double[] txVolts, double txSampleRateHz, double acousticDelaySec);

        /// <summary>Gönder / al bitti: TX ve RX dizileri.</summary>
        event EventHandler<TxRxData>? DataReady;

        /// <summary>Gönder / al yapılamadı.</summary>
        event EventHandler<Exception>? Failed;
    }

    /// <summary>
    /// DONANIMSIZ DENEME: dış sistemi benzetir. İçeride DaqTxSayisalRx örneğinin benzetimini kullanır (DAQ AO + kendi saati olan
    /// 250 kHz sayısal sensör, 20 dB iç kazanç), gönder / al bitince <see cref="DataReady"/>'yi ARKA PLAN iş parçacığından tetikler.
    /// </summary>
    public sealed class SimulatedExternalSystem : IExternalTxRxSystem
    {
        private readonly SimulatedDaqTx _ao;
        private readonly SimulatedSensor _sensor;

        public SimulatedExternalSystem(SimulatedWater water)
        {
            _ao = new SimulatedDaqTx(water);
            _sensor = new SimulatedSensor(water) { SampleRateHz = 250_000, SensorGainDb = 20 };
        }

        public string Name => "Benzetim dış sistem";

        /// <summary>Dış sistemin sensörü (deneme için: iç kazanç, gürültü …).</summary>
        public SimulatedSensor Sensor => _sensor;

        /// <summary>Deneme için: dış sistemin TX'i kontrolün dalgasından farklı göndermesi (genlik çarpanı).</summary>
        public double TxScale { get; set; } = 1.0;

        public event EventHandler<TxRxData>? DataReady;
        public event EventHandler<Exception>? Failed;

        public void StartMeasurement(double[] txVolts, double txSampleRateHz, double acousticDelaySec)
        {
            double[] sent = (double[])txVolts.Clone();
            if (TxScale != 1.0) for (int i = 0; i < sent.Length; i++) sent[i] *= TxScale;

            Task.Run(() =>
            {
                try
                {
                    // Dış sistemin kendi gönder / al sırası (burada kütüphanenin yardımcısıyla benzetildi):
                    // RX başlar → 50 ms → TX → d/c + 20 ms → RX durur.
                    var rx = new ExternalRxSource(_sensor);
                    RxCapture cap = TxRxAcquisition.Acquire(_ao, rx, sent, txSampleRateHz, acousticDelaySec);

                    DataReady?.Invoke(this, new TxRxData
                    {
                        Tx = sent,                              // gönderilen dalga (volt)
                        TxSampleRateHz = txSampleRateHz,
                        Rx = cap.Samples,                       // alınan kayıt (volt)
                        RxSampleRateHz = cap.SampleRateHz,      // sensörün GERÇEK hızı
                        RxInputGainDb = cap.InputGainDb,        // sensör iç kazancı
                        RxFullScaleVolts = cap.FullScaleVolts,
                        SourceName = Name + " · " + _sensor.Name,
                        SerialNumber = _sensor.SerialNumber,
                        StartedUtc = cap.StartedUtc,
                        StoppedUtc = cap.StoppedUtc
                    });
                }
                catch (Exception ex) { Failed?.Invoke(this, ex); }
            });
        }
    }
}
```

`MainForm.cs`:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;              // TxRxData
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsMeasurementFlow
using DaqTxSayisalRx;                                             // SimulatedWater (yalnız benzetim)

namespace DisTxRxOlay
{
    /// <summary>
    /// Gönder / al DIŞARIDA: TX ve RX dizileri dış sistemin <c>DataReady</c> olayıyla gelir; kütüphane TX'i denetler,
    /// analiz eder, kaydeder (<see cref="RvsMeasurementFlow.Run(RvsCalibrationContext, TxRxData, RvsFlowOptions?, CancellationToken)"/>).
    ///
    /// "Ölçümü Başlat ▶" olayında:
    ///   1. ctx = e.Context                      ölçüm ayarlarının anlık görüntüsü (TX dalgası dahil)
    ///   2. _system.StartMeasurement(…)         dış sisteme kontrolün TX dalgasını ver ve gönder / al'ı başlat
    ///   3. await TxRxData.WaitForAsync(…)      DataReady olayını bekle (zaman aşımı, iptal)
    ///   4. RvsMeasurementFlow.Run(ctx, data)   TX denetimi → analiz → kayıt → sonuç
    /// TVR · RVS bilinen projektör · RVS yerine koyma — üçü de aynı; türü kontrol seçer.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Dış sistem ──────────────────────────────────────────────────────
        // GERÇEK kullanımda: _system = new MyExternalSystem(...);   // SİZİN IExternalTxRxSystem uygulamanız
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IExternalTxRxSystem _system = new SimulatedExternalSystem(Water);

        /// <summary>Gönder / al bu süre içinde bitmezse ölçüm zaman aşımıyla düşer.</summary>
        private static readonly TimeSpan DataTimeout = TimeSpan.FromSeconds(30);

        private CancellationTokenSource? _cts;

        public MainForm()
        {
            InitializeComponent();

            // RX dış sistemin sayısal sensöründen → kontrol de bunu bilmeli (tasarımcıda DigitalRxSensor = true).
            // RX bir DAQ AI'dan geliyorsa false yapın: o zaman RX kazancı Filtre / Ön Amfi kalibrasyonundan alınır.
            referenceCalibrationMeasurementControl1.DigitalRxSensor = true;
            labelRx.Text = "TX + RX: " + _system.Name + " (olay)";

            referenceCalibrationMeasurementControl1.MeasurementRequested += OnMeasurementRequested;
            referenceCalibrationMeasurementControl1.MethodChanged += (s, e) => UpdateButtons();
            buttonSubstitutionResult.Click += (s, e) => FinishSubstitution();
            buttonCancel.Click += (s, e) => _cts?.Cancel();
            Load += (s, e) => UpdateButtons();
        }

        private void UpdateButtons() =>
            buttonSubstitutionResult.Enabled = referenceCalibrationMeasurementControl1.IsSubstitution && _cts == null;

        private async void OnMeasurementRequested(object? sender, MeasurementRequestedEventArgs e)
        {
            if (_cts != null) return;                                   // ölçüm sürüyor
            var ctx = e.Context;                                        // UI iş parçacığında alınmış anlık görüntü
            _cts = new CancellationTokenSource();
            referenceCalibrationMeasurementControl1.Enabled = false;
            buttonCancel.Enabled = true;
            UpdateButtons();
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName}");
            try
            {
                var token = _cts.Token;
                var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası yok: " + ctx.Validation.ToText());
                double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;

                // 2–3. Olaya ÖNCE abone ol, SONRA başlat: veri çok hızlı gelse bile kaçmaz.
                //      Failed olayı da beklemeyi hata ile bitirir.
                var failed = new TaskCompletionSource<TxRxData>(TaskCreationOptions.RunContinuationsAsynchronously);
                EventHandler<Exception> onFailed = (s, ex) => failed.TrySetException(ex);
                _system.Failed += onFailed;
                TxRxData data;
                try
                {
                    Task<TxRxData> wait = TxRxData.WaitForAsync(h => _system.DataReady += h, h => _system.DataReady -= h,
                                                                DataTimeout, token);
                    _system.StartMeasurement(pkg.Samples, pkg.SampleRate, ctx.TxRxDistanceM / c);
                    Write($"Dış sisteme gönderildi: TX {pkg.Samples.Length} örnek · {pkg.SampleRate:0} Sa/s; veri bekleniyor…");
                    data = await await Task.WhenAny(wait, failed.Task);
                }
                finally { _system.Failed -= onFailed; }

                // 4. Kütüphane: TX denetimi (kontrolün dalgasıyla aynı mı) → analiz → kayıt → sonuç.
                var options = new RvsFlowOptions { Log = Write };       // TxCheck = Strict (varsayılan)
                RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, options, token));
                Write(r.ToText());
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                referenceCalibrationMeasurementControl1.Enabled = true;
                buttonCancel.Enabled = false;
                UpdateButtons();
            }
        }

        /// <summary>Yerine koyma: oturumun referans koşusu + SON test koşusu → M_test(f).</summary>
        private void FinishSubstitution()
        {
            try
            {
                var r = RvsMeasurementFlow.FinishSubstitution(referenceCalibrationMeasurementControl1.GetContext());
                Write(r.ToText());
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
```

İki ayrıntı: olaya **önce** abone olun, **sonra** başlatın; veri çok hızlı gelse bile kaçmaz. Dış sistemin hata olayı (`Failed`)
da beklemeyi bitirir, böylece form zaman aşımına kadar asılı kalmaz.

### 9.6 Olay: dış sistem veriyi kendiliğinden gönderiyorsa

Dış sistem kendi tetiğiyle ölçüyorsa ve veri "Ölçümü Başlat ▶"a basılmadan geliyorsa, olayda kontrolün o anki ayarlarını alıp
akışı çağırın. Kontrolün ayarları (`GetContext`) UI iş parçacığında okunur; olay ise sürücünün iş parçacığından gelir:

```csharp
_system.DataReady += OnExternalData;

private void OnExternalData(object? sender, TxRxData data)
{
    BeginInvoke(new Action(async () =>
    {
        if (_cts != null) return;                                        // bir ölçüm sürüyor
        var ctx = referenceCalibrationMeasurementControl1.GetContext();  // UI iş parçacığında
        if (!ctx.CanMeasure) { Write("Ölçüme hazır değil:\n" + ctx.Validation.ToText()); return; }
        try
        {
            var r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, new RvsFlowOptions { Log = Write }));
            Write(r.ToText());
        }
        catch (Exception ex) { Write("HATA: " + ex.Message); }
    }));
}
```

Bu yolda dış sistemin gönderdiği dalga ile kontroldeki ayarların aynı olduğunu siz sağlamalısınız (aynı Signal Editor
planı, aynı RVS Tx Vp). TX denetimi (§9.4) bir fark varsa ölçümü kaydetmeden durdurur.

### 9.7 TVR, RVS bilinen projektör, RVS yerine koyma

Üçü de aynı koddan geçer; hangisinin yapılacağını kontrolün **Ölçüm** ve **Yöntem** seçicileri belirler. Ekranda hazırlık
bölüm 8.5–8.7'deki gibidir (RX sayısal sensörse `DigitalRxSensor = true`, Filtre / Ön Amfi gerekmez).

| Ölçüm | Sonuç (`ValueDb`) | Ek adım |
|---|---|---|
| TVR | TVR, dB re 1 µPa·m/V | — |
| RVS bilinen projektör | RVS, dB re 1 V/µPa | — |
| RVS yerine koyma | Koşularda **L** (RVS değil) | Referans ve test koşusundan sonra `RvsMeasurementFlow.FinishSubstitution(ctx)` → M_test |

Yerine koymada her koşunun kendi `RxInputGainDb`'si kayda yazılır ve sonuç hesabında o koşunun değeri kullanılır; iki hidrofon
arasında sensör kazancını değiştirebilirsiniz.

### 9.8 Doğrulama (benzetim)

Dış sistem benzetimi: DAQ AO 1 MS/s; kendi saati olan 250 kHz sayısal sensör (+80 ppm), iç kazanç 20 dB, 16 bit, ±2,5 V. Veri
`DataReady` olayıyla arka plan iş parçacığından gelir.

| Deneme | Beklenen | Sonuç |
|---|---|---|
| TVR, olayla gelen diziler | 140,00 dB | 140,00 / 140,00 / 140,00 / 139,95 · `…_DIG-TVR`, cihaz adı `SourceName`'den |
| RVS bilinen projektör, olayla | −190,00 dB | −190,00 / −190,00 / −190,01 / −190,02 |
| `Run(ctx, tx[], rx[], 250000, 20, 2.5)` | 140,00 dB | 140,00 / 140,00 / 139,99 / 139,95 |
| Dış sistem TX'i %10 düşük gönderdi, `Strict` | Hata, kayıt yok | "tepe genlik 0,45 V, beklenen 0,5 V"; kayıt yazılmadı |
| Aynısı, `Warn` | Uyarı; −0,92 dB kayık sonuç | 139,09 / 139,09 / 139,08 / 139,06 |
| TX sonuna 5000 sıfır eklendi | Kabul | Uyarı yok |
| TX'in ilk yarısı sıfır | Hata | "dalga biçimi farklı" |
| TX null | Uyarı, kayıt yazılır | "TX dizisi verilmedi …" |
| RX boş | Hata | "RX verisi geçersiz: Samples boş." |
| `WaitForAsync`, veri gelmedi (0,2 s) | `TimeoutException` | Geldi |
| `WaitForAsync`, iptal | `OperationCanceledException` | Geldi |
| Yerine koyma: referans −190 (sensör 20 dB), test −185 (sensör 14 dB) | −185,00 dB | −185,00 / −185,00 / −184,99 / −185,00 |
| `DigitalRxSensor = false`, `RxInputGainDb` = 20 verildi | Uyarı, `…_DAQ-TVR` | Geldi |

### 9.9 Sık hatalar

| Belirti | Neden | Çözüm |
|---|---|---|
| "Gönderilen TX, kontrolün TX dalgasıyla uyuşmuyor" | Dış sistem başka genlik / plan gönderdi | Dış sisteme `ctx.TxPackage.Samples`'ı verin. Bilerek farklıysa `TxCheck = Warn` (sonuç kayar). |
| `TimeoutException`: "TX / RX verisi … içinde gelmedi" | Olay hiç tetiklenmedi ya da `StartMeasurement`'tan önce abone olunmadı | Önce `WaitForAsync`, sonra `StartMeasurement` (§9.5). Dış sistemin hata olayını da dinleyin. |
| İlk / son pulse bulunamadı | RX TX'ten sonra başladı ya da son pulse'tan önce durdu | §9.1'deki kurallar |
| Sonuç sabit bir dB kadar kayık | `RxInputGainDb` ya da volt dönüşümü hatalı | §8.9'daki gibi |
| "Ölçüme hazır değil" (§9.6) | Veri geldiğinde ekranda eksik ayar vardı | Hazır olma listesini tamamlayın |

### 9.10 "Ölçümü Başlat" başka bir formdaysa (`samples/DisTxRxOlayAyriForm`)

§9.5'te ölçüm, kontrolün kendi "Ölçümü Başlat ▶" butonuyla başlıyordu: kontrol `MeasurementRequested` olayını tetikliyor, ölçüm
kodu o olayın işleyicisinde çalışıyordu. Buton başka bir formdaysa (ayrı bir kumanda penceresi, ana menü, araç çubuğu …) bu olaya
gerek yoktur. Ölçüm için gereken tek şey `ctx`'tir ve `ctx` her zaman `control.GetContext()` ile alınabilir.

Kütüphane tarafında değişen bir şey yok; `RvsMeasurementFlow.Run` aynıdır. Değişen yalnız sizin kodunuzun yeridir: ölçüm kodu olay
işleyicisinden çıkıp **formlardan bağımsız bir sınıfa** taşınır ve her form o sınıfı çağırır.

```mermaid
flowchart LR
    subgraph MF["MainForm"]
      C["ReferenceCalibrationMeasurementControl<br/>ShowStartButton = false"]
    end
    subgraph KF["KumandaForm"]
      B{{"Ölçümü Başlat ▶"}}
    end
    B -- "MeasureAsync(this)" --> S
    subgraph S["MeasurementService (sizin)"]
      direction TB
      S1["1 · ctx = control.GetContext()<br/>hazır mı · uyarı onayı"] --> S2["2 · dış sistem: StartMeasurement → DataReady"]
      S2 --> S3["3 · RvsMeasurementFlow.Run(ctx, data)"]
    end
    C -. "GetContext()" .-> S1
    C -. "ReadinessChanged · MethodChanged" .-> KF
```

| Adım | Kontrolün kendi butonuyla (§9.5) | Başka formdan (bu bölüm) |
|---|---|---|
| Başlatma | Kontrol `MeasurementRequested(ctx)` tetikler | Sizin butonunuz `MeasurementService.MeasureAsync()` çağırır |
| `ctx` | `e.Context` | `control.GetContext()`, UI iş parçacığında |
| "Hazır değil" ve uyarı sorusu | Kontrol yapar (`ConfirmWarningsBeforeStart`) | **Sizin kodunuz** yapar: `ctx.CanMeasure`, `ctx.State == ReadyWithWarnings` |
| Butonun açık / kapalı olması | Kontrol yapar | Siz: `control.ReadinessChanged`, `control.MethodChanged`, `control.CanMeasure` |
| Kontrolün butonu | Görünür | Tasarımcıda `ShowStartButton = false` |
| Gönder / al + analiz | Aynı | Aynı |

İki formun aynı uygulamada olması yeterli. Kumanda formu, kontrolün bulunduğu formun sahipliğinde açılır (`Show(this)`). Bu yüzden
`GetContext()` her iki formun butonundan da aynı UI iş parçacığında çağrılır.

**Dosyalar:**

| Dosya | İçinde |
|---|---|
| `MeasurementService.cs` | Ölçümü yürüten sınıf: hazır olma ve uyarı onayı, dış sistem, `RvsMeasurementFlow.Run`, iptal, yerine koyma sonucu |
| `MainForm.cs`, `MainForm.Designer.cs` | Kontrolün olduğu form (`ShowStartButton = false`); servisi kurar ve kumanda formunu açar |
| `KumandaForm.cs`, `KumandaForm.Designer.cs` | "Ölçümü Başlat", "İptal", "Yerine koyma sonucu" butonları, hazır olma satırı, sonuç |
| `ExternalSystem.cs` | `DisTxRxOlay`'dan bağlantıyla alınır (`IExternalTxRxSystem` + benzetim) |
| `Simulation.cs` | `DaqTxSayisalRx`'ten bağlantıyla alınır (yalnız benzetim) |

#### `MeasurementService.cs`

`RunMeasurementAsync`, §9.5'teki `OnMeasurementRequested`'in `try` bloğundaki kodun aynısıdır; tek fark `ctx`'in dışarıdan
gelmesidir. Bu metot kütüphanede değil, bu sınıftadır (sizin kodunuz).

```csharp
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;               // TxRxData
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsMeasurementFlow
using DisTxRxOlay;                                                // IExternalTxRxSystem (ExternalSystem.cs, bağlantılı)

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// Ölçümü YÜRÜTEN sınıf — formlardan bağımsız. Ölçüm ayarları kontrolde, "Ölçümü Başlat" hangi formda olursa olsun
    /// o form yalnız <see cref="MeasureAsync"/>'i çağırır.
    ///
    /// Bu sınıf SİZİN kodunuzdur (kütüphanede değil). İçinde üç adım var:
    ///   1. ctx = control.GetContext()               ölçüm ayarlarının anlık görüntüsü (UI iş parçacığında)
    ///      + hazır mı / uyarılar onaylandı mı         (kontrolün kendi butonu bunu kendisi yapıyordu)
    ///   2. dış sistem: StartMeasurement → DataReady  gönder / al DIŞARIDA; TX ve RX dizileri olayla gelir
    ///   3. RvsMeasurementFlow.Run(ctx, data)         KÜTÜPHANE: TX denetimi → analiz → kayıt → sonuç
    /// </summary>
    public sealed class MeasurementService
    {
        private readonly ReferenceCalibrationMeasurementControl _control;
        private readonly IExternalTxRxSystem _system;
        private CancellationTokenSource? _cts;

        public MeasurementService(ReferenceCalibrationMeasurementControl control, IExternalTxRxSystem system)
        {
            _control = control ?? throw new ArgumentNullException(nameof(control));
            _system = system ?? throw new ArgumentNullException(nameof(system));
        }

        /// <summary>Gönder / al bu süre içinde bitmezse ölçüm zaman aşımıyla düşer.</summary>
        public TimeSpan DataTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>Ölçüm sürüyor.</summary>
        public bool IsRunning => _cts != null;

        /// <summary>Ölçüm başlatılabilir: ölçüm sürmüyor ve kontrolün hazır olma listesi tamam.</summary>
        public bool CanStart => !IsRunning && _control.CanMeasure;

        /// <summary>Yerine koyma sonucu istenebilir (RVS · referans hidrofonla karşılaştırma seçili).</summary>
        public bool CanFinishSubstitution => !IsRunning && _control.IsSubstitution;

        /// <summary><see cref="IsRunning"/> / <see cref="CanStart"/> değişmiş olabilir (UI iş parçacığında tetiklenir).</summary>
        public event EventHandler? StateChanged;

        /// <summary>İlerleme ve sonuç satırları (herhangi bir iş parçacığından gelebilir).</summary>
        public event EventHandler<string>? Output;

        /// <summary>
        /// Ölçümü başlatır ve bitmesini bekler. UI iş parçacığından çağırın (herhangi bir formun butonundan).
        /// Hazır değilse ya da kullanıcı uyarıları onaylamazsa null döner.
        /// </summary>
        /// <param name="owner">Mesaj kutularının sahibi olacak form (butonun bulunduğu form).</param>
        public async Task<RvsFlowResult?> MeasureAsync(IWin32Window? owner = null)
        {
            if (IsRunning) return null;

            // ── 1. Ayarlar + hazır olma ─────────────────────────────────────
            RvsCalibrationContext ctx = _control.GetContext();          // UI iş parçacığında
            if (!ctx.CanMeasure)
            {
                Write("Ölçüme hazır değil:\n" + ctx.Validation.ToText());
                MessageBox.Show(owner, ctx.Validation.ToText(), "Ölçüme hazır değil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            // Kontrolün kendi butonu uyarıları ConfirmWarningsBeforeStart'a göre soruyordu; başka formdan başlatınca biz soruyoruz.
            if (ctx.State == ReadinessState.ReadyWithWarnings && _control.ConfirmWarningsBeforeStart)
            {
                string text = string.Join(Environment.NewLine, ctx.Validation.Problems.Select(p => "• " + p.Title + ": " + p.Message));
                if (MessageBox.Show(owner, "Uyarılar var:" + Environment.NewLine + Environment.NewLine + text +
                                    Environment.NewLine + Environment.NewLine + "Ölçüme yine de başlansın mı?",
                                    "Ölçümü Başlat", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return null;
            }

            _cts = new CancellationTokenSource();
            _control.Enabled = false;                                   // ölçüm sürerken ayarlar değişmesin
            StateChanged?.Invoke(this, EventArgs.Empty);
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName}");
            try
            {
                RvsFlowResult r = await RunMeasurementAsync(ctx, _cts.Token);
                Write(r.ToText());
                return r;
            }
            catch (OperationCanceledException) { Write("İptal edildi."); return null; }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(owner, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                _control.Enabled = true;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Sürmekte olan ölçümü iptal eder (veri beklenirken ya da analizde).</summary>
        public void Cancel() => _cts?.Cancel();

        /// <summary>Yerine koyma: oturumun referans koşusu + SON test koşusu → M_test(f).</summary>
        public RvsFlowResult? FinishSubstitution(IWin32Window? owner = null)
        {
            try
            {
                var r = RvsMeasurementFlow.FinishSubstitution(_control.GetContext());
                Write(r.ToText());
                return r;
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(owner, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        // ── 2–3. Dış sistem + kütüphane ─────────────────────────────────────
        // DisTxRxOlay/MainForm.OnMeasurementRequested'in try bloğundaki kodun aynısı; yalnız ctx dışarıdan geliyor.
        private async Task<RvsFlowResult> RunMeasurementAsync(RvsCalibrationContext ctx, CancellationToken token)
        {
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası yok: " + ctx.Validation.ToText());
            double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;

            // Olaya ÖNCE abone ol, SONRA başlat: veri çok hızlı gelse bile kaçmaz. Failed da beklemeyi bitirir.
            var failed = new TaskCompletionSource<TxRxData>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<Exception> onFailed = (s, ex) => failed.TrySetException(ex);
            _system.Failed += onFailed;
            TxRxData data;
            try
            {
                Task<TxRxData> wait = TxRxData.WaitForAsync(h => _system.DataReady += h, h => _system.DataReady -= h,
                                                            DataTimeout, token);
                _system.StartMeasurement(pkg.Samples, pkg.SampleRate, ctx.TxRxDistanceM / c);
                Write($"Dış sisteme gönderildi: TX {pkg.Samples.Length} örnek · {pkg.SampleRate:0} Sa/s; veri bekleniyor…");
                data = await await Task.WhenAny(wait, failed.Task);
            }
            finally { _system.Failed -= onFailed; }

            // KÜTÜPHANE: TX denetimi (kontrolün dalgasıyla aynı mı) → analiz → kayıt → sonuç.
            var options = new RvsFlowOptions { Log = Write };            // TxCheck = Strict (varsayılan)
            return await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, options, token));
        }

        private void Write(string text) => Output?.Invoke(this, text);
    }
}
```

#### `KumandaForm.cs`

```csharp
using System;
using System.Windows.Forms;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsFlowResult

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// "Ölçümü Başlat" BAŞKA BİR FORMDA. Bu form ölçüm ayarlarını bilmez; yalnız <see cref="MeasurementService"/>'i çağırır.
    /// Kontrolün hazır olma durumunu izlemek için kontrolün olaylarına abone olur (butonların açık / kapalı olması için).
    /// </summary>
    public partial class KumandaForm : Form
    {
        private readonly MeasurementService _service;
        private readonly ReferenceCalibrationMeasurementControl _control;

        public KumandaForm(MeasurementService service, ReferenceCalibrationMeasurementControl control)
        {
            InitializeComponent();
            _service = service;
            _control = control;

            buttonStart.Click += async (s, e) =>
            {
                RvsFlowResult? r = await _service.MeasureAsync(this);   // ayarlar kontrolden, mesajlar bu formun önünde
                if (r != null) textResult.Text = r.ToText().Replace("\n", Environment.NewLine);
            };
            buttonCancel.Click += (s, e) => _service.Cancel();
            buttonSubstitutionResult.Click += (s, e) =>
            {
                RvsFlowResult? r = _service.FinishSubstitution(this);
                if (r != null) textResult.Text = r.ToText().Replace("\n", Environment.NewLine);
            };

            // Buton durumları: kontrolün hazır olma durumu, ölçüm türü / yöntemi ve ölçümün sürüp sürmediği.
            _control.ReadinessChanged += OnControlChanged;
            _control.MethodChanged += OnControlChanged;
            _service.StateChanged += OnControlChanged;
            FormClosed += (s, e) =>
            {
                _control.ReadinessChanged -= OnControlChanged;
                _control.MethodChanged -= OnControlChanged;
                _service.StateChanged -= OnControlChanged;
            };
            Load += (s, e) => UpdateUi();
        }

        private void OnControlChanged(object? sender, EventArgs e) => UpdateUi();

        private void UpdateUi()
        {
            if (IsDisposed) return;
            buttonStart.Enabled = _service.CanStart;
            buttonCancel.Enabled = _service.IsRunning;
            buttonSubstitutionResult.Enabled = _service.CanFinishSubstitution;
            labelReadiness.Text = _service.IsRunning
                ? "Ölçüm sürüyor…"
                : "Hazır olma: " + _control.ReadinessState + " — " + _control.Report.Summary;
        }
    }
}
```

#### `MainForm.cs`

```csharp
using System;
using System.Drawing;
using System.Windows.Forms;
using DaqTxSayisalRx;                                             // SimulatedWater (yalnız benzetim)
using DisTxRxOlay;                                                // IExternalTxRxSystem, SimulatedExternalSystem

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// Ölçüm AYARLARININ olduğu form: kontrol burada, kendi "Ölçümü Başlat" butonu gizli (tasarımcıda ShowStartButton = false).
    /// Ölçümü <see cref="KumandaForm"/> başlatır; ikisi de aynı <see cref="MeasurementService"/>'i kullanır.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Dış sistem ──────────────────────────────────────────────────────
        // GERÇEK kullanımda: _system = new MyExternalSystem(...);   // SİZİN IExternalTxRxSystem uygulamanız
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IExternalTxRxSystem _system = new SimulatedExternalSystem(Water);

        private readonly MeasurementService _service;
        private KumandaForm? _kumanda;

        public MainForm()
        {
            InitializeComponent();

            _service = new MeasurementService(referenceCalibrationMeasurementControl1, _system);
            _service.Output += (s, text) => Write(text);

            // Kumanda formu: bu formun sahipliğinde (önünde durur, bununla kapanır), sağ kenarına yerleşir.
            Shown += (s, e) =>
            {
                _kumanda = new KumandaForm(_service, referenceCalibrationMeasurementControl1);
                _kumanda.Location = new Point(Right - _kumanda.Width - 24, Top + 80);
                _kumanda.Show(this);
            };
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
```

**Kendi uygulamanızda:**
- **Dış sistem:** `MainForm`'daki `_system` satırını kendi `IExternalTxRxSystem` uygulamanızla değiştirin.
- **Başlatma:** "Ölçümü Başlat" hangi formdaysa o form `_service.MeasureAsync(this)` çağırsın. Formlar servise kurucu üzerinden
  erişir (örnekte `new KumandaForm(_service, control)`).
- **Kontrolün butonunu da kullanmak isterseniz:** `ShowStartButton` açık kalsın ve olayı servise bağlayın. Bu durumda
  `MeasureAsync` yerine `ctx`'i alan bir metot gerekir, çünkü kontrol hazır olma denetimini ve uyarı sorusunu zaten yapmıştır.
  Bunun için `RunMeasurementAsync`'i `public` yapıp olay işleyicisinden çağırmanız yeterli:
  `control.MeasurementRequested += async (s, e) => await service.RunMeasurementAsync(e.Context, CancellationToken.None);` (iptal gerekiyorsa servisteki `_cts`'i burada da kurun).
- **TX'i DAQ'tan, RX'i sensörden kendiniz yönetiyorsanız** (bölüm 8): aynı yapı geçerli. `RunMeasurementAsync` içinde 2–3. adımların
  yerine `RvsMeasurementFlow.Run(ctx, _tx, _rx, options, token)` çağrılır.

---

## 10. Çok konumlu karşılaştırma: Referans Seti ve HUT serisi (robot / konumlama sistemiyle)

Bölüm 7 tek konumda, iki koşuyla (referans + test) yerine koymadır. Bu bölüm aynı yöntemi **n konumda** ve **iki ayrı zamanda**
yapar. Örneğin konumları bir robot ya da konumlama sistemi yönetir; referans hidrofon bugün ölçülür, test hidrofonu (HUT) 22 gün
sonra ölçülür.

| Adım | Ne olur | RX | Sonuç |
|---|---|---|---|
| **1 · Referans Seti** | Referans hidrofon n konumda ölçülür. TX sabit, d konuma göre değişir. | DAQ AI | `reference-set.json`: konum başına L_ref, TVR_k = L_ref − M_ref + 20·lg d. 1 yıl geçerli. |
| **2 · HUT serisi** | HUT, setteki konumların hepsinde ya da bir kısmında, istediğiniz sırada ölçülür. | Sayısal hidrofon (FTDI …), kazanç 0 dB | Konum başına M_test,k(f) = M_ref + (L_HUT,k − L_ref,k) ve kalibrasyon dosyası; `hut-series.json` özeti |

Referans hidrofon ile HUT havuzda aynı anda bulunmaz. Ayrıca bir doğrulama ölçümü yapılmaz. Tasarımın tamamı (sorular, kararlar,
denetimler): [Referans-Seti-Senaryosu.md](Referans-Seti-Senaryosu.md). Çalışan örnek: **`samples/ReferansSetiY1Benzetim`**
(robot, DAQ ve FTDI benzetimi; adımlar aynı belgenin §13'ünde).

> **Paket sürümü:** seri API'si 26.12.06.12, Kalibrasyon Arama ▸ Referans Setleri sekmesi 26.12.06.13, sekmenin bölgelerini göster / gizle (`ReferansSetleri.*`) 26.12.06.14, seri klasör adları 26.12.06.15, sonuç olayları ve `HutSeriesResult.Load` 26.12.06.16, ayrı klasörler (`ReferenceSetsFolder`, `HutSeriesFolder`) 26.12.06.17 ve sonrası.

### 10.1 Ekranda hazırlık (bir kez)

| Yer | Ayar |
|---|---|
| Başlık | Ölçüm **RVS** · Yöntem **Referans hidrofon ile karşılaştırma**. "Adım" seçicisi seride kullanılmaz. |
| Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı | Referans hidrofonun kalibrasyon dosyası (zorunlu) |
| Kalibrasyon Arama/Gözlem ▸ Güç Amfisi | PA dosyası ya da sabit kazanç (set ile HUT serisinde aynı olmalı; farklıysa uyarı) |
| Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi | **Referans zincirinin** (DAQ AI önündeki) kazancı. HUT zinciri bunu kullanmaz: HUT kazancı `HutSeriesStart.HutGainDb`'dir. |
| Signal Editor, RVS Tx Vp | Pulse planı ve genlik. **Set ile HUT serisinde aynı plan** olmalı (frekans, PW, PRI, Vp); HUT planı setinkinin alt kümesi olabilir. |
| Havuz / Konum | Su sıcaklığı ve geometri. Mesafe (d) buradan değil, seride her konum için **sizden** gelir. |
| Yerine Koyma sekmesi | Yalnız elektriksel yükleme (kablo, kapasitans) ayarları kullanılır; oturum ve koşu listesi seriye karışmaz. |

Hazır olma rozeti "HAZIR" ya da "UYARILARLA HAZIR" olmalıdır. Seri başlarken kontrol bunu yeniden denetler, ayarları **dondurur**
ve kendini kilitler (`Enabled = false`). Kilit `Complete` ya da `Cancel` ile açılır.

### 10.2 Akış

```
 Sizin uygulamanız (robot + DAQ + FTDI)                         Kontrol / kütüphane
 ───────────────────────────────────────────────                ─────────────────────────────────────────────
 "Referans Seti ölç"
   rs = control.BeginReferenceSet(start)  ───────────────────►  ayarlar donar, kontrol kilitlenir
   her konum k:
     robot → k
     DAQ: rs.TxSamples gönder, AI ile al → TxRxData
     rs.AddPosition(k.Id, d_k, data)      ───────────────────►  analiz, …_DAQ-RVS koşusu, L_ref, TVR_k
     (geçersizse aynı k'yı yeniden ölç: yerine geçer)
   set = rs.Complete()                    ───────────────────►  ReferenceSets\RS_…\reference-set.json

 … günler sonra …

 "HUT ölç"
   hut = control.BeginHutSeries(start)    ───────────────────►  set seçimi + denetimler (engel → ReferenceSetException)
   her konum k (sette olanlar, sıra serbest):
     robot → k
     DAQ: hut.TxSamples gönder, FTDI ile al → TxRxData
     hut.AddPosition(k.Id, d_k, data)     ───────────────────►  eşleştirme (kimlik + d ±5 mm), …_DIG-RVS koşusu,
                                                                M_test,k, kalibrasyon dosyası
   res = hut.Complete()                   ───────────────────►  HutSeries\HUT_…\hut-series.json
```

### 10.3 Kod

Aşağıdaki kod örnekteki `MainForm.cs`'in sadeleştirilmiş hâlidir. `MoveTo`, `SendAndReceiveDaq` ve `SendAndReceiveFtdi`
sizin sürücülerinizdir; geri kalanı aynen kalır.

```csharp
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AcousticMeasurements.Measurement.Acquisition;               // TxRxData
using AcousticMeasurements.Measurement.ReferenceSets;             // ReferenceSet, ReferenceSetException
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;       // ReferenceCalibrationMeasurementControl
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // ReferenceSetSeries, HutSeries, …

public sealed record Position(string Id, double DistanceM);

public sealed class SubstitutionSeriesRunner
{
    private readonly ReferenceCalibrationMeasurementControl _control;
    public SubstitutionSeriesRunner(ReferenceCalibrationMeasurementControl control) => _control = control;

    // ── Sizin sürücüleriniz ──
    public Func<Position, Task> MoveTo = _ => Task.CompletedTask;                        // robot
    public Func<double[], double, TxRxData> SendAndReceiveDaq = null!;                   // TX: DAQ AO, RX: DAQ AI (referans)
    public Func<double[], double, TxRxData> SendAndReceiveFtdi = null!;                  // TX: DAQ AO, RX: FTDI (HUT)
    public Action<string> Log = _ => { };

    /// <summary>1 · Referans Seti. UI iş parçacığından çağırın.</summary>
    public async Task<ReferenceSet> MeasureReferenceSetAsync(IReadOnlyList<Position> positions, string projectorName,
                                                             string projectorSerial, CancellationToken ct)
    {
        ReferenceSetSeries rs = _control.BeginReferenceSet(new ReferenceSetSeriesStart
        {
            Label = "Havuz ortası",
            ProjectorName = projectorName,                     // zorunlu: setin kimliğinin parçası
            ProjectorSerial = projectorSerial
        });
        try
        {
            foreach (var k in positions)
            {
                SeriesPositionResult r = await MeasureAsync(rs, k, ct);
                if (!r.IsValid) r = await MeasureAsync(rs, k, ct);          // aynı konum → yerine geçer
                Log(r.ToText());
            }
            ReferenceSet set = rs.Complete();                              // geçersiz konum kaldıysa ReferenceSetException
            Log($"Referans Seti: {set.Id} · TVR farkı {set.TvrConsistency?.MaxSpreadDb:0.00} dB");
            return set;
        }
        finally { if (rs.IsActive) rs.Cancel(); }                          // hata / iptal: kaydetmeden bitir, kilidi aç
    }

    private async Task<SeriesPositionResult> MeasureAsync(ReferenceSetSeries rs, Position k, CancellationToken ct)
    {
        await MoveTo(k);
        TxRxData data = await Task.Run(() => SendAndReceiveDaq(rs.TxSamples, rs.TxSampleRateHz), ct);
        return await rs.AddPositionAsync(k.Id, k.DistanceM, data, ct: ct);
    }

    /// <summary>2 · HUT serisi. UI iş parçacığından çağırın.</summary>
    public async Task<HutSeriesResult> MeasureHutAsync(IReadOnlyList<Position> positions, string hutLabel, string projectorName,
                                                       string projectorSerial, bool setupUnchangedConfirmed, CancellationToken ct)
    {
        HutSeries hut = _control.BeginHutSeries(new HutSeriesStart     // engel varsa ReferenceSetException (Issues listesiyle)
        {
            ReferenceSet = null,                               // null = Referans Setleri sekmesinde seçili; seçim yoksa en yeni geçerli
            HutLabel = hutLabel,                               // ör. "D70 SN777" → kalibrasyon dosyasının adı
            HutGainDb = 0,                                     // sayısal hidrofonun kazanç ayarı
            ProjectorName = projectorName,                     // setteki projektörle aynı olmalı
            ProjectorSerial = projectorSerial,
            SetupUnchangedConfirmed = setupUnchangedConfirmed, // kullanıcının onayı; yoksa seri başlamaz
            Test = null                                        // Geçti / Kaldı: null = Test Ayarları sekmesinin kriteri (26.12.06.21)
        });
        try
        {
            foreach (var w in hut.StartCheck.Warnings) Log("Uyarı: " + w.Message);
            foreach (var k in positions)
            {
                await MoveTo(k);
                TxRxData data = await Task.Run(() => SendAndReceiveFtdi(hut.TxSamples, hut.TxSampleRateHz), ct);
                try { Log((await hut.AddPositionAsync(k.Id, k.DistanceM, data, ct)).ToText()); }
                catch (ReferenceSetException ex) { Log("Konum atlandı: " + ex.Message); }   // sette yok / d farkı > 5 mm
            }
            return hut.Complete();                                         // hut-series.json
        }
        finally { if (hut.IsActive) hut.Cancel(); }                        // iptal: ölçülenler "Eksik" özetiyle kaydedilir
    }
}
```

`TxRxData` oluşturma (bölüm 9.3):

```csharp
// Referans: RX = DAQ AI. Kazanç Kalibrasyon Arama ▸ Filtre / Ön Amfi'den alınır; rxInputGainDb verilmez.
var refData = new TxRxData(tx, aiVolts, aiSampleRateHz, rxFullScaleVolts: aiRangeVolts);

// HUT: RX = sayısal hidrofon (volt). Kazanç HutSeriesStart.HutGainDb'den alınır (burada verilen yok sayılır).
var hutData = new TxRxData(tx, ftdiVolts, ftdiSampleRateHz, rxFullScaleVolts: sensorFullScaleVolts);
```

**Kurallar:**

- `Begin…` ve `Complete` / `Cancel` UI iş parçacığında çağrılır. `AddPosition` çağıran iş parçacığında çalışır; `AddPositionAsync` ise arka planda çalışır.
- Aynı anda tek seri sürer. İkinci `Begin…` çağrısı `InvalidOperationException` verir.
- `rs.TxSamples` serinin başında dondurulan dalgadır; her konumda aynısını gönderin.
- Konum kimliği büyük / küçük harfe duyarlı değildir. d, metre cinsinden ve sizin sisteminizden gelir; Havuz / Konum'daki mesafe kullanılmaz.
- `x`, `y`, `z` (isteğe bağlı) referans serisinde konumla birlikte sete yazılır: `rs.AddPosition(id, d, data, x, y, z)`.

### 10.4 Denetimler

`BeginHutSeries` ve `hut.AddPosition` şunları denetler. Engel `ReferenceSetException` olarak gelir; `ex.Issues` listesinde kodlar
bulunur (kodla karşılaştırın, metinle değil).

| Kod | Tür | Ne zaman |
|---|---|---|
| `RS_INVALIDATED` | Engel | Set "geçersiz" işaretli |
| `RS_EXPIRED` | Engel | Setin süresi dolmuş (varsayılan 365 gün; 30 gün kala bilgi) |
| `RS_PROJECTOR` | Engel | Projektör adı / seri no setinkinden farklı (boşsa `RS_PROJECTOR_UNKNOWN` uyarısı) |
| `RS_PLAN` | Engel | Sinyal planı farklı: sette olmayan frekans, farklı PW / PRI ya da Vp (±0,05 dB) |
| `RS_SETUP_CONFIRM` | Engel | `SetupUnchangedConfirmed = false` |
| `RS_WATER_TEMP` | Uyarı | Su sıcaklığı farkı > 2 °C |
| `RS_PA`, `RS_REF_CAL` | Uyarı | PA ya da referans hidrofon kalibrasyonu setinkinden farklı |
| `RS_HUT_GAIN` | Uyarı | `HutGainDb` 0 değil |
| `RS_POSITION_UNKNOWN` | Engel (konum) | Konum sette yok (mesajda setteki konumlar) |
| `RS_DISTANCE` / `RS_DISTANCE_INVALID` | Engel (konum) | d setteki d'den ±5 mm'den fazla farklı / geçersiz d |

Eşikler `HutSeriesStart.Limits` (`ReferenceSetLimits`) ile değiştirilebilir. Referans serisinde `rs.Complete()` şu durumda tamamlanmaz:
bir konumda herhangi bir frekans geçersizse ya da planda olup ölçülmemiş bir frekans varsa. O konumu yeniden ölçün.

### 10.5 Kalibrasyon Arama ▸ "Referans Setleri" sekmesi

Kayıtlı setler burada listelenir: durum, tarih, cihazlar, konumlar, frekanslar, TVR farkı. Seçilen set için konum başına L_ref /
TVR_k eğrileri ve konumlar arası TVR farkı çizilir. Bu sekmeden şunlar yapılır:

- **"HUT ölçümünde bunu kullan":** seçim kalıcıdır. `HutSeriesStart.ReferenceSet = null` iken bu set kullanılır.
- **"Otomatik":** kullanılabilir en yeni set kullanılır.
- **"Geçersiz işaretle…" / "Geçerli yap"**.

Koddan:

```csharp
control.SelectedReferenceSetId = null;                       // otomatik
ReferenceSet? set = control.GetSelectedReferenceSet();      // BeginHutSeries'in kullanacağı set
ReferenceSetStore store = control.GetReferenceSetStore();   // List / Load / Invalidate / Revalidate
control.ShowReferenceSetsTab = false;                        // sekmeyi gizle (= ReferansSetleri.ShowTab)
control.ReferansSetleri.ShowValidityButtons = false;         // bölgeleri göster / gizle (ShowSetList, ShowChart, ShowDetails …)
```

Ayrıntı: [Referans-Seti-Senaryosu.md §14](Referans-Seti-Senaryosu.md).

### 10.6 Kayıt yerleri

```
<RunRoot>\                                   (boş = %AppData%\PulseSweep)
  <seri başlangıcı>_DAQ-RVS_RS-<konum>\      ← referans koşuları (konum başına; yeniden ölçüm …_RS-K3_2; Workbench / Offline Analysis)
  ReferenceSets\RS_<referans>_<projektör>_<tarih>\reference-set.json
  <seri başlangıcı>_DIG-RVS_HUT-<konum>\     ← HUT koşuları
  HutSeries\HUT_<etiket>_<tarih>_r<tekrar>\
    hut-series.json                          ← set bağlantısı, konum başına M_test, konumlar arası özet
    <konum>\<HUT>_….json                     ← konum başına hidrofon kalibrasyon dosyası (Calibration Library biçimi)
```

Referans Setleri ve HUT serileri ayrı klasörlere de yazılabilir: `ReferenceSetsFolder`, `HutSeriesFolder` (boş = `<RunRoot>\ReferenceSets`, `<RunRoot>\HutSeries`). Ekrandan Referans Setleri sekmesinin Klasörler bölümünden de seçilir. Hangi dosyada ne olduğu, ayar dosyaları ve taşıma: [Referans-Seti-Senaryosu.md §15](Referans-Seti-Senaryosu.md).

Koşu manifestlerinde `Series` bloğu (seri kimliği, rol, konum, d) ve `RvsComparison` bloğu bulunur. Set, koşu klasörlerini
`RunRoot`'a göre **göreli** saklar: `RunRoot` taşınınca set bozulmaz.

### 10.7 Sık hatalar

| Belirti | Neden / çözüm |
|---|---|
| `BeginReferenceSet`: "Projektör adı ya da seri no gerekli" | `ProjectorName` / `ProjectorSerial` boş |
| `Begin…`: "Seri başlatılamaz: • …" | Maddeler: Ölçüm / Yöntem RVS + karşılaştırma değil, referans hidrofon kalibrasyonu yüklü değil, TX dalgası yok ya da hazır olma listesinde hata var |
| `BeginHutSeries`: "Kullanılabilir Referans Seti yok" | Hiç set yok, ya da hepsi geçersiz / süresi dolmuş |
| `BeginHutSeries`: "Seçili Referans Seti bulunamadı" | Seçili setin klasörü silinmiş ya da `RunRoot` değişmiş. Sekmeden başka set seçin ya da "Otomatik". |
| `rs.Complete()`: "Referans Seti tamamlanamaz." (`ex.Issues`: `RS_POSITION_INVALID` K3 · 40 kHz …) | O konumu yeniden ölçün (`AddPosition` aynı kimlikle) |
| Bütün konumlarda M_test ~20 dB kaymış | Referans zinciri kazancı yanlış: Filtre / Ön Amfi seçimi gerçek ön amfiyle uyuşmuyor (seçilmezse 20 dB varsayılır) |
| HUT konumları arasında büyük fark, referansta yok | HUT'un takıldığı yer ya da d gerçekte farklı; d ±5 mm denetimi yalnız Y1'in verdiği değeri denetler |
| Seri sürerken kontrol gri | Beklenen davranış: seri boyunca kilitli. `Complete` ya da `Cancel` çağrılmadıysa kilit kalır; `finally` içinde `Cancel` çağırın. |
| "Bir seri zaten sürüyor" | Önceki seri bitirilmedi (`IsSeriesActive`, `ActiveSeries`) |

### 10.8 Sonuçları başka bir forma göndermek ve sonradan okumak (26.12.06.16)

Konum başına M_test dört yoldan alınabilir:

| Yol | Ne zaman | İş parçacığı |
|---|---|---|
| `AddPosition` / `AddPositionAsync` dönüşü, `hut.Complete()` dönüşü | Ölçüm döngüsünün içinde | Çağıran |
| Kontrolün olayları `HutPositionMeasured`, `HutSeriesCompleted` (referans için `ReferencePositionMeasured`, `ReferenceSetCompleted`) | Döngüye dokunmadan, ör. ayrı bir grafik formu | **UI** (Invoke gerekmez) |
| Serinin olayları `series.PositionMeasured`, `series.Completed` | Kontrolsüz kullanımda | `AddPosition`'ı çağıran |
| `HutSeriesResult.Load(hut-series.json ya da seri klasörü)`, `HutSeriesResult.List(runRoot)`, `control.ListHutSeries()` | Günler sonra | Herhangi biri |

```csharp
var grafik = new SonucGrafikForm();                    // sizin formunuz (örnekte: samples/ReferansSetiY1Benzetim/SonucGrafikForm.cs)
grafik.Show(this);

control.HutPositionMeasured += (s, e) =>               // e.Result.Points: FrequencyHz, ValueDb = M_test, IsValid
    grafik.AddPosition(e.SeriesId, e.Result);
control.HutSeriesCompleted += (s, e) =>                // e.IsComplete: Tamamlandı / iptal → Eksik
    grafik.ShowSeries(e.Result);                       // e.Result.Summary: frekans başına ortalama, fark, std

// Sonradan:
foreach (var entry in control.ListHutSeries())          // <RunRoot>\HutSeries, yeniden eskiye
    Debug.WriteLine(entry.Result?.ToString() ?? entry.Folder + " okunamadı: " + entry.Error);
HutSeriesResult res = HutSeriesResult.Load(@"…\HutSeries\HUT_D70-SN777_20261228_210000_r1");
grafik.ShowSeries(res);
```

- `HutSeriesCompleted`, iptalde de gelir; bunun için en az bir konumun ölçülmüş olması gerekir (`Status = "Eksik"`).
- `Load` edilen sonuçta yollar mutlaktır: `RunFolder`, `ReferenceRunFolder`, `CalibrationFile`. Konumlar d'ye göre sıralıdır. `Substitution` ayrıntısı dosyada yoktur (null).
- Olay işleyicisinde uzun iş yapmayın; işleyici UI iş parçacığında çalışır.

---

## 11. Kayıt, Offline Analysis ve reçete döngüsü

Her ölçüm bir koşu klasörü yazar:

```
%AppData%\PulseSweep\20261206_143000_DAQ-TVR\
  manifest.json   kurulum: segmentler (gerçek PA / RX kazançlarıyla), kalibrasyon dosyaları, havuz, su, reçete, Dut (sizin ürününüz), RvsComparison (yerine koymada)
  records.jsonl   her pulse'un TX ve RX dalgası
  results.json    sonuç satırları (run.Rows ile aynı)
  recipe.json     reçeteli analizde reçetenin bayt bayt kopyası (.mrecipe ile aynı içerik)
```

Döngü:

1. **Ölçün:** varsayılan analizle ya da bir reçeteyle.
2. **İnceleyin:** Workbench ▸ **Kayıtlar** koşuyu listeler. "Offline Analysis'te aç" ile pulse'lar ve dalga şekilleri görülür.
   RVS koşusunda Offline Analysis bir hidrofon eğrisi yüklenmesini ister (C:\Repos davranışı).
3. **Reçete hazırlayın:** Offline Analysis'te pencere, genlik kestiricisi ve kalite kurallarını ayarlayıp reçeteyi kaydedin. Reçete
   `%AppData%\AcousticMeasurements\Recipes\*.mrecipe` dosyasına yazılır.
4. **Yeniden ölçün:** reçete kontrolün **Analiz** listesinde görünür (liste her açılışta yeniden taranır). Seçin ya da koddan
   `_measurement.RecipeKey = "Id@Sürüm"` verin. Sonraki ölçümler o reçeteyle analiz edilir.
5. **Ya da yeniden analiz edin:** eski koşular Workbench'te başka reçeteyle yeniden analiz edilebilir; ölçüm tekrarlanmaz. Sonuç
   `results-<Id@Sürüm>.json` olarak yazılır, ölçülen `results.json` değişmez.

Reçete ayrıntıları: [Receteli-Analiz.md](Receteli-Analiz.md) · Koşu biçimi: [Kosu-Kaydi.md](Kosu-Kaydi.md).

### 11.1 Test Ayarları: ürün, seri no, cihazlar, geçti/kaldı

Kontrolün **Test Ayarları** sekmesi doluysa (seri no, kriter), siz ek kod yazmadan kayıt sırasında değerlendirme yapılır:

```csharp
var ctx = _measurement.GetContext();      // ctx.Test: Test Ayarları'nın o anki kopyası
// … ölçüm …
var run = ctx.Save(request);              // TVR ve bilinen projektörle RVS: kriterle değerlendirir, test-result.json yazar
if (run.TestEvaluation != null)
    log(run.TestEvaluation.Summary);      // "KALDI · 2 geçti, 1 kaldı, 0 sınırsız"
```

- **Yerine koyma:** değerlendirme sonuçta yapılır. Kod ile:

  ```csharp
  var r = ctx.ComputeSubstitution();
  var ev = ctx.EvaluateSubstitution(r);               // M_test, RVS kuralıyla
  ctx.WriteSubstitutionTestResult(r, calFile, ev);    // test koşusunun klasörüne test-result.json
  ```

- **Bu rehberin `ProductAndLimits.cs` dosyası:** `LimitTable` sınıfı basit bir frekans – alt/üst tablosudur ve olduğu gibi çalışır. Ürün şablonu (`*.mproduct`) ve frekansa bağlı eğri kriteri (`*.mcriteria`) için [Test-Ayarlari.md](Test-Ayarlari.md) belgesine bakın. İkisi birlikte kullanılabilir.

---

## 12. Hazır olma listesi

Kalemler `ctx.Validation.Items` içindedir (`Code`, `Severity`, `Source`, `Title`, `Message`). **Eksik** (✕) ve **Hata** (⛔) ölçümü
engeller; **Uyarı** (!) engellemez (onay sorulabilir).

| Kaynak | Kod | Ne zaman |
|---|---|---|
| Kalibrasyon | `CAL_HYDROPHONE`, `CAL_PROJECTOR`, `CAL_POWER_AMP`, `CAL_FILTER` | Bilinen taraf eksik (Eksik), PA / Filtre seçilmedi (Uyarı: 40 / 20 dB varsayılır), `…_EXPIRED` / `…_DUE_SOON` geçerlilik tarihi |
| Kalibrasyon | `BAND_OUTSIDE` | Pulse frekansı bilinen tarafın kalibrasyon bandı dışında (Hata) |
| Kalibrasyon | `TVR_DRIVE_ESTIMATE` | TVR + Calculated Tx, yaklaşık projektör eğrisi yok (Eksik) |
| Signal Editor | `SIG_NO_PULSE`, `SIG_ERRORS`, `SIG_WARNINGS` | Pulse yok / doğrulama hatası / uyarısı |
| Tx Vp | `TXVP_NOT_READY`, `TXVP_WARN` | Calculated Tx hazır değil / uyarılı |
| TX çıkışı | `DAQ_LIMIT`, `PA_LIMIT` | TX tepesi `DaqMaxOutputVp`'yi ya da PA dosyasındaki `MaxOutputVp`'yi aşıyor (Hata), %95'ini aşıyor (Uyarı) |
| Havuz / Konum | `GEOMETRY`, `EFZ_ERROR`, `EFZ_WARN` | Geometri geçersiz; PW yankısız süreye sığmıyor (reçetesizde Hata, reçeteliyse Uyarı) |
| Reçete | `RECIPE_MISSING`, `RECIPE_SUIT_*`, `RECIPE_EFZ`, `RECIPE_TXPOINT` | Reçete bulunamadı (Hata); uygunluk ve pencere uyarıları |
| Yerine koyma | `SUB_GATE` | Referans adımında referans hidrofon dosyası yok · testte etiket boş · pasifte C_h yok (Eksik) |
| Yerine koyma | `SUB_POSITION` | Mesafe referanstakinden > 10 mm farklı (Uyarı; sonuçta HATALI) |
| Yerine koyma | `SUB_WARN` | Referans bandı dışında / referansta olmayan frekans, referans koşusu yok |
| Yerine koyma | `SUB_REF_CAL_CHANGED` | Referans koşusu başka bir referans dosyasıyla ölçülmüş |
| Yerine koyma | `SUB_RX_GAIN_DIFF`, `SUB_PA_GAIN_DIFF` | Kazanç referanstakinden farklı (Bilgi) |
| Yerine koyma | `SUB_SESSION`, `SUB_REF_RUN`, `SUB_REF_EXISTS`, `SUB_LOADING` | Oturum, referans koşusu, yükleme özeti (Bilgi) |

Bir kaleme çift tıklamak ilgili sekmeyi açar.

---

## 13. Sınırlar, sık hatalar, derleme hataları

### 13.1 Sınırlar

1. **TX ölçülmez, hesaplanır:** projektöre giden gerilim = DAQ çıkışı × PA kalibrasyonu. PA kalibrasyonu doğru ve güncel olmalı.
   (TVR ve bilinen-projektör RVS'de sonuca doğrudan girer; yerine koymada sadeleşir.)
2. **Mesafe geometriden gelir**, ölçülmez: Havuz / Konum doğru girilmeli.
3. **Reçetesiz** analiz darbenin tamamını kullanır. PW yankısız süreden uzunsa nokta geçersiz olur; uzun pulse'larda pencereyi
   yansımadan önce kesen bir reçete kullanın.
4. Yerine koymada konum denetimi Havuz / Konum mesafesiyle yapılır; hidrofonun gerçekten aynı yere takıldığını teknisyen sağlamalıdır.
5. TVR için yerine koyma (referans projektörle karşılaştırma) ve eşzamanlı karşılaştırma (iki RX kanalı) yok.
6. Çok konumlu seride (bölüm 10) konum eşleştirmesi yalnız konum kimliği ve sizin verdiğiniz d ile yapılır; robotun gerçekten aynı yere gittiğini sizin sisteminiz sağlamalıdır.

### 13.2 Sık hatalar

| Belirti | Neden / çözüm |
|---|---|
| Bütün sonuçlar ~20 dB kaymış | Filtre / Ön Amfi seçilmedi, 20 dB varsayıldı. Doğrudan bağlantıda 0 dB sabit seçin. |
| Bütün sonuçlar ~40 dB kaymış | Güç Amfisi seçilmedi (40 dB varsayıldı) ya da yanlış PA dosyası |
| Son birkaç pulse "bulunamadı" | AI erken durdu. `DaqChannels.TailMarginSec`'i artırın, AO'nun gerçekten bittiğinden emin olun. |
| İlk pulse "bulunamadı" | AI, AO'dan sonra başladı (ön kayıt yok) ya da SNR düşük |
| "RX kırpılmış" | `AiRangeVolts` küçük ya da RX çok yüksek; aralığı büyütün ya da TX genliğini düşürün |
| Yerine koymada `ValueDb` anlamsız (ör. −50 dB) | Beklenen davranış: koşu değeri L'dir. Sonuç `FinishSubstitution` / `ComputeSubstitution`'dan alınır. |
| Yerine koyma sonucunda bütün noktalar HATALI "konum farkı" | Havuz / Konum mesafesi referans koşusundakinden > 10 mm farklı |
| `ComputeSubstitution`: "Oturumda referans koşusu yok" | Referans koşusu kaydedilmedi ya da "Yeni oturum" açıldı; Adım 1'i yapın ya da "Referans koşusu seç…" |
| Kalibrasyon dosyası adı "…_RVS-KARS_…" | Parça no ya da seri no rakam değil; dosya yazılır ama Calibration Library "ad hatası" gösterir |
| "PW > yankısız süre" | Pulse uzun ya da TX/RX yüzeye / tabana yakın; Havuz / Konum ▸ Zamanlama |
| Reçeteyle düşük frekanslar geçersiz ("usable cycles below minimum") | Pencereye yeterli periyot sığmıyor; PW'yi uzatın ya da reçete profilini düzenleyin |
| `RECIPE_MISSING` | Seçili reçete kütüphanede yok; `RecipeFolder` ya da dosyayı kontrol edin |

### 13.3 Derleme hataları

| Hata | Neden / çözüm |
|---|---|
| CS0246 `RvsCalibrationContext` / `SubstitutionSession` bulunamadı | `using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;` / `using AcousticMeasurements.Measurement.Substitution;` eksik, ya da paket sürümü eski (< 26.12.06.3) |
| CS1061 `Save` / `ComputeSubstitution` / `Substitution` yok | Paket sürümü eski |
| CS1061 `BeginReferenceSet` / `BeginHutSeries` yok; CS0246 `ReferenceSetSeries` / `HutSeriesStart` | Paket sürümü eski (< 26.12.06.12) ya da `using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;` eksik |
| CS0246 `ReferenceSet` / `ReferenceSetException` / `TxRxData` | `using AcousticMeasurements.Measurement.ReferenceSets;` / `using AcousticMeasurements.Measurement.Acquisition;` eksik |
| CS1061 `SelectedReferenceSetId` / `GetSelectedReferenceSet` yok | Paket sürümü eski (< 26.12.06.13) |
| CS1061 `ReferansSetleri` yok | Paket sürümü eski (< 26.12.06.14) |
| CS1061 `HutPositionMeasured` / `HutSeriesCompleted` / `ListHutSeries`; CS0117 `HutSeriesResult.Load` | Paket sürümü eski (< 26.12.06.16) |
| CS1061 `ReferenceSetsFolder` / `HutSeriesFolder` / `EffectiveFolders` | Paket sürümü eski (< 26.12.06.17) |
| CS1061 `Sekmeler` / `Title` (rol sekmesi) / `ShowTabIcons` | Paket sürümü eski (< 26.12.06.18) |
| CS1061 `PoolName` / `FrequencyAxis` / `ShowReferenceSetsFolder` | Paket sürümü eski (< 26.12.06.20) |
| CS1061 `SelectFile` / `SetConstantGain`; CS0117 `HutSeriesStart.Test`, `Overall` | Paket sürümü eski (< 26.12.06.21) |
| CS0012 "türü başvurulmamış bir derlemede tanımlı" | Paketsiz kullanımda HintPath DLL'i eksik (bölüm 1.3). NuGet paketinde olmaz. |
| CS0104 `ConstantGain` belirsiz | `AcousticMeasurements.Calibration` ve `AcousticMeasurements.Measurement` aynı dosyada; tam ad yazın |
| CS0103 `ApplicationConfiguration` yok | Proje bir WinForms uygulaması değil: `<UseWindowsForms>true</UseWindowsForms>` ve `<OutputType>WinExe</OutputType>` gerekli |
| Toolbox'ta kontrol yok | Projeyi bir kez derleyin; hedef `net10.0-windows` olmalı |

---

## Ek A: Yerine koyma, teknik ayrıntı ve doğrulama

### C:\Repos ile uyum

- Oturum durumu C:\Repos'un `RvsComparisonWorkflow` nesnesidir: `%AppData%\AcousticMeasurements\RvsComparison-WF-<StateKey>.json`.
  Manifest'e yazılan `RvsComparison` bloğu `RvsComparisonSupport.ManifestBlock`'tan, M_test ön izlemesi `RvsComparisonPreview`'dan gelir.
- Hesap C:\Repos'un kendi çekirdeğiyle yapılır: `RvsRunObservationReader` → `ComparisonSubstitutionMethod` (`comparison-substitution@1`).
  C:\Repos'ta bu hesabın "RVS Karşılaştırma" sayfası (I-4) henüz yok; o da aynı çekirdeği kullanacak.
- Kalibrasyon dosyasını C:\Repos'un `HydrophoneCalibrationExporter`'ı yazar: F kHz, M dB re 1 V/µPa, U genişletilmiş belirsizlik,
  yalnız geçerli noktalar. HATALI noktalar dosyada `RvsComparison.InvalidPoints` altında gerekçesiyle durur.
- Koşu klasörleri Workbench "Kayıtlar" ve Offline Analysis'te açılır. Offline Analysis yerine koyma koşusunu bilinen-projektör RVS
  gibi analiz eder; karşılaştırma hesabını yapmaz.

### Kod ile kullanılabilecek türler

| Tür | Ne yapar |
|---|---|
| `SubstitutionSession.Load(anahtar)` / `new SubstitutionSession()` | Kalıcı / bellekte oturum: rol, etiketler, yükleme, referans ve test koşuları |
| `session.Snapshot(cal)` | Koşu başında anlık görüntü (`MeasurementRunRequest.Comparison`) |
| `session.OnRunSaved(snapshot, run)` | Koşuyu oturuma bağlar, rolü günceller (`ctx.Save` bunu kendisi yapar) |
| `session.Check(cal, frekanslar, mesafe, rxKazanç, paKazanç)` | `SUB_*` hazır olma kalemleri |
| `session.UseReferenceRun(klasör)`, `AddTestRun(klasör)` | Kayıtlı koşularla sonradan eşleştirme |
| `SubstitutionCalculator.Compute(…)` | Sonuç (`SubstitutionResult`: `Points`, `Warnings`, `Notes`, `ValidCount`) |
| `SubstitutionExport.CreateInfo / Write / WriteTo / ToJson / DefaultFolder` | Kalibrasyon dosyası |

### Doğrulama (benzetim, C:\Repos okuyucularıyla)

Kurulum: 3 × 3 × 3 m havuz, 1 m mesafe, 6 frekans (5–20 kHz). Projektör S(f) analiz tarafından bilinmiyor. Referans: gerçek
`D140H_MS-PE-61347_SN50412_CalDate20250918…json`. Test hidrofonu: M(f) = −203 + 2·cos(f / 5 kHz) dB, **pasif**
(5 nF + 10 m × 100 pF/m + 100 pF → +1,727 dB). Test koşusu referanstan farklı **sensör kazancı** (20 / 0 dB), farklı **PA**
(37 / 40 dB) ve farklı **genlikle** (0,8 / 0,5 Vp) ölçüldü.

| Kontrol | Sonuç |
|---|---|
| Referans kaydı → rol Test | geçti |
| M_test ön izlemesi (satır) | gerçeğe < 0,1 dB |
| Sonuç (`ComparisonSubstitutionMethod`) | 6/6 geçerli, gerçeğe **0,0000 dB** |
| Yükleme düzeltmesi çekirdeğe ulaştı | +1,727 dB |
| Kalibrasyon dosyası → C:\Repos `TabulatedHydrophoneSensitivity` | geri okuma farkı 0,0004 dB (yazım hassasiyeti 0,001 dB) |
| Dosya adı → Calibration Library ayrıştırıcısı | `D70` / MS-PE 70001 / SN 777 / +24 ay |
| İkinci test hidrofonu, oturum diskten yeniden yüklendi | 2 test koşusu, −190,000 dB |
| Konum 20 mm farklı | hazırlıkta `SUB_POSITION`, sonuçta tüm noktalar HATALI |
| Referans hidrofon yok / test etiketi boş | `SUB_GATE` eksik |
| Kayıtlı klasörlerden sonradan eşleştirme | aynı sonuç |
| Offline Analysis manifest doğrulaması | VALID |

---

## Ek B: Bu rehberin kodunun doğrulanması

Bölüm 4'teki dosyalar (`SimulatedDaq.cs`, `ProductAndLimits.cs`, `MeasurementRunner.cs`) ve kütüphanedeki akış
(`RvsMeasurementFlow`, `TxRxAcquisition`, `DaqRxSource`) **bu sürümün gerçek `RvsCalibrationContext`'i** ve C:\Repos çekirdeğiyle
`SimulatedDaq` üzerinden çalıştırıldı. Akış kütüphaneye taşındıktan sonra aynı denemeler yinelendi; sonuçlar değişmedi. Benzetim ayarları: PA 40 dB, Filtre 0 dB,
DAQ'tan DAQ'a toplam kazanç −40 dB, 1 m, 5 / 10 / 20 kHz.

| Ölçüm | Kalibrasyon | Beklenen | Ölçülen | Sınır | Sonuç |
|---|---|---|---|---|---|
| TVR | Referans hidrofon −190 dB | −40 − 40 + 190 = **110 dB** | 110,00 / 110,00 / 109,99 | 100…120 | GEÇTİ |
| RVS, bilinen projektör | Projektör 140 dB | −40 − 40 − 140 = **−220 dB** | −220,00 / −220,00 / −220,01 | −215…−200 | KALDI (beklenen) |
| Yerine koyma, referans | Referans hidrofon −190 dB, projektör yok | L = −80 dB | −80,00 | — | rol → Test |
| Yerine koyma, test | Kazanç 10 dB düşük | ön izleme −200 dB | −200,00 / −200,00 / −200,01 | — | — |
| Yerine koyma, sonuç | — | **−200 dB** | −200,00 / −200,00 / −200,01 | −205…−195 | GEÇTİ, `D70_MS-PE-70001_SN777_CalDate…json` |

Bölüm 10'un akışı (referans seti 4 konum 1,0 / 1,5 / 2,0 / 2,5 m, RX DAQ AI; HUT ters sırada, RX sayısal, kazanç 0 dB;
referans −190 dB, HUT 5 dB daha duyarlı) `samples/ReferansSetiY1Benzetim`'in `Y1Simulator`'ıyla çalıştırıldı: TVR her konumda 90,00 dB,
M_test her konumda −185,00 … −184,97 dB (beklenen −185), `reference-set.json` ve `hut-series.json` yazıldı. Bölüm 10.3'teki kod
derleme denetiminden geçti.

Manifest'te `Dut` (ürün bilgisi), DAQ modeli ve `RvsComparison` bloğu doğrulandı; CSV satırları yazıldı. `MainForm.cs` ve `Program.cs`
derleme denetiminden geçti; çalışma anında Windows'ta denenmelidir.
