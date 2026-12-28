using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AcousticMeasurements.AwgScopeSweep;
using AcousticMeasurements.AwgScopeSweep.App;
using AcousticMeasurements.Contracts;
using AcousticMeasurements.Physics;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.Services;
using AcousticMeasurements.Ui.SweepCommon.ViewModels;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Models;

namespace AcousticMeasurements.Measurement.Runs
{
    /// <summary>Koşunun RX tarafı nasıl alındı (manifest "AcquisitionChain" + klasör etiketi).</summary>
    public enum RunAcquisition
    {
        /// <summary>Analog DAQ girişi, kullanıcının kendi sürücüsüyle (RX zinciri = Filtre / Ön Amfi kalibrasyonu).</summary>
        Daq,

        /// <summary>Sayısal sensör (RX kazancı = <see cref="RxCapture.InputGainDb"/>).</summary>
        DigitalSensor
    }

    /// <summary><see cref="MeasurementRunWriter.Write"/> girdileri.</summary>
    public sealed class MeasurementRunRequest
    {
        /// <summary>Ölçüm kurulumu (tür, plan, kalibrasyonlar, akustik, reçete).</summary>
        public MeasurementSetup Setup { get; set; } = new MeasurementSetup();

        /// <summary><see cref="RxMeasurement.Analyze"/> sonucu.</summary>
        public DigitalMeasurementResult Result { get; set; } = new DigitalMeasurementResult();

        /// <summary>RX kaydı (sensör / DAQ bilgileri ve süreler manifest'e yazılır).</summary>
        public RxCapture Capture { get; set; } = new RxCapture();

        /// <summary>Signal Editor segmentleri (manifest "Segments" — Offline Analysis bunları zorunlu tutar). Boşsa plandan türetilir.</summary>
        public IReadOnlyList<PulseSegment>? Segments { get; set; }

        /// <summary>"PulseAmplitude" | "CalculatedTx".</summary>
        public string TxSource { get; set; } = "PulseAmplitude";

        /// <summary>Kalibrasyon bağlamı (dosya adları manifest'e). null = yalnız <see cref="MeasurementSetup.Calibrations"/>.</summary>
        public MeasurementCalibrationContext? Calibration { get; set; }

        /// <summary>Havuz geometrisi (Geometry bloğu: konumlar, yankısız süre, 6 yansıma). null = blok yalnız mesafeyle.</summary>
        public TankGeometry? Tank { get; set; }

        public WaterConditions? Water { get; set; }

        public RunAcquisition Acquisition { get; set; } = RunAcquisition.DigitalSensor;

        /// <summary>Yerine koyma (RVS karşılaştırma) koşusu; null = bilinen projektör / TVR.</summary>
        public RvsComparisonSetup? Comparison { get; set; }

        /// <summary>Test bilgisi (ürün, Ölçüm Bilgileri, cihazlar, kriterler) — manifest "Test" bloğu. null = yazılmaz.</summary>
        public AcousticMeasurements.Measurement.Testing.TestSnapshot? Test { get; set; }

        /// <summary>Kayıt kökü; null = C:\Repos varsayılanı (%AppData%\PulseSweep) — Workbench "Kayıtlar" sekmesiyle aynı.</summary>
        public string? Root { get; set; }

        /// <summary>Koşu klasörünü kendiniz verin (null = kökte yyyyMMdd_HHmmss_&lt;etiket&gt;-&lt;kod&gt;).</summary>
        public string? ExplicitRunFolder { get; set; }

        /// <summary>
        /// Klasör adının zaman damgası (boş = <see cref="StartedAt"/>). Seriler bütün konumlarda serinin başlangıcını verir:
        /// bir serinin koşuları yan yana sıralanır. Manifest'teki başlangıç zamanı değişmez.
        /// </summary>
        public DateTime? FolderStamp { get; set; }

        /// <summary>Klasör adının sonuna eklenir: …_DAQ-RVS_&lt;ek&gt; (ör. "RS-K1"). Harf, rakam, '-' dışındaki karakterler '-' olur.</summary>
        public string? FolderSuffix { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? FinishedAt { get; set; }

        /// <summary>"Tamamlandı" | "İptal edildi" | "Hata: …" (C:\Repos results.json Status).</summary>
        public string Status { get; set; } = "Tamamlandı";

        public bool Simulated { get; set; }

        /// <summary>Cihaz / kanal bilgisi (serbest; manifest "Acquisition" bloğu).</summary>
        public string? DeviceModel { get; set; }
        public string? DeviceSerialNumber { get; set; }
        public string? RxChannel { get; set; }
        public string? TxChannel { get; set; }

        /// <summary>İsteğe bağlı ek manifest blokları (ör. "Dut", "Operator"); aynı adlı standart blokları ezmez.</summary>
        public IDictionary<string, object?>? Extra { get; set; }

        public Action<string>? Log { get; set; }
    }

    /// <summary><see cref="MeasurementRunWriter.Write"/> çıktısı.</summary>
    public sealed class MeasurementRunInfo
    {
        public string Folder { get; init; } = "";
        public string ManifestPath => Path.Combine(Folder, MeasurementRunStore.ManifestFile);
        public string RecordsPath => Path.Combine(Folder, MeasurementRunStore.RecordsFile);
        public string ResultsPath => Path.Combine(Folder, MeasurementRunStore.ResultsFile);
        public string? RecipeCopyPath { get; init; }
        public int RecordCount { get; init; }
        public int OkCount { get; init; }
        public int FaultyCount { get; init; }

        /// <summary>results.json satırları (C:\Repos SweepResultRow — Workbench tablosuyla aynı).</summary>
        public IReadOnlyList<SweepResultRow> Rows { get; init; } = Array.Empty<SweepResultRow>();

        /// <summary>Yerine koyma oturumunun "sıradaki adım" mesajı (RvsCalibrationContext.SaveRun doldurur; null = oturum yok).</summary>
        public string? SubstitutionMessage { get; set; }

        /// <summary>Test Ayarları kullanıldıysa bu koşunun geçti/kaldı değerlendirmesi (RvsCalibrationContext.Save doldurur).</summary>
        public AcousticMeasurements.Measurement.Testing.TestEvaluation? TestEvaluation { get; set; }

        /// <summary>Yazılan test-result.json yolu (yoksa null).</summary>
        public string? TestResultFile { get; set; }
    }

    /// <summary>
    /// Ölçümü C:\Repos koşu klasörü biçiminde yazar — Workbench "Kayıtlar" listesi, Offline Analysis, yeniden analiz
    /// (RunReanalyzer) ve yerine koyma okuyucusu (RvsRunObservationReader) bu klasörü DEĞİŞİKLİK OLMADAN açar.
    ///
    ///   &lt;kök&gt;\yyyyMMdd_HHmmss_DIG-RVS\   (sayısal sensör)   ·   …_DAQ-RVS\ (kendi DAQ sürücünüz)
    ///     manifest.json  — C:\Repos MeasurementManifestBuilder (Offline Analysis şeması) + Acquisition / Geometry / Water / Recipe …
    ///     records.jsonl  — pulse başına PulseRecord (C:\Repos JsonRecordSink, float): sentez TX + RX dilimi
    ///     results.json   — C:\Repos DaqSweepRunner ile aynı alanlar (SweepResultRow)
    ///     recipe.json    — reçetenin bayt bayt kopyası (reçeteli analizde)
    ///
    /// Yazıcı sınıflar C:\Repos'un kendileridir (Production.Engine'e _snapshot'tan bağlı) — biçim kopyalanmadı.
    /// records ↔ results satırları 1:1 (yeniden analiz sırası buna dayanır); bulunamayan pulse'un kaydı tahmini konumdandır.
    /// </summary>
    public static class MeasurementRunWriter
    {
        public const string EngineName = "AcousticMeasurements.Measurement.RxMeasurement";
        public const string ChainTagDigital = "DIG";
        public const string ChainTagDaq = "DAQ";
        public const string ChainDigitalSensor = "DigitalSensor";

        /// <summary>Koşu klasörünü yazar ve özetini döner. Hata yutulmaz (çağıran gösterir).</summary>
        public static MeasurementRunInfo Write(MeasurementRunRequest req)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            var setup = req.Setup ?? throw new ArgumentException("Setup gerekli.", nameof(req));
            var result = req.Result ?? throw new ArgumentException("Result gerekli.", nameof(req));
            var plan = setup.Plan ?? throw new ArgumentException("Setup.Plan gerekli.", nameof(req));
            bool digital = req.Acquisition == RunAcquisition.DigitalSensor;
            // Manifest "Calibration" bloğu GERÇEKTE kullanılan zinciri yazsın (sayısal sensörde giriş kazancı; kalibrasyon yoksa varsayılan sabitler).
            var cal = ManifestCalibration(req.Calibration ?? new MeasurementCalibrationContext(), setup, req.Capture, digital);
            var cmp = req.Comparison is { IsComparison: true } c0 ? c0 : null;

            var pageProfile = setup.Kind == AcousticMeasurementKind.Tvr ? MeasurementModeProfile.Tvr : MeasurementModeProfile.Rvs;
            var prof = RvsComparisonSupport.ProfileFor(pageProfile, cmp);

            string dir = req.ExplicitRunFolder ?? MeasurementRunStore.NewRunFolder(
                MeasurementRunStore.ResolveRoot(req.Root), prof.Code, req.FolderStamp ?? req.StartedAt, digital ? ChainTagDigital : ChainTagDaq)
                + FolderSuffixPart(req.FolderSuffix);
            if (req.ExplicitRunFolder == null) dir = UniqueRunFolder(dir);   // aynı saniyede iki koşu birbirinin üstüne yazmasın
            Directory.CreateDirectory(dir);

            // ── Segmentler: gerçekte kullanılan PA / RX zinciri kazançlarıyla (Offline Analysis, kalibrasyon yüklü değilse bunları kullanır) ──
            var segments = ManifestSegments(req, plan, digital);

            var hydro = cmp != null ? (cmp.IsReference ? cal.ReferenceHydrophoneSensitivity : null) : setup.Calibrations.Hydrophone;
            var projector = setup.Calibrations.Projector is UnitProjectorResponse ? null : setup.Calibrations.Projector;
            var calTable = SegmentCalibrationTable.Build(segments, hydro, projector, prof);
            var recipeSel = new RecipeRunSelection { Recipe = setup.Recipe, Entry = RecipeEntry(setup) };
            double geo = setup.Acoustics.TxRxDistanceM;
            bool geoValid = geo > 0 && !double.IsNaN(geo);
            var efz = SafeEfz(req.Tank);
            const string txPoint = "CommandReference";

            var extra = new List<KeyValuePair<string, object?>>
            {
                new("Acquisition", new
                {
                    Type = digital ? "Sayısal sensör" : "DAQ (kullanıcı sürücüsü)",
                    Model = req.DeviceModel,
                    SensorName = req.Capture.SensorName,
                    SerialNumber = req.DeviceSerialNumber ?? req.Capture.SerialNumber,
                    req.TxChannel,
                    req.RxChannel,
                    TxSampleRateHz = plan.SampleRateHz,
                    RxSampleRateHz = req.Capture.SampleRateHz,
                    RxSampleCount = req.Capture.Samples?.Length ?? 0,
                    InputGainDb = digital ? req.Capture.InputGainDb : (double?)null,
                    FullScaleVolts = req.Capture.FullScaleVolts,
                    req.Capture.StartedUtc,
                    req.Capture.StoppedUtc,
                    PulseCount = plan.Slots.Count,
                    TimeBase = "TX ile RX arasında ortak saat YOK — pulse'lar RX kaydında sinyalden bulundu (RxPulseLocator); " +
                               "TX, plandan analitik sentezlendi (komut dalgası, varıştan d/c önce)",
                    RecordAxis = "PulseRecord.T0 = −txStart: t = 0 → TX başlangıcı (DAQ kayıtlarıyla aynı)"
                }),
                new("Geometry", new
                {
                    CoordinateSystem = "tank-mutlak (m): X = boy, Y = derinlik (0 = yüzey), Z = en",
                    TankLengthM = req.Tank?.Length,
                    TankWidthM = req.Tank?.Width,
                    TankDepthM = req.Tank?.Depth,
                    Tx = req.Tank != null ? new { req.Tank.TxPosition.X, req.Tank.TxPosition.Y, req.Tank.TxPosition.Z } : null,
                    Rx = req.Tank != null ? new { req.Tank.RxPosition.X, req.Tank.RxPosition.Y, req.Tank.RxPosition.Z } : null,
                    OriginCorner = req.Tank?.OriginCorner.ToString(),
                    TxRxDistanceM = geoValid ? geo : (double?)null,
                    Valid = geoValid,
                    EchoFreeTimeSec = Finite(setup.Acoustics.EchoFreeTimeSec) ?? efz?.EchoFreeTimeSec,
                    FirstReflection = efz?.FirstReflection?.Surface,
                    DirectDelaySec = efz?.DirectDelaySeconds,
                    Reflections = efz?.AllReflections?.Select(rp => new
                    {
                        rp.Surface, PathM = rp.PathLengthMeters, DelaySec = rp.DelaySeconds, ExtraDelaySec = rp.ExtraDelaySeconds
                    }).ToArray()
                }),
                new("Water", new
                {
                    SoundSpeedMps = setup.Acoustics.SoundSpeedMps,
                    TemperatureC = Finite(req.Water?.TemperatureC ?? double.NaN),
                    SalinityPpt = Finite(req.Water?.SalinityPpt ?? double.NaN),
                    Ph = Finite(req.Water?.Ph ?? double.NaN)
                }),
                new("Quality", new
                {
                    Locator = "RxPulseLocator (ton demodülasyonu + PW koşan toplam; matched filter ile kesin varış)",
                    MeasurementFaults = "pulse bulunamadı / kırpılma → HATALI (Ölçüm)",
                    MethodFaults = "reçete kalitesi / reçetesizde PW > yankısız süre → HATALI (Yöntem)"
                }),
                new("Angle", null),
                new("Recipe", RecipeRunSupport.ManifestBlock(recipeSel, txPoint, geoValid ? geo : (double?)null)),
                new("Locator", result.Located.Select(l => new
                {
                    l.SlotIndex, l.FrequencyHz, l.Found,
                    ArrivalSec = Finite(l.ArrivalSec), SnrDb = Finite(l.SnrDb), l.Problem
                }).ToArray())
            };
            if (cmp != null)
                extra.Add(new(RvsComparisonSupport.ManifestKey, RvsComparisonSupport.ManifestBlock(cmp, cal, projector != null)));
            if (req.Test != null)
                extra.Add(new("Test", req.Test.ManifestBlock()));
            if (req.Extra != null)
                foreach (var kv in req.Extra)
                    if (!extra.Any(e => string.Equals(e.Key, kv.Key, StringComparison.OrdinalIgnoreCase))) extra.Add(new(kv.Key, kv.Value));

            var p = new PulseSweepParameters
            {
                SoundSpeedMps = setup.Acoustics.SoundSpeedMps,
                ReferenceDistanceM = setup.ReferenceDistanceM,
                MaxExpectedDistanceM = geoValid ? geo : 1.1,
                AveragesPerStep = 1
            };

            // ── Kayıtlar: records ↔ results 1:1 ──
            int recordCount = 0;
            using (var sink = new JsonRecordSink(dir, floatPrecision: true))
            {
                sink.WriteManifest(dir, MeasurementManifestBuilder.Build(new ManifestRequest
                {
                    TimeStamp = req.StartedAt,
                    Profile = prof,
                    Engine = EngineName + " " + typeof(MeasurementRunWriter).Assembly.GetName().Version,
                    AcquisitionChain = digital ? ChainDigitalSensor : MeasurementManifestBuilder.ChainDaq,
                    Method = recipeSel.MethodKey,
                    TxSource = req.TxSource,
                    TxMeasurementPoint = txPoint,
                    Parameters = p,
                    Segments = segments,
                    CalTable = calTable,
                    Calibration = cal,
                    Hydrophone = hydro,
                    HydrophoneSourceOverride = cmp != null && hydro != null ? cal.ReferenceHydrophoneSource : null,
                    Projector = projector,
                    Simulated = req.Simulated,
                    // Offline Analysis doğrulaması: Simulated=true ise gecikme zorunlu (benzetimdeki d/c).
                    SimulatedDelaySec = req.Simulated ? (geoValid && setup.Acoustics.SoundSpeedMps > 0 ? geo / setup.Acoustics.SoundSpeedMps : 0.0) : null,
                    Extra = extra
                }));
                foreach (var pt in result.Points)
                {
                    sink.Append(pt.Record ?? Placeholder(pt, plan));
                    recordCount++;
                }
            }

            string? recipeCopy = RecipeRunSupport.CopyToRun(recipeSel, dir, req.Log);

            // ── results.json (C:\Repos DaqSweepRunner.WriteRunResults ile aynı alanlar) ──
            var rows = Rows(result, setup.Kind, cmp, cal, projector != null);
            MeasurementRunStore.WriteResults(dir, new
            {
                Measurement = prof.Code,
                AcquisitionChain = digital ? ChainDigitalSensor : MeasurementManifestBuilder.ChainDaq,
                Method = recipeSel.MethodKey,
                req.Status,
                req.StartedAt,
                FinishedAt = req.FinishedAt ?? DateTime.Now,
                Engine = EngineName,
                req.Simulated,
                RecordCount = recordCount,
                PointCount = rows.Count,
                OkCount = rows.Count(r => r.Quality == "OK"),
                FaultyCount = rows.Count(r => r.Quality != "OK"),
                LevelUnit = prof.LevelLabel,
                KnownSide = prof.KnownSide,
                Points = rows.Select(r => new
                {
                    r.SegmentIndex,
                    r.FrequencyHz,
                    r.LevelDb,
                    r.KnownCalibrationDb,
                    r.DelaySec,
                    r.DistanceM,
                    r.DriveVolts,
                    r.HydrophoneVolts,
                    r.PressureMicroPa,
                    r.Quality,
                    r.QualityReason,
                    r.FaultSource,
                    r.SnrDb,
                    AbsorptionDb = Finite(r.AbsorptionDb),
                    PaGainMeasuredDb = Finite(r.PaGainMeasuredDb),
                    PaGainDeviationDb = Finite(r.PaGainDeviationDb),
                    InfoRvsDb = Finite(r.InfoRvsDb),
                    PreviewSensitivityDb = Finite(r.PreviewSensitivityDb)
                }).ToArray()
            });
            req.Log?.Invoke($"Koşu kaydedildi: {dir} ({rows.Count} nokta, {rows.Count(r => r.Quality == "OK")} OK).");

            return new MeasurementRunInfo
            {
                Folder = dir,
                RecipeCopyPath = recipeCopy,
                RecordCount = recordCount,
                OkCount = rows.Count(r => r.Quality == "OK"),
                FaultyCount = rows.Count(r => r.Quality != "OK"),
                Rows = rows
            };
        }

        /// <summary>
        /// Analiz noktaları → C:\Repos SweepResultRow (FromRvs / FromTvr + kalite). Karşılaştırmada satır seviyesi
        /// L = 20·log10(V_hyd / V_drive) (RvsComparisonSupport.ToRow); Test rolünde oturumun referans koşusu varsa M_test ön izlemesi.
        /// </summary>
        public static List<SweepResultRow> Rows(DigitalMeasurementResult result, AcousticMeasurementKind kind,
                                                RvsComparisonSetup? cmp, MeasurementCalibrationContext? cal, bool projectorIsReal)
        {
            var mk = kind == AcousticMeasurementKind.Tvr ? MeasurementKind.Tvr : MeasurementKind.Rvs;
            RvsComparisonPreview? preview = null;
            if (cmp != null && !cmp.IsReference)
                preview = RvsComparisonPreview.TryLoad(cmp.ReferenceRunFolder, cal?.ReferenceHydrophoneSensitivity, out _);
            var known = cmp != null && cal != null ? RvsComparisonSupport.KnownHydrophone(cmp, cal) : null;

            var rows = new List<SweepResultRow>(result.Points.Count);
            for (int i = 0; i < result.Points.Count; i++)
            {
                var pt = result.Points[i];
                double snr = pt.LocatorSnrDb;
                SweepResultRow row = pt.AnalyzerPoint switch
                {
                    RvsPoint rp => SweepResultRow.FromRvs(i, rp),
                    TvrPoint tp => SweepResultRow.FromTvr(i, tp),
                    _ => SweepResultRow.Faulty(mk, i, pt.FrequencyHz, pt.SegmentIndex, pt.Problem ?? "analiz edilmedi", snr,
                                               pt.FaultSource ?? SweepResultRow.SourceMeasurement)
                };
                if (pt.AnalyzerPoint != null)
                    row = pt.IsValid
                        ? row.WithQuality("OK", "", snr, pt.SegmentIndex)
                        : row.WithQuality("HATALI", pt.Problem ?? row.QualityReason, snr, pt.SegmentIndex,
                                          pt.FaultSource ?? (row.FaultSource == "" ? SweepResultRow.SourceMethod : row.FaultSource));
                if (cmp != null) row = RvsComparisonSupport.ToRow(row, cmp, known, projectorIsReal, preview);
                rows.Add(row);
            }
            return rows;
        }

        // ──────────────────────────────────────────────────────────────────────

        /// <summary>"_" + güvenli ek; ek boşsa "".</summary>
        internal static string FolderSuffixPart(string? suffix)
        {
            if (string.IsNullOrWhiteSpace(suffix)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in suffix!.Trim()) sb.Append(char.IsLetterOrDigit(ch) || ch == '-' ? ch : '-');
            string s = sb.ToString().Trim('-');
            return s.Length == 0 ? "" : "_" + s;
        }

        /// <summary>Klasör zaten bir koşu içeriyorsa "_2", "_3"… ekler.</summary>
        private static string UniqueRunFolder(string dir)
        {
            if (!File.Exists(Path.Combine(dir, "manifest.json")) && !File.Exists(Path.Combine(dir, "records.jsonl"))) return dir;
            for (int n = 2; ; n++)
            {
                string d = dir.TrimEnd('\\', '/') + "_" + n;
                if (!Directory.Exists(d)) return d;
            }
        }

        private static List<PulseSegment> ManifestSegments(MeasurementRunRequest req, AcousticMeasurements.DaqSweep.DaqPulsePlan plan, bool digital)
        {
            var cals = req.Setup.Calibrations;
            double PaDb(double f) => GainDb(cals.PowerAmplifier, f, 40.0);
            // Sayısal sensörde frekansa bağlı eğri verildiyse (setup.Calibrations.RxChain) analiz onu kullandı; yoksa InputGainDb.
            double RxDb(double f) => digital && cals.RxChain == null ? req.Capture.InputGainDb : GainDb(cals.RxChain, f, 20.0);

            var src = req.Segments;
            var list = new List<PulseSegment>();
            if (src != null && src.Count > 0)
            {
                foreach (var s in src)
                    list.Add(new PulseSegment
                    {
                        SourceSweepId = s.SourceSweepId, Id = s.Id, BandNo = s.BandNo,
                        PulseWidth = s.PulseWidth, PulseRepetitionInterval = s.PulseRepetitionInterval,
                        Frequency = s.Frequency, Amplitude = s.Amplitude, SampleRate = s.SampleRate,
                        WindowType = s.WindowType, TaperPercent = s.TaperPercent, CalculatedTxVp = s.CalculatedTxVp,
                        // Gerçekte kullanılan kazançlar (Offline Analysis'te kalibrasyon yüklenmezse bunlar kullanılır).
                        PowerAmplifierGain = PaDb(s.Frequency),
                        FilterPreAmplifierGain = RxDb(s.Frequency)
                    });
                return list;
            }
            // Segment verilmediyse plandan (PRI = sonraki dilim başlangıcı farkı).
            for (int i = 0; i < plan.Slots.Count; i++)
            {
                var sl = plan.Slots[i];
                double next = i + 1 < plan.Slots.Count ? plan.Slots[i + 1].StartSample : sl.StartSample + sl.Length;
                list.Add(new PulseSegment
                {
                    Frequency = sl.FrequencyHz,
                    PulseWidth = sl.Shape.PulseWidthSec * 1000.0,
                    PulseRepetitionInterval = (next - sl.StartSample) / plan.SampleRateHz * 1000.0,
                    Amplitude = sl.Shape.AmplitudeVp,
                    SampleRate = plan.SampleRateHz,
                    WindowType = sl.Shape.Window switch
                    {
                        PulseWindow.Hann => WindowTypes.Hanning,
                        PulseWindow.Hamming => WindowTypes.Hamming,
                        PulseWindow.Tukey => WindowTypes.Tukey,
                        _ => WindowTypes.None
                    },
                    // PSG / C:\Repos: TaperPercent adına rağmen ORAN (0–1) — Offline Analysis bunu WindowAlpha olarak kullanır.
                    TaperPercent = sl.Shape.Window == PulseWindow.Tukey ? sl.Shape.WindowAlpha : 0.0,
                    PowerAmplifierGain = PaDb(sl.FrequencyHz),
                    FilterPreAmplifierGain = RxDb(sl.FrequencyHz)
                });
            }
            return list;
        }

        /// <summary>
        /// Manifest için kalibrasyon bağlamı kopyası: yüklü eğriler aynen, ama zincirde gerçekte kullanılan kazançlar
        /// (sayısal sensör giriş kazancı; PA / RX zinciri kalibrasyonu seçilmemişse kullanılan sabit) adlarıyla.
        /// </summary>
        private static MeasurementCalibrationContext ManifestCalibration(MeasurementCalibrationContext src, MeasurementSetup setup, RxCapture cap, bool digital)
        {
            var c = new MeasurementCalibrationContext();
            if (src.HydrophoneSensitivity != null) c.SetHydrophone(src.HydrophoneSensitivity, src.HydrophoneSource, src.HydrophoneFrequencyUnit);
            if (src.ProjectorResponse != null) c.SetProjector(src.ProjectorResponse, src.ProjectorSource, src.ProjectorFrequencyUnit);
            if (src.ReferenceHydrophoneSensitivity != null)
                c.SetReferenceHydrophone(src.ReferenceHydrophoneSensitivity, src.ReferenceHydrophoneSource, src.ReferenceHydrophoneFrequencyUnit);

            var pa = src.PowerAmplifierGain ?? setup.Calibrations.PowerAmplifier;
            if (pa != null)
                c.SetPowerAmplifier(pa, src.PowerAmplifierGain != null ? src.PowerAmplifierSource : GainLabel(pa, "Sabit", "dB (varsayılan)"),
                                    src.PowerAmplifierGain != null ? src.PowerAmplifierFrequencyUnit : "Hz");
            c.SetPowerAmplifierMaxOutputVp(src.PowerAmplifierMaxOutputVp);

            if (digital && setup.Calibrations.RxChain != null)
                // Sayısal sensör + frekansa bağlı kazanç eğrisi: analiz InputGainDb yerine bu eğriyi kullandı → kayıt da onu taşımalı
                // (yerine koyma ve yeniden analiz her koşunun RX kazancını buradan okur).
                c.SetFilterPreAmplifier(setup.Calibrations.RxChain, GainLabel(setup.Calibrations.RxChain, "Sayısal sensör kazanç eğrisi", "dB (1 kHz)"));
            else if (digital)
                c.SetFilterPreAmplifier(new ConstantGain(cap?.InputGainDb ?? 0.0),
                    string.Format(System.Globalization.CultureInfo.InvariantCulture, "Sayısal sensör giriş kazancı {0:0.##} dB", cap?.InputGainDb ?? 0.0));
            else if (src.FilterPreAmplifierGain != null)
                c.SetFilterPreAmplifier(src.FilterPreAmplifierGain, src.FilterPreAmplifierSource, src.FilterPreAmplifierFrequencyUnit);
            else if (setup.Calibrations.RxChain != null)
                c.SetFilterPreAmplifier(setup.Calibrations.RxChain, GainLabel(setup.Calibrations.RxChain, "Sabit", "dB (varsayılan)"));
            return c;
        }

        private static string GainLabel(IGainResponse g, string prefix, string suffix) =>
            prefix + " " + GainDb(g, 1000.0, double.NaN).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + suffix;

        private static double GainDb(IGainResponse? g, double f, double fallbackDb)
        {
            if (g == null) return fallbackDb;
            try
            {
                double lin = g.LinearGain(f);
                return lin > 0 && !double.IsInfinity(lin) ? 20.0 * Math.Log10(lin) : fallbackDb;
            }
            catch { return fallbackDb; }
        }

        private static AcousticMeasurements.Recipes.RecipeCatalogEntry? RecipeEntry(MeasurementSetup setup)
        {
            if (setup.Recipe == null || string.IsNullOrWhiteSpace(setup.RecipeFile) || !File.Exists(setup.RecipeFile)) return null;
            try
            {
                var dir = Path.GetDirectoryName(setup.RecipeFile);
                return new AcousticMeasurements.Recipes.RecipeCatalog(dir!).List()
                    .FirstOrDefault(e => string.Equals(e.Path, setup.RecipeFile, StringComparison.OrdinalIgnoreCase));
            }
            catch { return null; }
        }

        private static EchoFreeZoneResult? SafeEfz(TankGeometry? tank)
        {
            if (tank == null || !tank.Validate(out _)) return null;
            try { return EchoFreeZoneCalculator.Compute(tank); } catch { return null; }
        }

        /// <summary>Hiç pulse bulunamayan koşuda bile records ↔ results 1:1 kalsın: kısa sıfır kayıt (Offline'da açılabilir).</summary>
        private static PulseRecord Placeholder(MeasuredPoint pt, AcousticMeasurements.DaqSweep.DaqPulsePlan plan)
        {
            var slot = plan.Slots.FirstOrDefault(s => s.Index == pt.SlotIndex) ?? plan.Slots[Math.Min(pt.SlotIndex, plan.Slots.Count - 1)];
            return new PulseRecord
            {
                FrequencyHz = pt.FrequencyHz,
                Tx = new double[16],
                Rx = new double[16],
                Dt = 1.0 / plan.SampleRateHz,
                T0 = 0,
                DelaySec = double.NaN,
                DistanceM = double.NaN,
                Shape = slot.Shape,
                SegmentIndex = pt.SegmentIndex,
                TxMeasurementPoint = "CommandReference"
            };
        }

        private static double? Finite(double x) => double.IsNaN(x) || double.IsInfinity(x) ? null : x;
    }
}
