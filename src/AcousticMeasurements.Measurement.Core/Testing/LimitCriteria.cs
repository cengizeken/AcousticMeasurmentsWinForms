using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcousticMeasurements.Measurement.Testing
{
    /// <summary>
    /// Geçti/kaldı kriterleri — tasarımcının verdiği JSON (şema "AcousticMeasurements.Criteria" 1.0). Sınırlar FREKANSA BAĞLI:
    /// ya frekans–sınır noktaları (aralarında enterpolasyon) ya da anma eğrisi ± tolerans.
    /// <code>
    /// {
    ///   "schema": "AcousticMeasurements.Criteria", "schemaVersion": "1.0",
    ///   "name": "D70 RVS kabul", "version": "1.0", "author": "Tasarım", "description": "…",
    ///   "requireAllValid": true,
    ///   "requiredFrequenciesHz": [ 5000, 10000, 20000 ],
    ///   "rules": [
    ///     { "id": "RVS-1", "quantity": "RVS", "unit": "dB re 1 V/µPa",
    ///       "points": [ { "frequencyHz": 5000, "minDb": -206, "maxDb": -198 },
    ///                   { "frequencyHz": 20000, "minDb": -205, "maxDb": -197 } ] },
    ///     { "id": "RVS-2", "quantity": "RVS",
    ///       "nominal": [ { "frequencyHz": 5000, "db": -202 }, { "frequencyHz": 20000, "db": -201 } ],
    ///       "toleranceMinusDb": 3, "tolerancePlusDb": 3, "required": false }
    ///   ]
    /// }
    /// </code>
    /// Bir kural yalnız kendi frekans aralığında (ilk – son nokta) uygulanır. Aynı frekansa birden çok kural uyarsa
    /// HEPSİ sağlanmalıdır (raporda en dar sınır görünür).
    /// </summary>
    public sealed class LimitCriteria
    {
        public const string SchemaName = "AcousticMeasurements.Criteria";
        public const string CurrentVersion = "1.0";
        public const string FileExtension = ".mcriteria";

        public string Schema { get; set; } = SchemaName;
        public string SchemaVersion { get; set; } = CurrentVersion;
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";
        public DateTimeOffset? CreatedUtc { get; set; }
        public string Description { get; set; } = "";

        /// <summary>true (varsayılan): bir kuralın aralığındaki GEÇERSİZ nokta "kaldı" sayılır. false: geçersiz nokta bilgi olur.</summary>
        public bool RequireAllValid { get; set; } = true;

        /// <summary>Bu frekanslar ölçülmezse (ya da geçersizse) genel sonuç en iyi ihtimalle EKSİK olur.</summary>
        public List<double> RequiredFrequenciesHz { get; set; } = new List<double>();

        public List<LimitRule> Rules { get; set; } = new List<LimitRule>();

        /// <summary>Yüklenen dosyanın yolu ve SHA-256'sı (izlenebilirlik; JSON'a yazılmaz).</summary>
        [JsonIgnore] public string? SourceFile { get; set; }
        [JsonIgnore] public string? SourceSha256 { get; set; }

        // ── Dosya ─────────────────────────────────────────────────────────

        /// <summary>Okur ve doğrular. Hatalıysa bütün sorunlar tek <see cref="InvalidDataException"/>'da.</summary>
        public static LimitCriteria Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var c = Parse(bytes);
            c.SourceFile = path;
            c.SourceSha256 = Sha256(bytes);
            return c;
        }

        public static LimitCriteria Parse(byte[] utf8Json)
        {
            LimitCriteria? c;
            try { c = JsonSerializer.Deserialize<LimitCriteria>(utf8Json, TestJson.Options); }
            catch (JsonException ex) { throw new InvalidDataException("Kriter dosyası okunamadı: " + ex.Message, ex); }
            if (c == null) throw new InvalidDataException("Kriter dosyası boş.");
            c.Validate();
            return c;
        }

        public static LimitCriteria Parse(string json) => Parse(Encoding.UTF8.GetBytes(json ?? ""));

        /// <param name="includeNulls">true: boş alanlar da yazılır ("minDb": null) — şablonda tasarımcı neyi dolduracağını görsün.</param>
        public void Save(string path, bool includeNulls = false)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(this, includeNulls ? TestJson.WithNulls : TestJson.Options);
            File.WriteAllBytes(path, bytes);
            SourceFile = path;
            SourceSha256 = Sha256(bytes);
        }

        public string ToJson() => JsonSerializer.Serialize(this, TestJson.Options);

        /// <summary>Bütün sorunları toplar; varsa <see cref="InvalidDataException"/>.</summary>
        public void Validate()
        {
            var p = Problems();
            if (p.Count > 0) throw new InvalidDataException("Kriter dosyasında " + p.Count + " sorun:\n• " + string.Join("\n• ", p));
        }

        /// <summary>Sorun listesi (boş = geçerli).</summary>
        public List<string> Problems()
        {
            var p = new List<string>();
            if (!string.Equals(Schema, SchemaName, StringComparison.Ordinal)) p.Add($"schema \"{SchemaName}\" olmalı (\"{Schema}\").");
            if (Rules == null || Rules.Count == 0) p.Add("en az bir kural (rules) gerekli.");
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < (Rules?.Count ?? 0); i++)
            {
                var r = Rules![i];
                string tag = string.IsNullOrWhiteSpace(r.Id) ? $"{i + 1}. kural" : r.Id;
                if (string.IsNullOrWhiteSpace(r.Id)) p.Add($"{tag}: id boş.");
                else if (!ids.Add(r.Id)) p.Add($"{tag}: id tekrar ediyor.");
                if (!LimitRule.IsKnownQuantity(r.Quantity)) p.Add($"{tag}: quantity \"{r.Quantity}\" — TVR, RVS ya da * olmalı.");
                bool hasPts = r.Points != null && r.Points.Count > 0, hasNom = r.Nominal != null && r.Nominal.Count > 0;
                if (hasPts == hasNom) p.Add($"{tag}: ya \"points\" ya \"nominal\" verilmeli (yalnız biri).");
                if (hasPts)
                {
                    double last = double.NegativeInfinity;
                    foreach (var pt in r.Points!)
                    {
                        string at = $"{tag} @ {TestFormat.Khz(pt.FrequencyHz)} kHz";
                        if (!(pt.FrequencyHz > 0)) p.Add($"{at}: frequencyHz > 0 olmalı.");
                        if (pt.FrequencyHz <= last) p.Add($"{at}: frekanslar artan sırada ve tekrarsız olmalı.");
                        last = pt.FrequencyHz;
                        if (!pt.MinDb.HasValue && !pt.MaxDb.HasValue) p.Add($"{at}: minDb ya da maxDb gerekli (sınırsız nokta).");
                        if (pt.MinDb.HasValue && pt.MaxDb.HasValue && pt.MinDb > pt.MaxDb) p.Add($"{at}: minDb > maxDb.");
                    }
                }
                if (hasNom)
                {
                    double last = double.NegativeInfinity;
                    foreach (var pt in r.Nominal!)
                    {
                        string at = $"{tag} @ {TestFormat.Khz(pt.FrequencyHz)} kHz";
                        if (!(pt.FrequencyHz > 0)) p.Add($"{at}: frequencyHz > 0 olmalı.");
                        if (pt.FrequencyHz <= last) p.Add($"{at}: frekanslar artan sırada ve tekrarsız olmalı.");
                        last = pt.FrequencyHz;
                        if (double.IsNaN(pt.Db) || double.IsInfinity(pt.Db)) p.Add($"{at}: db sayı olmalı.");
                    }
                    if (!r.ToleranceMinusDb.HasValue && !r.TolerancePlusDb.HasValue) p.Add($"{tag}: toleranceMinusDb ya da tolerancePlusDb gerekli.");
                    if (r.ToleranceMinusDb < 0 || r.TolerancePlusDb < 0) p.Add($"{tag}: toleranslar ≥ 0 olmalı (alt sınır = anma − toleranceMinusDb).");
                }
                if (!string.IsNullOrWhiteSpace(r.Interpolation) && !LimitRule.IsKnownInterpolation(r.Interpolation))
                    p.Add($"{tag}: interpolation \"{r.Interpolation}\" — log ya da linear olmalı.");
            }
            foreach (var f in RequiredFrequenciesHz ?? new List<double>())
                if (!(f > 0)) p.Add("requiredFrequenciesHz: frekanslar > 0 olmalı.");
            return p;
        }

        // ── Değerlendirme ────────────────────────────────────────────────

        /// <summary>Bu ölçüm büyüklüğüne (TVR / RVS) uyan kurallar.</summary>
        public IEnumerable<LimitRule> RulesFor(string quantity) => (Rules ?? new List<LimitRule>()).Where(r => r.Matches(quantity));

        /// <summary><paramref name="frequencyHz"/>'de uygulanan en dar sınırlar (uyan kural yoksa NaN, NaN ve boş liste).</summary>
        public (double MinDb, double MaxDb, List<string> RuleIds) LimitsAt(string quantity, double frequencyHz)
        {
            double min = double.NaN, max = double.NaN;
            var ids = new List<string>();
            foreach (var r in RulesFor(quantity))
            {
                if (!r.TryLimitsAt(frequencyHz, out double lo, out double hi)) continue;
                ids.Add(r.Id);
                if (!double.IsNaN(lo)) min = double.IsNaN(min) ? lo : Math.Max(min, lo);
                if (!double.IsNaN(hi)) max = double.IsNaN(max) ? hi : Math.Min(max, hi);
            }
            return (min, max, ids);
        }

        /// <summary>Noktaları değerlendirir ve genel sonucu çıkarır.</summary>
        /// <param name="quantity">"TVR" ya da "RVS" (yerine koyma sonucu M_test de RVS'dir).</param>
        public TestEvaluation Evaluate(string quantity, IEnumerable<TestPointInput> points, string unit = "")
        {
            var ev = new TestEvaluation { Quantity = quantity ?? "", Unit = unit ?? "", CriteriaName = Name, CriteriaVersion = Version };
            var list = (points ?? Enumerable.Empty<TestPointInput>()).OrderBy(p => p.FrequencyHz).ToList();
            var applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var pt in list)
            {
                var (min, max, ids) = LimitsAt(ev.Quantity, pt.FrequencyHz);
                var r = new TestPointResult
                {
                    FrequencyHz = pt.FrequencyHz, ValueDb = pt.ValueDb, IsValid = pt.IsValid, Reason = pt.Reason, FaultSource = pt.FaultSource,
                    MinDb = min, MaxDb = max, RuleIds = ids.Count > 0 ? string.Join(", ", ids) : null
                };
                if (ids.Count > 0)
                {
                    bool valid = pt.IsValid && !double.IsNaN(pt.ValueDb) && !double.IsInfinity(pt.ValueDb);
                    if (!valid)
                    {
                        if (RequireAllValid) { r.Verdict = TestVerdict.Fail; r.Note = "geçersiz nokta" + (string.IsNullOrWhiteSpace(pt.Reason) ? "" : ": " + pt.Reason); }
                        else r.Note = "geçersiz nokta (değerlendirilmedi)";
                    }
                    else
                    {
                        foreach (var id in ids) applied.Add(id);
                        if (!double.IsNaN(min) && pt.ValueDb < min) { r.Verdict = TestVerdict.Fail; r.Note = $"alt sınırın {TestFormat.Db(min - pt.ValueDb)} dB altında"; }
                        else if (!double.IsNaN(max) && pt.ValueDb > max) { r.Verdict = TestVerdict.Fail; r.Note = $"üst sınırın {TestFormat.Db(pt.ValueDb - max)} dB üstünde"; }
                        else r.Verdict = TestVerdict.Pass;
                    }
                }
                ev.Points.Add(r);
            }

            foreach (double f in RequiredFrequenciesHz ?? new List<double>())
                if (!list.Any(p => SameFrequency(p.FrequencyHz, f) && p.IsValid && !double.IsNaN(p.ValueDb)))
                    ev.MissingFrequenciesHz.Add(f);
            foreach (var rule in RulesFor(ev.Quantity))
                if (rule.Required && !applied.Contains(rule.Id)) ev.UnmetRequiredRules.Add(rule.Id);

            if (ev.FailCount > 0) ev.Overall = TestOverall.Fail;
            else if (ev.MissingFrequenciesHz.Count > 0 || ev.UnmetRequiredRules.Count > 0) ev.Overall = TestOverall.Incomplete;
            else if (ev.PassCount > 0) ev.Overall = TestOverall.Pass;
            else ev.Overall = TestOverall.NotEvaluated;
            return ev;
        }

        /// <summary>Kriter yokken: noktalar yalnız bilgi, genel sonuç DEĞERLENDİRİLMEDİ.</summary>
        public static TestEvaluation NotEvaluated(string quantity, IEnumerable<TestPointInput> points, string unit = "")
        {
            var ev = new TestEvaluation { Quantity = quantity ?? "", Unit = unit ?? "" };
            foreach (var pt in (points ?? Enumerable.Empty<TestPointInput>()).OrderBy(p => p.FrequencyHz))
                ev.Points.Add(new TestPointResult { FrequencyHz = pt.FrequencyHz, ValueDb = pt.ValueDb, IsValid = pt.IsValid, Reason = pt.Reason, FaultSource = pt.FaultSource });
            return ev;
        }

        /// <summary>
        /// Şablon: verilen frekanslarda kural. Ölçülmüş değerler verilirse anma eğrisi = ölçülen, ± <paramref name="toleranceDb"/>;
        /// verilmezse sınırları BOŞ noktalar (tasarımcı doldurur; doldurulmadan yüklenmez).
        /// </summary>
        public static LimitCriteria CreateTemplate(string quantity, string unit, IEnumerable<double> frequenciesHz,
                                                   IEnumerable<TestPointInput>? measured = null, double toleranceDb = 3.0,
                                                   string name = "Yeni kriter seti")
        {
            var freqs = (frequenciesHz ?? Enumerable.Empty<double>()).Where(f => f > 0).Distinct().OrderBy(f => f).ToList();
            var c = new LimitCriteria
            {
                Name = name, Version = "1.0", Author = Environment.UserName, CreatedUtc = DateTimeOffset.UtcNow,
                Description = "Şablon — sınırları tasarımcı doldurur.",
                RequiredFrequenciesHz = freqs
            };
            var m = (measured ?? Enumerable.Empty<TestPointInput>()).Where(p => p.IsValid && !double.IsNaN(p.ValueDb)).ToList();
            string q = string.IsNullOrWhiteSpace(quantity) ? "RVS" : quantity.ToUpperInvariant();
            if (m.Count > 0)
            {
                c.Rules.Add(new LimitRule
                {
                    Id = q + "-1", Quantity = q, Unit = unit, Description = $"Anma = ölçülen eğri, ± {toleranceDb:0.##} dB",
                    Nominal = m.OrderBy(p => p.FrequencyHz).GroupBy(p => Math.Round(p.FrequencyHz, 3))
                               .Select(g => new NominalPoint { FrequencyHz = g.Key, Db = Math.Round(g.Average(p => p.ValueDb), 2) }).ToList(),
                    ToleranceMinusDb = toleranceDb, TolerancePlusDb = toleranceDb
                });
            }
            else
            {
                c.Rules.Add(new LimitRule
                {
                    Id = q + "-1", Quantity = q, Unit = unit, Description = "minDb / maxDb doldurun",
                    Points = freqs.Select(f => new LimitPoint { FrequencyHz = f }).ToList()
                });
            }
            return c;
        }

        internal static bool SameFrequency(double a, double b) => Math.Abs(a - b) <= Math.Max(1.0, Math.Abs(b) * 1e-3);

        internal static string Sha256(byte[] data)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(data).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        public override string ToString() =>
            $"{(string.IsNullOrWhiteSpace(Name) ? "(adsız)" : Name)}{(string.IsNullOrWhiteSpace(Version) ? "" : " v" + Version)} · {Rules?.Count ?? 0} kural";
    }

    /// <summary>Tek kural: bir ölçüm büyüklüğü için frekansa bağlı sınır.</summary>
    public sealed class LimitRule
    {
        public string Id { get; set; } = "";

        /// <summary>"TVR", "RVS" ya da "*" (ikisi).</summary>
        public string Quantity { get; set; } = "RVS";

        public string? Unit { get; set; }
        public string? Description { get; set; }

        /// <summary>true (varsayılan): aralığında hiç geçerli ölçüm yoksa genel sonuç EKSİK.</summary>
        public bool Required { get; set; } = true;

        /// <summary>"log" (varsayılan; logaritmik frekans ekseninde doğrusal) ya da "linear".</summary>
        public string? Interpolation { get; set; }

        /// <summary>Frekans–sınır noktaları (yalnız biri: <see cref="Points"/> ya da <see cref="Nominal"/>).</summary>
        public List<LimitPoint>? Points { get; set; }

        /// <summary>Anma eğrisi; sınır = anma − <see cref="ToleranceMinusDb"/> … anma + <see cref="TolerancePlusDb"/>.</summary>
        public List<NominalPoint>? Nominal { get; set; }
        public double? ToleranceMinusDb { get; set; }
        public double? TolerancePlusDb { get; set; }

        public static bool IsKnownQuantity(string? q) =>
            string.Equals(q, "TVR", StringComparison.OrdinalIgnoreCase) || string.Equals(q, "RVS", StringComparison.OrdinalIgnoreCase) || q == "*";

        public static bool IsKnownInterpolation(string? s) =>
            string.Equals(s, "log", StringComparison.OrdinalIgnoreCase) || string.Equals(s, "linear", StringComparison.OrdinalIgnoreCase);

        public bool Matches(string? quantity) => Quantity == "*" || string.Equals(Quantity, quantity, StringComparison.OrdinalIgnoreCase);

        private bool Log => !string.Equals(Interpolation, "linear", StringComparison.OrdinalIgnoreCase);

        /// <summary>Kuralın frekans aralığı (ilk – son nokta).</summary>
        [JsonIgnore]
        public (double MinHz, double MaxHz) Range
        {
            get
            {
                var fs = Points != null && Points.Count > 0 ? Points.Select(p => p.FrequencyHz) : (Nominal ?? new List<NominalPoint>()).Select(p => p.FrequencyHz);
                var l = fs.ToList();
                return l.Count == 0 ? (double.NaN, double.NaN) : (l.Min(), l.Max());
            }
        }

        /// <summary>Frekansta sınırlar; aralık dışıysa false. Bir yönde sınır yoksa o değer NaN.</summary>
        public bool TryLimitsAt(double f, out double minDb, out double maxDb)
        {
            minDb = maxDb = double.NaN;
            if (!(f > 0)) return false;
            if (Points != null && Points.Count > 0)
            {
                if (!Bracket(Points.Select(p => p.FrequencyHz).ToList(), f, out int i, out int j, out double t)) return false;
                minDb = Lerp(Points[i].MinDb, Points[j].MinDb, t);
                maxDb = Lerp(Points[i].MaxDb, Points[j].MaxDb, t);
                return true;
            }
            if (Nominal != null && Nominal.Count > 0)
            {
                if (!Bracket(Nominal.Select(p => p.FrequencyHz).ToList(), f, out int i, out int j, out double t)) return false;
                double nom = Nominal[i].Db + (Nominal[j].Db - Nominal[i].Db) * t;
                minDb = ToleranceMinusDb.HasValue ? nom - ToleranceMinusDb.Value : double.NaN;
                maxDb = TolerancePlusDb.HasValue ? nom + TolerancePlusDb.Value : double.NaN;
                return true;
            }
            return false;
        }

        private bool Bracket(List<double> fs, double f, out int i, out int j, out double t)
        {
            i = j = 0; t = 0;
            if (fs.Count == 0) return false;
            if (fs.Count == 1)
            {
                if (!LimitCriteria.SameFrequency(f, fs[0])) return false;
                return true;
            }
            if (f < fs[0] && !LimitCriteria.SameFrequency(f, fs[0])) return false;
            if (f > fs[fs.Count - 1] && !LimitCriteria.SameFrequency(f, fs[fs.Count - 1])) return false;
            if (f <= fs[0]) { i = j = 0; return true; }
            if (f >= fs[fs.Count - 1]) { i = j = fs.Count - 1; return true; }
            for (int k = 0; k < fs.Count - 1; k++)
            {
                if (f >= fs[k] && f <= fs[k + 1])
                {
                    i = k; j = k + 1;
                    t = Log ? (Math.Log(f) - Math.Log(fs[k])) / (Math.Log(fs[k + 1]) - Math.Log(fs[k])) : (f - fs[k]) / (fs[k + 1] - fs[k]);
                    return true;
                }
            }
            return false;
        }

        /// <summary>İki uçta da sınır varsa enterpolasyon; yalnız birinde varsa o uç ancak tam o frekansta (t=0/1) geçerli.</summary>
        private static double Lerp(double? a, double? b, double t)
        {
            if (a.HasValue && b.HasValue) return a.Value + (b.Value - a.Value) * t;
            if (a.HasValue && t <= 1e-12) return a.Value;
            if (b.HasValue && t >= 1 - 1e-12) return b.Value;
            return double.NaN;
        }
    }

    /// <summary>Frekans–sınır noktası (dB; biri boş olabilir).</summary>
    public sealed class LimitPoint
    {
        public double FrequencyHz { get; set; }
        public double? MinDb { get; set; }
        public double? MaxDb { get; set; }
    }

    /// <summary>Anma eğrisi noktası.</summary>
    public sealed class NominalPoint
    {
        public double FrequencyHz { get; set; }
        public double Db { get; set; }
    }
}
