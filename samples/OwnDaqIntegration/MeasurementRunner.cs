using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace OwnDaqIntegration
{
    /// <summary>
    /// Üç ölçümün (TVR · RVS bilinen projektör · RVS yerine koyma) ORTAK akışı:
    ///   1. TX dalgası  — kontrolün doğruladığı, dondurulmuş dalga (ctx.TxPackage)
    ///   2. Gönder / al — SİZİN DAQ'ınız (IMeasurementDaq)
    ///   3. Analiz      — RxMeasurement.Analyze (C:\Repos analizörleri; reçete seçiliyse reçeteyle)
    ///   4. Kayıt       — C:\Repos koşu klasörü (Workbench "Kayıtlar", Offline Analysis); yerine koymada oturuma bağlanır
    ///   5. Sonuç       — SİZİN tablonuza yazılacak noktalar + SİZİN sınırlarınızla geçti/kaldı
    /// Ölçüm türünü / yöntemi kontrol belirler (ctx.Kind, ctx.IsSubstitution); bu sınıf üçünde de aynıdır.
    /// UI iş parçacığı DIŞINDA çağrılabilir (ctx bir anlık görüntüdür).
    /// </summary>
    public static class MeasurementRunner
    {
        public const string UnitTvr = "dB re 1 µPa·m/V";
        public const string UnitRvs = "dB re 1 V/µPa";
        public const string UnitLevel = "dB (L = 20·log(U_uç/V_sürüş))";

        public static MeasurementOutcome Run(RvsCalibrationContext ctx, IMeasurementDaq daq, DaqChannels channels,
                                             ProductInfo? product = null, LimitTable? limits = null,
                                             Action<string>? log = null, CancellationToken ct = default)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (daq == null) throw new ArgumentNullException(nameof(daq));
            channels ??= new DaqChannels();
            if (!ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());

            // ── 1. TX dalgası ─────────────────────────────────────────────
            var tx = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası üretilemedi (Signal Editor / Tx Vp).");
            double[] ao = tx.Samples;            // VOLT — DAQ çıkışı = güç amfisi girişi
            double aoRate = tx.SampleRate;       // Sa/s

            // ── 2. Gönder / al ─────────────────────────────────────────────
            double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;
            double d = ctx.TxRxDistanceM > 0 ? ctx.TxRxDistanceM : 1.0;
            var capture = Acquire(daq, channels, ao, aoRate, d / c, log, ct);

            // ── 3. Analiz ─────────────────────────────────────────────────
            // digitalRx:false → RX zinciri kazancı = Filtre / Ön Amfi kalibrasyonu (seçilmemişse 20 dB varsayılır!).
            // Tür (TVR / RVS), reçete, kalibrasyonlar, mesafe, ses hızı, yankısız süre kontrolden gelir.
            // Yerine koymada projektör yüklü değilse birim projektör (S = 1) kullanılır — sonuç L olarak okunur (aşağıda).
            var setup = ctx.ToMeasurementSetup(digitalRx: false);
            var problems = RxMeasurement.Check(setup, capture);
            if (problems.Count > 0) throw new InvalidOperationException("Analiz yapılamaz: " + string.Join(" ", problems));
            var result = RxMeasurement.Analyze(setup, capture);
            log?.Invoke($"Analiz: {result.ValidCount}/{result.Points.Count} geçerli · {result.MethodKey}");

            // ── 4. Kayıt ──────────────────────────────────────────────────
            var req = ctx.CreateRunRequest(setup, result, capture, RunAcquisition.Daq);
            req.DeviceModel = daq.Model;
            req.DeviceSerialNumber = daq.SerialNumber;
            req.TxChannel = channels.AoChannel;
            req.RxChannel = channels.AiChannel;
            req.FinishedAt = DateTime.Now;
            req.Extra = new Dictionary<string, object?>
            {
                ["Dut"] = product,                    // SİZİN ürün bilginiz (manifest'e JSON olarak)
                ["Limits"] = limits?.Name
            };
            var run = ctx.Save(req);                  // yerine koymada koşuyu oturuma bağlar (rol Referans → Test)
            log?.Invoke("Koşu kaydedildi: " + run.Folder);

            // ── 5. Sonuç ──────────────────────────────────────────────────
            bool substitution = ctx.Comparison is { IsComparison: true };
            var o = new MeasurementOutcome
            {
                RunFolder = run.Folder,
                MethodKey = result.MethodKey,
                NextStep = run.SubstitutionMessage,
                What = ctx.Kind == AcousticMeasurementKind.Tvr ? "TVR"
                     : !substitution ? "RVS — bilinen projektör"
                     : "RVS — yerine koyma (" + ctx.Comparison!.RoleText.ToLowerInvariant() + " koşusu)",
                Unit = ctx.Kind == AcousticMeasurementKind.Tvr ? UnitTvr : substitution ? UnitLevel : UnitRvs
            };
            o.Warnings.AddRange(result.Warnings);

            // run.Rows = results.json satırları (Workbench tablosuyla aynı). LevelDb:
            //   TVR → TVR · RVS bilinen projektör → RVS · yerine koyma → L (oran seviyesi; RVS DEĞİL)
            foreach (var r in run.Rows)
            {
                bool ok = r.Quality == "OK";
                var p = new PointResult
                {
                    FrequencyHz = r.FrequencyHz,
                    ValueDb = r.LevelDb,
                    IsValid = ok,
                    Reason = ok ? "" : r.QualityReason,
                    FaultSource = ok ? "" : r.FaultSource,
                    PreviewDb = r.PreviewSensitivityDb
                };
                // Sınırlar: yerine koymada koşu başına değil, SONUÇTA (M_test) uygulanır → FinishSubstitution.
                if (!substitution && limits != null) ApplyLimit(p, limits);
                o.Points.Add(p);
            }
            return o;
        }

        /// <summary>
        /// Gönder / al. Kural: AI önce başlar, AO biter, son pulse'un varışı (d/c) + pay kadar daha kaydedilir.
        /// </summary>
        public static RxCapture Acquire(IMeasurementDaq daq, DaqChannels ch, double[] ao, double aoRate, double acousticDelaySec,
                                        Action<string>? log = null, CancellationToken ct = default)
        {
            double aiRate = ch.AiSampleRateHz > 0 ? ch.AiSampleRateHz : aoRate;
            double aoSec = ao.Length / aoRate;
            var started = DateTime.UtcNow;

            daq.StartAcquisition(ch.AiChannel, aiRate, ch.AiRangeVolts);
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(ch.PreRecordSec));          // sessiz ön kayıt (gürültü tabanı)
                ct.ThrowIfCancellationRequested();
                daq.Generate(ch.AoChannel, ao, aoRate);
                daq.WaitGenerationDone(TimeSpan.FromSeconds(aoSec + 5));
                Thread.Sleep(TimeSpan.FromSeconds(acousticDelaySec + ch.TailMarginSec));   // son pulse'un varışı
            }
            catch
            {
                try { daq.StopAcquisition(); } catch { /* asıl hata gösterilsin */ }   // iptal / hata: AI açık kalmasın
                throw;
            }
            double[] ai = daq.StopAcquisition();
            ct.ThrowIfCancellationRequested();
            log?.Invoke($"Alındı: {ai.Length} örnek · {aiRate:0} Sa/s · {ai.Length / aiRate:0.000} s (AO {aoSec:0.000} s)");

            return new RxCapture
            {
                Samples = ai,                     // VOLT, kesintisiz
                SampleRateHz = aiRate,            // AI'nın GERÇEK hızı
                FullScaleVolts = ch.AiRangeVolts, // kırpma denetimi
                InputGainDb = 0,                  // DAQ yolunda kullanılmaz (Filtre / Ön Amfi kalibrasyonu geçerli)
                SensorName = daq.Model + " " + ch.AiChannel,
                SerialNumber = daq.SerialNumber,
                StartedUtc = started,
                StoppedUtc = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Yerine koyma SONUCU: oturumun referans koşusu + seçilen test koşusu → M_test(f) (C:\Repos ComparisonSubstitutionMethod).
        /// İsteğe bağlı: sınırlar M_test'e uygulanır, sonuç hidrofon kalibrasyon dosyası olarak yazılır.
        /// </summary>
        /// <param name="testIndex">Oturumdaki test koşusu sırası; &lt; 0 = sonuncusu.</param>
        /// <param name="exportFolder">null = dosya yazılmaz. Örn. SubstitutionExport.DefaultFolder(control.CalibrationRootFolder).</param>
        /// <param name="partNumber">Dosya adındaki MS-PE parça numarası (yalnız rakam). Kısa ad ve seri no test etiketinden ("D70 SN777").</param>
        public static MeasurementOutcome FinishSubstitution(RvsCalibrationContext ctx, int testIndex = -1, LimitTable? limits = null,
                                                            RvsUncertaintyInputs? uncertainty = null,
                                                            string? exportFolder = null, string? partNumber = null)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            SubstitutionResult sr = ctx.ComputeSubstitution(testIndex, null, uncertainty);

            var o = new MeasurementOutcome
            {
                What = "RVS — yerine koyma sonucu (" + sr.TestLabel + ")",
                Unit = UnitRvs,
                RunFolder = sr.Test.Folder,
                MethodKey = sr.Calibration.MethodKey
            };
            foreach (var p in sr.Points)
            {
                var pr = new PointResult
                {
                    FrequencyHz = p.FrequencyHz,
                    ValueDb = p.SensitivityDb,          // M_test (dB re 1 V/µPa)
                    IsValid = p.IsValid,
                    Reason = string.Join("; ", p.Reasons)
                };
                if (limits != null) ApplyLimit(pr, limits);
                o.Points.Add(pr);
            }
            o.Warnings.AddRange(sr.Warnings);
            o.Warnings.AddRange(sr.Notes);

            if (exportFolder != null && sr.ValidCount > 0)
            {
                var info = SubstitutionExport.CreateInfo(sr);      // tarih, su sıcaklığı, mesafe, referans dosyası, kısa ad / SN
                if (!string.IsNullOrWhiteSpace(partNumber)) info.PartNumber = partNumber!;
                var file = SubstitutionExport.Write(sr, info, exportFolder, overwrite: true);
                o.CalibrationFile = file.Path;
                if (!file.IsWellFormed) o.Warnings.Add("Dosya adı Calibration Library kuralına uymuyor: " + string.Join("; ", file.Problems));
            }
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
