using System;
using System.IO;
using System.Text.Json;
using AcousticMeasurements.SignalChain.Propagation;

namespace AcousticMeasurements.WinForms.RvsTxVp.Logic
{
    /// <summary>
    /// RVS Tx Vp zincir parametrelerinin kalıcı durumu.
    /// Mühendislik arayüzünün RvsTxCalc.json dosyasından AYRIDIR:
    /// %AppData%\AcousticMeasurements.Production\RvsTxVp.{anahtar}.json. Hata sessizce yutulur.
    /// Filtre sınırları metin olarak tutulur ("" = ∞), C:\Repos ile aynı.
    /// </summary>
    public sealed class RvsTxState
    {
        public double TargetVrxVp { get; set; } = 1.5;
        public double DistanceM { get; set; } = 1.0;
        public double TemperatureC { get; set; } = 20.0;
        public double DepthM { get; set; } = 1.0;
        public int SelectedSpreadingIndex { get; set; }
        public double DaqOutVp { get; set; } = 2.0;
        public double DaqInVp { get; set; } = 10.0;
        public double PaMaxOutVp { get; set; } = 200.0;
        public string FilterMaxInText { get; set; } = "";
        public string FilterMaxOutText { get; set; } = "";
        public int FrequencySourceIndex { get; set; }

        // ── Görünüm seçimleri (kullanıcının açıp kapattıkları; null = tasarım değeri) ──
        public bool? SettingsCollapsed { get; set; }
        public bool? TraceExpanded { get; set; }
        public bool? ReportExpanded { get; set; }

        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { WriteIndented = true };

        public static string PathFor(string? key)
        {
            string safe = string.IsNullOrWhiteSpace(key) ? "default" : key!.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "AcousticMeasurements.Production", $"RvsTxVp.{safe}.json");
        }

        /// <summary>Kayıt yoksa / bozuksa null.</summary>
        public static RvsTxState? Load(string? key)
        {
            try
            {
                string path = PathFor(key);
                if (File.Exists(path))
                    return JsonSerializer.Deserialize<RvsTxState>(File.ReadAllText(path), Opt);
            }
            catch { }
            return null;
        }

        public void Save(string? key)
        {
            try
            {
                string path = PathFor(key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(this, Opt));
            }
            catch { }
        }

        public static RvsTxState From(RvsTxCalculator c) => new RvsTxState
        {
            TargetVrxVp = c.TargetVrxVp,
            DistanceM = c.DistanceM,
            TemperatureC = c.TemperatureC,
            DepthM = c.DepthM,
            SelectedSpreadingIndex = c.Spreading == SpreadingType.Cylindrical ? 1 : 0,
            DaqOutVp = c.DaqOutVp,
            DaqInVp = c.DaqInVp,
            PaMaxOutVp = c.PaMaxOutVp,
            FilterMaxInText = RvsTxCalculator.FormatLimit(c.FilterMaxInVp),
            FilterMaxOutText = RvsTxCalculator.FormatLimit(c.FilterMaxOutVp),
            FrequencySourceIndex = (int)c.FrequencySource
        };

        /// <summary>C:\Repos LoadSettings ile aynı koruma kuralları (geçersiz değer varsayılanı bozmaz).</summary>
        public void ApplyTo(RvsTxCalculator c)
        {
            if (TargetVrxVp > 0) c.TargetVrxVp = TargetVrxVp;
            if (DistanceM > 0) c.DistanceM = DistanceM;
            c.TemperatureC = TemperatureC;
            if (DepthM >= 0) c.DepthM = DepthM;
            c.Spreading = SelectedSpreadingIndex == 1 ? SpreadingType.Cylindrical : SpreadingType.Spherical;
            if (DaqOutVp > 0) c.DaqOutVp = DaqOutVp;
            if (DaqInVp > 0) c.DaqInVp = DaqInVp;
            if (PaMaxOutVp > 0) c.PaMaxOutVp = PaMaxOutVp;
            c.FilterMaxInVp = RvsTxCalculator.ParseLimit(FilterMaxInText);
            c.FilterMaxOutVp = RvsTxCalculator.ParseLimit(FilterMaxOutText);
            c.FrequencySource = FrequencySourceIndex == 1 ? RvsTxFrequencySource.CommonBandSweep : RvsTxFrequencySource.SignalPlanSegments;
        }
    }
}
