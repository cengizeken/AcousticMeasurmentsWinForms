using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AcousticMeasurements.WinForms.Calibration.Logic
{
    /// <summary>
    /// Kalibrasyon tarayıcısının kalıcı durumu: kök klasör, rol başına son aktif dosya adı,
    /// kazanç rolleri için sabit kazanç modu/değeri.
    /// Mühendislik arayüzünün ayar dosyasından AYRIDIR:
    /// %AppData%\AcousticMeasurements.Production\CalibrationBrowser.{anahtar}.json.
    /// Okuma/yazma hatası sessizce yutulur (ayar dosyası uygulamayı hiçbir zaman bloklamaz).
    /// </summary>
    /// <summary>Bir rol sekmesinin grafik tercihleri.</summary>
    public sealed class RolePlotState
    {
        public string? SeriesKey { get; set; }
        public string? XUnit { get; set; }
        public string? YUnit { get; set; }
        public bool? LogX { get; set; }
        /// <summary>LogX kullanıcının seçimi mi (eski dosyalarda yok → seçeneğin varsayılanı uygulanır).</summary>
        public bool? LogXUser { get; set; }
        public bool? ShowMarkers { get; set; }
    }

    public sealed class CalibrationBrowserState
    {
        public string? RootFolder { get; set; }
        public Dictionary<string, string> SelectedFiles { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, bool> UseConstantGain { get; set; } = new Dictionary<string, bool>();
        public Dictionary<string, double> ConstantGainDb { get; set; } = new Dictionary<string, double>();

        /// <summary>Rol başına grafik tercihleri (Y serisi, birimler, log eksen, nokta işaretleri).</summary>
        public Dictionary<string, RolePlotState> Plot { get; set; } = new Dictionary<string, RolePlotState>();

        /// <summary>Son seçili rol sekmesi (CalibrationRole adı).</summary>
        public string? SelectedRole { get; set; }

        /// <summary>Rol başına "Dosya ayrıntıları" açık mı.</summary>
        public Dictionary<string, bool> DetailsExpanded { get; set; } = new Dictionary<string, bool>();

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { WriteIndented = true };

        public static string PathFor(string? key)
        {
            string safe = string.IsNullOrWhiteSpace(key) ? "default" : key!.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "AcousticMeasurements.Production",
                $"CalibrationBrowser.{safe}.json");
        }

        public static CalibrationBrowserState Load(string? key)
        {
            try
            {
                string path = PathFor(key);
                if (File.Exists(path))
                {
                    var s = JsonSerializer.Deserialize<CalibrationBrowserState>(File.ReadAllText(path), JsonOptions);
                    if (s != null)
                    {
                        s.SelectedFiles ??= new Dictionary<string, string>();
                        s.UseConstantGain ??= new Dictionary<string, bool>();
                        s.ConstantGainDb ??= new Dictionary<string, double>();
                        s.Plot ??= new Dictionary<string, RolePlotState>();
                        s.DetailsExpanded ??= new Dictionary<string, bool>();
                        return s;
                    }
                }
            }
            catch
            {
                // Bozuk ayar dosyası → varsayılan.
            }

            return new CalibrationBrowserState();
        }

        public void Save(string? key)
        {
            try
            {
                string path = PathFor(key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
            }
            catch
            {
                // Ayar yazılamazsa akış etkilenmez.
            }
        }
    }
}
