using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AcousticMeasurements.Measurement.ReferenceSets
{
    /// <summary>Denetim eşikleri (docs/Referans-Seti-Senaryosu.md §6; başlangıç değerleri).</summary>
    public sealed class ReferenceSetLimits
    {
        /// <summary>HUT konumunun d'si ile setteki d arasındaki en büyük fark (m). Aşılırsa ENGEL.</summary>
        public double DistanceToleranceM { get; set; } = 0.005;

        /// <summary>Su sıcaklığı farkı (°C). Aşılırsa UYARI.</summary>
        public double WaterTemperatureToleranceC { get; set; } = 2.0;

        /// <summary>Frekans eşleştirme toleransı (Hz).</summary>
        public double FrequencyToleranceHz { get; set; } = 0.5;

        /// <summary>PW / PRI eşleştirme toleransı (s).</summary>
        public double TimeToleranceSec { get; set; } = 1e-6;

        /// <summary>TX tepe genliği farkı (dB). Aşılırsa ENGEL (sinyal planı farklı).</summary>
        public double TxVpToleranceDb { get; set; } = 0.05;

        /// <summary>Süresi dolmaya bu kadar gün kala bilgi verilir.</summary>
        public int ExpiryNoticeDays { get; set; } = 30;
    }

    /// <summary>HUT serisi başlarken o anki durum (kontrolden ve Y1'den).</summary>
    public sealed class HutSeriesFacts
    {
        public DeviceIdentity Projector { get; set; } = new DeviceIdentity();
        public SignalPlanFingerprint SignalPlan { get; set; } = new SignalPlanFingerprint();
        public CalibrationFingerprint? PowerAmplifier { get; set; }
        /// <summary>Kalibrasyon Arama'da şu an seçili referans hidrofon kalibrasyonu (seçili değilse null).</summary>
        public CalibrationFingerprint? ReferenceCalibration { get; set; }
        public double? WaterTemperatureC { get; set; }
        /// <summary>HUT'un (sayısal hidrofon) kazanç ayarı (dB); ölçümlerde 0.</summary>
        public double HutGainDb { get; set; }
        /// <summary>Kullanıcı "kurulum setten bu yana değişmedi" onayını verdi mi.</summary>
        public bool SetupUnchangedConfirmed { get; set; }

        /// <summary>HUT ölçümünün havuzu; boş = belirtilmedi.</summary>
        public string? Pool { get; set; }
        public DateTime NowUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Denetim sonucu.</summary>
    public sealed class ReferenceSetCheckResult
    {
        public ReferenceSetCheckResult(IReadOnlyList<ReferenceSetIssue> issues) { Issues = issues; }
        public IReadOnlyList<ReferenceSetIssue> Issues { get; }
        public bool IsBlocked => Issues.Any(i => i.Severity == ReferenceSetSeverity.Block);
        public IEnumerable<ReferenceSetIssue> Blocks => Issues.Where(i => i.Severity == ReferenceSetSeverity.Block);
        public IEnumerable<ReferenceSetIssue> Warnings => Issues.Where(i => i.Severity == ReferenceSetSeverity.Warning);

        public string ToText() => string.Join(Environment.NewLine, Issues.Select(i => i.ToString()));
    }

    /// <summary>Bir HUT konumunun setteki karşılığı.</summary>
    public sealed class PositionMatch
    {
        public PositionMatch(ReferencePosition? position, IReadOnlyList<ReferenceSetIssue> issues)
        {
            Position = position; Issues = issues;
        }
        /// <summary>Eşleşen referans ölçümü; engel varsa null.</summary>
        public ReferencePosition? Position { get; }
        public IReadOnlyList<ReferenceSetIssue> Issues { get; }
        public bool IsBlocked => Issues.Any(i => i.Severity == ReferenceSetSeverity.Block);
        /// <summary>d_HUT − d_RO (m); eşleşme yoksa NaN.</summary>
        public double DistanceDifferenceM { get; init; } = double.NaN;
    }

    /// <summary>
    /// HUT serisi için denetimler ve konum eşleştirme (UI'sız). Ağırlıklar docs/Referans-Seti-Senaryosu.md §6:
    ///
    ///   ENGEL : set geçersiz işaretli · süresi dolmuş · projektör farklı · sinyal planı farklı · kurulum onayı yok
    ///           · (konumda) set'te yok · d farkı &gt; tolerans
    ///   UYARI : su sıcaklığı farkı · PA kalibrasyonu farklı · referans hidrofon kalibrasyonu değişti · HUT kazancı ≠ 0 dB
    ///           · projektör / sıcaklık bilinmiyor (denetlenemedi)
    /// </summary>
    public static class ReferenceSetChecks
    {
        /// <summary>HUT serisi başlarken.</summary>
        public static ReferenceSetCheckResult CheckHutSeries(ReferenceSet set, HutSeriesFacts facts, ReferenceSetLimits? limits = null)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            limits ??= new ReferenceSetLimits();
            var list = new List<ReferenceSetIssue>
            {
                new ReferenceSetIssue("RS_INFO", ReferenceSetSeverity.Info, "Referans Seti",
                    $"{set.Id} · {set.Positions.Count} konum · {set.CompletedUtc.ToLocalTime():yyyy-MM-dd} · geçerlilik {set.ExpiresUtc.ToLocalTime():yyyy-MM-dd}")
            };

            // Durum ve yaş
            if (set.Status == ReferenceSetStatus.Invalidated)
                list.Add(Block("RS_INVALIDATED", "Set geçersiz", "Set geçersiz işaretlenmiş" +
                    (string.IsNullOrEmpty(set.InvalidatedReason) ? "." : ": " + set.InvalidatedReason) + " Yeni bir referans seti ölçün."));
            if (facts.NowUtc >= set.ExpiresUtc)
                list.Add(Block("RS_EXPIRED", "Süresi dolmuş",
                    $"Set {set.CompletedUtc.ToLocalTime():yyyy-MM-dd} tarihli, {set.ValidityDays} gün geçerli ({set.ExpiresUtc.ToLocalTime():yyyy-MM-dd} doldu). Yeni bir referans seti ölçün."));
            else if ((set.ExpiresUtc - facts.NowUtc).TotalDays <= limits.ExpiryNoticeDays)
                list.Add(new ReferenceSetIssue("RS_EXPIRES_SOON", ReferenceSetSeverity.Info, "Süre",
                    $"Setin süresi {(int)Math.Ceiling((set.ExpiresUtc - facts.NowUtc).TotalDays)} gün sonra doluyor."));

            // Projektör
            if (string.IsNullOrWhiteSpace(facts.Projector?.Name) && string.IsNullOrWhiteSpace(facts.Projector?.SerialNumber))
                list.Add(Warn("RS_PROJECTOR_UNKNOWN", "Projektör", $"Projektör bilgisi verilmedi; setteki projektörle ({set.Projector}) aynı olduğu denetlenemedi."));
            else if (!set.Projector.SameAs(facts.Projector))
                list.Add(Block("RS_PROJECTOR", "Projektör farklı", $"Set: {set.Projector} · şimdi: {facts.Projector}."));

            // Havuz: yerine koyma aynı havuzda yapılır.
            bool setPool = !string.IsNullOrWhiteSpace(set.Pool), nowPool = !string.IsNullOrWhiteSpace(facts.Pool);
            if (setPool && nowPool && !string.Equals(set.Pool!.Trim(), facts.Pool!.Trim(), StringComparison.OrdinalIgnoreCase))
                list.Add(Block("RS_POOL", "Havuz farklı", $"Set \"{set.Pool}\" havuzunda ölçüldü · şimdi: \"{facts.Pool}\". Yerine koyma aynı havuzda yapılır."));
            else if (setPool != nowPool)
                list.Add(Warn("RS_POOL_UNKNOWN", "Havuz", setPool
                    ? $"Set \"{set.Pool}\" havuzunda ölçüldü; şimdiki havuz belirtilmedi (PoolName)."
                    : $"Setin havuzu kayıtlı değil; şimdiki havuz \"{facts.Pool}\". Aynı havuz olduğu denetlenemedi."));

            // Sinyal planı
            foreach (var p in ComparePlans(set.SignalPlan, facts.SignalPlan, limits))
                list.Add(Block("RS_PLAN", "Sinyal planı farklı", p));

            // Kurulum onayı
            if (!facts.SetupUnchangedConfirmed)
                list.Add(Block("RS_SETUP_CONFIRM", "Kurulum onayı",
                    "\"Kurulum referans setinden bu yana değişmedi\" onayı verilmedi (projektör, konumlandırma, kablolar). Kurulum değiştiyse seti geçersiz işaretleyip yeniden ölçün."));

            // Uyarılar
            if (set.WaterTemperatureC is double ts && facts.WaterTemperatureC is double tn)
            {
                if (Math.Abs(tn - ts) > limits.WaterTemperatureToleranceC)
                    list.Add(Warn("RS_WATER_TEMP", "Su sıcaklığı", string.Format(CultureInfo.InvariantCulture,
                        "Set {0:0.0} °C, şimdi {1:0.0} °C (fark {2:0.0} °C > {3:0.0} °C).", ts, tn, Math.Abs(tn - ts), limits.WaterTemperatureToleranceC)));
            }
            else list.Add(new ReferenceSetIssue("RS_WATER_TEMP_UNKNOWN", ReferenceSetSeverity.Info, "Su sıcaklığı", "Su sıcaklığı farkı denetlenemedi (değer yok)."));

            if (set.PowerAmplifier != null && facts.PowerAmplifier != null && !set.PowerAmplifier.SameAs(facts.PowerAmplifier))
                list.Add(Warn("RS_PA", "Güç amfisi kalibrasyonu", $"Set: {set.PowerAmplifier} · şimdi: {facts.PowerAmplifier}."));

            if (facts.ReferenceCalibration != null && !set.ReferenceCalibration.SameAs(facts.ReferenceCalibration))
                list.Add(Warn("RS_REF_CAL", "Referans hidrofon kalibrasyonu",
                    $"Set {set.ReferenceCalibration} ile ölçüldü; şu an seçili: {facts.ReferenceCalibration}. Sonuç setteki kalibrasyonla hesaplanır."));

            if (Math.Abs(facts.HutGainDb) > 1e-9)
                list.Add(Warn("RS_HUT_GAIN", "HUT kazanç ayarı", string.Format(CultureInfo.InvariantCulture,
                    "HUT kazancı {0:+0.0;-0.0} dB (ölçümlerde 0 dB). Sonuç bu kazançla düzeltilir ve sonuçta belirtilir.", facts.HutGainDb)));

            return new ReferenceSetCheckResult(list);
        }

        /// <summary>Bir HUT konumunu setteki referans ölçümüyle eşleştirir.</summary>
        public static PositionMatch MatchPosition(ReferenceSet set, string positionId, double distanceM, ReferenceSetLimits? limits = null)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            limits ??= new ReferenceSetLimits();
            var issues = new List<ReferenceSetIssue>();
            var ro = set.Position(positionId);
            if (ro == null)
            {
                issues.Add(Block("RS_POSITION_UNKNOWN", "Konum " + positionId,
                    "Bu konum sette yok. Setteki konumlar: " + string.Join(", ", set.Positions.Select(p => p.Id)) + "."));
                return new PositionMatch(null, issues);
            }
            if (!(distanceM > 0) || double.IsInfinity(distanceM))
            {
                issues.Add(Block("RS_DISTANCE_INVALID", "Konum " + ro.Id, "Mesafe geçersiz."));
                return new PositionMatch(null, issues);
            }
            double dd = distanceM - ro.DistanceM;
            if (Math.Abs(dd) > limits.DistanceToleranceM + 1e-12)
            {
                issues.Add(Block("RS_DISTANCE", "Konum " + ro.Id, string.Format(CultureInfo.InvariantCulture,
                    "d = {0:0.0000} m, setteki {1:0.0000} m (fark {2:+0.0;-0.0} mm > ±{3:0.0} mm).",
                    distanceM, ro.DistanceM, dd * 1000, limits.DistanceToleranceM * 1000)));
                return new PositionMatch(null, issues) { DistanceDifferenceM = dd };
            }
            if (!ro.AllValid)
                issues.Add(Block("RS_POSITION_INVALID", "Konum " + ro.Id, "Setteki referans ölçümünde geçersiz frekans var."));
            return new PositionMatch(issues.Count == 0 ? ro : null, issues) { DistanceDifferenceM = dd };
        }

        /// <summary>
        /// HUT planı setin planıyla uyumlu mu. HUT frekansları setin frekansları İÇİNDE olmalı; ortak frekanslarda PW ve PRI aynı;
        /// TX genliği ve örnekleme hızı aynı. Dönüş: farklar (boş = uyumlu).
        /// </summary>
        public static IReadOnlyList<string> ComparePlans(SignalPlanFingerprint set, SignalPlanFingerprint now, ReferenceSetLimits? limits = null)
        {
            limits ??= new ReferenceSetLimits();
            var diffs = new List<string>();
            if (now == null || now.Pulses.Count == 0) { diffs.Add("HUT sinyal planı boş."); return diffs; }

            foreach (var p in now.Pulses)
            {
                var s = set.Pulses.FirstOrDefault(q => Math.Abs(q.FrequencyHz - p.FrequencyHz) <= limits.FrequencyToleranceHz);
                if (s == null) { diffs.Add(ReferenceSetBuilder.Hz(p.FrequencyHz) + " sette yok."); continue; }
                if (Math.Abs(s.PulseWidthSec - p.PulseWidthSec) > limits.TimeToleranceSec)
                    diffs.Add(string.Format(CultureInfo.InvariantCulture, "{0}: PW {1:0.######} s, sette {2:0.######} s.", ReferenceSetBuilder.Hz(p.FrequencyHz), p.PulseWidthSec, s.PulseWidthSec));
                if (Math.Abs(s.PriSec - p.PriSec) > limits.TimeToleranceSec)
                    diffs.Add(string.Format(CultureInfo.InvariantCulture, "{0}: PRI {1:0.######} s, sette {2:0.######} s.", ReferenceSetBuilder.Hz(p.FrequencyHz), p.PriSec, s.PriSec));
            }
            if (set.TxVp > 0 && now.TxVp > 0)
            {
                double db = 20 * Math.Log10(now.TxVp / set.TxVp);
                if (Math.Abs(db) > limits.TxVpToleranceDb)
                    diffs.Add(string.Format(CultureInfo.InvariantCulture, "TX genliği {0:0.####} Vp, sette {1:0.####} Vp ({2:+0.00;-0.00} dB).", now.TxVp, set.TxVp, db));
            }
            if (set.TxSampleRateHz > 0 && now.TxSampleRateHz > 0 && Math.Abs(set.TxSampleRateHz - now.TxSampleRateHz) > 1e-6 * set.TxSampleRateHz)
                diffs.Add(string.Format(CultureInfo.InvariantCulture, "TX örnekleme hızı {0:0} Sa/s, sette {1:0} Sa/s.", now.TxSampleRateHz, set.TxSampleRateHz));
            return diffs;
        }

        private static ReferenceSetIssue Block(string code, string title, string msg) => new ReferenceSetIssue(code, ReferenceSetSeverity.Block, title, msg);
        private static ReferenceSetIssue Warn(string code, string title, string msg) => new ReferenceSetIssue(code, ReferenceSetSeverity.Warning, title, msg);
    }
}
