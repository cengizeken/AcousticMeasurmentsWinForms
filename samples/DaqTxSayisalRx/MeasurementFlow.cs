using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace DaqTxSayisalRx
{
    /// <summary>
    /// TX = DAQ AO, RX = sayısal sensör ölçüm akışı. TVR · RVS bilinen projektör · RVS yerine koyma — üçünde de AYNI:
    ///
    ///   1. TX dalgası   ctx.TxPackage — kontrolün doğruladığı, dondurulmuş dalga (VOLT, DAQ çıkışı)
    ///   2. Gönder / al  rx.Start → tx.Generate → tx.WaitGenerationDone → d/c + pay bekle → rx.Stop  (ortak saat GEREKMEZ)
    ///   3. Analiz       ctx.ToMeasurementSetup() + RxMeasurement.Analyze (C:\Repos analizörleri, reçete seçiliyse reçeteyle)
    ///   4. Kayıt        ctx.Save — C:\Repos koşu klasörü …_DIG-TVR / …_DIG-RVS (Offline Analysis açar);
    ///                   yerine koymada koşu oturuma bağlanır; Test Ayarları doluysa geçti/kaldı + test-result.json
    ///   5. Sonuç        frekans başına değer (TVR / RVS / yerine koymada L)
    ///
    /// Ölçüm türünü ve yöntemi KONTROL belirler (ctx.Kind, ctx.IsSubstitution); bu sınıf türden bağımsızdır.
    /// UI iş parçacığı DIŞINDA çağrılabilir: ctx bir anlık görüntüdür.
    /// </summary>
    public static class MeasurementFlow
    {
        public static FlowResult Run(RvsCalibrationContext ctx, IDaqTx tx, IRxSource rx, TxSettings? settings = null,
                                     Action<string>? log = null, CancellationToken ct = default)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (tx == null) throw new ArgumentNullException(nameof(tx));
            if (rx == null) throw new ArgumentNullException(nameof(rx));
            settings ??= new TxSettings();

            // Kontrolün ayarı ile RX kaynağı uyuşmalı: hazır olma listesi ve RX zinciri kazancı buna göre kuruldu.
            if (ctx.DigitalRx != rx.IsDigital)
                throw new InvalidOperationException(rx.IsDigital
                    ? "RX sayısal sensör ama kontrolde DigitalRxSensor = false. Özellikler penceresinde DigitalRxSensor'ı açın."
                    : "RX DAQ AI ama kontrolde DigitalRxSensor = true. DigitalRxSensor'ı kapatın.");
            if (!ctx.CanMeasure) throw new InvalidOperationException("Ölçüme hazır değil:\n" + ctx.Validation.ToText());

            // ── 1. TX dalgası ─────────────────────────────────────────────
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası üretilemedi (Signal Editor / RVS Tx Vp).");
            double[] ao = pkg.Samples;          // VOLT — DAQ çıkışı = güç amfisi girişi
            double aoRate = pkg.SampleRate;     // Sa/s
            double aoSec = ao.Length / aoRate;

            // ── 2. Gönder / al ─────────────────────────────────────────────
            double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;
            double d = ctx.TxRxDistanceM > 0 ? ctx.TxRxDistanceM : 1.0;
            double acousticDelay = d / c;                                  // son pulse'un hidrofona varması için
            double total = settings.PreRecordSec + aoSec + acousticDelay + settings.TailMarginSec;

            rx.Start(total);                                               // (a) RX ÖNCE başlar
            RxCapture capture;
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(Math.Max(0, settings.PreRecordSec)));   // (b) sessiz ön kayıt: gürültü tabanı
                ct.ThrowIfCancellationRequested();
                tx.Generate(settings.AoChannel, ao, aoRate);               // (c) TX katarı
                tx.WaitGenerationDone(TimeSpan.FromSeconds(aoSec + 5));
                Thread.Sleep(TimeSpan.FromSeconds(Math.Max(0, acousticDelay + settings.TailMarginSec)));   // (d) son varış + pay
            }
            catch
            {
                try { rx.Stop(); } catch { /* asıl hata gösterilsin */ }    // iptal / hata: sensör açık kalmasın
                throw;
            }
            capture = rx.Stop();                                           // (e) RX SONRA durur
            ct.ThrowIfCancellationRequested();
            log?.Invoke(string.Format(CultureInfo.InvariantCulture,
                "Alındı: {0} örnek · {1:0} Sa/s · {2:0.000} s (TX {3:0.000} s) · RX kazancı {4:0.0} dB · {5}",
                capture.Samples.Length, capture.SampleRateHz, capture.DurationSec, aoSec, capture.InputGainDb, capture.SensorName));

            // ── 3. Analiz ─────────────────────────────────────────────────
            // ctx.DigitalRx = true → RX zinciri = RxCapture.InputGainDb (Filtre / Ön Amfi kalibrasyonu zincire GİRMEZ).
            // Tür (TVR / RVS), reçete, kalibrasyonlar, mesafe, ses hızı, yankısız süre kontrolden gelir.
            var setup = ctx.ToMeasurementSetup();
            var problems = RxMeasurement.Check(setup, capture);
            if (problems.Count > 0) throw new InvalidOperationException("Analiz yapılamaz: " + string.Join(" ", problems));
            var result = RxMeasurement.Analyze(setup, capture);
            log?.Invoke($"Analiz: {result.ValidCount}/{result.Points.Count} geçerli · {result.MethodKey}");
            foreach (var lp in result.Located.Where(l => !l.Found))
                log?.Invoke($"  pulse {lp.SlotIndex} ({lp.FrequencyHz:0} Hz) bulunamadı: {lp.Problem}");

            // ── 4. Kayıt ──────────────────────────────────────────────────
            var req = ctx.CreateRunRequest(setup, result, capture, ctx.Acquisition);   // DigitalSensor → …_DIG-…
            req.DeviceModel = tx.Model + " (TX) + " + rx.Name + " (RX)";
            req.DeviceSerialNumber = tx.SerialNumber + " / " + rx.SerialNumber;
            req.TxChannel = settings.AoChannel;
            req.RxChannel = rx.Name;
            req.FinishedAt = DateTime.Now;
            var run = ctx.Save(req);
            log?.Invoke("Koşu kaydedildi: " + run.Folder);

            // ── 5. Sonuç ──────────────────────────────────────────────────
            bool substitution = ctx.Comparison is { IsComparison: true };
            var o = new FlowResult
            {
                RunFolder = run.Folder,
                MethodKey = result.MethodKey,
                NextStep = run.SubstitutionMessage,
                Evaluation = run.TestEvaluation?.Summary,
                What = ctx.Kind == AcousticMeasurementKind.Tvr ? "TVR"
                     : !substitution ? "RVS — bilinen projektör"
                     : "RVS — yerine koyma (" + ctx.Comparison!.RoleText.ToLowerInvariant() + " koşusu)",
                Unit = ctx.Kind == AcousticMeasurementKind.Tvr ? FlowResult.UnitTvr
                     : substitution ? FlowResult.UnitLevel : FlowResult.UnitRvs
            };
            o.Warnings.AddRange(result.Warnings);
            // run.Rows = results.json satırları. LevelDb: TVR → TVR · RVS bilinen projektör → RVS · yerine koyma → L (RVS DEĞİL)
            foreach (var r in run.Rows)
                o.Points.Add(new FlowPoint(r.FrequencyHz, r.LevelDb, r.Quality == "OK",
                                           r.Quality == "OK" ? "" : (r.FaultSource + " " + r.QualityReason).Trim()));
            return o;
        }

        /// <summary>
        /// Yerine koyma SONUCU: oturumun referans koşusu + son test koşusu → M_test(f) = M_ref + (L_test − L_ref).
        /// Koşular sayısal sensörle alındıysa her koşunun kendi InputGainDb'si kayıttan okunur (RunGainTable).
        /// </summary>
        public static FlowResult FinishSubstitution(RvsCalibrationContext ctx, RvsUncertaintyInputs? uncertainty = null)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            SubstitutionResult sr = ctx.ComputeSubstitution(-1, null, uncertainty);
            var o = new FlowResult
            {
                What = "RVS — yerine koyma sonucu (" + sr.TestLabel + ")",
                Unit = FlowResult.UnitRvs,
                RunFolder = sr.Test.Folder,
                MethodKey = sr.Calibration.MethodKey
            };
            foreach (var p in sr.Points)
                o.Points.Add(new FlowPoint(p.FrequencyHz, p.SensitivityDb, p.IsValid, string.Join("; ", p.Reasons)));
            o.Warnings.AddRange(sr.Warnings);
            o.Warnings.AddRange(sr.Notes);
            try
            {
                var ev = ctx.EvaluateSubstitution(sr);                    // Test Ayarları kriteri varsa
                if (ev != null) { o.Evaluation = ev.Summary; ctx.WriteSubstitutionTestResult(sr, null, ev); }
            }
            catch (Exception ex) { o.Warnings.Add("Geçti/kaldı değerlendirmesi yapılamadı: " + ex.Message); }
            return o;
        }
    }

    public sealed record FlowPoint(double FrequencyHz, double ValueDb, bool IsValid, string Reason);

    public sealed class FlowResult
    {
        public const string UnitTvr = "dB re 1 µPa·m/V";
        public const string UnitRvs = "dB re 1 V/µPa";
        public const string UnitLevel = "dB (L = 20·log(U_uç/V_sürüş))";

        public string What { get; set; } = "";
        public string Unit { get; set; } = "";
        public string? RunFolder { get; set; }
        public string? MethodKey { get; set; }
        public string? NextStep { get; set; }
        public string? Evaluation { get; set; }
        public List<FlowPoint> Points { get; } = new List<FlowPoint>();
        public List<string> Warnings { get; } = new List<string>();

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{What} · {Unit} · {MethodKey}");
            foreach (var p in Points)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,8:0} Hz  {1,9:0.00}  {2}", p.FrequencyHz, p.ValueDb,
                                            p.IsValid ? "OK" : "HATALI " + p.Reason));
            if (Evaluation != null) sb.AppendLine("Geçti/kaldı: " + Evaluation);
            foreach (var w in Warnings) sb.AppendLine("Uyarı: " + w);
            if (RunFolder != null) sb.AppendLine("Klasör: " + RunFolder);
            if (!string.IsNullOrEmpty(NextStep)) sb.AppendLine("Sıradaki adım: " + NextStep);
            return sb.ToString();
        }
    }
}
