using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AcousticMeasurements.Measurement.ReferenceSets
{
    /// <summary>Denetim sonucunun ağırlığı.</summary>
    public enum ReferenceSetSeverity
    {
        /// <summary>Bilgi.</summary>
        Info,
        /// <summary>Uyarı: işlem sürer, sonuçta görünür.</summary>
        Warning,
        /// <summary>Engel: işlem yapılmaz.</summary>
        Block
    }

    /// <summary>Bir denetim kalemi.</summary>
    public sealed class ReferenceSetIssue
    {
        public ReferenceSetIssue(string code, ReferenceSetSeverity severity, string title, string message)
        {
            Code = code; Severity = severity; Title = title; Message = message;
        }

        /// <summary>Kalıcı kod (ör. "RS_EXPIRED"); kodla karşılaştırma yapın, metinle değil.</summary>
        public string Code { get; }
        public ReferenceSetSeverity Severity { get; }
        public string Title { get; }
        public string Message { get; }

        public override string ToString() => $"[{Severity}] {Title}: {Message}";
    }

    /// <summary>Engel içeren bir işlem denendiğinde atılır; kalemler <see cref="Issues"/>'ta.</summary>
    public sealed class ReferenceSetException : InvalidOperationException
    {
        public ReferenceSetException(string message, IReadOnlyList<ReferenceSetIssue> issues)
            : base(message + Environment.NewLine + string.Join(Environment.NewLine,
                   issues.Where(i => i.Severity == ReferenceSetSeverity.Block).Select(i => "• " + i.Title + ": " + i.Message)))
        {
            Issues = issues;
        }

        public IReadOnlyList<ReferenceSetIssue> Issues { get; }
    }

    /// <summary>Bir referans ölçümünün bir frekanstaki sonucu (koşu satırından).</summary>
    public sealed class ReferencePointInput
    {
        public ReferencePointInput(double frequencyHz, double levelDb, bool isValid, string? reason = null)
        {
            FrequencyHz = frequencyHz; LevelDb = levelDb; IsValid = isValid; Reason = reason ?? "";
        }

        public double FrequencyHz { get; }
        /// <summary>L_ref (dB), koşu satırının LevelDb'si.</summary>
        public double LevelDb { get; }
        public bool IsValid { get; }
        public string Reason { get; }
    }

    /// <summary>Set oluşturulurken sabit kalan bilgiler.</summary>
    public sealed class ReferenceSetStart
    {
        public string Label { get; set; } = "";
        public DeviceIdentity ReferenceHydrophone { get; set; } = new DeviceIdentity();
        public CalibrationFingerprint ReferenceCalibration { get; set; } = new CalibrationFingerprint();
        public DeviceIdentity Projector { get; set; } = new DeviceIdentity();
        public CalibrationFingerprint? PowerAmplifier { get; set; }
        public CalibrationFingerprint? FilterPreAmplifier { get; set; }
        public SignalPlanFingerprint SignalPlan { get; set; } = new SignalPlanFingerprint();
        public double? WaterTemperatureC { get; set; }
        public double? SoundSpeedMps { get; set; }
        public string? Operator { get; set; }
        public string? Notes { get; set; }
        /// <summary>Ölçümün yapıldığı havuz (ör. "Havuz-1"); boş = belirtilmedi.</summary>
        public string? Pool { get; set; }
        public int ValidityDays { get; set; } = 365;
    }

    /// <summary>
    /// Referans Setini konum konum kurar (Y1 "Start Reference Calibration" serisi).
    ///
    ///  • <see cref="AddOrReplace"/>: bir konumun referans ölçümünü ekler; aynı konum yeniden verilirse eskisinin YERİNE geçer
    ///    (Y1 geçersiz çıkan konumu yeniden ölçer).
    ///  • <see cref="Check"/>: tamamlanabilir mi (engeller: konum yok, geçersiz frekans, planda olup ölçülmemiş frekans).
    ///  • <see cref="Complete"/>: engel yoksa seti üretir (TVR tutarlılığıyla); varsa <see cref="ReferenceSetException"/>.
    ///
    /// Her konum için TVR_k(f) = L_ref − M_ref + 20·lg d hesaplanır (yalnız gösterim ve denetim; yerine koyma L farkıyla yapılır).
    /// </summary>
    public sealed class ReferenceSetBuilder
    {
        private readonly ReferenceSetStart _start;
        private readonly Func<double, double> _mRefDb;
        private readonly List<ReferencePosition> _positions = new List<ReferencePosition>();
        private readonly DateTime _createdUtc;

        /// <param name="start">Setin sabit bilgileri.</param>
        /// <param name="referenceSensitivityDb">Referans hidrofonun kalibrasyonu: frekans (Hz) → M_ref (dB re 1 V/µPa).</param>
        /// <param name="createdUtc">Başlangıç anı (test için); null = şimdi.</param>
        public ReferenceSetBuilder(ReferenceSetStart start, Func<double, double> referenceSensitivityDb, DateTime? createdUtc = null)
        {
            _start = start ?? throw new ArgumentNullException(nameof(start));
            _mRefDb = referenceSensitivityDb ?? throw new ArgumentNullException(nameof(referenceSensitivityDb));
            _createdUtc = createdUtc ?? DateTime.UtcNow;
            if (_start.SignalPlan == null || _start.SignalPlan.Pulses.Count == 0)
                throw new ArgumentException("Sinyal planı boş.", nameof(start));
        }

        /// <summary>Frekans eşleştirme toleransı (Hz).</summary>
        public double FrequencyToleranceHz { get; set; } = 0.5;

        public IReadOnlyList<ReferencePosition> Positions => _positions;

        /// <summary>Bir konumun referans ölçümünü ekler ya da (aynı kimlik) yerine koyar.</summary>
        public ReferencePosition AddOrReplace(string positionId, double distanceM, string runFolder,
                                              IEnumerable<ReferencePointInput> points,
                                              double? x = null, double? y = null, double? z = null, DateTime? measuredUtc = null)
        {
            if (string.IsNullOrWhiteSpace(positionId)) throw new ArgumentException("Konum kimliği boş.", nameof(positionId));
            if (!(distanceM > 0) || double.IsInfinity(distanceM)) throw new ArgumentOutOfRangeException(nameof(distanceM), "Mesafe > 0 olmalı.");
            var list = (points ?? throw new ArgumentNullException(nameof(points))).ToList();
            if (list.Count == 0) throw new ArgumentException("Konumda sonuç yok.", nameof(points));

            var pos = new ReferencePosition
            {
                Id = positionId.Trim(),
                DistanceM = distanceM,
                X = x, Y = y, Z = z,
                RunFolder = runFolder ?? "",
                MeasuredUtc = measuredUtc ?? DateTime.UtcNow
            };
            double spreading = 20 * Math.Log10(distanceM);
            foreach (var p in list.OrderBy(p => p.FrequencyHz))
            {
                double m = SafeM(p.FrequencyHz);
                bool ok = p.IsValid && !double.IsNaN(p.LevelDb) && !double.IsNaN(m);
                pos.Points.Add(new ReferencePoint
                {
                    FrequencyHz = p.FrequencyHz,
                    LevelDb = p.LevelDb,
                    ReferenceSensitivityDb = m,
                    TvrDb = ok ? p.LevelDb - m + spreading : double.NaN,
                    IsValid = ok,
                    Reason = ok ? "" : (!string.IsNullOrEmpty(p.Reason) ? p.Reason
                                        : double.IsNaN(m) ? "Referans hidrofon kalibrasyonunda bu frekans yok." : "Geçersiz ölçüm.")
                });
            }

            int i = _positions.FindIndex(q => ReferencePosition.NormId(q.Id) == ReferencePosition.NormId(pos.Id));
            if (i >= 0) _positions[i] = pos; else _positions.Add(pos);
            return pos;
        }

        /// <summary>Konumu çıkarır.</summary>
        public bool Remove(string positionId) =>
            _positions.RemoveAll(q => ReferencePosition.NormId(q.Id) == ReferencePosition.NormId(positionId)) > 0;

        /// <summary>Tamamlanabilir mi: engel ve uyarılar.</summary>
        public IReadOnlyList<ReferenceSetIssue> Check()
        {
            var issues = new List<ReferenceSetIssue>();
            if (_positions.Count == 0)
            {
                issues.Add(new ReferenceSetIssue("RS_NO_POSITION", ReferenceSetSeverity.Block, "Konum yok", "Sette hiç referans ölçümü yok."));
                return issues;
            }
            var planF = _start.SignalPlan.Pulses.Select(p => p.FrequencyHz).Distinct().ToList();
            foreach (var pos in _positions)
            {
                var bad = pos.Points.Where(p => !p.IsValid).ToList();
                if (bad.Count > 0)
                    issues.Add(new ReferenceSetIssue("RS_POSITION_INVALID", ReferenceSetSeverity.Block, "Konum " + pos.Id,
                        "Geçersiz frekans: " + string.Join(", ", bad.Select(p => Hz(p.FrequencyHz) + (p.Reason.Length > 0 ? " (" + p.Reason + ")" : ""))) +
                        ". Konumu yeniden ölçün."));
                var missing = planF.Where(f => pos.PointAt(f, FrequencyToleranceHz) == null).ToList();
                if (missing.Count > 0)
                    issues.Add(new ReferenceSetIssue("RS_POSITION_MISSING_FREQ", ReferenceSetSeverity.Block, "Konum " + pos.Id,
                        "Planda olup ölçülmemiş frekans: " + string.Join(", ", missing.Select(Hz)) + "."));
            }
            foreach (var g in _positions.GroupBy(p => Math.Round(p.DistanceM, 4)).Where(g => g.Count() > 1))
                issues.Add(new ReferenceSetIssue("RS_SAME_DISTANCE", ReferenceSetSeverity.Warning, "Aynı mesafe",
                    string.Join(", ", g.Select(p => p.Id)) + " konumlarının d'si aynı (" + g.Key.ToString("0.####", CultureInfo.InvariantCulture) + " m)."));
            var c = ComputeConsistency(_positions);
            if (c != null && c.PerFrequency.Count > 0)
                issues.Add(new ReferenceSetIssue("RS_TVR_CONSISTENCY", ReferenceSetSeverity.Info, "Konumlar arası TVR tutarlılığı",
                    string.Format(CultureInfo.InvariantCulture, "en büyük fark {0:0.00} dB ({1}, en uzak konum {2}).",
                                  c.MaxSpreadDb, Hz(c.WorstFrequencyHz), c.WorstPositionId)));
            return issues;
        }

        /// <summary>Seti üretir. Engel varsa <see cref="ReferenceSetException"/>.</summary>
        /// <param name="completedUtc">Tamamlanma anı (test için); null = şimdi.</param>
        public ReferenceSet Complete(DateTime? completedUtc = null)
        {
            var issues = Check();
            if (issues.Any(i => i.Severity == ReferenceSetSeverity.Block))
                throw new ReferenceSetException("Referans Seti tamamlanamaz.", issues);

            var done = completedUtc ?? DateTime.UtcNow;
            return new ReferenceSet
            {
                Id = ReferenceSetStore.MakeId(_start.ReferenceHydrophone, _start.Projector, done),
                Label = _start.Label,
                CreatedUtc = _createdUtc,
                CompletedUtc = done,
                ValidityDays = _start.ValidityDays,
                ReferenceHydrophone = _start.ReferenceHydrophone,
                ReferenceCalibration = _start.ReferenceCalibration,
                Projector = _start.Projector,
                PowerAmplifier = _start.PowerAmplifier,
                FilterPreAmplifier = _start.FilterPreAmplifier,
                SignalPlan = _start.SignalPlan,
                WaterTemperatureC = _start.WaterTemperatureC,
                SoundSpeedMps = _start.SoundSpeedMps,
                Operator = _start.Operator,
                Notes = _start.Notes,
                Pool = string.IsNullOrWhiteSpace(_start.Pool) ? null : _start.Pool!.Trim(),
                Positions = _positions.OrderBy(p => p.DistanceM).ToList(),
                TvrConsistency = ComputeConsistency(_positions)
            };
        }

        /// <summary>Konumlar arası TVR farkı (frekans başına en büyük − en küçük).</summary>
        public static TvrConsistency? ComputeConsistency(IReadOnlyList<ReferencePosition> positions, double toleranceHz = 0.5)
        {
            if (positions.Count < 2) return null;
            var freqs = positions.SelectMany(p => p.Points).Where(p => p.IsValid).Select(p => p.FrequencyHz)
                                 .OrderBy(f => f).Aggregate(new List<double>(), (l, f) => { if (l.Count == 0 || f - l[^1] > toleranceHz) l.Add(f); return l; });
            var c = new TvrConsistency();
            double worst = -1;
            foreach (var f in freqs)
            {
                var vals = positions.Select(p => (p.Id, pt: p.PointAt(f, toleranceHz)))
                                    .Where(v => v.pt != null && v.pt.IsValid && !double.IsNaN(v.pt.TvrDb))
                                    .Select(v => (v.Id, tvr: v.pt!.TvrDb)).ToList();
                if (vals.Count < 2) continue;
                double mean = vals.Average(v => v.tvr);
                double spread = vals.Max(v => v.tvr) - vals.Min(v => v.tvr);
                c.PerFrequency.Add(new TvrSpreadPoint { FrequencyHz = f, SpreadDb = spread, MeanTvrDb = mean });
                if (spread > worst)
                {
                    worst = spread;
                    c.MaxSpreadDb = spread;
                    c.WorstFrequencyHz = f;
                    c.WorstPositionId = vals.OrderByDescending(v => Math.Abs(v.tvr - mean)).First().Id;
                }
            }
            return c.PerFrequency.Count > 0 ? c : null;
        }

        private double SafeM(double f)
        {
            try { return _mRefDb(f); } catch { return double.NaN; }
        }

        internal static string Hz(double f) =>
            f >= 1000 ? (f / 1000).ToString("0.###", CultureInfo.InvariantCulture) + " kHz" : f.ToString("0.#", CultureInfo.InvariantCulture) + " Hz";
    }
}
