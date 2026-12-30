using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.DaqSweep;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Physics;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.DaqSweep.Services;
using AcousticMeasurements.Ui.RvsTxCalc.ViewModels;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;
using AcousticMeasurements.Ui.SweepCommon.Services;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Models;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// <c>GetContext()</c> çıktısı: RVS / TVR ölçümünün ihtiyaç duyduğu her şeyin o anki görüntüsü.
    /// Yöntem, aktif kalibrasyonlar (kaynak + geçerlilik), RVS Tx Vp satırları, pulse planı ve doğrulama raporu.
    /// Listeler kopyadır; <see cref="Calibration"/> ve <see cref="SignalPlan"/> CANLI bağlamlardır
    /// (ölçüm motoru W6'da bunlardan okur).
    /// </summary>
    public sealed class RvsCalibrationContext
    {
        public RvsCalibrationContext(
            RvsCalibrationMethod method,
            SubstitutionStep step,
            MeasurementCalibrationContext calibration,
            IEnumerable<ActiveCalibrationInfo> activeFiles,
            IEnumerable<RvsTxResultRow> txVpRows,
            bool txVpReady,
            string txVpSummary,
            IEnumerable<PulseSegment> segments,
            double sampleRate,
            TxAmplitudeSource outputAmplitudeSource,
            SignalPlanContext? signalPlan,
            ValidationReport validation,
            DateTime createdAt)
        {
            Method = method;
            Step = step;
            Calibration = calibration ?? throw new ArgumentNullException(nameof(calibration));
            ActiveFiles = (activeFiles ?? Enumerable.Empty<ActiveCalibrationInfo>()).ToList().AsReadOnly();
            TxVpRows = (txVpRows ?? Enumerable.Empty<RvsTxResultRow>()).ToList().AsReadOnly();
            TxVpReady = txVpReady;
            TxVpSummary = txVpSummary ?? string.Empty;
            Segments = (segments ?? Enumerable.Empty<PulseSegment>()).ToList().AsReadOnly();
            SampleRate = sampleRate;
            OutputAmplitudeSource = outputAmplitudeSource;
            SignalPlan = signalPlan;
            Validation = validation ?? ValidationReport.Empty;
            CreatedAt = createdAt;
        }

        /// <summary>Ölçüm türü: RVS (hidrofon ölçülür) ya da TVR (projektör ölçülür).</summary>
        public AcousticMeasurementKind Kind { get; internal set; } = AcousticMeasurementKind.Rvs;

        /// <summary>RVS yöntemi (TVR'de kullanılmaz).</summary>
        public RvsCalibrationMethod Method { get; }
        public SubstitutionStep Step { get; }
        public string MethodDisplayName => RvsReadinessEvaluator.MethodDisplayName(Kind, Method, Step);

        /// <summary>Manifest/kayıt kodu: "TVR" ya da "RVS" (RVS'nin iki yönteminde de "RVS").</summary>
        public string MeasurementCode => RvsReadinessEvaluator.ProfileFor(Kind, Method).Code;

        // ── Kalibrasyon ──
        public MeasurementCalibrationContext Calibration { get; }
        public IReadOnlyList<ActiveCalibrationInfo> ActiveFiles { get; }
        public string ProjectorSource => Calibration.ProjectorResponse != null ? Calibration.ProjectorSource : string.Empty;
        public string HydrophoneSource => Calibration.HydrophoneSensitivity != null ? Calibration.HydrophoneSource : string.Empty;
        public string ReferenceHydrophoneSource => Calibration.ReferenceHydrophoneSensitivity != null ? Calibration.ReferenceHydrophoneSource : string.Empty;
        public string PowerAmplifierSource => Calibration.PowerAmplifierGain != null ? Calibration.PowerAmplifierSource : string.Empty;
        public string FilterPreAmplifierSource => Calibration.FilterPreAmplifierGain != null ? Calibration.FilterPreAmplifierSource : string.Empty;

        public ActiveCalibrationInfo? GetActiveFile(CalibrationRole role) => ActiveFiles.FirstOrDefault(a => a.Role == role);

        // ── RVS Tx Vp ──
        public IReadOnlyList<RvsTxResultRow> TxVpRows { get; }
        public bool TxVpReady { get; }
        public string TxVpSummary { get; }

        // ── Signal Editor ──
        public IReadOnlyList<PulseSegment> Segments { get; }
        public double SampleRate { get; }
        public TxAmplitudeSource OutputAmplitudeSource { get; }
        public SignalPlanContext? SignalPlan { get; }

        /// <summary>
        /// <c>GetContext()</c> anında DONDURULMUŞ TX paketi: DAQ'a (AO) yazılacak örnekler (volt, DAQ çıkışı = PA girişi),
        /// örnekleme hızı, segmentler. Hazır olma değerlendirmesi (DAQ/PA sınırları) bu paketle yapıldı.
        /// null = üretilemedi (Signal Editor doğrulama hatası ya da Calculated Tx hazır değil).
        /// </summary>
        public TxSignalPackage? TxPackage { get; internal set; }

        /// <summary>Analiz yöntemi: reçete (dosya, SHA-256 dahil) ya da varsayılan matched-filter.</summary>
        public RecipeChoice Recipe { get; internal set; } = RecipeChoice.Default;

        /// <summary>Yöntem damgası: reçete "Id@Sürüm" ya da "default/matched-filter" (kayıt / rapor için).</summary>
        public string MethodKey => Recipe.MethodKey;

        /// <summary>TX paketinin pulse yerleşimi (dilim başlangıcı / uzunluğu / frekans) + örnekler (C:\Repos PsgDaqPlanMapper.Map).</summary>
        public DaqPulsePlan? DaqPlan { get; internal set; }

        // ── Havuz / Konum ──
        /// <summary>Havuz geometrisi (TX/RX konumları dahil). Havuz / Konum bağlı değilse null.</summary>
        public TankGeometry? Tank { get; internal set; }
        public bool GeometryValid { get; internal set; }
        public double TxRxDistanceM { get; internal set; } = double.NaN;
        public double EchoFreeTimeSec { get; internal set; } = double.NaN;
        public WaterConditions? Water { get; internal set; }

        // ── Doğrulama ──
        public ValidationReport Validation { get; }
        public ReadinessState State => Validation.State;
        public bool CanMeasure => Validation.CanMeasure;
        public DateTime CreatedAt { get; }

        /// <summary>Koşu klasörü kökü (boş = C:\Repos varsayılanı %AppData%\PulseSweep — Workbench "Kayıtlar" ile ortak).</summary>
        public string? RunRoot { get; internal set; }

        /// <summary>Referans Setlerinin klasörü (boş = &lt;RunRoot&gt;\ReferenceSets).</summary>
        public string? ReferenceSetsFolder { get; internal set; }

        /// <summary>HUT serilerinin klasörü (boş = &lt;RunRoot&gt;\HutSeries).</summary>
        public string? HutSeriesFolder { get; internal set; }

        /// <summary>Ölçümün yapıldığı havuz (kontrolün PoolName'i).</summary>
        public string? PoolName { get; internal set; }

        /// <summary>
        /// Kontrolün <c>DigitalRxSensor</c> ayarı: RX sayısal sensörden. <see cref="ToMeasurementSetup"/>'ın varsayılanı
        /// (Filtre / Ön Amfi yerine <c>RxCapture.InputGainDb</c>) ve önerilen kayıt türü (<see cref="Acquisition"/>) buna göre.
        /// </summary>
        public bool DigitalRx { get; internal set; }

        /// <summary>Kayıt türü: <see cref="DigitalRx"/> ise <see cref="RunAcquisition.DigitalSensor"/> (klasör …_DIG-…), değilse <see cref="RunAcquisition.Daq"/>.</summary>
        public RunAcquisition Acquisition => DigitalRx ? RunAcquisition.DigitalSensor : RunAcquisition.Daq;

        // ── Yerine koyma ──
        /// <summary>RVS + "Referans hidrofon ile karşılaştırma (yerine koyma)" seçili mi.</summary>
        public bool IsSubstitution => Kind == AcousticMeasurementKind.Rvs && Method == RvsCalibrationMethod.ReferenceSubstitution;

        /// <summary>Kontrolün yerine koyma oturumu (yerine koymada dolu; referans koşusu, test koşuları, etiketler, yükleme).</summary>
        public SubstitutionSession? Substitution { get; internal set; }

        /// <summary>
        /// Bu koşunun yerine koyma anlık görüntüsü (rol, oturum, etiket, yükleme, testte referans koşusu) — <c>GetContext()</c> anında
        /// donduruldu; kayıtta manifest "RvsComparison" bloğu olur. null = yerine koyma değil.
        /// </summary>
        public RvsComparisonSetup? Comparison { get; internal set; }

        /// <summary>
        /// Koşu kaydı isteği: bu bağlamdaki segmentler (dondurulmuş TX paketi), TX kaynağı, kalibrasyonlar, havuz ve su
        /// doldurulmuş olarak. Ek bilgi (cihaz, DUT, durum…) eklenip <see cref="MeasurementRunWriter.Write"/> çağrılır.
        /// <paramref name="setup"/> analizde KULLANILAN kurulum olmalı (<see cref="ToMeasurementSetup"/>).
        /// </summary>
        public MeasurementRunRequest CreateRunRequest(MeasurementSetup setup, DigitalMeasurementResult result, RxCapture capture,
                                                     RunAcquisition acquisition = RunAcquisition.DigitalSensor) =>
            new MeasurementRunRequest
            {
                Setup = setup,
                Result = result,
                Capture = capture,
                Segments = TxPackage?.Segments ?? Segments,
                TxSource = (TxPackage?.AmplitudeSource ?? OutputAmplitudeSource).ToString(),
                Calibration = Calibration,
                Tank = Tank,
                Water = Water,
                Acquisition = acquisition,
                Comparison = Comparison,
                Test = Test,
                Root = string.IsNullOrWhiteSpace(RunRoot) ? null : RunRoot,
                StartedAt = capture?.StartedUtc?.ToLocalTime() ?? DateTime.Now
            };

        /// <summary>
        /// Ölçümü C:\Repos koşu klasörü biçiminde kaydeder (manifest.json + records.jsonl + results.json [+ recipe.json]) —
        /// Workbench "Kayıtlar", Offline Analysis ve yeniden analiz açar. Klasör yolu ve satırlar döner.
        /// Yerine koymada koşu oturuma bağlanır: referans koşusundan sonra rol Test'e geçer, test koşusu listeye eklenir;
        /// sıradaki adım <see cref="MeasurementRunInfo.SubstitutionMessage"/>'da.
        /// </summary>
        public MeasurementRunInfo SaveRun(MeasurementSetup setup, DigitalMeasurementResult result, RxCapture capture,
                                          RunAcquisition acquisition = RunAcquisition.DigitalSensor, string? root = null)
        {
            var req = CreateRunRequest(setup, result, capture, acquisition);
            if (!string.IsNullOrWhiteSpace(root)) req.Root = root;
            return Save(req);
        }

        /// <summary><see cref="CreateRunRequest"/> ile hazırlanıp doldurulan isteği yazar; yerine koymada koşuyu oturuma bağlar.</summary>
        public MeasurementRunInfo Save(MeasurementRunRequest request)
        {
            var info = MeasurementRunWriter.Write(request);
            bool substitution = request.Comparison is { IsComparison: true };
            if (substitution && Substitution != null)
                info.SubstitutionMessage = Substitution.OnRunSaved(request.Comparison!, info, completed: request.Status == "Tamamlandı");

            // Test Ayarları: TVR / bilinen-projektör RVS koşusu kendi kriteriyle değerlendirilir ve test-result.json yazılır.
            // Yerine koyma koşuları seviye (L) taşır; değerlendirme SONUÇTA yapılır (EvaluateSubstitution).
            var test = request.Test ?? Test;
            if (test != null && !substitution)
            {
                try
                {
                    string q = QuantityOf(request.Setup.Kind);
                    var ev = test.Evaluate(q, PointsOf(info), UnitOf(request.Setup.Kind));
                    info.TestEvaluation = ev;
                    var doc = TestResultWriter.Create(test, ev, MeasurementTitle(false), info.Folder, request.Result.MethodKey,
                                                      warnings: request.Result.Warnings);
                    info.TestResultFile = TestResultWriter.Write(info.Folder, doc);
                    TestEvaluated?.Invoke(ev, info.Folder);
                }
                catch (Exception ex) { info.TestResultFile = null; TestError?.Invoke("Test sonucu yazılamadı: " + ex.Message); }
            }
            return info;
        }

        // ── Test Ayarları ──

        /// <summary>Test Ayarları anlık görüntüsü: ürün, Ölçüm Bilgileri, kullanılan cihazlar, kriterler (sekme kapalıysa null).</summary>
        public TestSnapshot? Test { get; internal set; }

        /// <summary>Kontrol bağlar: değerlendirme yapılınca Test Ayarları sekmesinde gösterilsin (değerlendirme, klasör).</summary>
        internal Action<TestEvaluation, string?>? TestEvaluated { get; set; }
        internal Action<string>? TestError { get; set; }

        /// <summary>"TVR" ya da "RVS" (kriter dosyasındaki quantity).</summary>
        public static string QuantityOf(AcousticMeasurementKind kind) => kind == AcousticMeasurementKind.Tvr ? "TVR" : "RVS";

        public static string UnitOf(AcousticMeasurementKind kind) => kind == AcousticMeasurementKind.Tvr ? "dB re 1 µPa·m/V" : "dB re 1 V/µPa";

        private string MeasurementTitle(bool substitutionResult) =>
            Kind == AcousticMeasurementKind.Tvr ? "TVR"
            : substitutionResult ? "RVS — referans hidrofonla karşılaştırma (yerine koyma) sonucu"
            : "RVS — bilinen projektör";

        /// <summary>Koşu satırlarından değerlendirme noktaları (results.json ile aynı).</summary>
        public static List<TestPointInput> PointsOf(MeasurementRunInfo run) =>
            run.Rows.Select(r => new TestPointInput(r.FrequencyHz, r.LevelDb, r.Quality == "OK",
                                                    r.Quality == "OK" ? null : r.QualityReason, r.Quality == "OK" ? null : r.FaultSource)).ToList();

        /// <summary>Yerine koyma sonucunu (M_test, RVS) Test Ayarları kriteriyle değerlendirir; Test yoksa DEĞERLENDİRİLMEDİ.</summary>
        public TestEvaluation EvaluateSubstitution(SubstitutionResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var pts = result.Points.Select(p => new TestPointInput(p.FrequencyHz, p.SensitivityDb, p.IsValid,
                                                                   p.IsValid ? null : string.Join("; ", p.Reasons), p.IsValid ? null : "Yöntem"));
            return Test != null ? Test.Evaluate("RVS", pts, "dB re 1 V/µPa") : LimitCriteria.NotEvaluated("RVS", pts, "dB re 1 V/µPa");
        }

        /// <summary>
        /// Yerine koyma sonucunu değerlendirir ve test koşusunun klasörüne test-result.json yazar (Test yoksa yazmaz, null döner).
        /// </summary>
        public string? WriteSubstitutionTestResult(SubstitutionResult result, string? calibrationFile = null, TestEvaluation? evaluation = null)
        {
            if (Test == null || result == null) return null;
            var ev = evaluation ?? EvaluateSubstitution(result);
            var doc = TestResultWriter.Create(Test, ev, MeasurementTitle(true), result.Test.Folder, result.Calibration.MethodKey,
                                              result.Reference.Folder, calibrationFile, result.Warnings.Concat(result.Notes));
            string path = TestResultWriter.Write(result.Test.Folder, doc);
            TestEvaluated?.Invoke(ev, result.Test.Folder);
            return path;
        }

        /// <summary>
        /// Yerine koyma sonucu: oturumun referans koşusu ile test koşusundan (C:\Repos ComparisonSubstitutionMethod,
        /// M_test = M_ref + (L_test − L_ref)). <paramref name="testIndex"/> &lt; 0 = son test koşusu. M_ref = yüklü referans hidrofon.
        /// </summary>
        public SubstitutionResult ComputeSubstitution(int testIndex = -1, RvsMethodOptions? options = null, RvsUncertaintyInputs? uncertainty = null)
        {
            var s = Substitution ?? throw new InvalidOperationException("Yerine koyma oturumu yok (Yöntem: Referans hidrofon ile karşılaştırma seçili değil).");
            int i = testIndex < 0 ? s.TestRuns.Count - 1 : testIndex;
            return SubstitutionCalculator.Compute(s, i, Calibration, options, uncertainty);
        }

        /// <summary>C:\Repos CalibrationReadiness ile aynı varsayılanlar (kalibrasyon seçilmemişse).</summary>
        public const double DefaultPowerAmpGainDb = 40.0;
        public const double DefaultPreAmpGainDb = 20.0;

        /// <summary>
        /// Ölçüm çekirdeğinin (Measurement.Core) kurulumu: pulse planı (C:\Repos PsgDaqPlanMapper), kalibrasyonlar,
        /// havuz geometrisinden mesafe / ses hızı / yankısız süre / su. Analog DAQ ve sayısal sensör yolu ORTAK.
        /// </summary>
        /// <param name="kind">Boş = <see cref="Kind"/> (kontrolde seçili ölçüm türü).</param>
        /// <param name="digitalRx">
        /// true: RX sayısal sensörden (RxCapture.InputGainDb kullanılır, Filtre/Ön Amfi kalibrasyonu zincire girmez).
        /// false: analog DAQ zinciri (Filtre/Ön Amfi; seçilmemişse sabit 20 dB).
        /// null (varsayılan): kontrolün <c>DigitalRxSensor</c> ayarı (<see cref="DigitalRx"/>).
        /// </param>
        public MeasurementSetup ToMeasurementSetup(AcousticMeasurementKind? kind = null, bool? digitalRx = null)
        {
            bool digital = digitalRx ?? DigitalRx;
            var cal = Calibration;
            var plan = DaqPlan ?? (Segments.Count > 0
                ? PsgDaqPlanMapper.Describe(Segments, SampleRate, OutputAmplitudeSource)
                : null);
            double c = Water != null && Water.SoundSpeedMps > 0 ? Water.SoundSpeedMps : (Tank?.SoundSpeed ?? double.NaN);
            return new MeasurementSetup
            {
                Kind = kind ?? this.Kind,
                Recipe = Recipe.Recipe,
                RecipeFile = Recipe.Entry?.Path,
                RecipeSha256 = Recipe.Entry?.Sha256,
                Plan = plan,
                Calibrations = new CalibrationSet
                {
                    // Yerine koymada projektör bilinen taraf DEĞİL: yüklü değilse birim projektör (S = 1, C:\Repos AnalysisProjector);
                    // V_hyd ve V_sürüş bundan etkilenmez, satır seviyesi L = 20·log(V_hyd / V_sürüş) olur.
                    Projector = IsSubstitution && (kind ?? this.Kind) == AcousticMeasurementKind.Rvs
                        ? RvsComparisonSupport.AnalysisProjector(cal, out _)
                        : cal.ProjectorResponse,
                    Hydrophone = cal.HydrophoneSensitivity,
                    PowerAmplifier = cal.PowerAmplifierGain ?? new ConstantGain(DefaultPowerAmpGainDb),
                    RxChain = digital ? null : (cal.FilterPreAmplifierGain ?? new ConstantGain(DefaultPreAmpGainDb))
                },
                Acoustics = new AcousticSetup
                {
                    TxRxDistanceM = GeometryValid ? TxRxDistanceM : double.NaN,
                    SoundSpeedMps = c,
                    EchoFreeTimeSec = GeometryValid ? EchoFreeTimeSec : double.NaN,
                    Water = Water
                }
            };
        }
    }
}
