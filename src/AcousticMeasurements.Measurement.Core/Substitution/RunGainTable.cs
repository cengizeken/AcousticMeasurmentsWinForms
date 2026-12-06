using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.Measurement.Substitution
{
    /// <summary>Koşuda bir frekansta kullanılan kazançlar (manifest "Segments").</summary>
    public sealed class RunGainRow
    {
        public double FrequencyHz { get; init; }

        /// <summary>Güç amfisi kazancı (dB) — manifest "PowerAmpliferGain".</summary>
        public double PowerAmplifierGainDb { get; init; } = double.NaN;

        /// <summary>RX zinciri kazancı (dB): Filtre / Ön Amfi ya da sayısal sensör giriş kazancı — manifest "FilterPreamplifierGain".</summary>
        public double RxChainGainDb { get; init; } = double.NaN;
    }

    /// <summary>
    /// Koşunun frekans başına KULLANILAN kazançları (manifest.json "Segments"). Bu reponun yazıcısı segmentlere gerçekte
    /// uygulanan PA ve RX zinciri kazancını yazar; C:\Repos DAQ koşularında da aynı alanlar vardır.
    /// </summary>
    public sealed class RunGainTable
    {
        private RunGainTable(string folder, List<RunGainRow> rows, string chain)
        {
            Folder = folder; Rows = rows; AcquisitionChain = chain;
        }

        public string Folder { get; }
        public string AcquisitionChain { get; }
        public IReadOnlyList<RunGainRow> Rows { get; }

        /// <summary>Okur; manifest yok / bozuk → null.</summary>
        public static RunGainTable? TryRead(string runFolder)
        {
            try
            {
                string p = Path.Combine(runFolder, MeasurementRunStore.ManifestFile);
                if (!File.Exists(p)) return null;
                using var doc = JsonDocument.Parse(File.ReadAllText(p), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                var r = doc.RootElement;
                string chain = r.TryGetProperty("AcquisitionChain", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : "";
                var rows = new List<RunGainRow>();
                if (r.TryGetProperty("Segments", out var segs) && segs.ValueKind == JsonValueKind.Array)
                    foreach (var s in segs.EnumerateArray())
                    {
                        double f = Num(s, "FrequencyHz") ?? Num(s, "Frequency") ?? double.NaN;
                        if (!(f > 0)) continue;
                        rows.Add(new RunGainRow
                        {
                            FrequencyHz = f,
                            PowerAmplifierGainDb = Num(s, "PowerAmpliferGain") ?? Num(s, "PowerAmplifierGain") ?? double.NaN,
                            RxChainGainDb = Num(s, "FilterPreamplifierGain") ?? Num(s, "FilterPreAmplifierGain") ?? double.NaN
                        });
                    }
                return new RunGainTable(runFolder, rows, chain);
            }
            catch (Exception) { return null; }
        }

        /// <summary>Frekansa en yakın satır (göreli %0,1 / 1 Hz toleransla); yoksa null.</summary>
        public RunGainRow? Find(double frequencyHz)
        {
            double tol = Math.Max(1.0, Math.Abs(frequencyHz) * 1e-3);
            return Rows.Where(r => Math.Abs(r.FrequencyHz - frequencyHz) <= tol)
                       .OrderBy(r => Math.Abs(r.FrequencyHz - frequencyHz)).FirstOrDefault();
        }

        private static double? Num(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out var v)) return null;
            if (v.ValueKind == JsonValueKind.Number) return v.GetDouble();
            if (v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            return null;
        }
    }
}
