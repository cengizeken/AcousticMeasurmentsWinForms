using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AcousticMeasurements.Contracts;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Rvs.Methods.Comparison;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.Measurement.Substitution
{
    /// <summary>Yerine koyma sonucu: C:\Repos çekirdeğinin sonucu + iki koşunun özeti + bu katmanın notları.</summary>
    public sealed class SubstitutionResult
    {
        internal SubstitutionResult(RvsCalibrationResult calibration, RvsRunInfo reference, RvsRunInfo test,
                                    string? referenceCalibrationSource, IReadOnlyList<string> notes,
                                    RvsMethodOptions options, RvsUncertaintyInputs uncertainty)
        {
            Calibration = calibration; Reference = reference; Test = test;
            ReferenceCalibrationSource = referenceCalibrationSource; Notes = notes;
            Options = options; Uncertainty = uncertainty;
        }

        /// <summary>C:\Repos Rvs.Methods sonucu: frekans başına M_test (dB re 1 V/µPa), L_ref, L_test, belirsizlik, HATALI gerekçeleri.</summary>
        public RvsCalibrationResult Calibration { get; }

        /// <summary>Frekansa göre artan noktalar.</summary>
        public IReadOnlyList<RvsCalibrationPoint> Points => Calibration.Points;
        public int ValidCount => Calibration.ValidCount;

        /// <summary>Çekirdeğin koşu düzeyi uyarıları (konum, sıcaklık, eşleşmeyen frekans …).</summary>
        public IReadOnlyList<string> Warnings => Calibration.Warnings;

        /// <summary>Bu katmanın notları (kazanç farkı, oturum / rol uyuşmazlığı, kalibrasyon dosyası farkı).</summary>
        public IReadOnlyList<string> Notes { get; }

        public RvsRunInfo Reference { get; }
        public RvsRunInfo Test { get; }

        /// <summary>M_ref'in alındığı kalibrasyon dosyası (izlenebilirlik).</summary>
        public string? ReferenceCalibrationSource { get; }

        public RvsMethodOptions Options { get; }
        public RvsUncertaintyInputs Uncertainty { get; }

        public string ReferenceLabel => Calibration.ReferenceLabel ?? "";
        public string TestLabel => Calibration.TestLabel ?? "";

        /// <summary>Kısa metin özeti (log / rapor).</summary>
        public string Summary =>
            $"{TestLabel}: {ValidCount}/{Points.Count} frekans geçerli" +
            (ValidCount > 0
                ? string.Format(CultureInfo.InvariantCulture, " · M_test {0:0.##} … {1:0.##} dB re 1 V/µPa",
                                Calibration.ValidPoints.Min(p => p.SensitivityDb), Calibration.ValidPoints.Max(p => p.SensitivityDb))
                : "") +
            $" · ref {ReferenceLabel}";
    }

    /// <summary>
    /// Yerine koyma hesabı — C:\Repos'un kendi çekirdeği: koşu klasörleri <see cref="RvsRunObservationReader"/> ile okunur
    /// (results.json: V_hyd = preamp/filtre/sensör kazancı çıkarılmış uç gerilimi, V_sürüş, kalite), sonuç
    /// <see cref="ComparisonSubstitutionMethod"/> (<c>comparison-substitution@1</c>, IEC 60565-1) ile hesaplanır:
    ///
    ///   L = 20·log10(U_uç / V_sürüş) + ΔL_yük        (frekans başına pulse'ların medyanı)
    ///   M_test = M_ref + (L_test − L_ref)
    ///
    /// Analog DAQ ve sayısal sensör koşuları karışık olabilir (her koşu kendi kazancıyla yazılmıştır).
    /// </summary>
    public static class SubstitutionCalculator
    {
        public static string MethodKey => ComparisonSubstitutionMethod.MethodKey;

        /// <summary>Oturumun referans koşusu ile <paramref name="testIndex"/>'inci test koşusundan hesaplar (M_ref = yüklü referans hidrofon).</summary>
        public static SubstitutionResult Compute(SubstitutionSession session, int testIndex, MeasurementCalibrationContext calibration,
                                                 RvsMethodOptions? options = null, RvsUncertaintyInputs? uncertainty = null)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (!session.HasReferenceRun) throw new InvalidOperationException("Oturumda referans koşusu yok — önce Adım 1'i (referans ölçümü) yapın.");
            if (testIndex < 0 || testIndex >= session.TestRuns.Count) throw new ArgumentOutOfRangeException(nameof(testIndex), "Oturumda bu sırada test koşusu yok.");
            var cal = calibration ?? throw new ArgumentNullException(nameof(calibration));
            if (cal.ReferenceHydrophoneSensitivity == null)
                throw new InvalidOperationException("Referans hidrofon kalibrasyonu yüklü değil: Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı.");
            var t = session.TestRuns[testIndex];
            return Compute(session.ReferenceRunFolder!, t.Folder, cal.ReferenceHydrophoneSensitivity, cal.ReferenceHydrophoneSource,
                           options, uncertainty, testLabel: t.Label);
        }

        /// <summary>
        /// İki kayıtlı koşudan hesaplar. Eski koşular da olur: kalibre hidrofonla yapılmış bir TVR / bilinen-projektör RVS koşusu
        /// referans olarak kullanılabilir (çekirdek rolü koşudan değil bu çağrıdan alır).
        /// </summary>
        /// <param name="referenceHydrophone">Referans hidrofonun M(f) eğrisi (V/µPa).</param>
        /// <param name="referenceHydrophoneSource">Eğrinin dosya adı (izlenebilirlik + koşudakiyle karşılaştırma).</param>
        /// <param name="testLabel">Boşsa koşunun manifest etiketi / klasör adı.</param>
        public static SubstitutionResult Compute(string referenceRunFolder, string testRunFolder, IHydrophoneSensitivity referenceHydrophone,
                                                 string? referenceHydrophoneSource = null, RvsMethodOptions? options = null,
                                                 RvsUncertaintyInputs? uncertainty = null, string? testLabel = null)
        {
            if (string.IsNullOrWhiteSpace(referenceRunFolder)) throw new ArgumentNullException(nameof(referenceRunFolder));
            if (string.IsNullOrWhiteSpace(testRunFolder)) throw new ArgumentNullException(nameof(testRunFolder));
            if (referenceHydrophone == null) throw new ArgumentNullException(nameof(referenceHydrophone));
            var opt = options ?? new RvsMethodOptions();
            var unc = uncertainty ?? new RvsUncertaintyInputs();

            var refSet = RvsRunObservationReader.Read(referenceRunFolder, RvsRoles.Reference, out var refInfo);
            var testSet = RvsRunObservationReader.Read(testRunFolder, RvsRoles.Test, out var testInfo);
            if (!string.IsNullOrWhiteSpace(testLabel)) testSet.Label = testLabel!.Trim();
            if (refInfo.DeviceLabel == null && !string.IsNullOrWhiteSpace(referenceHydrophoneSource))
                refSet.Label = RvsComparisonWorkflow.LabelFromCalibrationFile(referenceHydrophoneSource);

            var input = new RvsMethodInput { ReferenceHydrophone = referenceHydrophone, Options = opt, Uncertainty = unc };
            input.Runs.Add(refSet);
            input.Runs.Add(testSet);
            var result = RvsMethodRegistry.Get(ComparisonSubstitutionMethod.MethodKey).Compute(input);

            return new SubstitutionResult(result, refInfo, testInfo, referenceHydrophoneSource,
                                          Notes(refInfo, testInfo, referenceRunFolder, testRunFolder, referenceHydrophoneSource), opt, unc);
        }

        private static List<string> Notes(RvsRunInfo r, RvsRunInfo t, string refFolder, string testFolder, string? refSource)
        {
            var n = new List<string>();
            if (!string.Equals(r.Measurement, "RVS", StringComparison.OrdinalIgnoreCase) && !string.Equals(r.Measurement, "TVR", StringComparison.OrdinalIgnoreCase))
                n.Add($"Referans koşusunun ölçüm türü '{r.Measurement}'.");
            if (r.IsComparisonRun && r.Role != null && !string.Equals(r.Role, RvsRoles.Reference, StringComparison.OrdinalIgnoreCase))
                n.Add($"Referans olarak seçilen koşu kendi kaydında '{r.Role}' rolünde ölçülmüş.");
            if (t.IsComparisonRun && t.Role != null && !string.Equals(t.Role, RvsRoles.Test, StringComparison.OrdinalIgnoreCase))
                n.Add($"Test olarak seçilen koşu kendi kaydında '{t.Role}' rolünde ölçülmüş.");
            if (!string.IsNullOrWhiteSpace(r.SessionId) && !string.IsNullOrWhiteSpace(t.SessionId) &&
                !string.Equals(r.SessionId, t.SessionId, StringComparison.Ordinal))
                n.Add($"Koşular farklı oturumlardan ({r.SessionId} / {t.SessionId}) — aynı konum ve sinyal planı ile ölçüldüklerinden emin olun.");
            if (!string.IsNullOrWhiteSpace(r.ReferenceCalibrationFile) && !string.IsNullOrWhiteSpace(refSource) &&
                !SubstitutionSession.SameFile(r.ReferenceCalibrationFile!, refSource!))
                n.Add($"Referans koşusu '{SubstitutionSession.FileName(r.ReferenceCalibrationFile)}' ile ölçüldü; M_ref '{SubstitutionSession.FileName(refSource)}' dosyasından alındı.");

            var rg = RunGainTable.TryRead(refFolder);
            var tg = RunGainTable.TryRead(testFolder);
            if (rg != null && tg != null)
            {
                var rx = new List<string>();
                foreach (var row in tg.Rows)
                {
                    var m = rg.Find(row.FrequencyHz);
                    if (m == null || double.IsNaN(m.RxChainGainDb) || double.IsNaN(row.RxChainGainDb)) continue;
                    if (Math.Abs(m.RxChainGainDb - row.RxChainGainDb) > 0.01)
                        rx.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.###} kHz {1:0.##}→{2:0.##} dB", row.FrequencyHz / 1000, m.RxChainGainDb, row.RxChainGainDb));
                }
                if (rx.Count > 0)
                    n.Add($"RX zinciri kazancı koşular arasında farklı ({string.Join(", ", rx.Distinct().Take(4))}{(rx.Count > 4 ? " …" : "")}); " +
                          "her koşunun kendi kazancı çıkarıldı (U_uç), kazanç kalibrasyonlarının doğruluğu sonuca girer.");
                if (!string.Equals(rg.AcquisitionChain, tg.AcquisitionChain, StringComparison.OrdinalIgnoreCase))
                    n.Add($"Edinim zincirleri farklı ({rg.AcquisitionChain} / {tg.AcquisitionChain}).");
            }
            if (r.Loading.IsApplied || t.Loading.IsApplied)
                n.Add($"Elektriksel yükleme: referans {r.Loading}, test {t.Loading}.");
            if (r.Simulated || t.Simulated) n.Add("Koşulardan en az biri BENZETİM.");
            return n;
        }
    }
}
