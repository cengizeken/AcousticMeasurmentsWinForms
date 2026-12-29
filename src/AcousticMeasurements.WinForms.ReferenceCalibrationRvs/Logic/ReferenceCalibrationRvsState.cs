using System;
using System.IO;
using System.Text.Json;
using AcousticMeasurements.Measurement;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// Birleşik kontrolün kalıcı durumu (yöntem, adım, seçili sekme).
    /// %AppData%\AcousticMeasurements.Production\ReferenceCalibrationRvs.{anahtar}.json. Hata sessizce yutulur.
    /// Alt kontroller kendi durumlarını kendi dosyalarında tutar.
    /// </summary>
    public sealed class ReferenceCalibrationRvsState
    {
        /// <summary>Ölçüm türü (null = tasarım değeri; eski dosyalarda yok).</summary>
        public AcousticMeasurementKind? Kind { get; set; }
        public RvsCalibrationMethod Method { get; set; } = RvsCalibrationMethod.KnownProjector;

        /// <summary>Seçili reçete anahtarı (null = tasarım değeri; "default/matched-filter" = varsayılan).</summary>
        public string? RecipeKey { get; set; }
        /// <summary>Kullanıcının ekrandan seçtiği klasörler (null = tasarımcı / kod değeri).</summary>
        public string? RunRootOverride { get; set; }
        public string? ReferenceSetsFolderOverride { get; set; }
        public string? HutSeriesFolderOverride { get; set; }

        /// <summary>HUT serisinde kullanılacak Referans Seti (null = kullanılabilir en yeni).</summary>
        public string? ReferenceSetId { get; set; }
        public SubstitutionStep Step { get; set; } = SubstitutionStep.Reference;
        public ReferenceCalibrationTab SelectedTab { get; set; } = ReferenceCalibrationTab.RvsTxVp;

        /// <summary>Hazır olma listesi açık mı (null = tasarım değeri).</summary>
        public bool? ReadinessExpanded { get; set; }

        /// <summary>Özet şeridi görünür mü / biçimi / kalemleri (null = tasarım değeri; operatör sağ tık menüsüyle değiştirir).</summary>
        public bool? ShowSummaryStrip { get; set; }
        public AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui.SummaryStripStyle? SummaryStripStyle { get; set; }
        public AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui.SummaryItems? SummaryStripItems { get; set; }

        private static readonly JsonSerializerOptions Opt = new JsonSerializerOptions { WriteIndented = true };

        public static string PathFor(string? key)
        {
            string safe = string.IsNullOrWhiteSpace(key) ? "default" : key!.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "AcousticMeasurements.Production", $"ReferenceCalibrationRvs.{safe}.json");
        }

        public static ReferenceCalibrationRvsState? Load(string? key)
        {
            try
            {
                string path = PathFor(key);
                if (File.Exists(path))
                    return JsonSerializer.Deserialize<ReferenceCalibrationRvsState>(File.ReadAllText(path), Opt);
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
    }
}
