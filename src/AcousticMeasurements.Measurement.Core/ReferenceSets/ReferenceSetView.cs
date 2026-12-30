using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AcousticMeasurements.Measurement.ReferenceSets
{
    /// <summary>Setin HUT serisinde kullanılabilirliği.</summary>
    public enum ReferenceSetUsability
    {
        /// <summary>Geçerli işaretli ve süresi dolmamış.</summary>
        Usable,
        /// <summary>Geçerli işaretli ama süresi dolmuş.</summary>
        Expired,
        /// <summary>"Geçersiz" işaretlenmiş.</summary>
        Invalidated,
        /// <summary>Dosya okunamadı.</summary>
        Unreadable
    }

    /// <summary>Çizilecek eğri.</summary>
    public enum ReferenceSetCurveKind
    {
        /// <summary>Konum başına L_ref (referans hidrofonun önündeki ses basıncı düzeyi, dB re 1 µPa).</summary>
        ReferenceLevel,
        /// <summary>Konum başına TVR_k = L_ref − M_ref + 20·lg d (dB re 1 µPa/V @ 1 m).</summary>
        Tvr,
        /// <summary>Frekans başına konumlar arası TVR farkı (en büyük − en küçük, dB).</summary>
        TvrSpread
    }

    /// <summary>Bir eğri: geçerli noktalar, frekansa göre sıralı.</summary>
    public sealed class ReferenceSetCurve
    {
        public ReferenceSetCurve(string label, double[] frequencyHz, double[] valueDb)
        {
            Label = label; FrequencyHz = frequencyHz; ValueDb = valueDb;
        }

        public string Label { get; }
        public double[] FrequencyHz { get; }
        public double[] ValueDb { get; }
    }

    /// <summary>Listede bir satır.</summary>
    public sealed class ReferenceSetRow
    {
        public string Id { get; set; } = "";
        public string Folder { get; set; } = "";
        public ReferenceSet? Set { get; set; }
        public ReferenceSetUsability Usability { get; set; }
        public string StatusText { get; set; } = "";
        public string CompletedText { get; set; } = "";
        public string ExpiresText { get; set; } = "";
        public string ReferenceText { get; set; } = "";
        public string ProjectorText { get; set; } = "";
        public string PositionsText { get; set; } = "";
        public string FrequenciesText { get; set; } = "";
        public string SpreadText { get; set; } = "";
        public string Label { get; set; } = "";
        public string PoolText { get; set; } = "";
    }

    /// <summary>
    /// Kalibrasyon Arama ▸ Referans Setleri'nin UI'sız mantığı: durum metni, liste satırları, eğriler, ayrıntı metni,
    /// HUT serisinde kullanılacak setin çözümü. WinForms'tan bağımsız (testli).
    /// </summary>
    public static class ReferenceSetView
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        public static ReferenceSetUsability Usability(ReferenceSet? set, DateTime nowUtc)
        {
            if (set == null) return ReferenceSetUsability.Unreadable;
            if (set.Status == ReferenceSetStatus.Invalidated) return ReferenceSetUsability.Invalidated;
            return nowUtc >= set.ExpiresUtc ? ReferenceSetUsability.Expired : ReferenceSetUsability.Usable;
        }

        public static string StatusText(ReferenceSet? set, DateTime nowUtc)
        {
            switch (Usability(set, nowUtc))
            {
                case ReferenceSetUsability.Usable:
                    int days = (int)Math.Ceiling((set!.ExpiresUtc - nowUtc).TotalDays);
                    return $"Geçerli ({days} gün kaldı)";
                case ReferenceSetUsability.Expired:
                    return "Süresi doldu";
                case ReferenceSetUsability.Invalidated:
                    return string.IsNullOrWhiteSpace(set!.InvalidatedReason) ? "Geçersiz" : "Geçersiz: " + set.InvalidatedReason;
                default:
                    return "Okunamadı";
            }
        }

        /// <summary>Deponun listesinden satırlar (yeniden eskiye).</summary>
        public static IReadOnlyList<ReferenceSetRow> Rows(IEnumerable<ReferenceSetEntry> entries, DateTime nowUtc)
        {
            var rows = new List<ReferenceSetRow>();
            foreach (var e in entries ?? Enumerable.Empty<ReferenceSetEntry>())
            {
                var s = e.Set;
                var row = new ReferenceSetRow
                {
                    Folder = e.Folder,
                    Set = s,
                    Id = s?.Id ?? System.IO.Path.GetFileName(e.Folder.TrimEnd('\\', '/')),
                    Usability = Usability(s, nowUtc),
                    StatusText = s == null ? "Okunamadı: " + e.Error : StatusText(s, nowUtc)
                };
                if (s != null)
                {
                    row.Label = s.Label;
                    row.PoolText = string.IsNullOrWhiteSpace(s.Pool) ? "—" : s.Pool!;
                    row.CompletedText = s.CompletedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Ci);
                    row.ExpiresText = s.ExpiresUtc.ToLocalTime().ToString("yyyy-MM-dd", Ci);
                    row.ReferenceText = s.ReferenceHydrophone.ToString();
                    row.ProjectorText = s.Projector.ToString();
                    row.PositionsText = PositionsText(s);
                    row.FrequenciesText = FrequenciesText(s);
                    var sp = s.TvrConsistency?.MaxSpreadDb ?? double.NaN;
                    row.SpreadText = double.IsNaN(sp) ? "—" : sp.ToString("F2", Ci) + " dB";
                }
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>"4 · K1 1.000 m, K2 1.500 m, …" (d'ye göre sıralı).</summary>
        public static string PositionsText(ReferenceSet s)
        {
            if (s.Positions.Count == 0) return "0";
            return s.Positions.Count.ToString(Ci) + " · " + string.Join(", ", s.Positions
                .OrderBy(p => double.IsNaN(p.DistanceM) ? double.MaxValue : p.DistanceM)
                .Select(p => double.IsNaN(p.DistanceM) ? p.Id : p.Id + " " + p.DistanceM.ToString("0.000", Ci) + " m"));
        }

        public static string FrequenciesText(ReferenceSet s)
        {
            var f = s.SignalPlan.Frequencies.Distinct().OrderBy(x => x).ToList();
            if (f.Count == 0) return "—";
            if (f.Count <= 4) return string.Join(", ", f.Select(FormatHz));
            return $"{f.Count} frekans: {FormatHz(f[0])} … {FormatHz(f[f.Count - 1])}";
        }

        public static string FormatHz(double hz) =>
            hz >= 1e6 ? (hz / 1e6).ToString("0.###", Ci) + " MHz"
          : hz >= 1e3 ? (hz / 1e3).ToString("0.###", Ci) + " kHz"
          : hz.ToString("0.###", Ci) + " Hz";

        /// <summary>Çizilecek eğriler. Geçersiz ve NaN noktalar atlanır.</summary>
        public static IReadOnlyList<ReferenceSetCurve> Curves(ReferenceSet set, ReferenceSetCurveKind kind)
        {
            var list = new List<ReferenceSetCurve>();
            if (set == null) return list;
            if (kind == ReferenceSetCurveKind.TvrSpread)
            {
                var pts = (set.TvrConsistency?.PerFrequency ?? new List<TvrSpreadPoint>())
                    .Where(p => !double.IsNaN(p.SpreadDb)).OrderBy(p => p.FrequencyHz).ToList();
                if (pts.Count > 0)
                    list.Add(new ReferenceSetCurve("TVR farkı", pts.Select(p => p.FrequencyHz).ToArray(), pts.Select(p => p.SpreadDb).ToArray()));
                return list;
            }
            foreach (var pos in set.Positions)
            {
                var pts = pos.Points
                    .Select(p => (p.FrequencyHz, V: kind == ReferenceSetCurveKind.Tvr ? p.TvrDb : p.LevelDb, p.IsValid))
                    .Where(p => p.IsValid && !double.IsNaN(p.V) && !double.IsInfinity(p.V))
                    .OrderBy(p => p.FrequencyHz).ToList();
                if (pts.Count == 0) continue;
                list.Add(new ReferenceSetCurve(PositionLabel(pos), pts.Select(p => p.FrequencyHz).ToArray(), pts.Select(p => p.V).ToArray()));
            }
            return list;
        }

        public static string PositionLabel(ReferencePosition p) =>
            double.IsNaN(p.DistanceM) ? p.Id : $"{p.Id} · {p.DistanceM.ToString("0.000", Ci)} m";

        public static string CurveTitle(ReferenceSetCurveKind kind) =>
            kind == ReferenceSetCurveKind.ReferenceLevel ? "L_ref (konum başına)"
          : kind == ReferenceSetCurveKind.Tvr ? "TVR_k = L_ref − M_ref + 20·lg d (konum başına)"
          : "Konumlar arası TVR farkı";

        public static string CurveYLabel(ReferenceSetCurveKind kind) =>
            kind == ReferenceSetCurveKind.ReferenceLevel ? "L_ref (dB re 1 µPa)"
          : kind == ReferenceSetCurveKind.Tvr ? "TVR (dB re 1 µPa/V @ 1 m)"
          : "Fark (dB)";

        /// <summary>Ayrıntı metni (çok satırlı).</summary>
        public static string Describe(ReferenceSet set, DateTime nowUtc)
        {
            if (set == null) return "";
            var sb = new StringBuilder();
            void L(string k, string? v) { if (!string.IsNullOrWhiteSpace(v)) sb.Append(k).Append(": ").Append(v).Append("\r\n"); }
            L("Kimlik", set.Id);
            L("Etiket", set.Label);
            L("Havuz", set.Pool);
            L("Durum", StatusText(set, nowUtc));
            if (set.Status == ReferenceSetStatus.Invalidated && set.InvalidatedUtc.HasValue)
                L("Geçersiz işaretlenme", set.InvalidatedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Ci));
            L("Tamamlandı", set.CompletedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Ci));
            L("Geçerlilik", $"{set.ValidityDays} gün · {set.ExpiresUtc.ToLocalTime():yyyy-MM-dd}");
            L("Referans hidrofon", set.ReferenceHydrophone.ToString());
            L("Referans kalibrasyonu", set.ReferenceCalibration?.Label);
            L("Projektör", set.Projector.ToString());
            L("Güç amfisi", set.PowerAmplifier?.Label);
            L("Filtre / Ön amfi", set.FilterPreAmplifier?.Label);
            var plan = set.SignalPlan;
            L("Sinyal planı", $"{plan.Pulses.Count} darbe · {FrequenciesText(set)} · Tx {plan.TxVp.ToString("0.###", Ci)} Vp");
            if (set.WaterTemperatureC.HasValue) L("Su sıcaklığı", set.WaterTemperatureC.Value.ToString("0.0", Ci) + " °C");
            if (set.SoundSpeedMps.HasValue) L("Ses hızı", set.SoundSpeedMps.Value.ToString("0.0", Ci) + " m/s");
            L("Operatör", set.Operator);
            L("Not", set.Notes);
            var c = set.TvrConsistency;
            if (c != null && !double.IsNaN(c.MaxSpreadDb))
                L("TVR tutarlılığı", $"en büyük fark {c.MaxSpreadDb.ToString("F2", Ci)} dB · {FormatHz(c.WorstFrequencyHz)}" +
                                    (string.IsNullOrEmpty(c.WorstPositionId) ? "" : " · " + c.WorstPositionId));
            sb.Append("\r\nKonumlar:\r\n");
            foreach (var p in set.Positions)
            {
                sb.Append("  ").Append(PositionLabel(p));
                if (p.X.HasValue || p.Y.HasValue || p.Z.HasValue)
                    sb.Append($" · ({F(p.X)}, {F(p.Y)}, {F(p.Z)})");
                sb.Append(" · ").Append(p.MeasuredUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Ci));
                if (!p.AllValid) sb.Append(" · geçersiz nokta var");
                if (!string.IsNullOrWhiteSpace(p.RunFolder)) sb.Append(" · ").Append(p.RunFolder);
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        private static string F(double? v) => v.HasValue ? v.Value.ToString("0.###", Ci) : "—";

        /// <summary>
        /// HUT serisinde kullanılacak set: <paramref name="selectedId"/> doluysa o set (kullanılabilir olmasa da döner;
        /// HUT denetimleri engeller), boşsa kullanılabilir en yeni set. Seçili set bulunamazsa hata.
        /// </summary>
        public static ReferenceSet? Resolve(ReferenceSetStore store, string? selectedId, DateTime? nowUtc = null)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (string.IsNullOrWhiteSpace(selectedId)) return store.Latest(nowUtc);
            try { return store.Load(selectedId!.Trim()); }
            catch (Exception ex) when (ex is System.IO.FileNotFoundException || ex is System.IO.DirectoryNotFoundException)
            {
                throw new InvalidOperationException(
                    $"Seçili Referans Seti bulunamadı: {selectedId} ({store.Root}). Kalibrasyon Arama ▸ Referans Setleri'nden başka bir set seçin ya da seçimi kaldırın.", ex);
            }
        }
    }
}
