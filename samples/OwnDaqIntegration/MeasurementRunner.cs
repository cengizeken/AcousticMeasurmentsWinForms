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
