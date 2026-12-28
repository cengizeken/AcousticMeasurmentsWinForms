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
            if (!options.SkipReadinessCheck && !ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());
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
            req.FolderStamp = options.RunFolderStamp;
            req.FolderSuffix = options.RunFolderSuffix;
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

    /// <summary><see cref="RvsMeasurementFlow.Run(RvsCalibrationContext, IDaqTx, IRxSource, RvsFlowOptions?, CancellationToken)"/> seçenekleri.</summary>
    public sealed class RvsFlowOptions
    {
        /// <summary>AO kanalı ve zamanlama. null = varsayılanlar.</summary>
        public TxSettings? Tx { get; set; }

        /// <summary>İlerleme satırları (herhangi bir iş parçacığından çağrılır).</summary>
        public Action<string>? Log { get; set; }

        /// <summary>Manifest'e eklenecek bloklar (ör. ["Dut"] = ürün bilginiz). JSON olarak yazılır.</summary>
        public IDictionary<string, object?>? Extra { get; set; }

        /// <summary>Kayıttaki cihaz adı / seri no. null = TX / RX'ten.</summary>
        public string? DeviceModel { get; set; }
        public string? DeviceSerialNumber { get; set; }

        /// <summary>
        /// Yalnız dış dizilerle çalışan Run (<see cref="TxRxData"/>): gönderilen TX kontrolün dalgasından farklıysa ne yapılsın.
        /// Strict (varsayılan): hata, kayıt yazılmaz · Warn: uyarıyla devam · Off: denetlenmez.
        /// </summary>
        public TxCheckMode TxCheck { get; set; } = TxCheckMode.Strict;

        /// <summary>TX tepe genliği için izin verilen fark (dB).</summary>
        public double TxToleranceDb { get; set; } = 0.1;

        /// <summary>Analizden hemen önce kurulumu değiştirmek için (ör. frekansa bağlı sensör kazancı: <c>s => s.Calibrations.RxChain = curve</c>).</summary>
        public Action<MeasurementSetup>? ConfigureSetup { get; set; }

        /// <summary>
        /// Seriler (Referans Seti / HUT) hazır olma denetimini kendileri yapar: kontrolün yerine koyma OTURUMU kalemleri
        /// (Adım 1 / 2 durumu) seriyle ilgisizdir. Yalnız kütüphane içinden.
        /// </summary>
        internal bool SkipReadinessCheck { get; set; }

        /// <summary>Koşu klasörü adının zaman damgası ve eki (seriler: serinin başlangıcı + "RS-K1"). Yalnız kütüphane içinden.</summary>
        internal DateTime? RunFolderStamp { get; set; }
        internal string? RunFolderSuffix { get; set; }
    }

    /// <summary>Dış TX dizisinin denetimi.</summary>
    public enum TxCheckMode
    {
        /// <summary>Uyuşmazsa hata; ölçüm kaydedilmez.</summary>
        Strict,
        /// <summary>Uyuşmazsa uyarı; ölçüm kaydedilir.</summary>
        Warn,
        /// <summary>Denetlenmez.</summary>
        Off
    }

    /// <summary><see cref="RvsMeasurementFlow.FinishSubstitution"/> seçenekleri.</summary>
    public sealed class RvsSubstitutionOptions
    {
        /// <summary>Oturumdaki test koşusu sırası; &lt; 0 = sonuncusu.</summary>
        public int TestIndex { get; set; } = -1;
        public RvsUncertaintyInputs? Uncertainty { get; set; }

        /// <summary>Kalibrasyon dosyasının yazılacağı klasör; null = yazılmaz. Örn. SubstitutionExport.DefaultFolder(control.CalibrationRootFolder).</summary>
        public string? ExportFolder { get; set; }

        /// <summary>Dosya adındaki MS-PE parça numarası (yalnız rakam). Kısa ad ve seri no test etiketinden ("D70 SN777").</summary>
        public string? PartNumber { get; set; }

        /// <summary>Test Ayarları kriteriyle geçti/kaldı değerlendir.</summary>
        public bool Evaluate { get; set; } = true;

        /// <summary>Değerlendirmeyi test-result.json olarak yaz.</summary>
        public bool WriteTestResult { get; set; } = true;
    }

    /// <summary>Frekans başına sonuç.</summary>
    public sealed class RvsFlowPoint
    {
        public double FrequencyHz { get; set; }

        /// <summary>TVR / RVS / (yerine koyma koşusunda) L; yerine koyma sonucunda M_test.</summary>
        public double ValueDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }
        public string Reason { get; set; } = "";

        /// <summary>Hatanın kaynağı (Ölçüm / Kalibrasyon …), geçerliyse boş.</summary>
        public string FaultSource { get; set; } = "";

        /// <summary>Yerine koyma koşusunda ön izleme duyarlılığı (dB re 1 V/µPa); yoksa NaN.</summary>
        public double PreviewDb { get; set; } = double.NaN;
    }

    /// <summary>Bir koşunun ya da yerine koyma sonucunun özeti.</summary>
    public sealed class RvsFlowResult
    {
        public const string UnitTvr = "dB re 1 µPa·m/V";
        public const string UnitRvs = "dB re 1 V/µPa";
        public const string UnitLevel = "dB (L = 20·log(U_uç/V_sürüş))";

        public AcousticMeasurementKind Kind { get; set; }

        /// <summary>true: değerler L (yerine koyma koşusu), RVS değil.</summary>
        public bool IsLevel { get; set; }
        public string What { get; set; } = "";
        public string Unit { get; set; } = "";
        public string? RunFolder { get; set; }
        public string? MethodKey { get; set; }

        /// <summary>Yerine koymada sıradaki adım ("Şimdi test hidrofonunu takın …").</summary>
        public string? NextStep { get; set; }

        /// <summary>Test Ayarları kriteriyle geçti/kaldı; kriter yoksa null.</summary>
        public TestEvaluation? Evaluation { get; set; }

        /// <summary>Hidrofon kalibrasyon dosyası (yalnız yerine koyma sonucu, dışa aktarıldıysa).</summary>
        public string? CalibrationFile { get; set; }

        /// <summary>Alınan RX kaydı (yalnız koşu).</summary>
        public RxCapture? Capture { get; set; }

        /// <summary>Hesap ayrıntısı (yalnız yerine koyma sonucu).</summary>
        public SubstitutionResult? Substitution { get; set; }

        public List<RvsFlowPoint> Points { get; } = new List<RvsFlowPoint>();
        public List<string> Warnings { get; } = new List<string>();
        public int ValidCount => Points.Count(p => p.IsValid);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{What} · {Unit} · {MethodKey}");
            foreach (var p in Points)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,8:0} Hz  {1,9:0.00}  {2}", p.FrequencyHz, p.ValueDb,
                                            p.IsValid ? "OK" : ("HATALI " + p.FaultSource + " " + p.Reason).TrimEnd()));
            if (Evaluation != null) sb.AppendLine("Geçti/kaldı: " + Evaluation.Summary);
            foreach (var w in Warnings) sb.AppendLine("Uyarı: " + w);
            if (RunFolder != null) sb.AppendLine("Klasör: " + RunFolder);
            if (CalibrationFile != null) sb.AppendLine("Kalibrasyon dosyası: " + CalibrationFile);
            if (!string.IsNullOrEmpty(NextStep)) sb.AppendLine("Sıradaki adım: " + NextStep);
            return sb.ToString();
        }
    }
}
