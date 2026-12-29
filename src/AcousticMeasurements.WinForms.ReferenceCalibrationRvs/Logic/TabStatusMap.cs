using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.WinForms.Common;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>Bir sekmenin durumu ve ipucu.</summary>
    public readonly struct TabStatusInfo
    {
        public TabStatusInfo(TabStatus status, string tip) { Status = status; Tip = tip; }
        public TabStatus Status { get; }
        public string Tip { get; }
        public override string ToString() => Status + ": " + Tip;
    }

    /// <summary>
    /// Hazır olma raporundan sekme durumları (yeşil / sarı / kırmızı nokta ve ipucu). UI'sız, testli.
    /// Kurallar: Eksik / Hata → kırmızı, Uyarı → sarı, yalnız bilgi → yeşil. "– …" ile başlayan bilgi kalemi "bu ölçümde
    /// kullanılmaz" demektir: o sekmeye nokta konmaz, ipucunda açıklaması görünür.
    /// </summary>
    public static class TabStatusMap
    {
        /// <summary>Ana sekmeler (Kalibrasyon Arama = rol sekmelerinin en kötüsü).</summary>
        public static Dictionary<ReferenceCalibrationTab, TabStatusInfo> ForMainTabs(ValidationReport report)
        {
            var map = new Dictionary<ReferenceCalibrationTab, TabStatusInfo>();
            if (report == null) return map;
            foreach (var g in report.Items.Where(i => TabOf(i.Source).HasValue).GroupBy(i => TabOf(i.Source)!.Value))
                map[g.Key] = Combine(g, g.Key == ReferenceCalibrationTab.RvsTxVp ? i => i.Code == "TXVP_UNUSED" : (Func<ValidationItem, bool>?)null);
            return map;
        }

        /// <summary>
        /// Kalibrasyon Arama rol sekmeleri. Hidrofon kalemi doğrudan yöntemlerde (TVR, bilinen projektör) RX Referans Hidrofon'a,
        /// karşılaştırma yönteminde RVS Karşılaştırma Referansı'na aittir. Kalemi olmayan rolde nokta yoktur.
        /// </summary>
        public static Dictionary<CalibrationRole, TabStatusInfo> ForRoles(ValidationReport report, bool directHydrophone, bool usesCalculatedTx = false)
        {
            var map = new Dictionary<CalibrationRole, TabStatusInfo>();
            if (report == null) return map;
            var cal = report.Items.Where(i => i.Source == RvsReadinessEvaluator.SrcCalibration).ToList();
            void Add(CalibrationRole role, string prefix)
            {
                var items = cal.Where(i => i.Code == prefix || i.Code.StartsWith(prefix + "_", StringComparison.Ordinal)).ToList();
                if (items.Count > 0) map[role] = Combine(items, null);
            }
            Add(directHydrophone ? CalibrationRole.Hydrophone : CalibrationRole.ReferenceHydrophone, "CAL_HYDROPHONE");
            Add(CalibrationRole.Projector, "CAL_PROJECTOR");
            Add(CalibrationRole.PowerAmplifier, "CAL_POWER_AMP");
            Add(CalibrationRole.FilterPreAmplifier, "CAL_FILTER");
            // Karşılaştırma yönteminde RX Referans Hidrofon sonuca girmez; Calculated Tx'te yalnız Vp hesabında kullanılır.
            if (!directHydrophone && usesCalculatedTx && !map.ContainsKey(CalibrationRole.Hydrophone))
            {
                var tx = report.Items.Where(i => i.Source == RvsReadinessEvaluator.SrcTxVp && i.Code != "TXVP_UNUSED").ToList();
                var c = Combine(tx, null);
                map[CalibrationRole.Hydrophone] = new TabStatusInfo(c.Status,
                    "Yalnız Calculated Tx Vp hesabı için (sonuca girmez)." + Environment.NewLine + c.Tip);
            }
            return map;
        }

        /// <summary>Kalemin kaynağına göre sekme (hazır olma listesinde çift tıkla gidilen sekme).</summary>
        public static ReferenceCalibrationTab? TabOf(string source)
        {
            if (source == RvsReadinessEvaluator.SrcCalibration) return ReferenceCalibrationTab.Calibration;
            if (source == RvsReadinessEvaluator.SrcSignal || source == RvsReadinessEvaluator.SrcTx) return ReferenceCalibrationTab.SignalEditor;
            if (source == RvsReadinessEvaluator.SrcTxVp) return ReferenceCalibrationTab.RvsTxVp;
            if (source == RvsReadinessEvaluator.SrcPool) return ReferenceCalibrationTab.PoolGeometry;
            if (source == RvsReadinessEvaluator.SrcSubstitution) return ReferenceCalibrationTab.Substitution;
            if (source == RvsReadinessEvaluator.SrcTest) return ReferenceCalibrationTab.TestSettings;
            return null;
        }

        private static bool NotApplicable(ValidationItem i) =>
            i.Severity == ValidationSeverity.Info && i.Message.StartsWith("–", StringComparison.Ordinal);

        private static TabStatusInfo Combine(IEnumerable<ValidationItem> items, Func<ValidationItem, bool>? unused)
        {
            var list = items.ToList();
            var relevant = list.Where(i => !NotApplicable(i) && !(unused?.Invoke(i) ?? false)).ToList();
            TabStatus st;
            if (relevant.Count == 0) st = TabStatus.None;
            else if (relevant.Any(i => i.Severity == ValidationSeverity.Error || i.Severity == ValidationSeverity.Missing)) st = TabStatus.Error;
            else if (relevant.Any(i => i.Severity == ValidationSeverity.Warning)) st = TabStatus.Warning;
            else st = TabStatus.Ok;

            // İpucu: önce sorunlar, sonra bilgi; en çok 6 satır.
            var ordered = list.OrderByDescending(i => i.Severity).ToList();
            var lines = ordered.Take(6).Select(i => (i.Severity == ValidationSeverity.Info ? "" : Mark(i.Severity) + " ") + i.Title + ": " + i.Message.TrimStart('–', ' ')).ToList();
            if (ordered.Count > 6) lines.Add($"… +{ordered.Count - 6}");
            string head = st == TabStatus.None ? "Bu ölçümde kullanılmaz." : st == TabStatus.Ok ? "Hazır." : st == TabStatus.Warning ? "Uyarı var." : "Eksik / hata var.";
            return new TabStatusInfo(st, head + Environment.NewLine + string.Join(Environment.NewLine, lines));
        }

        private static string Mark(ValidationSeverity s) => s == ValidationSeverity.Warning ? "!" : "✗";
    }
}
