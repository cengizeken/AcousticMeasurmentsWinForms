using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AcousticMeasurements.Calibration.Catalog.FileNaming;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Recipes;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.ViewModels;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>Aktif kalibrasyon dosyasının geçerlilik bilgisi (rol başına).</summary>
    public sealed class ActiveCalibrationInfo
    {
        public ActiveCalibrationInfo(CalibrationRole role, string fileName, string? serialNumber, ValidityState validity, string validityText)
        {
            Role = role;
            FileName = fileName ?? string.Empty;
            SerialNumber = serialNumber;
            Validity = validity;
            ValidityText = validityText ?? string.Empty;
        }

        public CalibrationRole Role { get; }
        public string FileName { get; }
        public string? SerialNumber { get; }
        public ValidityState Validity { get; }
        public string ValidityText { get; }

        /// <summary>Klasör dışından yüklenmiş dosya: S/N ve geçerlilik dosya adından (C:\Repos adlandırma kuralı).</summary>
        public static ActiveCalibrationInfo? FromFileName(CalibrationRole role, string? source)
        {
            if (string.IsNullOrWhiteSpace(source) || source!.StartsWith("Constant", StringComparison.OrdinalIgnoreCase)) return null;
            var name = CalibrationFileName.Parse(source);
            if (name.ParseError != null) return new ActiveCalibrationInfo(role, source, null, ValidityState.Unknown, "dosya adından tarih okunamadı");
            var v = CalibrationValidity.Compute(name.DueDate);
            return new ActiveCalibrationInfo(role, source, name.SerialNumber, v.State, v.DisplayText);
        }
    }

    /// <summary>Değerlendirme girdileri — üç sekmenin anlık durumunun özeti (UI'dan bağımsız).</summary>
    public sealed class RvsReadinessInputs
    {
        /// <summary>Ölçüm türü. TVR'de yöntem/adım kullanılmaz (referans hidrofon ile doğrudan).</summary>
        public AcousticMeasurementKind Kind { get; set; } = AcousticMeasurementKind.Rvs;
        public RvsCalibrationMethod Method { get; set; } = RvsCalibrationMethod.KnownProjector;
        public SubstitutionStep Step { get; set; } = SubstitutionStep.Reference;
        public MeasurementCalibrationContext Calibration { get; set; } = new MeasurementCalibrationContext();

        /// <summary>
        /// RX sayısal sensörden (Ethernet, FTDI …): Filtre / Ön Amfi kalibrasyonu zincire girmez, RX kazancı
        /// <c>RxCapture.InputGainDb</c>'dir. true iken CAL_FILTER kalemi bilgi olur.
        /// </summary>
        public bool DigitalRx { get; set; }

        /// <summary>Süresi geçmiş kalibrasyon hata mı (Engelle) yoksa uyarı mı (Uyar).</summary>
        public bool BlockExpiredCalibration { get; set; }

        /// <summary>Rol → aktif dosyanın geçerliliği (sabit kazanç / yüklü değil → yok).</summary>
        public IDictionary<CalibrationRole, ActiveCalibrationInfo> ActiveFiles { get; set; } = new Dictionary<CalibrationRole, ActiveCalibrationInfo>();

        // ── Signal Editor ──
        /// <summary>Signal Editor çıkış genliği "Calculated Tx" mi.</summary>
        public bool UsesCalculatedTx { get; set; }
        public int SegmentCount { get; set; }
        public IReadOnlyList<double> SegmentFrequenciesHz { get; set; } = Array.Empty<double>();
        public int SignalErrorCount { get; set; }
        public int SignalWarningCount { get; set; }

        // ── RVS Tx Vp ──
        public bool TxVpReady { get; set; }
        /// <summary>0 = uygun, 1 = uyarı, 2 = hata/eksik (RvsTxCalculator.SummaryLevel).</summary>
        public int TxVpSummaryLevel { get; set; } = 2;
        public string? TxVpWarning { get; set; }
        public int TxVpResultCount { get; set; }

        // ── Havuz / Konum ──
        /// <summary>Havuz geometrisi geçerli mi. null = Havuz / Konum bağlı değil (kalem eklenmez).</summary>
        public bool? GeometryValid { get; set; }
        public string GeometryText { get; set; } = "";
        /// <summary>Yankısız süreye sığmayan (Hata) ve sınırda (Uyarı) pulse sayıları (C:\Repos EfzTimeline).</summary>
        public int EfzErrorCount { get; set; }
        public int EfzWarningCount { get; set; }
        public string? EfzWorstReason { get; set; }
        /// <summary>Yankısız süre (s); NaN = bilinmiyor. Reçetenin tüm-darbe pencereleri için kullanılır.</summary>
        public double EchoFreeTimeSec { get; set; } = double.NaN;

        // ── TX çıkışı (DAQ / PA sınırları) ──
        /// <summary>TX dalgasının tepe değerleri; null = dalga üretilemedi (Signal Editor hatası / Tx Vp hazır değil).</summary>
        public TxLimitResult? TxLimits { get; set; }
        /// <summary>DAQ analog çıkış sınırı (Vp). NaN ya da ≤ 0 = denetlenmez.</summary>
        public double DaqMaxOutputVp { get; set; } = 10.0;
        /// <summary>PA kalibrasyon dosyasındaki en büyük çıkış (Vp); null = dosyada yok.</summary>
        public double? PaMaxOutputVp { get; set; }

        // ── Analiz yöntemi (reçete) ──
        /// <summary>null = reçete kalemi eklenmez (eski kullanım). <see cref="RecipeChoice.Default"/> = varsayılan matched-filter.</summary>
        public RecipeChoice? Recipe { get; set; }
        /// <summary>Reçete uygunluk kontrolüne giren pulse'lar (frekans, PW, Tukey oranı, Fs).</summary>
        public IReadOnlyList<SegmentSpec> SegmentSpecs { get; set; } = Array.Empty<SegmentSpec>();

        // ── Yerine koyma oturumu ──
        /// <summary><see cref="SubstitutionSession.Check"/> sonucu (yalnız RVS + yerine koymada). null = kalem eklenmez.</summary>
        public IReadOnlyList<SubstitutionIssue>? SubstitutionIssues { get; set; }

        /// <summary><see cref="TestSettingsCheck.Check"/> sonucu (Test Ayarları sekmesi açıksa). null = kalem eklenmez.</summary>
        public IReadOnlyList<TestIssue>? TestIssues { get; set; }
    }

    /// <summary>
    /// W4 birleşik hazır olma değerlendirmesi. Kalibrasyon kalemleri C:\Repos <see cref="CalibrationReadiness"/>
    /// (Apply / ApplyComparison) kurallarıyla BİREBİR doldurulur; üstüne geçerlilik tarihi, bant kapsamı,
    /// Signal Editor ve RVS Tx Vp kalemleri eklenir. Sonuç: <see cref="ValidationReport"/>.
    /// </summary>
    public static class RvsReadinessEvaluator
    {
        public const string SrcMethod = "Yöntem";
        public const string SrcCalibration = "Kalibrasyon";
        public const string SrcTxVp = "Tx Vp";
        public const string SrcSignal = "Signal Editor";
        public const string SrcPool = "Havuz / Konum";
        public const string SrcTx = "TX çıkışı";
        public const string SrcRecipe = "Reçete";
        public const string SrcSubstitution = "Yerine koyma";
        public const string SrcTest = "Test Ayarları";

        /// <summary>DAQ / PA sınırına bu oranın üstü uyarıdır.</summary>
        public const double LimitWarnFraction = 0.95;

        /// <summary>Ekranda ve kayıtta görünen yöntem adı (ölçüm türüyle).</summary>
        public static string MethodDisplayName(AcousticMeasurementKind kind, RvsCalibrationMethod method, SubstitutionStep step) =>
            kind == AcousticMeasurementKind.Tvr
                ? "TVR — referans hidrofon ile (doğrudan)"
                : "RVS — " + MethodDisplayName(method, step);

        public static string MethodDisplayName(RvsCalibrationMethod method, SubstitutionStep step) =>
            method == RvsCalibrationMethod.KnownProjector
                ? "Bilinen projektör"
                : "Referans hidrofon ile karşılaştırma (yerine koyma) — " + (step == SubstitutionStep.Reference ? "referans koşusu" : "test koşusu");

        /// <summary>Yönteme göre C:\Repos ölçüm profili (manifest kodu "RVS").</summary>
        public static MeasurementModeProfile ProfileFor(RvsCalibrationMethod method) =>
            method == RvsCalibrationMethod.KnownProjector ? MeasurementModeProfile.Rvs : MeasurementModeProfile.RvsComparison;

        /// <summary>Ölçüm türü + yönteme göre C:\Repos ölçüm profili (manifest kodu "TVR" / "RVS").</summary>
        public static MeasurementModeProfile ProfileFor(AcousticMeasurementKind kind, RvsCalibrationMethod method) =>
            kind == AcousticMeasurementKind.Tvr ? MeasurementModeProfile.Tvr : ProfileFor(method);

        /// <summary>TVR ya da bilinen projektörlü RVS: C:\Repos CalibrationReadiness.Apply (bilinen taraf zorunlu).</summary>
        private static bool IsDirect(RvsReadinessInputs input) =>
            input.Kind == AcousticMeasurementKind.Tvr || input.Method == RvsCalibrationMethod.KnownProjector;

        public static ValidationReport Evaluate(RvsReadinessInputs input) => Evaluate(input, DateTime.Now);

        public static ValidationReport Evaluate(RvsReadinessInputs input, DateTime now)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var cal = input.Calibration ?? new MeasurementCalibrationContext();
            var items = new List<ValidationItem>();
            var prof = ProfileFor(input.Kind, input.Method);
            bool direct = IsDirect(input);

            items.Add(new ValidationItem("METHOD", ValidationSeverity.Info, SrcMethod,
                MethodDisplayName(input.Kind, input.Method, input.Step),
                prof.LongName + " · bilinen taraf: " + prof.KnownSide + " · ölçülen: " + prof.MeasuredSide));

            // ── 1) Kalibrasyon kalemleri: C:\Repos kuralları birebir ──
            var hyd = new ReadinessItem("Hidrofon (RX) kalibrasyonu", false);
            var proj = new ReadinessItem("Projektör (TX) kalibrasyonu", false);
            var pa = new ReadinessItem("Güç amfisi (PA) kazancı", false);
            var flt = new ReadinessItem("Filtre / ön amfi kazancı", false);

            if (direct)
                CalibrationReadiness.Apply(prof, cal, hyd, proj, pa, flt, input.UsesCalculatedTx);
            else
                CalibrationReadiness.ApplyComparison(input.Step == SubstitutionStep.Reference, cal, hyd, proj, pa, flt, input.UsesCalculatedTx);

            var hydRole = direct ? CalibrationRole.Hydrophone : CalibrationRole.ReferenceHydrophone;
            // Hidrofon/projektör yalnız ZORUNLU ise sonuca girer (aksi hâlde bilgi sütunu / ön izleme);
            // PA ve filtre her iki yöntemde de zincirdedir.
            AddCalibrationItem(items, input, "CAL_HYDROPHONE", hyd, hydRole, usedInResult: hyd.IsRequired);
            AddCalibrationItem(items, input, "CAL_PROJECTOR", proj, CalibrationRole.Projector, usedInResult: proj.IsRequired);
            AddCalibrationItem(items, input, "CAL_POWER_AMP", pa, CalibrationRole.PowerAmplifier, usedInResult: true);
            if (input.DigitalRx)
                items.Add(new ValidationItem("CAL_FILTER", ValidationSeverity.Info, SrcCalibration, flt.Title,
                    "– RX sayısal sensörden: Filtre / Ön Amfi kullanılmaz; RX kazancı her ölçümde RxCapture.InputGainDb'den alınır."));
            else
                AddCalibrationItem(items, input, "CAL_FILTER", flt, CalibrationRole.FilterPreAmplifier, usedInResult: true,
                    hint: "Hidrofon DAQ girişine doğrudan bağlıysa (filtre / ön amfi yok) Filtre / Ön Amfi sekmesinde 0 dB sabit kazanç seçin; " +
                          "aksi hâlde sonuç 20 dB kayar.");
            AddTvrDriveEstimate(items, input, cal);

            // ── 2) Signal Editor ──
            if (input.SegmentCount <= 0)
                items.Add(new ValidationItem("SIG_NO_PULSE", ValidationSeverity.Missing, SrcSignal, "Pulse planı",
                    "Signal Editor'de en az bir pulse segmenti tanımlayın."));
            else
                items.Add(new ValidationItem("SIG_PULSES", ValidationSeverity.Info, SrcSignal, "Pulse planı",
                    $"{input.SegmentCount} pulse segmenti" + FrequencySpan(input.SegmentFrequenciesHz)));

            if (input.SignalErrorCount > 0)
                items.Add(new ValidationItem("SIG_ERRORS", ValidationSeverity.Error, SrcSignal, "Pulse doğrulaması",
                    $"{input.SignalErrorCount} doğrulama hatası — Signal Editor durum çubuğuna bakın."));
            else if (input.SignalWarningCount > 0)
                items.Add(new ValidationItem("SIG_WARNINGS", ValidationSeverity.Warning, SrcSignal, "Pulse doğrulaması",
                    $"{input.SignalWarningCount} doğrulama uyarısı."));

            // ── 1b) Yerine koyma oturumu: rol, etiket, yükleme, referans koşusu, konum / frekans / kazanç farkı ──
            if (!direct) AddSubstitution(items, input);
            AddTest(items, input);

            // ── 3) Bant kapsamı: bilinen tarafın kalibrasyon bandı pulse frekanslarını kapsamalı ──
            AddBandCoverage(items, input, cal);

            // ── 4) Havuz / Konum: mesafe ve yankısız süre ──
            AddGeometry(items, input);

            // ── 4b) Analiz yöntemi: reçete / varsayılan ──
            AddRecipe(items, input);

            // ── 5) Tx Vp ──
            AddTxVp(items, input);

            // ── 6) TX çıkışı: DAQ ve PA sınırları ──
            AddTxLimits(items, input);

            return new ValidationReport(items, now);
        }

        private static void AddTest(List<ValidationItem> items, RvsReadinessInputs input)
        {
            if (input.TestIssues == null) return;
            foreach (var i in input.TestIssues)
            {
                var sev = i.Level == TestIssueLevel.Error ? ValidationSeverity.Error
                        : i.Level == TestIssueLevel.Missing ? ValidationSeverity.Missing
                        : i.Level == TestIssueLevel.Warning ? ValidationSeverity.Warning : ValidationSeverity.Info;
                items.Add(new ValidationItem(i.Code, sev, SrcTest, i.Title, i.Message));
            }
        }

        private static void AddSubstitution(List<ValidationItem> items, RvsReadinessInputs input)
        {
            var list = input.SubstitutionIssues;
            if (list == null) return;
            foreach (var i in list)
            {
                var sev = i.Level == SubstitutionIssueLevel.Error ? ValidationSeverity.Error
                        : i.Level == SubstitutionIssueLevel.Missing ? ValidationSeverity.Missing
                        : i.Level == SubstitutionIssueLevel.Warning ? ValidationSeverity.Warning : ValidationSeverity.Info;
                items.Add(new ValidationItem(i.Code, sev, SrcSubstitution, i.Title, i.Message));
            }
        }

        private static void AddCalibrationItem(List<ValidationItem> items, RvsReadinessInputs input, string code, ReadinessItem item, CalibrationRole role, bool usedInResult, string? hint = null)
        {
            string extra = string.IsNullOrEmpty(hint) ? string.Empty : " " + hint;
            if (item.IsNotApplicable)
            {
                items.Add(new ValidationItem(code, ValidationSeverity.Info, SrcCalibration, item.Title, "– " + item.Detail));
                return;
            }
            if (item.IsMissingRequired)
            {
                items.Add(new ValidationItem(code, ValidationSeverity.Missing, SrcCalibration, item.Title, item.Detail));
                return;
            }
            if (item.IsMissingOptional)
            {
                items.Add(new ValidationItem(code, ValidationSeverity.Warning, SrcCalibration, item.Title, item.Detail + extra));
                return;
            }

            // Hazır: geçerlilik tarihi
            items.Add(new ValidationItem(code, ValidationSeverity.Info, SrcCalibration, item.Title, item.Detail));
            if (input.ActiveFiles != null && input.ActiveFiles.TryGetValue(role, out var info) && info != null)
            {
                if (!usedInResult)
                {
                    if (info.Validity == ValidityState.Expired || info.Validity == ValidityState.DueSoon)
                        items.Add(new ValidationItem(code + "_INFO_VALIDITY", ValidationSeverity.Info, SrcCalibration, item.Title,
                            $"{info.FileName} ({info.ValidityText}) — sonuca girmediği için uyarı sayılmaz."));
                    return;
                }
                switch (info.Validity)
                {
                    case ValidityState.Expired:
                        items.Add(new ValidationItem(code + "_EXPIRED",
                            input.BlockExpiredCalibration ? ValidationSeverity.Error : ValidationSeverity.Warning,
                            SrcCalibration, item.Title,
                            $"Süresi geçmiş kalibrasyon: {info.FileName} ({info.ValidityText})" +
                            (input.BlockExpiredCalibration ? " — politika: Engelle." : ".")));
                        break;
                    case ValidityState.DueSoon:
                        items.Add(new ValidationItem(code + "_DUE_SOON", ValidationSeverity.Warning, SrcCalibration, item.Title,
                            $"Kalibrasyon tarihi yaklaşıyor: {info.FileName} ({info.ValidityText})."));
                        break;
                }
            }
        }

        private static void AddBandCoverage(List<ValidationItem> items, RvsReadinessInputs input, MeasurementCalibrationContext cal)
        {
            var freqs = input.SegmentFrequenciesHz ?? Array.Empty<double>();
            if (freqs.Count == 0) return;

            double min, max; string what;
            if (input.Kind == AcousticMeasurementKind.Tvr)
            {
                if (cal.HydrophoneSensitivity == null) return;
                min = cal.HydrophoneSensitivity.MinFrequencyHz; max = cal.HydrophoneSensitivity.MaxFrequencyHz; what = "Referans hidrofon";
            }
            else if (input.Method == RvsCalibrationMethod.KnownProjector)
            {
                if (cal.ProjectorResponse == null) return;
                min = cal.ProjectorResponse.MinFrequencyHz; max = cal.ProjectorResponse.MaxFrequencyHz; what = "Projektör";
            }
            else
            {
                if (input.Step != SubstitutionStep.Reference || cal.ReferenceHydrophoneSensitivity == null) return;
                min = cal.ReferenceHydrophoneSensitivity.MinFrequencyHz; max = cal.ReferenceHydrophoneSensitivity.MaxFrequencyHz; what = "Referans hidrofon";
            }

            var outside = freqs.Where(f => f < min * (1 - 1e-9) || f > max * (1 + 1e-9)).Distinct().OrderBy(f => f).ToList();
            if (outside.Count == 0)
            {
                items.Add(new ValidationItem("BAND_OK", ValidationSeverity.Info, SrcCalibration, what + " bandı",
                    $"Tüm pulse frekansları kalibrasyon bandında ({Khz(min)} – {Khz(max)} kHz)."));
                return;
            }
            string list = string.Join(", ", outside.Take(5).Select(Khz)) + (outside.Count > 5 ? $" (+{outside.Count - 5} tane daha)" : "");
            items.Add(new ValidationItem("BAND_OUTSIDE", ValidationSeverity.Error, SrcCalibration, what + " bandı",
                $"{outside.Count} pulse frekansı kalibrasyon bandı ({Khz(min)} – {Khz(max)} kHz) dışında: {list} kHz."));
        }

        private static void AddGeometry(List<ValidationItem> items, RvsReadinessInputs input)
        {
            if (!input.GeometryValid.HasValue) return;
            if (!input.GeometryValid.Value)
            {
                items.Add(new ValidationItem("GEOMETRY", ValidationSeverity.Missing, SrcPool, "Havuz geometrisi",
                    "Geçersiz: " + input.GeometryText + " — TX–RX mesafesi ve yankısız süre hesaplanamıyor."));
                return;
            }
            items.Add(new ValidationItem("GEOMETRY", ValidationSeverity.Info, SrcPool, "Havuz geometrisi", input.GeometryText));
            string why = string.IsNullOrWhiteSpace(input.EfzWorstReason) ? string.Empty : " — " + input.EfzWorstReason;
            bool recipe = input.Recipe?.Recipe != null;
            if (input.EfzErrorCount > 0 && recipe)
                // Reçeteli analiz ölçüm penceresini yansımadan önce kesebilir (ReflectionFreeAuto, ManualTime, kapı…);
                // pencere yansımaya taşarsa reçetenin RequireReflectionFreeForValid kuralı noktayı geçersiz sayar.
                items.Add(new ValidationItem("EFZ_ERROR", ValidationSeverity.Warning, SrcPool, "Pulse zamanlaması",
                    $"{input.EfzErrorCount} pulse yankısız süreden uzun{why}. Reçeteli analiz ölçüm penceresini yansımadan önce " +
                    "sınırlayabilir — reçetenin pencere kuralına bakın (WholePulse yansımayı içerir)."));
            else if (input.EfzErrorCount > 0)
                items.Add(new ValidationItem("EFZ_ERROR", ValidationSeverity.Error, SrcPool, "Pulse zamanlaması",
                    $"{input.EfzErrorCount} pulse yankısız süreye sığmıyor; yansıma ölçüme karışır{why}. " +
                    "Pulse'u kısaltın ya da ölçüm penceresini kesen bir reçete seçin."));
            else if (input.EfzWarningCount > 0)
                items.Add(new ValidationItem("EFZ_WARN", ValidationSeverity.Warning, SrcPool, "Pulse zamanlaması",
                    $"{input.EfzWarningCount} pulse yankısız süre sınırında{why}."));
        }

        /// <summary>
        /// TVR + Calculated Tx: projektör ölçülen cihazdır, ama sürüş genliğini hesaplamak için yaklaşık bir TVR eğrisi
        /// (nominal / veri sayfası / önceki kalibrasyon) gerekir. Bu eğri yalnız Tx Vp hesabına girer, sonuca girmez.
        /// </summary>
        private static void AddTvrDriveEstimate(List<ValidationItem> items, RvsReadinessInputs input, MeasurementCalibrationContext cal)
        {
            if (input.Kind != AcousticMeasurementKind.Tvr || !input.UsesCalculatedTx) return;
            if (cal.ProjectorResponse == null)
                items.Add(new ValidationItem("TVR_DRIVE_ESTIMATE", ValidationSeverity.Missing, SrcCalibration, "Projektör yaklaşık TVR eğrisi (Calculated Tx)",
                    "Calculated Tx için TX Projektör sekmesinden ölçülen projektörün yaklaşık TVR eğrisini (nominal, veri sayfası ya da önceki kalibrasyon) seçin. " +
                    "Yalnız sürüş genliğini hesaplamak için kullanılır, TVR sonucuna girmez. İstemiyorsanız Signal Editor'de TX Source = Pulse Amplitude seçin."));
            else
                items.Add(new ValidationItem("TVR_DRIVE_ESTIMATE", ValidationSeverity.Info, SrcCalibration, "Projektör yaklaşık TVR eğrisi (Calculated Tx)",
                    cal.ProjectorSource + " — yalnız Calculated Tx sürüş genliği için; TVR sonucuna girmez."));
        }

        private static void AddTxVp(List<ValidationItem> items, RvsReadinessInputs input)
        {
            string warn = string.IsNullOrWhiteSpace(input.TxVpWarning) ? string.Empty : " " + input.TxVpWarning;
            if (input.UsesCalculatedTx)
            {
                if (!input.TxVpReady)
                    items.Add(new ValidationItem("TXVP_NOT_READY", ValidationSeverity.Missing, SrcTxVp, "Calculated Tx",
                        "Signal Editor çıkış genliği 'Calculated Tx' ama Tx Vp hesabı hazır değil." + warn));
                else if (input.TxVpSummaryLevel >= 1)
                    items.Add(new ValidationItem("TXVP_WARN", ValidationSeverity.Warning, SrcTxVp, "Calculated Tx",
                        $"Tx Vp hesabı {input.TxVpResultCount} frekans." + warn));
                else
                    items.Add(new ValidationItem("TXVP_OK", ValidationSeverity.Info, SrcTxVp, "Calculated Tx",
                        $"Tx Vp hesabı uygun ({input.TxVpResultCount} frekans)." + warn));
            }
            else
            {
                items.Add(new ValidationItem("TXVP_UNUSED", ValidationSeverity.Info, SrcTxVp, "Calculated Tx",
                    "Çıkış genliği pulse genliğinden (Pulse Amplitude); Tx Vp hesabı yalnız bilgi." +
                    (input.TxVpReady ? string.Empty : warn)));
            }
        }

        private static void AddRecipe(List<ValidationItem> items, RvsReadinessInputs input)
        {
            var choice = input.Recipe;
            if (choice == null) return;
            if (choice.Error != null)
            {
                items.Add(new ValidationItem("RECIPE_MISSING", ValidationSeverity.Error, SrcRecipe, "Analiz yöntemi",
                    choice.Error + " Reçeteyi kütüphaneye ekleyin ya da başka bir yöntem seçin."));
                return;
            }
            var r = choice.Recipe;
            if (r == null)
            {
                items.Add(new ValidationItem("RECIPE_DEFAULT", ValidationSeverity.Info, SrcRecipe, "Analiz yöntemi",
                    "Reçete yok — varsayılan (matched-filter), darbenin tamamı kullanılır. Pencere / kestirici / kalite kuralları için reçete seçin."));
                return;
            }

            int profiles = r.Pulses?.Count ?? 0;
            items.Add(new ValidationItem("RECIPE", ValidationSeverity.Info, SrcRecipe, "Analiz yöntemi",
                $"Reçete {r.Name} v{r.Version} [{r.Key}] · {profiles} frekans profili" +
                (r.DefaultProfile != null ? " + varsayılan profil" : "") +
                (choice.Entry?.FileName != null ? " · " + choice.Entry.FileName : "")));

            if (r.TxMeasurementPoint != AcousticMeasurements.PulseSweep.Analysis.TxMeasurementPoint.CommandReference)
                items.Add(new ValidationItem("RECIPE_TXPOINT", ValidationSeverity.Warning, SrcRecipe, "Reçete TX ölçüm noktası",
                    $"Reçetede '{r.TxMeasurementPoint}'; bu zincirde 'CommandReference' (komut dalgası × PA kazancı) kullanılır."));

            // C:\Repos RecipeSuitability: ölçümü ENGELLEMEZ, uyarı üretir. Aynı nedenli sorunlar tek kalemde.
            IReadOnlyList<SuitabilityIssue> issues;
            try { issues = RecipeSuitability.Check(r, input.SegmentSpecs ?? Array.Empty<SegmentSpec>()); }
            catch (Exception ex)
            {
                items.Add(new ValidationItem("RECIPE_SUIT", ValidationSeverity.Warning, SrcRecipe, "Reçete uygunluğu", "Kontrol yapılamadı: " + ex.Message));
                return;
            }
            foreach (var g in issues.GroupBy(i => (i.IsCertain, i.Reason ?? i.Message)))
            {
                var freqs = g.Select(i => i.FrequencyHz).Distinct().OrderBy(f => f).ToList();
                string list = string.Join(", ", freqs.Take(6).Select(Khz)) + (freqs.Count > 6 ? $" (+{freqs.Count - 6})" : "");
                items.Add(new ValidationItem(g.Key.IsCertain ? "RECIPE_SUIT_INVALID" : "RECIPE_SUIT_WARN", ValidationSeverity.Warning, SrcRecipe,
                    g.Key.IsCertain ? "Reçete uygunluğu — kesin geçersiz" : "Reçete uygunluğu",
                    $"{freqs.Count} frekans ({list} kHz): {g.Key.Item2}"));
            }
            // Tüm darbeyi kullanan pencereler (WholePulse, ReferenceWindowAware) yansımayı keserek ölçemez.
            if (input.EchoFreeTimeSec > 0)
            {
                var whole = (input.SegmentSpecs ?? Array.Empty<SegmentSpec>())
                    .Where(sp => sp.PulseWidthSec > input.EchoFreeTimeSec)
                    .Select(sp => (sp, prof: r.FindProfileOrDefault(sp.FrequencyHz)))
                    .Where(x => x.prof != null && (x.prof.WindowPolicy == AcousticMeasurements.PulseSweep.Analysis.MeasurementWindowPolicy.WholePulse ||
                                                   x.prof.WindowPolicy == AcousticMeasurements.PulseSweep.Analysis.MeasurementWindowPolicy.ReferenceWindowAware))
                    .ToList();
                if (whole.Count > 0)
                {
                    var freqs = whole.Select(x => x.sp.FrequencyHz).Distinct().OrderBy(f => f).ToList();
                    bool strict = whole.Any(x => x.prof!.RequireReflectionFreeForValid);
                    items.Add(new ValidationItem("RECIPE_EFZ", ValidationSeverity.Warning, SrcRecipe, "Reçete penceresi ↔ yankısız süre",
                        $"{freqs.Count} frekans ({string.Join(", ", freqs.Take(6).Select(Khz))} kHz): reçete penceresi darbenin tamamı " +
                        $"(WholePulse / ReferenceWindowAware) ama PW yankısız süreden ({input.EchoFreeTimeSec * 1e3:0.###} ms) uzun → " +
                        (strict ? "yansıma pencereye girer, RequireReflectionFreeForValid nedeniyle noktalar GEÇERSİZ olur."
                                : "yansıma sonuca karışır.")));
                }
            }

            if (issues.Count == 0 && (input.SegmentSpecs?.Count ?? 0) > 0)
                items.Add(new ValidationItem("RECIPE_SUIT_OK", ValidationSeverity.Info, SrcRecipe, "Reçete uygunluğu",
                    "Tüm pulse'lar reçetenin periyot gereksinimlerini karşılıyor."));
        }

        private static void AddTxLimits(List<ValidationItem> items, RvsReadinessInputs input)
        {
            var t = input.TxLimits;
            if (t == null) return;

            double daqMax = input.DaqMaxOutputVp;
            if (daqMax > 0 && !double.IsNaN(daqMax))
            {
                string txt = $"DAQ çıkış tepesi {Vp(t.DaqPeakVp)} Vp ({Khz(t.DaqPeakFrequencyHz)} kHz) · sınır {Vp(daqMax)} Vp";
                if (t.DaqPeakVp > daqMax * (1 + 1e-9))
                    items.Add(new ValidationItem("DAQ_LIMIT", ValidationSeverity.Error, SrcTx, "DAQ çıkış sınırı",
                        txt + " — AŞILIYOR. Pulse genliğini ya da hedef RX gerilimini düşürün."));
                else if (t.DaqPeakVp > daqMax * LimitWarnFraction)
                    items.Add(new ValidationItem("DAQ_LIMIT", ValidationSeverity.Warning, SrcTx, "DAQ çıkış sınırı",
                        txt + $" — sınırın %{LimitWarnFraction * 100:F0}'inden fazla."));
                else
                    items.Add(new ValidationItem("DAQ_LIMIT", ValidationSeverity.Info, SrcTx, "DAQ çıkış sınırı", txt + "."));
            }

            string assumed = t.PaGainAssumed ? " (PA kalibrasyonu yok — varsayılan sabit kazançla)" : string.Empty;
            string paTxt = $"Beklenen PA çıkış tepesi {Vp(t.PaPeakVp)} Vp ({Khz(t.PaPeakFrequencyHz)} kHz){assumed}";
            if (input.PaMaxOutputVp is double paMax && paMax > 0)
            {
                paTxt += $" · PA sınırı {Vp(paMax)} Vp";
                if (t.PaPeakVp > paMax * (1 + 1e-9))
                    items.Add(new ValidationItem("PA_LIMIT", ValidationSeverity.Error, SrcTx, "Güç amfisi çıkış sınırı",
                        paTxt + " — AŞILIYOR (PA kırpar, projektör zarar görebilir)."));
                else if (t.PaPeakVp > paMax * LimitWarnFraction)
                    items.Add(new ValidationItem("PA_LIMIT", ValidationSeverity.Warning, SrcTx, "Güç amfisi çıkış sınırı",
                        paTxt + $" — sınırın %{LimitWarnFraction * 100:F0}'inden fazla."));
                else
                    items.Add(new ValidationItem("PA_LIMIT", ValidationSeverity.Info, SrcTx, "Güç amfisi çıkış sınırı", paTxt + "."));
            }
            else
                items.Add(new ValidationItem("PA_LIMIT", ValidationSeverity.Info, SrcTx, "Güç amfisi çıkış sınırı",
                    paTxt + " — PA kalibrasyon dosyasında en büyük çıkış (MaxOutputVp) yok; denetlenmedi."));
        }

        private static string Vp(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static string FrequencySpan(IReadOnlyList<double>? freqs)
        {
            if (freqs == null || freqs.Count == 0) return string.Empty;
            return $" ({Khz(freqs.Min())} – {Khz(freqs.Max())} kHz)";
        }

        private static string Khz(double hz) => (hz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
