using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.AwgScopeSweep;
using AcousticMeasurements.AwgScopeSweep.Analysis;
using AcousticMeasurements.DaqSweep;
using PsaTxPoint = AcousticMeasurements.PulseSweep.Analysis.TxMeasurementPoint;

namespace AcousticMeasurements.Measurement
{
    /// <summary>Tek frekans noktasının sonucu (RVS veya TVR).</summary>
    public sealed class MeasuredPoint
    {
        public int SlotIndex { get; set; }
        public int SegmentIndex { get; set; }
        public double FrequencyHz { get; set; }

        /// <summary>RVS: dB re 1 V/µPa · TVR: dB re 1 µPa·m/V.</summary>
        public double ValueDb { get; set; } = double.NaN;

        public double DelaySec { get; set; } = double.NaN;
        public double DistanceM { get; set; } = double.NaN;
        public double DriveVolts { get; set; } = double.NaN;
        public double HydrophoneVolts { get; set; } = double.NaN;
        public double PressureMicroPa { get; set; } = double.NaN;

        /// <summary>C:\Repos analizörünün kalite etiketi (reçeteli yol; varsayılan yolda null).</summary>
        public string? Quality { get; set; }
        public string? QualityReason { get; set; }
        public string? DistanceSource { get; set; }

        /// <summary>Pulse bulma düzeyi (dB, gürültü tabanına göre).</summary>
        public double LocatorSnrDb { get; set; } = double.NaN;

        public bool IsValid { get; set; }

        /// <summary>Geçersizse neden(ler).</summary>
        public string? Problem { get; set; }

        /// <summary>
        /// Geçersizliğin kaynağı (C:\Repos SweepResultRow ile aynı): "Ölçüm" (yeniden ölç: pulse yok, kırpılma) ya da
        /// "Yöntem" (yeniden analiz edilebilir: reçete kalitesi, PW &gt; yankısız süre). Geçerliyse null.
        /// </summary>
        public string? FaultSource { get; set; }

        /// <summary>Bu pulse'un analiz kaydı (sentez TX + RX dilimi) — koşu klasörüne records.jsonl satırı olarak yazılır.</summary>
        public PulseRecord? Record { get; set; }

        /// <summary>Pulse RX'te bulunamadı; kayıt komşu pulse'ların gecikmesinden TAHMİNİ konumda kesildi (yalnız inceleme için).</summary>
        public bool RecordEstimated { get; set; }

        /// <summary>C:\Repos analizörünün ham sonucu (RvsPoint / TvrPoint); analiz edilmediyse null.</summary>
        public object? AnalyzerPoint { get; set; }
    }

    /// <summary>Sayısal sensör ölçümünün sonucu.</summary>
    public sealed class DigitalMeasurementResult
    {
        public AcousticMeasurementKind Kind { get; set; }
        public string Unit => Kind == AcousticMeasurementKind.Rvs ? "dB re 1 V/µPa" : "dB re 1 µPa·m/V";
        public List<MeasuredPoint> Points { get; } = new List<MeasuredPoint>();
        public List<LocatedPulse> Located { get; } = new List<LocatedPulse>();

        /// <summary>
        /// Analize giren kayıtlar (C:\Repos PulseRecord, records.jsonl ile aynı tip): yeniden analiz ve izlenebilirlik için.
        /// TX dizisi pulse planından SENTEZLENMİŞ komut dalgasıdır (TxMeasurementPoint = CommandReference).
        /// </summary>
        public List<PulseRecord> Records { get; } = new List<PulseRecord>();

        public List<string> Warnings { get; } = new List<string>();
        public int ValidCount => Points.Count(p => p.IsValid);

        /// <summary>Kullanılan analiz yöntemi: reçete "Id@Sürüm" ya da "default/matched-filter".</summary>
        public string MethodKey { get; set; } = AcousticMeasurements.Recipes.RecipeCatalog.DefaultKey;
        public string? RecipeName { get; set; }
        public string? RecipeFile { get; set; }
        public string? RecipeSha256 { get; set; }
    }

    /// <summary>
    /// SAYISAL SENSÖR → RVS/TVR. DAQ ile ortak zaman tabanı olmadan:
    ///   1. <see cref="RxPulseLocator"/> her pulse'un RX kaydındaki direkt varışını bulur.
    ///   2. Her pulse için RX dilimi kesilir; matched filter ile kesin varış ölçülür.
    ///   3. TX dalgası pulse planından (şekil + komut genliği Vp) SENTEZLENİR ve kesin varıştan
    ///      "geometrik mesafe / ses hızı" kadar önceye yerleştirilir → TX ve RX aynı zaman ekseninde.
    ///   4. Kayıt C:\Repos analizörüne (PulseAnalyzerFactory.CreateRvs / CreateTvr) verilir — DAQ yoluyla AYNI matematik.
    ///
    /// SINIR: Mesafe/gecikme ölçülmez, GEOMETRİDEN verilir. Bu yüzden analizörün "TOF mesafesi" bağımsız bir
    /// doğrulama değildir; geometri doğru girilmelidir. Yansımasız pencere varışa göre kurulduğu için doğrudur.
    /// </summary>
    public static class DigitalRxMeasurement
    {
        private const double GuardSec = 0.5e-3;

        public static DigitalMeasurementResult Analyze(MeasurementSetup setup, RxCapture capture, LocatorOptions? options = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (capture == null) throw new ArgumentNullException(nameof(capture));
            var problems = Check(setup, capture);
            if (problems.Count > 0) throw new ArgumentException("Ölçüm kurulumu eksik: " + string.Join(" ", problems));

            var plan = setup.Plan!;
            var ac = setup.Acoustics;
            double fs = capture.SampleRateHz;
            double c = ac.SoundSpeedMps;
            double d = ac.TxRxDistanceM;

            var result = new DigitalMeasurementResult
            {
                Kind = setup.Kind,
                MethodKey = setup.MethodKey,
                RecipeName = setup.Recipe?.Name,
                RecipeFile = setup.RecipeFile,
                RecipeSha256 = setup.RecipeSha256
            };
            result.Warnings.AddRange(RecipeWarnings(setup));
            var located = RxPulseLocator.Locate(plan, capture, options);
            result.Located.AddRange(located);

            var analyzer = CreateAnalyzer(setup, capture, plan);
            double fullScale = capture.FullScaleVolts ?? double.NaN;

            for (int k = 0; k < plan.Slots.Count; k++)
            {
                var slot = plan.Slots[k];
                var loc = located[k];
                var point = new MeasuredPoint
                {
                    SlotIndex = slot.Index,
                    SegmentIndex = slot.SegmentIndex,
                    FrequencyHz = slot.FrequencyHz,
                    LocatorSnrDb = loc.SnrDb
                };
                result.Points.Add(point);
                if (!loc.Found)
                {
                    point.Problem = loc.Problem ?? "Pulse bulunamadı.";
                    point.FaultSource = FaultMeasurement;
                    // Koşu klasörü için yine de bir kayıt (records ↔ results 1:1, C:\Repos yeniden analiz sırası buna dayanır):
                    // RX dilimi, bulunan pulse'ların gecikmesinin medyanıyla tahmini konumdan kesilir.
                    try
                    {
                        var est = EstimateLocation(loc, located, fs);
                        if (est != null)
                        {
                            point.Record = BuildRecord(slot, est, capture, plan, d, c, located, k, out _);
                            point.RecordEstimated = true;
                        }
                    }
                    catch { /* tahmini kayıt yalnız inceleme içindir */ }
                    continue;
                }

                try
                {
                    var record = BuildRecord(slot, loc, capture, plan, d, c, located, k, out string? clipNote);
                    result.Records.Add(record);
                    point.Record = record;
                    Fill(point, analyzer, record, setup.Kind);
                    if (!point.IsValid) point.FaultSource = FaultMethod;
                    // Reçetesiz (C:\Repos varsayılan) analizör darbenin TAMAMINI kullanır: PW yansımasız süreyi aşarsa
                    // yansıma sonuca karışır (benzetimde 2 ms PW / 1,6 ms → 5,5 dB hata). Reçeteli analizör pencereyi keser.
                    if (setup.Recipe == null && !double.IsNaN(ac.EchoFreeTimeSec) && slot.Shape.PulseWidthSec > ac.EchoFreeTimeSec)
                    {
                        point.IsValid = false;
                        point.FaultSource = FaultMethod;
                        point.Problem = Join(point.Problem,
                            $"PW ({slot.Shape.PulseWidthSec * 1e3:0.###} ms) yansımasız süreden ({ac.EchoFreeTimeSec * 1e3:0.###} ms) uzun; " +
                            "reçetesiz analizde yansıma sonuca karışır — PW'yi kısaltın ya da reçeteli analiz kullanın.");
                    }
                    if (clipNote != null)
                    {
                        point.IsValid = false;
                        point.FaultSource = FaultMeasurement;
                        point.Problem = Join(point.Problem, clipNote);
                    }
                }
                catch (Exception ex)
                {
                    point.IsValid = false;
                    point.FaultSource = FaultMethod;
                    point.Problem = Join(point.Problem, "Analiz hatası: " + ex.Message);
                }
            }

            if (double.IsNaN(ac.EchoFreeTimeSec))
                result.Warnings.Add("Yansımasız süre bilinmiyor (havuz geometrisi verilmedi) — yansıma denetimi yapılamadı.");
            else if (setup.Recipe == null)
            {
                foreach (var s in plan.Slots.Where(s => s.Shape.PulseWidthSec > ac.EchoFreeTimeSec))
                    result.Warnings.Add($"{s.FrequencyHz / 1000:0.###} kHz: PW ({s.Shape.PulseWidthSec * 1e3:0.###} ms) yansımasız süreden " +
                                        $"({ac.EchoFreeTimeSec * 1e3:0.###} ms) uzun — ölçüm penceresi yansımayı içerebilir.");
            }
            foreach (var l in located.Where(l => l.Found && l.Problem != null))
                result.Warnings.Add($"{l.FrequencyHz / 1000:0.###} kHz: {l.Problem}");
            int notFound = located.Count(l => !l.Found);
            if (notFound > 0) result.Warnings.Add($"{notFound} pulse RX kaydında bulunamadı.");
            return result;
        }

        /// <summary>C:\Repos SweepResultRow.SourceMeasurement / SourceMethod ile aynı metinler.</summary>
        public const string FaultMeasurement = "Ölçüm";
        public const string FaultMethod = "Yöntem";

        /// <summary>Bulunamayan pulse için tahmini varış: bulunanların (varış − plan başlangıcı) medyanı.</summary>
        private static LocatedPulse? EstimateLocation(LocatedPulse missing, IReadOnlyList<LocatedPulse> all, double fs)
        {
            var offsets = all.Where(l => l.Found).Select(l => l.ArrivalSec - l.PlannedStartSec).OrderBy(x => x).ToList();
            if (offsets.Count == 0) return null;
            double med = offsets[offsets.Count / 2];
            return new LocatedPulse
            {
                SlotIndex = missing.SlotIndex, SegmentIndex = missing.SegmentIndex, FrequencyHz = missing.FrequencyHz,
                PlannedStartSec = missing.PlannedStartSec,
                ArrivalIndex = (long)Math.Round((missing.PlannedStartSec + med) * fs),
                ArrivalSec = missing.PlannedStartSec + med,
                Found = false, Problem = missing.Problem
            };
        }

        /// <summary>Kurulum + sözleşme denetimi (sorun yoksa boş).</summary>
        public static List<string> Check(MeasurementSetup setup, RxCapture capture)
        {
            var p = new List<string>();
            if (setup.Plan == null || setup.Plan.Slots.Count == 0) p.Add("Pulse planı yok.");
            if (setup.Calibrations.PowerAmplifier == null) p.Add("Güç amfisi kazancı (PowerAmplifier) yok.");
            if (setup.Kind == AcousticMeasurementKind.Rvs && setup.Calibrations.Projector == null) p.Add("RVS için bilinen projektör S(f) yok.");
            if (setup.Kind == AcousticMeasurementKind.Tvr && setup.Calibrations.Hydrophone == null) p.Add("TVR için referans hidrofon M(f) yok.");
            if (!(setup.Acoustics.TxRxDistanceM > 0)) p.Add("TX–RX mesafesi yok (havuz geometrisi / konumlar).");
            if (!(setup.Acoustics.SoundSpeedMps > 0)) p.Add("Ses hızı yok.");
            p.AddRange(capture.Validate());
            if (setup.Plan != null && capture.SampleRateHz > 0)
                foreach (var s in setup.Plan.Slots.Where(s => s.FrequencyHz * 2.0 >= capture.SampleRateHz))
                    p.Add($"{s.FrequencyHz / 1000:0.###} kHz sensör örnekleme hızının yarısının üzerinde (Nyquist).");
            return p;
        }

        /// <summary>
        /// Reçete ile bu yolun uyumu (C:\Repos RecipeRunSupport.Warnings ile aynı kurallar):
        /// profili olmayan frekanslar ve TX ölçüm noktası. Bu yolda TX, plandan SENTEZLENEN komut dalgasıdır
        /// (CommandReference: PA kazancı uygulanır) — reçete başka nokta söylese de bu kullanılır.
        /// </summary>
        public static List<string> RecipeWarnings(MeasurementSetup setup)
        {
            var list = new List<string>();
            var r = setup?.Recipe;
            if (r == null || setup!.Plan == null) return list;
            var miss = setup.Plan.Slots.Select(s => s.FrequencyHz).Distinct().Where(f => r.FindProfileOrDefault(f) == null).ToList();
            if (miss.Count > 0)
                list.Add($"Reçete {r.Key}: {miss.Count} frekansın profili yok (" +
                         string.Join(", ", miss.Take(5).Select(f => (f / 1000).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " kHz")) +
                         (miss.Count > 5 ? $" … +{miss.Count - 5}" : "") + ") → bu pulse'lar geçersiz.");
            if (r.TxMeasurementPoint != PsaTxPoint.CommandReference)
                list.Add($"Reçete TX ölçüm noktası '{r.TxMeasurementPoint}', bu yolda 'CommandReference' (sentez komut dalgası × PA kazancı) kullanılır.");
            return list;
        }

        private static string Join(string? a, string b) => string.IsNullOrEmpty(a) ? b : a + " " + b;

        private static object CreateAnalyzer(MeasurementSetup setup, RxCapture capture, DaqPulsePlan plan)
        {
            var first = plan.Slots[0].Shape;
            var p = new PulseSweepParameters
            {
                PulseWidthSec = first.PulseWidthSec,
                ArbSampleRateHz = plan.SampleRateHz,
                AmplitudeVp = first.AmplitudeVp,
                Window = first.Window,
                TukeyAlpha = first.WindowAlpha,
                SoundSpeedMps = setup.Acoustics.SoundSpeedMps,
                ReferenceDistanceM = setup.ReferenceDistanceM,
                MaxExpectedDistanceM = setup.Acoustics.TxRxDistanceM * 1.5
            };
            var ctx = new LiveRecipeContext
            {
                TxMeasurementPoint = PsaTxPoint.CommandReference,
                GeometryDistanceM = setup.Acoustics.TxRxDistanceM,
                EchoFreeTimeSec = setup.Acoustics.EchoFreeTimeSec,
                Water = setup.Acoustics.Water!
            };
            var cal = setup.Calibrations;
            var pre = cal.RxChain ?? new ConstantGain(capture.InputGainDb);
            return setup.Kind == AcousticMeasurementKind.Rvs
                ? PulseAnalyzerFactory.CreateRvs(setup.Recipe!, cal.Projector!, p, cal.PowerAmplifier!, pre, ctx, cal.Hydrophone!)
                : (object)PulseAnalyzerFactory.CreateTvr(setup.Recipe!, cal.Hydrophone!, p, cal.PowerAmplifier!, pre, ctx, cal.Projector!);
        }

        private static void Fill(MeasuredPoint point, object analyzer, PulseRecord record, AcousticMeasurementKind kind)
        {
            if (kind == AcousticMeasurementKind.Rvs)
            {
                var r = ((IPulseRecordConsumer<RvsPoint>)analyzer).Process(record);
                point.AnalyzerPoint = r;
                point.ValueDb = r.RvsDb;
                point.DelaySec = r.DelaySec;
                point.DistanceM = r.DistanceM;
                point.DriveVolts = r.DriveVolts;
                point.HydrophoneVolts = r.HydrophoneVolts;
                point.PressureMicroPa = r.PressureMicroPa;
                point.Quality = r.MethodQuality;
                point.QualityReason = r.MethodQualityReason;
                point.DistanceSource = r.DistanceSource;
                point.IsValid = IsFinite(r.RvsDb) && !MethodQualityExtensions.IsMethodInvalid(r);
            }
            else
            {
                var t = ((IPulseRecordConsumer<TvrPoint>)analyzer).Process(record);
                point.AnalyzerPoint = t;
                point.ValueDb = t.TvrDb;
                point.DelaySec = t.DelaySec;
                point.DistanceM = t.DistanceM;
                point.DriveVolts = t.DriveVolts;
                point.HydrophoneVolts = t.HydrophoneVolts;
                point.PressureMicroPa = t.PressureMicroPa;
                point.Quality = t.MethodQuality;
                point.QualityReason = t.MethodQualityReason;
                point.DistanceSource = t.DistanceSource;
                point.IsValid = IsFinite(t.TvrDb) && !MethodQualityExtensions.IsMethodInvalid(t);
            }
            if (!point.IsValid) point.Problem = Join(point.Problem, point.QualityReason ?? "Analiz sonucu geçersiz.");
        }

        /// <summary>C:\Repos AwgScopeSweep.PulseSynthesizer.WindowValue ile aynı (x ∈ [0,1]).</summary>
        private static double WindowValue(PulseWindow w, double x, double alpha)
        {
            switch (w)
            {
                case PulseWindow.Hann: return 0.5 * (1 - Math.Cos(2 * Math.PI * x));
                case PulseWindow.Hamming: return 0.54 - 0.46 * Math.Cos(2 * Math.PI * x);
                case PulseWindow.Tukey:
                    if (x < alpha / 2) return 0.5 * (1 + Math.Cos(Math.PI * (2 * x / alpha - 1)));
                    if (x > 1 - alpha / 2) return 0.5 * (1 + Math.Cos(Math.PI * (2 * x / alpha - 2 / alpha + 1)));
                    return 1.0;
                default: return 1.0;
            }
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>
        /// Bulunan pulse için ortak zaman eksenli PulseRecord: RX dilimi + varıştan d/c önceye yerleştirilmiş sentez TX.
        /// </summary>
        internal static PulseRecord BuildRecord(DaqPulseSlot slot, LocatedPulse loc, RxCapture capture, DaqPulsePlan plan,
                                                double distanceM, double soundSpeed, IReadOnlyList<LocatedPulse> all, int k,
                                                out string? clipNote)
        {
            clipNote = null;
            double fs = capture.SampleRateHz;
            double dt = 1.0 / fs;
            var shape = slot.Shape;
            double pw = shape.PulseWidthSec;
            double flight = distanceM / soundSpeed;

            // Dilim: varıştan (uçuş + PW + koruma) önce başlar → sentez TX dilime sığar.
            int pre = (int)Math.Ceiling((flight + pw + GuardSec) * fs);
            // Bitiş: bu pulse'un yuvası (PRI) kadar, ama sonraki pulse'un varışına taşmadan.
            int slotLen = (int)Math.Round(slot.Length / plan.SampleRateHz * fs);
            long end = loc.ArrivalIndex + Math.Max(slotLen, (int)Math.Ceiling((pw + GuardSec) * fs));
            for (int j = k + 1; j < all.Count; j++)
                if (all[j].Found) { end = Math.Min(end, all[j].ArrivalIndex - (int)(GuardSec * fs)); break; }
            long start = loc.ArrivalIndex - pre;
            int n = (int)Math.Max(1, end - start);

            var rx = new double[n];
            var x = capture.Samples;
            for (int i = 0; i < n; i++)
            {
                long src = start + i;
                rx[i] = src >= 0 && src < x.Length ? x[src] : 0.0;   // kayıt başından önce: sıfır doldurma
            }

            // Kırpma (yalnız direkt pulse bölgesi)
            if (capture.FullScaleVolts.HasValue)
            {
                double lim = 0.999 * capture.FullScaleVolts.Value;
                int a = pre, b = Math.Min(n, pre + (int)Math.Ceiling(pw * fs) + 1);
                for (int i = a; i < b; i++)
                    if (Math.Abs(rx[i]) >= lim) { clipNote = "RX kırpılmış (ADC tam ölçeğe ulaştı)."; break; }
            }

            // Kesin RX varışı: C:\Repos matched filter, analizörle AYNI replika (birim genlik)
            double[] ideal = PulseSynthesizer.WindowedToneBurst(shape.FrequencyHz, pw, shape.SampleRateHz, shape.Window, shape.WindowAlpha);
            double[] replica = MatchedFilter.Resample(ideal, 1.0 / shape.SampleRateHz, dt);
            var rxMatch = MatchedFilter.Run(rx, replica, dt);
            double rxDelay = rxMatch.DelaySec;

            // Sentez TX: komut genliği (Vp) × darbe, rxDelay − d/c anında başlar. Örnek altı (kesirli) konum için darbe
            // RX ızgarasında ANALİTİK üretilir — C:\Repos AwgScopeSweep.PulseSynthesizer ile AYNI pencere/faz tanımı
            // (n = round(PW·Fs_DAQ), x = t·Fs_DAQ/(n−1)). Aradeğer/yuvarlama 0,02–0,03 dB sapma yapıyordu.
            var tx = new double[n];
            double txStartSec = Math.Max(0.0, rxDelay - flight);
            double vp = shape.AmplitudeVp;
            int nIdeal = ideal.Length;
            double durSec = (nIdeal - 1) / shape.SampleRateHz;
            int i0 = Math.Max(0, (int)Math.Floor(txStartSec * fs));
            int i1 = Math.Min(n - 1, (int)Math.Ceiling((txStartSec + durSec) * fs));
            for (int i = i0; i <= i1; i++)
            {
                double t = i * dt - txStartSec;
                if (t < 0 || t > durSec) continue;
                double xw = t * shape.SampleRateHz / (nIdeal - 1);
                tx[i] = vp * Math.Sin(2.0 * Math.PI * shape.FrequencyHz * t) * WindowValue(shape.Window, xw, shape.WindowAlpha);
            }

            return new PulseRecord
            {
                FrequencyHz = slot.FrequencyHz,
                Tx = tx,
                Rx = rx,
                Dt = dt,
                // Zaman ekseni DAQ kayıtlarıyla aynı: t = 0 → TX başlangıcı (DaqBlockSweepEngine'de dilim = TX yuvası, T0 = 0).
                // Reçetenin ManualTime "Kayıt zamanı" referansı ve grafik ekseni buna dayanır.
                T0 = -txStartSec,
                Shape = shape,
                SegmentIndex = slot.SegmentIndex,
                CaptureOffsetSamples = start,
                TxMeasurementPoint = nameof(PsaTxPoint.CommandReference),
                DistanceM = distanceM,
                DelaySec = flight
            };
        }
    }
}
