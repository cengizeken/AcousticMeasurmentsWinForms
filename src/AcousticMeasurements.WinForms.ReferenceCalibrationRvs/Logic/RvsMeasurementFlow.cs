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
            bool sameDevice = rx is DaqRxSource dr && ReferenceEquals(dr.Daq, tx);
            req.DeviceModel = options.DeviceModel ?? (sameDevice ? tx.Model : tx.Model + " (TX) + " + rx.Name + " (RX)");
            req.DeviceSerialNumber = options.DeviceSerialNumber ?? (sameDevice ? tx.SerialNumber : tx.SerialNumber + " / " + rx.SerialNumber);
            req.TxChannel = tset.AoChannel;
            req.RxChannel = rx is DaqRxSource dch ? dch.Channel : rx.Name;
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

        /// <summary>TX ve RX aynı DAQ'ta (AO + AI). <paramref name="aiSampleRateHz"/> 0 = TX ile aynı.</summary>
        public static RvsFlowResult Run(RvsCalibrationContext ctx, IMeasurementDaq daq, string aiChannel = "ai0",
                                        double aiSampleRateHz = 0, double aiRangeVolts = 10.0,
                                        RvsFlowOptions? options = null, CancellationToken ct = default)
        {
            if (daq == null) throw new ArgumentNullException(nameof(daq));
            return Run(ctx, daq, new DaqRxSource(daq, aiChannel, aiSampleRateHz, aiRangeVolts), options, ct);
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

        /// <summary>Analizden hemen önce kurulumu değiştirmek için (ör. frekansa bağlı sensör kazancı: <c>s => s.Calibrations.RxChain = curve</c>).</summary>
        public Action<MeasurementSetup>? ConfigureSetup { get; set; }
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
