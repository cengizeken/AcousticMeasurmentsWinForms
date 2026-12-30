using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Acquisition;
using AcousticMeasurements.Measurement.ReferenceSets;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  ÇOK KONUMLU YERİNE KOYMA SERİLERİ (docs/Referans-Seti-Senaryosu.md)
    //
    //    BeginReferenceSet → AddPosition × n → Complete   referans hidrofon, RX = DAQ AI → Referans Seti kaydedilir
    //    BeginHutSeries    → AddPosition × m → Complete   HUT (sayısal hidrofon), RX = FTDI → konum başına M_test
    //
    //  • Ayarlar Begin anında DONDURULUR (GetContext): seri boyunca bütün konumlar aynı TX ve aynı zincirle.
    //  • Kontrol seri boyunca kilitlidir; Complete / Cancel / Dispose kilidi açar.
    //  • d Y1'den gelir (setup.Acoustics.TxRxDistanceM); Havuz / Konum yalnız yankısız süre için.
    //  • Kontrolün yerine koyma OTURUMUNA dokunulmaz; seriler kendi kayıtlarını tutar.
    //  • M_test mevcut SubstitutionCalculator ile hesaplanır (RX kazancı, elektriksel yükleme, belirsizlik aynı).
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Referans Seti serisinin başlangıç bilgileri.</summary>
    public sealed class ReferenceSetSeriesStart
    {
        /// <summary>Setin adı (ör. "D140H SN57771 · havuz ortası").</summary>
        public string Label { get; set; } = "";
        /// <summary>Projektör adı ve seri no — setin kimliğinin parçası, ZORUNLU.</summary>
        public string ProjectorName { get; set; } = "";
        public string ProjectorSerial { get; set; } = "";
        /// <summary>Referans hidrofon adı / seri no. Boş = referans kalibrasyon dosyasından.</summary>
        public string? ReferenceName { get; set; }
        public string? ReferenceSerial { get; set; }
        /// <summary>Su sıcaklığı (°C). null = Havuz / Konum sekmesindeki değer.</summary>
        public double? WaterTemperatureC { get; set; }
        public string? Operator { get; set; }
        public string? Notes { get; set; }
        /// <summary>Geçerlilik süresi (gün).</summary>
        public int ValidityDays { get; set; } = 365;
    }

    /// <summary>HUT serisinin başlangıç bilgileri.</summary>
    public sealed class HutSeriesStart
    {
        /// <summary>Kullanılacak set; null = Kalibrasyon Arama ▸ Referans Setleri'nde seçili set, seçim yoksa depodaki kullanılabilir en yeni set.</summary>
        public ReferenceSet? ReferenceSet { get; set; }
        /// <summary>HUT etiketi (ör. "D70 SN777"); kalibrasyon dosyasının kısa adı ve seri no buradan.</summary>
        public string HutLabel { get; set; } = "";
        /// <summary>Tekrar numarası (aynı HUT'un aynı setle kaçıncı ölçümü).</summary>
        public int Repeat { get; set; } = 1;
        /// <summary>
        /// HUT'un (sayısal hidrofon) kazanç ayarı (dB). Her konumda RX kazancı olarak kullanılır; TxRxData.RxInputGainDb yerine geçer.
        /// Ölçümlerde 0.
        /// </summary>
        public double HutGainDb { get; set; }
        /// <summary>Projektör adı / seri no; setteki projektörle aynı olmalı (boşsa uyarı).</summary>
        public string ProjectorName { get; set; } = "";
        public string ProjectorSerial { get; set; } = "";
        /// <summary>Su sıcaklığı (°C). null = Havuz / Konum sekmesindeki değer.</summary>
        public double? WaterTemperatureC { get; set; }
        /// <summary>Kullanıcının "kurulum referans setinden bu yana değişmedi" onayı. Yoksa seri başlamaz.</summary>
        public bool SetupUnchangedConfirmed { get; set; }
        /// <summary>Calibration Library dosya adındaki MS-PE parça numarası (yalnız rakam); null = adsız.</summary>
        public string? PartNumber { get; set; }
        /// <summary>Denetim eşikleri; null = varsayılan.</summary>
        public ReferenceSetLimits? Limits { get; set; }

        /// <summary>
        /// Geçti / Kaldı için Test Ayarları (ürün, bilgiler, cihazlar, <see cref="TestSnapshot.Criteria"/>). null = kontrolün Test Ayarları
        /// sekmesi (sekme gizliyse değerlendirme yapılmaz). Koddan: <c>new TestSnapshot { Criteria = LimitCriteria.Load(@"…\D70.mcriteria") }</c>.
        /// </summary>
        public TestSnapshot? Test { get; set; }
        public string? Operator { get; set; }
    }

    /// <summary>Bir konumun bir frekanstaki sonucu.</summary>
    public sealed class SeriesPoint
    {
        public double FrequencyHz { get; set; }
        /// <summary>Referans serisinde L_ref (dB); HUT serisinde M_test,k (dB re 1 V/µPa).</summary>
        public double ValueDb { get; set; } = double.NaN;
        /// <summary>Yalnız referans serisinde: TVR_k (dB re 1 µPa·m/V).</summary>
        public double TvrDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }
        public string Reason { get; set; } = "";
    }

    /// <summary>Bir konumun sonucu (<c>AddPosition</c> dönüşü).</summary>
    public sealed class SeriesPositionResult
    {
        public string PositionId { get; set; } = "";
        public double DistanceM { get; set; }
        /// <summary>Bu konumun koşu klasörü.</summary>
        public string RunFolder { get; set; } = "";
        /// <summary>HUT serisinde eşleşen referans ölçümünün koşu klasörü.</summary>
        public string? ReferenceRunFolder { get; set; }
        public string Unit { get; set; } = "";
        public List<SeriesPoint> Points { get; } = new List<SeriesPoint>();
        public bool IsValid => Points.Count > 0 && Points.All(p => p.IsValid);
        public int ValidCount => Points.Count(p => p.IsValid);
        public List<string> Warnings { get; } = new List<string>();
        /// <summary>HUT serisinde: konumun hidrofon kalibrasyon dosyası (Calibration Library biçimi).</summary>
        public string? CalibrationFile { get; set; }
        /// <summary>HUT serisinde: hesap ayrıntısı.</summary>
        public SubstitutionResult? Substitution { get; set; }

        /// <summary>HUT: Test Ayarları kriteriyle değerlendirme (kriter yoksa NotEvaluated). Referansta null.</summary>
        public TestEvaluation? Evaluation { get; set; }

        /// <summary>HUT: Geçti / Kaldı (Evaluation.Overall; referansta NotEvaluated).</summary>
        public TestOverall Overall { get => Evaluation?.Overall ?? _overall; set => _overall = value; }
        private TestOverall _overall = TestOverall.NotEvaluated;

        /// <summary>HUT: konum klasöründeki test-result.json (kriter varsa).</summary>
        public string? TestResultFile { get; set; }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Konum {PositionId} · d = {DistanceM.ToString("0.000", CultureInfo.InvariantCulture)} m · {Unit}");
            foreach (var p in Points)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,8:0} Hz  {1,9:0.00}{2}  {3}", p.FrequencyHz, p.ValueDb,
                    double.IsNaN(p.TvrDb) ? "" : string.Format(CultureInfo.InvariantCulture, "   TVR {0,7:0.00}", p.TvrDb),
                    p.IsValid ? "OK" : "HATALI " + p.Reason));
            foreach (var w in Warnings) sb.AppendLine("Uyarı: " + w);
            if (CalibrationFile != null) sb.AppendLine("Kalibrasyon dosyası: " + CalibrationFile);
            if (Evaluation != null && Evaluation.Overall != TestOverall.NotEvaluated)
                sb.AppendLine("Test: " + HutSeriesResult.VerdictText(Evaluation.Overall) + (Evaluation.CriteriaName is string c ? " (" + c + ")" : ""));
            return sb.ToString();
        }
    }

    /// <summary>Serilerin ortak kısmı: dondurulmuş bağlam, kilit, konum ölçümü.</summary>
    public abstract class RvsMeasurementSeries : IDisposable
    {
        private readonly Action<RvsMeasurementSeries> _onEnd;
        private bool _ended;
        private protected readonly RvsCalibrationContext Ctx;
        private protected readonly object Gate = new object();

        private protected RvsMeasurementSeries(RvsCalibrationContext ctx, bool digitalRx, Action<RvsMeasurementSeries> onEnd)
        {
            Ctx = ctx;
            _onEnd = onEnd;
            // Elektriksel yükleme ayarları kontrolün oturumundan (Yerine Koyma sekmesi) alınır; sonra seri bağlamı oturumdan
            // ayrılır: koşular oturuma bağlanmaz, kazanç zinciri serinin türünden.
            var session = ctx.Substitution;
            ReferenceLoading = session?.ReferenceLoading?.Clone() ?? new ElectricalLoadingSetup();
            TestLoading = session?.TestLoading?.Clone() ?? new ElectricalLoadingSetup();
            _baseComparison = ctx.Comparison is { IsComparison: true } c ? c : new RvsComparisonSetup { Method = RvsMeasurementMethod.ReferenceComparison };
            Ctx.Substitution = null;
            Ctx.DigitalRx = digitalRx;
            SeriesId = Guid.NewGuid().ToString("N").Substring(0, 12);
            StartedUtc = DateTime.UtcNow;
        }

        private readonly RvsComparisonSetup _baseComparison;
        private protected readonly ElectricalLoadingSetup ReferenceLoading;
        private protected readonly ElectricalLoadingSetup TestLoading;

        /// <summary>Serinin kimliği (koşu manifestlerinde "Series" bloğu ve RvsComparison.SessionId).</summary>
        public string SeriesId { get; }
        public DateTime StartedUtc { get; }

        /// <summary>Gönderilecek TX dalgası (VOLT, DAQ çıkışı) — Y1 bunu DAQ AO ile gönderir.</summary>
        public double[] TxSamples => Ctx.TxPackage!.Samples;
        public double TxSampleRateHz => Ctx.TxPackage!.SampleRate;

        /// <summary>Dondurulmuş bağlam (salt okunur kullanın).</summary>
        public RvsCalibrationContext Context => Ctx;

        /// <summary>Seri sürüyor mu (Complete / Cancel / Dispose çağrılmadı).</summary>
        public bool IsActive => !_ended;

        /// <summary>İlerleme satırları (herhangi bir iş parçacığından).</summary>
        public event EventHandler<string>? Log;

        /// <summary>
        /// Bir konum ölçüldü (referans: L_ref / TVR_k; HUT: M_test). <c>AddPosition</c>'ı çağıran iş parçacığında, dönüşten hemen önce
        /// gelir. UI iş parçacığında almak için kontrolün <c>ReferencePositionMeasured</c> / <c>HutPositionMeasured</c> olaylarını kullanın.
        /// </summary>
        public event EventHandler<SeriesPositionEventArgs>? PositionMeasured;

        private protected void RaisePositionMeasured(SeriesPositionResult r, bool isReference) =>
            PositionMeasured?.Invoke(this, new SeriesPositionEventArgs(this, r, isReference));

        /// <summary>Seriyi kaydetmeden bitirir ve kontrolün kilidini açar.</summary>
        public void Cancel() { lock (Gate) { if (_ended) return; OnCancel(); End(); } }

        public void Dispose() => Cancel();

        private protected virtual void OnCancel() { }

        private protected void End()
        {
            if (_ended) return;
            _ended = true;
            _onEnd(this);
        }

        private protected void EnsureActive()
        {
            if (_ended) throw new InvalidOperationException("Seri bitti (Complete / Cancel çağrıldı).");
        }

        private protected void Write(string text) => Log?.Invoke(this, text);

        /// <summary>Bir konumda analiz + kayıt (d Y1'den).</summary>
        private protected RvsFlowResult MeasureRun(string positionId, double distanceM, TxRxData data, string role,
                                                   string deviceLabel, string? referenceRunFolder,
                                                   IDictionary<string, object?> extra, CancellationToken ct)
        {
            // Koşunun yerine koyma bloğu (manifest "RvsComparison"): rol, seri kimliği, etiket, elektriksel yükleme.
            bool isRef = string.Equals(role, RvsRoles.Reference, StringComparison.OrdinalIgnoreCase);
            Ctx.Comparison = _baseComparison with
            {
                Role = isRef ? RvsRoles.Reference : RvsRoles.Test,
                SessionId = SeriesId,
                DeviceLabel = deviceLabel ?? "",
                Loading = (isRef ? ReferenceLoading : TestLoading).Clone(),
                ReferenceRunFolder = isRef ? null : referenceRunFolder
            };
            var options = new RvsFlowOptions
            {
                Log = Write,
                SkipReadinessCheck = true,                                   // seri kendi denetimini Begin'de yaptı
                // Klasör: <seri başlangıcı>_DAQ-RVS_RS-K1 / _DIG-RVS_HUT-K1 (yeniden ölçüm: …_RS-K1_2). Serinin koşuları yan yana.
                RunFolderStamp = StartedUtc.ToLocalTime(),
                RunFolderSuffix = (isRef ? "RS-" : "HUT-") + positionId,
                ConfigureSetup = s => s.Acoustics.TxRxDistanceM = distanceM,  // d Y1'den
                Extra = new Dictionary<string, object?>(extra)
                {
                    ["Series"] = new { Id = SeriesId, Role = role, PositionId = positionId, DistanceM = distanceM }
                }
            };
            return RvsMeasurementFlow.Run(Ctx, data, options, ct);
        }

        /// <summary>Referans hidrofonun M_ref'i ve L'ler — mevcut yerine koyma hesabıyla (iki koşu klasöründen).</summary>
        private protected SubstitutionResult Substitute(string referenceRunFolder, string testRunFolder, string? testLabel)
        {
            var mRef = Ctx.Calibration.ReferenceHydrophoneSensitivity
                       ?? throw new InvalidOperationException("Referans hidrofon kalibrasyonu yüklü değil (Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı).");
            return SubstitutionCalculator.Compute(referenceRunFolder, testRunFolder, mRef, Ctx.ReferenceHydrophoneSource, testLabel: testLabel);
        }

        // ── Başlangıç denetimi (kontrolden çağrılır) ─────────────────────────────

        /// <summary>
        /// Seri için gerekenler: RVS + referans hidrofonla karşılaştırma, referans hidrofon kalibrasyonu, TX dalgası ve hazır olma
        /// listesinde (yerine koyma OTURUMU kalemleri hariç) eksik / hata olmaması.
        /// </summary>
        internal static void CheckContext(RvsCalibrationContext ctx)
        {
            var problems = new List<string>();
            if (!ctx.IsSubstitution) problems.Add("Ölçüm: RVS, Yöntem: Referans hidrofon ile karşılaştırma seçili olmalı.");
            if (ctx.Calibration.ReferenceHydrophoneSensitivity == null)
                problems.Add("Referans hidrofon kalibrasyonu yüklü değil (Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı).");
            if (ctx.TxPackage == null || ctx.TxPackage.Samples.Length == 0) problems.Add("TX dalgası yok (Signal Editor / RVS Tx Vp).");
            foreach (var i in ctx.Validation.Items.Where(i => (i.Severity == ValidationSeverity.Error || i.Severity == ValidationSeverity.Missing)
                                                             && i.Source != RvsReadinessEvaluator.SrcSubstitution))
                problems.Add(i.Title + ": " + i.Message);
            if (problems.Count > 0)
                throw new InvalidOperationException("Seri başlatılamaz:" + Environment.NewLine + string.Join(Environment.NewLine, problems.Select(p => "• " + p)));
        }

        // ── Parmak izleri ──────────────────────────────────────────────────────

        internal static SignalPlanFingerprint PlanOf(RvsCalibrationContext ctx)
        {
            var setup = ctx.ToMeasurementSetup();
            var pkg = ctx.TxPackage!;
            var fp = new SignalPlanFingerprint
            {
                TxSampleRateHz = pkg.SampleRate,
                TxVp = pkg.Samples.Length == 0 ? 0 : pkg.Samples.Max(v => Math.Abs(v))
            };
            var slots = setup.Plan?.Slots;
            if (slots != null)
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    double pri = i + 1 < slots.Count ? (slots[i + 1].StartSample - s.StartSample) / pkg.SampleRate
                               : i > 0 ? (s.StartSample - slots[i - 1].StartSample) / pkg.SampleRate : 0;
                    fp.Pulses.Add(new PlanPulse { FrequencyHz = s.FrequencyHz, PulseWidthSec = s.Shape.PulseWidthSec, PriSec = pri });
                }
            return fp;
        }

        internal static CalibrationFingerprint? CalOf(string source, bool present)
        {
            if (!present) return null;
            var fp = new CalibrationFingerprint { Label = Path.GetFileName(source ?? "") };
            if (string.IsNullOrWhiteSpace(fp.Label)) fp.Label = source ?? "";
            try
            {
                if (!string.IsNullOrWhiteSpace(source) && File.Exists(source))
                {
                    fp.FilePath = Path.GetFullPath(source);
                    using var sha = SHA256.Create();
                    using var fs = File.OpenRead(source);
                    fp.Sha256 = Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
                }
            }
            catch { /* parmak izi etiketle kalır */ }
            return fp;
        }

        internal static CalibrationFingerprint PowerAmpOf(RvsCalibrationContext ctx) =>
            CalOf(ctx.PowerAmplifierSource, ctx.Calibration.PowerAmplifierGain != null)
            ?? new CalibrationFingerprint { Label = $"Sabit {RvsCalibrationContext.DefaultPowerAmpGainDb:0} dB (varsayılan)" };

        internal static CalibrationFingerprint FilterOf(RvsCalibrationContext ctx) =>
            CalOf(ctx.FilterPreAmplifierSource, ctx.Calibration.FilterPreAmplifierGain != null)
            ?? new CalibrationFingerprint { Label = $"Sabit {RvsCalibrationContext.DefaultPreAmpGainDb:0} dB (varsayılan)" };

        internal static string RunRootOf(RvsCalibrationContext ctx) => MeasurementRunStore.ResolveRoot(ctx.RunRoot);

        internal static ReferenceSetStore StoreOf(RvsCalibrationContext ctx) => new ReferenceSetStore(RunRootOf(ctx), ctx.ReferenceSetsFolder);

        internal static string HutSeriesRootOf(RvsCalibrationContext ctx) =>
            string.IsNullOrWhiteSpace(ctx.HutSeriesFolder) ? Path.Combine(RunRootOf(ctx), "HutSeries") : Path.GetFullPath(ctx.HutSeriesFolder!.Trim());

        internal static string Safe(string? s)
        {
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '-') sb.Append(c);
                else if (c == ' ' || c == '_' || c == '.') sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  REFERANS SETİ SERİSİ
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Referans hidrofon n konumda (RX = DAQ AI). Her konumda L_ref ve TVR_k; <see cref="Complete"/> seti kaydeder.
    /// Bir konumda herhangi bir frekans geçersizse set tamamlanamaz: o konumu yeniden ölçün (<see cref="AddPosition"/> aynı
    /// kimlikle → yerine geçer).
    /// </summary>
    public sealed class ReferenceSetSeries : RvsMeasurementSeries
    {
        private readonly ReferenceSetBuilder _builder;
        private readonly ReferenceSetStart _start;
        private readonly Dictionary<string, SeriesPositionResult> _results = new Dictionary<string, SeriesPositionResult>(StringComparer.OrdinalIgnoreCase);

        internal ReferenceSetSeries(RvsCalibrationContext ctx, ReferenceSetSeriesStart start, Action<RvsMeasurementSeries> onEnd)
            : base(ctx, digitalRx: false, onEnd)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (string.IsNullOrWhiteSpace(start.ProjectorName) && string.IsNullOrWhiteSpace(start.ProjectorSerial))
                throw new ArgumentException("Projektör adı ya da seri no gerekli (setin kimliği).", nameof(start));

            var refInfo = ctx.GetActiveFile(CalibrationRole.ReferenceHydrophone);
            string refName = !string.IsNullOrWhiteSpace(start.ReferenceName) ? start.ReferenceName!.Trim()
                           : RvsComparisonWorkflow.LabelFromCalibrationFile(ctx.ReferenceHydrophoneSource);
            _start = new ReferenceSetStart
            {
                Label = string.IsNullOrWhiteSpace(start.Label) ? refName : start.Label.Trim(),
                ReferenceHydrophone = new DeviceIdentity { Name = refName, SerialNumber = start.ReferenceSerial?.Trim() ?? refInfo?.SerialNumber ?? "" },
                ReferenceCalibration = CalOf(ctx.ReferenceHydrophoneSource, true)!,
                Projector = new DeviceIdentity { Name = start.ProjectorName.Trim(), SerialNumber = start.ProjectorSerial.Trim() },
                PowerAmplifier = PowerAmpOf(ctx),
                FilterPreAmplifier = FilterOf(ctx),
                SignalPlan = PlanOf(ctx),
                WaterTemperatureC = start.WaterTemperatureC ?? ctx.Water?.TemperatureC,
                SoundSpeedMps = ctx.Water?.SoundSpeedMps,
                Operator = start.Operator,
                Notes = start.Notes,
                Pool = ctx.PoolName,
                ValidityDays = start.ValidityDays
            };
            // M_ref'in frekansa göre değeri koşu sonucundan alınır (AddPosition); burada yalnız yer tutucu.
            _builder = new ReferenceSetBuilder(_start, f => _mRefLookup.TryGetValue(Math.Round(f, 1), out var m) ? m : double.NaN, StartedUtc);
        }

        private readonly Dictionary<double, double> _mRefLookup = new Dictionary<double, double>();

        /// <summary>Konumlar (yeniden ölçülenler son ölçümle).</summary>
        public IReadOnlyCollection<SeriesPositionResult> Results => _results.Values;

        /// <summary>
        /// Bir konumun referans ölçümü: analiz, kayıt (…_DAQ-RVS), L_ref ve TVR_k. Aynı konum yeniden verilirse yerine geçer.
        /// </summary>
        /// <param name="positionId">Y1'in konum kimliği (ör. "K3").</param>
        /// <param name="distanceM">TX–RX mesafesi (m), Y1'den.</param>
        /// <param name="data">TX ve RX dizileri (RX = DAQ AI, VOLT).</param>
        public SeriesPositionResult AddPosition(string positionId, double distanceM, TxRxData data,
                                                double? x = null, double? y = null, double? z = null, CancellationToken ct = default)
        {
            lock (Gate)
            {
                EnsureActive();
                if (string.IsNullOrWhiteSpace(positionId)) throw new ArgumentException("Konum kimliği boş.", nameof(positionId));
                if (!(distanceM > 0) || double.IsInfinity(distanceM)) throw new ArgumentOutOfRangeException(nameof(distanceM), "Mesafe > 0 olmalı.");
                Write($"── Referans · konum {positionId} · d = {distanceM.ToString("0.000", CultureInfo.InvariantCulture)} m");

                var run = MeasureRun(positionId, distanceM, data, RvsRoles.Reference, _start.ReferenceHydrophone.ToString(), null,
                                     new Dictionary<string, object?> { ["ReferenceSetLabel"] = _start.Label }, ct);
                var sr = Substitute(run.RunFolder!, run.RunFolder!, _start.ReferenceHydrophone.ToString());   // L_ref ve M_ref (kendisiyle)

                foreach (var p in sr.Points)
                    if (!double.IsNaN(p.ReferenceSensitivityDb)) _mRefLookup[Math.Round(p.FrequencyHz, 1)] = p.ReferenceSensitivityDb;
                var inputs = sr.Points.Select(p => new ReferencePointInput(p.FrequencyHz, p.ReferenceLevelDb, p.IsValid && !double.IsNaN(p.ReferenceLevelDb),
                                                                           string.Join("; ", p.Reasons))).ToList();
                var pos = _builder.AddOrReplace(positionId, distanceM, run.RunFolder!, inputs, x, y, z, DateTime.UtcNow);

                var res = new SeriesPositionResult
                {
                    PositionId = pos.Id,
                    DistanceM = distanceM,
                    RunFolder = run.RunFolder!,
                    Unit = "L_ref, dB (20·lg U/V)"
                };
                foreach (var p in pos.Points)
                    res.Points.Add(new SeriesPoint { FrequencyHz = p.FrequencyHz, ValueDb = p.LevelDb, TvrDb = p.TvrDb, IsValid = p.IsValid, Reason = p.Reason });
                res.Warnings.AddRange(run.Warnings);
                if (!res.IsValid) res.Warnings.Add("Bu konumda geçersiz frekans var; set bu haliyle tamamlanamaz. Konumu yeniden ölçün.");
                _results[pos.Id] = res;
                Write(res.ToText());
                RaisePositionMeasured(res, isReference: true);
                return res;
            }
        }

        /// <summary><see cref="AddPosition"/>'ın arka plan iş parçacığında çalışan biçimi.</summary>
        public Task<SeriesPositionResult> AddPositionAsync(string positionId, double distanceM, TxRxData data,
                                                           double? x = null, double? y = null, double? z = null, CancellationToken ct = default) =>
            Task.Run(() => AddPosition(positionId, distanceM, data, x, y, z, ct), ct);

        /// <summary>Tamamlanabilir mi (engel / uyarı / bilgi).</summary>
        public IReadOnlyList<ReferenceSetIssue> Check() { lock (Gate) return _builder.Check(); }

        /// <summary>Set kaydedildi (<see cref="Complete"/> içinde, çağıran iş parçacığında). UI için kontrolün <c>ReferenceSetCompleted</c> olayı.</summary>
        public event EventHandler<ReferenceSetCompletedEventArgs>? Completed;

        /// <summary>Seti tamamlar ve kaydeder. Engel varsa <see cref="ReferenceSetException"/> (seri sürer: konumu yeniden ölçün).</summary>
        public ReferenceSet Complete()
        {
            lock (Gate)
            {
                EnsureActive();
                var set = _builder.Complete();
                var store = StoreOf(Ctx);
                string folder = store.Save(set);
                Write($"Referans Seti kaydedildi: {folder}");
                if (set.TvrConsistency != null)
                    Write(string.Format(CultureInfo.InvariantCulture, "Konumlar arası TVR farkı en çok {0:0.00} dB ({1:0} Hz, {2}).",
                                        set.TvrConsistency.MaxSpreadDb, set.TvrConsistency.WorstFrequencyHz, set.TvrConsistency.WorstPositionId));
                Completed?.Invoke(this, new ReferenceSetCompletedEventArgs(set, folder));
                End();
                return set;
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    //  HUT SERİSİ
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>HUT serisinin sonucu.</summary>
    public sealed class HutSeriesResult
    {
        public string SeriesId { get; set; } = "";
        public DateTime StartedUtc { get; set; }
        public DateTime FinishedUtc { get; set; }
        public string ReferenceSetId { get; set; } = "";
        public string ReferenceSetLabel { get; set; } = "";
        /// <summary>Setin referans hidrofonu ve projektörü (metin).</summary>
        public string ReferenceHydrophone { get; set; } = "";
        public string Projector { get; set; } = "";
        public double HutGainDb { get; set; }
        /// <summary>HUT ölçümünün havuzu (kontrolün PoolName'i).</summary>
        public string Pool { get; set; } = "";

        /// <summary>Kullanılan kriterin adı (Test Ayarları); yoksa null.</summary>
        public string? CriteriaName { get; set; }

        /// <summary>
        /// Seri sonucu: konumların hepsi Geçti → Pass; en az biri Kaldı → Fail; seri eksik (iptal) ya da bir konum Eksik → Incomplete;
        /// kriter yoksa NotEvaluated. Bkz. <see cref="Combine"/>.
        /// </summary>
        public TestOverall Overall { get; set; } = TestOverall.NotEvaluated;

        /// <summary>Konumlar arası ortalama M_test eğrisinin kriterle değerlendirmesi (bilgi; seri sonucu konumlardan).</summary>
        public TestEvaluation? MeanEvaluation { get; set; }

        /// <summary>Ortalama eğrinin sonucu (MeanEvaluation.Overall; Load edilince dosyadan).</summary>
        public TestOverall MeanOverall { get => MeanEvaluation?.Overall ?? _meanOverall; set => _meanOverall = value; }
        private TestOverall _meanOverall = TestOverall.NotEvaluated;

        /// <summary>Konum sonuçlarından seri sonucu.</summary>
        public static TestOverall Combine(IEnumerable<TestOverall> positions, bool seriesComplete)
        {
            var l = positions.ToList();
            if (l.Count == 0 || l.All(o => o == TestOverall.NotEvaluated)) return TestOverall.NotEvaluated;
            if (l.Any(o => o == TestOverall.Fail)) return TestOverall.Fail;
            if (!seriesComplete || l.Any(o => o == TestOverall.Incomplete || o == TestOverall.NotEvaluated)) return TestOverall.Incomplete;
            return TestOverall.Pass;
        }

        public static string VerdictText(TestOverall o) => o switch
        {
            TestOverall.Pass => "GEÇTİ",
            TestOverall.Fail => "KALDI",
            TestOverall.Incomplete => "EKSİK",
            _ => "DEĞERLENDİRİLMEDİ"
        };
        public string HutLabel { get; set; } = "";
        public int Repeat { get; set; }
        /// <summary>Seri klasörü (&lt;RunRoot&gt;\HutSeries\…).</summary>
        public string Folder { get; set; } = "";
        public string SummaryFile { get; set; } = "";
        /// <summary>"Tamamlandı" ya da "Eksik" (iptal edildi).</summary>
        public string Status { get; set; } = "";
        public List<SeriesPositionResult> Positions { get; } = new List<SeriesPositionResult>();
        /// <summary>Frekans başına konumlar arası özet (yalnız bilgi).</summary>
        public List<HutFrequencySummary> Summary { get; } = new List<HutFrequencySummary>();
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>
        /// hut-series.json'u okur (dosya ya da seri klasörü). Göreli yollar &lt;RunRoot&gt;'a göre çözülür; günler sonra çizmek için.
        /// Konumlar d'ye göre sıralıdır; <see cref="SeriesPositionResult.Substitution"/> dosyada yoktur (null).
        /// </summary>
        public static HutSeriesResult Load(string fileOrFolder) => HutSeriesFile.Load(fileOrFolder);

        /// <summary>&lt;runRoot&gt;\HutSeries altındaki bütün seriler, yeniden eskiye. Okunamayan dosya <see cref="HutSeriesEntry.Error"/> ile döner.</summary>
        public static IReadOnlyList<HutSeriesEntry> List(string? runRoot = null) => HutSeriesFile.List(runRoot);

        /// <summary>Bir HUT serileri klasöründeki bütün seriler (kontrolün <c>HutSeriesFolder</c>'ı gibi), yeniden eskiye.</summary>
        public static IReadOnlyList<HutSeriesEntry> ListFolder(string hutSeriesFolder, string? runRoot = null) =>
            HutSeriesFile.ListFolder(hutSeriesFolder, string.IsNullOrWhiteSpace(runRoot) ? null : runRoot);

        /// <summary>Kısa özet: etiket, tekrar, konum sayısı, durum, set.</summary>
        public override string ToString() => $"{HutLabel} · r{Repeat} · {Positions.Count} konum · {Status} · {ReferenceSetId}";
    }

    /// <summary><see cref="HutSeriesResult.List"/> satırı.</summary>
    public sealed class HutSeriesEntry
    {
        public string Folder { get; set; } = "";
        public HutSeriesResult? Result { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>Bir konum ölçüldü.</summary>
    public sealed class SeriesPositionEventArgs : EventArgs
    {
        public SeriesPositionEventArgs(RvsMeasurementSeries series, SeriesPositionResult result, bool isReference)
        {
            Series = series; Result = result; IsReference = isReference;
        }
        public RvsMeasurementSeries Series { get; }
        /// <summary>Referans: <c>ValueDb</c> = L_ref, <c>TvrDb</c> = TVR_k. HUT: <c>ValueDb</c> = M_test (dB re 1 V/µPa).</summary>
        public SeriesPositionResult Result { get; }
        public bool IsReference { get; }
        public string SeriesId => Series.SeriesId;
    }

    /// <summary>Referans Seti kaydedildi.</summary>
    public sealed class ReferenceSetCompletedEventArgs : EventArgs
    {
        public ReferenceSetCompletedEventArgs(ReferenceSet set, string folder) { Set = set; Folder = folder; }
        public ReferenceSet Set { get; }
        public string Folder { get; }
    }

    /// <summary>HUT serisi bitti (Tamamlandı ya da iptal → Eksik).</summary>
    public sealed class HutSeriesCompletedEventArgs : EventArgs
    {
        public HutSeriesCompletedEventArgs(HutSeriesResult result) { Result = result; }
        public HutSeriesResult Result { get; }
        public bool IsComplete => Result.Status == "Tamamlandı";
    }

    public sealed class HutFrequencySummary
    {
        public double FrequencyHz { get; set; }
        public int Count { get; set; }
        public double MeanDb { get; set; } = double.NaN;
        /// <summary>En büyük − en küçük (dB).</summary>
        public double SpreadDb { get; set; } = double.NaN;
        public double StdDevDb { get; set; } = double.NaN;
    }

    /// <summary>
    /// HUT (sayısal hidrofon, RX = FTDI) setteki konumların hepsinde ya da bir kısmında; sıra serbest. Her konum setteki
    /// referans ölçümüyle eşleşir (konum kimliği + d ±tolerans) ve M_test,k = M_ref + (L_HUT,k − L_ref,k) hesaplanır.
    /// </summary>
    public sealed class HutSeries : RvsMeasurementSeries
    {
        private readonly HutSeriesStart _start;
        private readonly ReferenceSetLimits _limits;
        private readonly Dictionary<string, SeriesPositionResult> _results = new Dictionary<string, SeriesPositionResult>(StringComparer.OrdinalIgnoreCase);
        private string? _folder;

        internal HutSeries(RvsCalibrationContext ctx, ReferenceSet set, HutSeriesStart start, ReferenceSetCheckResult check,
                           Action<RvsMeasurementSeries> onEnd)
            : base(ctx, digitalRx: true, onEnd)
        {
            ReferenceSet = set;
            _start = start;
            _limits = start.Limits ?? new ReferenceSetLimits();
            StartCheck = check;
            _test = start.Test ?? ctx.Test;
            if (_test?.Criteria == null) _test = null;              // kriter yoksa değerlendirme yok (DEĞERLENDİRİLMEDİ)
        }

        private readonly TestSnapshot? _test;

        private static TestPointInput ToInput(SeriesPoint p) =>
            new TestPointInput(p.FrequencyHz, p.ValueDb, p.IsValid, p.IsValid ? null : p.Reason, p.IsValid ? null : "Yöntem");

        /// <summary>Değerlendirmede kullanılan Test Ayarları (kriter yoksa null).</summary>
        public TestSnapshot? Test => _test;

        public ReferenceSet ReferenceSet { get; }

        /// <summary>Başlangıç denetiminin sonucu (uyarılar ve bilgiler; engel olsaydı seri başlamazdı).</summary>
        public ReferenceSetCheckResult StartCheck { get; }

        public IReadOnlyCollection<SeriesPositionResult> Results => _results.Values;

        /// <summary>HUT serisi için denetim (kontrolden çağrılır).</summary>
        internal static ReferenceSetCheckResult Check(RvsCalibrationContext ctx, ReferenceSet set, HutSeriesStart start) =>
            ReferenceSetChecks.CheckHutSeries(set, new HutSeriesFacts
            {
                Projector = new DeviceIdentity { Name = start.ProjectorName ?? "", SerialNumber = start.ProjectorSerial ?? "" },
                SignalPlan = PlanOf(ctx),
                PowerAmplifier = PowerAmpOf(ctx),
                ReferenceCalibration = CalOf(ctx.ReferenceHydrophoneSource, ctx.Calibration.ReferenceHydrophoneSensitivity != null),
                WaterTemperatureC = start.WaterTemperatureC ?? ctx.Water?.TemperatureC,
                HutGainDb = start.HutGainDb,
                SetupUnchangedConfirmed = start.SetupUnchangedConfirmed,
                Pool = ctx.PoolName,
                NowUtc = DateTime.UtcNow
            }, start.Limits);

        /// <summary>
        /// Bir konumda HUT ölçümü: setteki karşılığıyla eşleştirme, analiz, kayıt (…_DIG-RVS), M_test,k ve kalibrasyon dosyası.
        /// Konum sette yoksa ya da d toleransın dışındaysa <see cref="ReferenceSetException"/> (koşu yazılmaz).
        /// Aynı konum yeniden verilirse yerine geçer.
        /// </summary>
        public SeriesPositionResult AddPosition(string positionId, double distanceM, TxRxData data, CancellationToken ct = default)
        {
            lock (Gate)
            {
                EnsureActive();
                if (data == null) throw new ArgumentNullException(nameof(data));
                var match = ReferenceSetChecks.MatchPosition(ReferenceSet, positionId, distanceM, _limits);
                if (match.IsBlocked) throw new ReferenceSetException($"Konum {positionId} ölçülemez.", match.Issues);
                var ro = match.Position!;
                Write($"── HUT {_start.HutLabel} · konum {ro.Id} · d = {distanceM.ToString("0.000", CultureInfo.InvariantCulture)} m " +
                      $"(sette {ro.DistanceM.ToString("0.000", CultureInfo.InvariantCulture)} m)");

                var warnings = new List<string>();
                if (Math.Abs(data.RxInputGainDb) > 1e-9 && Math.Abs(data.RxInputGainDb - _start.HutGainDb) > 1e-9)
                    warnings.Add(string.Format(CultureInfo.InvariantCulture,
                        "TxRxData.RxInputGainDb = {0:0.0} dB yok sayıldı; HUT kazancı seriden ({1:0.0} dB).", data.RxInputGainDb, _start.HutGainDb));
                data.RxInputGainDb = _start.HutGainDb;
                if (string.IsNullOrWhiteSpace(data.SourceName)) data.SourceName = _start.HutLabel;

                var run = MeasureRun(ro.Id, distanceM, data, RvsRoles.Test, _start.HutLabel, ro.RunFolder, new Dictionary<string, object?>
                {
                    ["ReferenceSetId"] = ReferenceSet.Id,
                    ["Hut"] = new { Label = _start.HutLabel, _start.Repeat, GainDb = _start.HutGainDb }
                }, ct);
                var sr = Substitute(ro.RunFolder, run.RunFolder!, _start.HutLabel);

                var res = new SeriesPositionResult
                {
                    PositionId = ro.Id,
                    DistanceM = distanceM,
                    RunFolder = run.RunFolder!,
                    ReferenceRunFolder = ro.RunFolder,
                    Unit = "M_test, dB re 1 V/µPa",
                    Substitution = sr
                };
                foreach (var p in sr.Points)
                    res.Points.Add(new SeriesPoint { FrequencyHz = p.FrequencyHz, ValueDb = p.SensitivityDb, IsValid = p.IsValid, Reason = string.Join("; ", p.Reasons) });
                res.Warnings.AddRange(warnings);
                res.Warnings.AddRange(run.Warnings);
                res.Warnings.AddRange(sr.Warnings);
                res.Warnings.AddRange(sr.Notes.Where(n => !n.Contains("farklı oturumlardan")));   // seride beklenen durum

                // Geçti / Kaldı: Test Ayarları kriteri (HutSeriesStart.Test ya da kontrolün Test Ayarları sekmesi).
                res.Evaluation = _test != null ? _test.Evaluate("RVS", res.Points.Select(ToInput), "dB re 1 V/µPa")
                                               : LimitCriteria.NotEvaluated("RVS", res.Points.Select(ToInput), "dB re 1 V/µPa");

                if (sr.ValidCount > 0)
                {
                    try
                    {
                        string posFolder = Path.Combine(EnsureFolder(), Safe(ro.Id));
                        Directory.CreateDirectory(posFolder);
                        var info = SubstitutionExport.CreateInfo(sr);
                        if (!string.IsNullOrWhiteSpace(_start.PartNumber)) info.PartNumber = _start.PartNumber!;
                        res.CalibrationFile = SubstitutionExport.Write(sr, info, posFolder, overwrite: true).Path;
                    }
                    catch (Exception ex) { res.Warnings.Add("Kalibrasyon dosyası yazılamadı: " + ex.Message); }
                }
                if (_test != null)
                {
                    try
                    {
                        string posFolder = Path.Combine(EnsureFolder(), Safe(ro.Id));
                        Directory.CreateDirectory(posFolder);
                        var doc = TestResultWriter.Create(_test, res.Evaluation,
                            $"RVS — referans hidrofonla karşılaştırma, HUT serisi {_start.HutLabel} r{_start.Repeat}, konum {ro.Id} (d = {distanceM.ToString("0.000", CultureInfo.InvariantCulture)} m)",
                            run.RunFolder!, sr.Calibration.MethodKey, ro.RunFolder, res.CalibrationFile, res.Warnings);
                        res.TestResultFile = TestResultWriter.Write(posFolder, doc);
                    }
                    catch (Exception ex) { res.Warnings.Add("Test sonucu yazılamadı: " + ex.Message); }
                }
                _results[ro.Id] = res;
                Write(res.ToText());
                RaisePositionMeasured(res, isReference: false);
                return res;
            }
        }

        /// <summary><see cref="AddPosition"/>'ın arka plan iş parçacığında çalışan biçimi.</summary>
        public Task<SeriesPositionResult> AddPositionAsync(string positionId, double distanceM, TxRxData data, CancellationToken ct = default) =>
            Task.Run(() => AddPosition(positionId, distanceM, data, ct), ct);

        /// <summary>
        /// Seri bitti ve hut-series.json yazıldı: <see cref="Complete"/> ("Tamamlandı") ya da ölçülmüş konum varken
        /// <c>Cancel</c> ("Eksik"). Çağıran iş parçacığında. UI için kontrolün <c>HutSeriesCompleted</c> olayı.
        /// </summary>
        public event EventHandler<HutSeriesCompletedEventArgs>? Completed;

        /// <summary>Seriyi bitirir: özet (hut-series.json) yazılır, sonuç döner.</summary>
        public HutSeriesResult Complete()
        {
            lock (Gate)
            {
                EnsureActive();
                if (_results.Count == 0) throw new InvalidOperationException("HUT serisinde ölçülmüş konum yok.");
                var r = WriteSummary("Tamamlandı");
                Completed?.Invoke(this, new HutSeriesCompletedEventArgs(r));
                End();
                return r;
            }
        }

        private protected override void OnCancel()
        {
            if (_results.Count == 0) return;
            HutSeriesResult? r = null;
            try { r = WriteSummary("Eksik"); } catch { /* iptalde özet yazılamazsa koşular yine de diskte */ }
            if (r != null) try { Completed?.Invoke(this, new HutSeriesCompletedEventArgs(r)); } catch { /* iptal yolu olay hatasıyla bozulmasın */ }
        }

        private string EnsureFolder()
        {
            if (_folder != null) return _folder;
            string root = HutSeriesRootOf(Ctx);
            string name = "HUT_" + (Safe(_start.HutLabel) is { Length: > 0 } s ? s : "X") + "_" +
                          StartedUtc.ToLocalTime().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_r" + _start.Repeat;
            _folder = Path.Combine(root, name);
            Directory.CreateDirectory(_folder);
            return _folder;
        }

        private HutSeriesResult WriteSummary(string status)
        {
            var r = new HutSeriesResult
            {
                SeriesId = SeriesId,
                StartedUtc = StartedUtc,
                FinishedUtc = DateTime.UtcNow,
                ReferenceSetLabel = ReferenceSet.Label ?? "",
                ReferenceHydrophone = ReferenceSet.ReferenceHydrophone.ToString(),
                Projector = ReferenceSet.Projector.ToString(),
                HutGainDb = _start.HutGainDb,
                Pool = Ctx.PoolName ?? "",
                ReferenceSetId = ReferenceSet.Id,
                HutLabel = _start.HutLabel,
                Repeat = _start.Repeat,
                Folder = EnsureFolder(),
                Status = status
            };
            r.Positions.AddRange(_results.Values.OrderBy(p => p.DistanceM));
            r.Warnings.AddRange(StartCheck.Warnings.Select(w => w.Title + ": " + w.Message));
            r.CriteriaName = _test?.Criteria?.Name;

            var freqs = r.Positions.SelectMany(p => p.Points).Select(p => Math.Round(p.FrequencyHz, 1)).Distinct().OrderBy(f => f);
            foreach (var f in freqs)
            {
                var v = r.Positions.Select(p => p.Points.FirstOrDefault(q => Math.Abs(q.FrequencyHz - f) <= 0.5))
                                   .Where(q => q != null && q.IsValid).Select(q => q!.ValueDb).ToList();
                var s = new HutFrequencySummary { FrequencyHz = f, Count = v.Count };
                if (v.Count > 0)
                {
                    s.MeanDb = v.Average();
                    s.SpreadDb = v.Max() - v.Min();
                    s.StdDevDb = v.Count > 1 ? Math.Sqrt(v.Sum(x => (x - s.MeanDb) * (x - s.MeanDb)) / (v.Count - 1)) : 0;
                }
                r.Summary.Add(s);
            }
            // Seri sonucu: konumların sonuçlarından (HutSeriesResult.Combine); ayrıca konumlar arası ortalama eğrinin değerlendirmesi.
            r.Overall = HutSeriesResult.Combine(r.Positions.Select(p => p.Overall), status == "Tamamlandı");
            if (_test != null)
                r.MeanEvaluation = _test.Evaluate("RVS",
                    r.Summary.Select(s => new TestPointInput(s.FrequencyHz, s.MeanDb, s.Count > 0 && !double.IsNaN(s.MeanDb),
                                                             s.Count > 0 ? null : "Geçerli konum yok", s.Count > 0 ? null : "Yöntem")),
                    "dB re 1 V/µPa");

            var doc = new
            {
                Schema = "AcousticMeasurements.HutSeries",
                SchemaVersion = 1,
                SeriesId,
                RunFoldersBase = ReferenceSetStore.RunFoldersBaseFor(r.Folder, RunRootOf(Ctx)),   // göreli yolların kökü
                Status = status,
                StartedUtc,
                r.FinishedUtc,
                ReferenceSet = new { ReferenceSet.Id, ReferenceSet.Label, ReferenceSet.CompletedUtc, ReferenceHydrophone = ReferenceSet.ReferenceHydrophone.ToString(), Projector = ReferenceSet.Projector.ToString(), ReferenceSet.Pool },
                Pool = Ctx.PoolName,
                Hut = new { Label = _start.HutLabel, _start.Repeat, GainDb = _start.HutGainDb, _start.PartNumber, _start.Operator },
                StartCheck = StartCheck.Issues.Select(i => new { i.Code, Severity = i.Severity.ToString(), i.Title, i.Message }),
                Positions = r.Positions.Select(p => new
                {
                    p.PositionId,
                    p.DistanceM,
                    RunFolder = Rel(p.RunFolder),
                    ReferenceRunFolder = Rel(p.ReferenceRunFolder),
                    CalibrationFile = Rel(p.CalibrationFile),
                    Points = p.Points.Select(q => new { q.FrequencyHz, MTestDb = q.ValueDb, q.IsValid, q.Reason }),
                    p.Warnings,
                    Test = new { Overall = p.Overall.ToString(), TestResultFile = Rel(p.TestResultFile) }
                }),
                Summary = r.Summary,
                Test = new
                {
                    Criteria = r.CriteriaName,
                    Overall = r.Overall.ToString(),
                    MeanOverall = (r.MeanEvaluation?.Overall ?? TestOverall.NotEvaluated).ToString(),
                    Rule = "Konumların hepsi Geçti → Geçti; biri Kaldı → Kaldı; seri eksik ya da zorunlu frekans ölçülmediyse Eksik."
                }
            };
            r.SummaryFile = Path.Combine(r.Folder, "hut-series.json");
            File.WriteAllText(r.SummaryFile, JsonSerializer.Serialize(doc, ReferenceSetJson.Options), new UTF8Encoding(false));
            Write($"HUT serisi ({status}): {r.SummaryFile}" +
                  (r.Overall == TestOverall.NotEvaluated ? "" : " · Test: " + HutSeriesResult.VerdictText(r.Overall)));
            return r;
        }

        private string? Rel(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            string root = RunRootOf(Ctx);
            try
            {
                string full = Path.GetFullPath(path);
                return full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    ? Path.GetRelativePath(root, full) : full;
            }
            catch { return path; }
        }
    }
}
