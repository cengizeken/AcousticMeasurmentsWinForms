using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AcousticMeasurements.Measurement.ReferenceSets;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// hut-series.json okuyucu (<see cref="HutSeries"/> yazar). Şema "AcousticMeasurements.HutSeries" v1, camelCase,
    /// NaN "NaN" olarak. Yollar &lt;RunRoot&gt;'a göre göreli saklanır; okurken &lt;seri klasörü&gt;\..\.. kök kabul edilir.
    /// </summary>
    internal static class HutSeriesFile
    {
        public const string FileName = "hut-series.json";
        public const string SchemaName = "AcousticMeasurements.HutSeries";

        public static HutSeriesResult Load(string fileOrFolder, string? runRootFallback = null)
        {
            if (string.IsNullOrWhiteSpace(fileOrFolder)) throw new ArgumentException("Dosya ya da klasör gerekli.", nameof(fileOrFolder));
            string file = Directory.Exists(fileOrFolder) ? Path.Combine(fileOrFolder, FileName) : fileOrFolder;
            if (!File.Exists(file)) throw new FileNotFoundException("HUT serisi özeti bulunamadı: " + file, file);

            var doc = JsonSerializer.Deserialize<Doc>(File.ReadAllText(file), ReferenceSetJson.Options)
                      ?? throw new InvalidDataException("hut-series.json boş: " + file);
            if (!string.IsNullOrEmpty(doc.Schema) && doc.Schema != SchemaName)
                throw new InvalidDataException($"Bu dosya bir HUT serisi özeti değil ({doc.Schema}): {file}");

            string folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
            // Göreli yolların kökü: dosyadaki runFoldersBase (seri klasörüne göre); eski dosyalarda <RunRoot>\HutSeries\HUT_… varsayımı.
            string legacy = Directory.GetParent(folder)?.Parent?.FullName ?? folder;
            string root = ReferenceSetStore.ResolveRunFoldersBase(folder, doc.RunFoldersBase, runRootFallback ?? legacy);
            string? Abs(string? p) => string.IsNullOrWhiteSpace(p) ? p : Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(root, p!));

            var r = new HutSeriesResult
            {
                SeriesId = doc.SeriesId ?? "",
                Status = doc.Status ?? "",
                StartedUtc = doc.StartedUtc,
                FinishedUtc = doc.FinishedUtc,
                ReferenceSetId = doc.ReferenceSet?.Id ?? "",
                ReferenceSetLabel = doc.ReferenceSet?.Label ?? "",
                ReferenceHydrophone = doc.ReferenceSet?.ReferenceHydrophone ?? "",
                Projector = doc.ReferenceSet?.Projector ?? "",
                HutLabel = doc.Hut?.Label ?? "",
                Repeat = doc.Hut?.Repeat ?? 0,
                HutGainDb = doc.Hut?.GainDb ?? 0,
                Pool = doc.Pool ?? "",
                Folder = folder,
                SummaryFile = Path.GetFullPath(file)
            };
            foreach (var p in (doc.Positions ?? new List<PositionDoc>()).OrderBy(p => p.DistanceM))
            {
                var pr = new SeriesPositionResult
                {
                    PositionId = p.PositionId ?? "",
                    DistanceM = p.DistanceM,
                    RunFolder = Abs(p.RunFolder) ?? "",
                    ReferenceRunFolder = Abs(p.ReferenceRunFolder),
                    CalibrationFile = Abs(p.CalibrationFile),
                    Unit = "M_test, dB re 1 V/µPa"
                };
                foreach (var q in p.Points ?? new List<PointDoc>())
                    pr.Points.Add(new SeriesPoint { FrequencyHz = q.FrequencyHz, ValueDb = q.MTestDb, IsValid = q.IsValid, Reason = q.Reason ?? "" });
                if (p.Warnings != null) pr.Warnings.AddRange(p.Warnings);
                pr.Overall = ParseOverall(p.Test?.Overall);
                pr.TestResultFile = Abs(p.Test?.TestResultFile);
                r.Positions.Add(pr);
            }
            if (doc.Summary != null) r.Summary.AddRange(doc.Summary);
            r.CriteriaName = doc.Test?.Criteria;
            r.Overall = ParseOverall(doc.Test?.Overall);
            r.MeanOverall = ParseOverall(doc.Test?.MeanOverall);
            foreach (var i in doc.StartCheck ?? new List<IssueDoc>())
                if (string.Equals(i.Severity, "Warning", StringComparison.OrdinalIgnoreCase))
                    r.Warnings.Add(i.Title + ": " + i.Message);
            return r;
        }

        public static IReadOnlyList<HutSeriesEntry> List(string? runRoot) =>
            ListFolder(Path.Combine(MeasurementRunStore.ResolveRoot(runRoot), "HutSeries"), MeasurementRunStore.ResolveRoot(runRoot));

        public static IReadOnlyList<HutSeriesEntry> ListFolder(string dir, string? runRootFallback = null)
        {
            var list = new List<HutSeriesEntry>();
            if (!Directory.Exists(dir)) return list;
            foreach (var d in Directory.EnumerateDirectories(dir))
            {
                if (!File.Exists(Path.Combine(d, FileName))) continue;
                var e = new HutSeriesEntry { Folder = d };
                try { e.Result = Load(d, runRootFallback); }
                catch (Exception ex) { e.Error = ex.Message; }
                list.Add(e);
            }
            return list.OrderByDescending(e => e.Result?.StartedUtc ?? DateTime.MinValue).ToList();
        }

        // ── Dosya şeması (HutSeries.WriteSummary ile aynı) ──
        private sealed class Doc
        {
            public string? Schema { get; set; }
            public int SchemaVersion { get; set; }
            public string? SeriesId { get; set; }
            public string? RunFoldersBase { get; set; }
            public string? Pool { get; set; }
            public string? Status { get; set; }
            public DateTime StartedUtc { get; set; }
            public DateTime FinishedUtc { get; set; }
            public RefDoc? ReferenceSet { get; set; }
            public HutDoc? Hut { get; set; }
            public List<IssueDoc>? StartCheck { get; set; }
            public List<PositionDoc>? Positions { get; set; }
            public List<HutFrequencySummary>? Summary { get; set; }
            public SeriesTestDoc? Test { get; set; }
        }

        private sealed class SeriesTestDoc
        {
            public string? Criteria { get; set; }
            public string? Overall { get; set; }
            public string? MeanOverall { get; set; }
        }

        private sealed class PositionTestDoc
        {
            public string? Overall { get; set; }
            public string? TestResultFile { get; set; }
        }

        private static TestOverall ParseOverall(string? s) =>
            Enum.TryParse(s, true, out TestOverall o) ? o : TestOverall.NotEvaluated;

        private sealed class RefDoc
        {
            public string? Id { get; set; }
            public string? Label { get; set; }
            public DateTime CompletedUtc { get; set; }
            public string? ReferenceHydrophone { get; set; }
            public string? Projector { get; set; }
        }

        private sealed class HutDoc
        {
            public string? Label { get; set; }
            public int Repeat { get; set; }
            public double GainDb { get; set; }
            public string? PartNumber { get; set; }
            public string? Operator { get; set; }
        }

        private sealed class IssueDoc
        {
            public string? Code { get; set; }
            public string? Severity { get; set; }
            public string? Title { get; set; }
            public string? Message { get; set; }
        }

        private sealed class PositionDoc
        {
            public string? PositionId { get; set; }
            public double DistanceM { get; set; }
            public string? RunFolder { get; set; }
            public string? ReferenceRunFolder { get; set; }
            public string? CalibrationFile { get; set; }
            public List<PointDoc>? Points { get; set; }
            public List<string>? Warnings { get; set; }
            public PositionTestDoc? Test { get; set; }
        }

        private sealed class PointDoc
        {
            public double FrequencyHz { get; set; }
            public double MTestDb { get; set; } = double.NaN;
            public bool IsValid { get; set; }
            public string? Reason { get; set; }
        }
    }
}
