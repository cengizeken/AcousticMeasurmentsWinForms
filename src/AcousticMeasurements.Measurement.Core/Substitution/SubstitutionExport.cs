using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AcousticMeasurements.Rvs.Methods.Export;

namespace AcousticMeasurements.Measurement.Substitution
{
    /// <summary>Dışa aktarılan kalibrasyon dosyası.</summary>
    public sealed class ExportedCalibrationFile
    {
        public string Path { get; init; } = "";
        public string FileName => System.IO.Path.GetFileName(Path);

        /// <summary>Ad, Calibration Library kuralına (Kısa_MS-PE-…_SN…_CalDate…_DueDate….json) uyuyor mu.</summary>
        public bool IsWellFormed { get; init; }

        /// <summary>Ad kuralı sorunları (boş = yok).</summary>
        public IReadOnlyList<string> Problems { get; init; } = Array.Empty<string>();

        /// <summary>Dosyaya yazılan (geçerli) nokta sayısı.</summary>
        public int PointCount { get; init; }

        /// <summary>Dosyaya girmeyen HATALI nokta sayısı (dosyada RvsComparison.InvalidPoints).</summary>
        public int InvalidPointCount { get; init; }
    }

    /// <summary>
    /// Yerine koyma sonucunu hidrofon kalibrasyon dosyası olarak yazar — C:\Repos'un kendi dışa aktarıcısıyla
    /// (<see cref="HydrophoneCalibrationExporter"/>: F kHz, M dB re 1 V/µPa, U genişletilmiş belirsizlik; yalnız geçerli noktalar).
    /// Dosya Calibration Library'de RX Referans Hidrofon / RVS Karşılaştırma Referansı sekmelerinde listelenir ve yüklenir.
    /// </summary>
    public static class SubstitutionExport
    {
        /// <summary>C:\Repos KalibrasyonDosyalari düzeninde hidrofon dosyalarının alt klasörü.</summary>
        public static readonly string[] HydrophoneSubfolders =
        {
            System.IO.Path.Combine("SensorKalibrasyonDosyalari", "HidrofonKalibrasyonDosyalari"),
            "HidrofonKalibrasyonDosyalari"
        };

        /// <summary>
        /// Sonuçtan ön doldurulmuş metadata: kalibrasyon tarihi = test koşusu tarihi, su sıcaklığı, ölçüm mesafesi, referans dosyası,
        /// test yüklemesi, koşu klasörleri; kısa ad / seri no test etiketinden ("D70 SN777" → "D70", "777").
        /// Parça numarası (MS-PE) ve diğer alanları kullanıcı doldurur.
        /// </summary>
        public static HydrophoneCalibrationExportInfo CreateInfo(SubstitutionResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var info = new HydrophoneCalibrationExportInfo
            {
                CalibrationDate = (result.Test.TimeStamp ?? DateTime.Today).Date,
                WaterTemperatureC = result.Test.WaterTemperatureC,
                MeasurementDistanceM = result.Test.GeometryDistanceM,
                ReferenceCalibrationFile = SubstitutionSession.FileName(result.ReferenceCalibrationSource ?? result.Reference.ReferenceCalibrationFile),
                TestLoading = result.Test.Loading,
                Description = "RVS — referans hidrofon ile karşılaştırma (yerine koyma, IEC 60565-1)"
            };
            info.RunFolders.Add(result.Reference.Folder);
            info.RunFolders.Add(result.Test.Folder);
            ParseLabel(result.TestLabel, out string shortName, out string serial);
            info.ShortName = shortName;
            info.SerialNumber = serial;
            return info;
        }

        /// <summary>Calibration Library ad kuralına göre dosya adı (uymuyorsa güvenli ad + sorunlar).</summary>
        public static CalibrationFileNameResult FileNameFor(HydrophoneCalibrationExportInfo info) => HydrophoneCalibrationExporter.BuildFileName(info);

        /// <summary>Dosya metni (JSON). Geçerli nokta yoksa <see cref="InvalidOperationException"/>.</summary>
        public static string ToJson(SubstitutionResult result, HydrophoneCalibrationExportInfo info)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (info == null) throw new ArgumentNullException(nameof(info));
            info.ExportedAtUtc ??= DateTime.UtcNow;
            return HydrophoneCalibrationExporter.ToJson(result.Calibration, info);
        }

        /// <summary>
        /// Dosyayı <paramref name="folder"/>'a yazar (ad: <see cref="FileNameFor"/>). Aynı adlı dosya varsa ve
        /// <paramref name="overwrite"/> false ise <see cref="IOException"/>. Geçerli nokta yoksa <see cref="InvalidOperationException"/>.
        /// </summary>
        public static ExportedCalibrationFile Write(SubstitutionResult result, HydrophoneCalibrationExportInfo info, string folder, bool overwrite = false)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentNullException(nameof(folder));
            var name = FileNameFor(info);
            return WriteTo(result, info, System.IO.Path.Combine(folder, name.FileName), overwrite, name);
        }

        /// <summary>Tam yola yazar (Kaydet iletişim kutusu). Ad kuralı denetimi dosya adına göre yapılır.</summary>
        public static ExportedCalibrationFile WriteTo(SubstitutionResult result, HydrophoneCalibrationExportInfo info, string path, bool overwrite = true)
            => WriteTo(result, info, path, overwrite, null);

        private static ExportedCalibrationFile WriteTo(SubstitutionResult result, HydrophoneCalibrationExportInfo info, string path, bool overwrite,
                                                       CalibrationFileNameResult? name)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException(nameof(path));
            string json = ToJson(result, info);
            if (File.Exists(path) && !overwrite) throw new IOException("Dosya zaten var: " + path);
            string? dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, json, new UTF8Encoding(false));

            name ??= FileNameFor(info);
            bool wellFormed = name.IsWellFormed && string.Equals(System.IO.Path.GetFileName(path), name.FileName, StringComparison.OrdinalIgnoreCase);
            var problems = name.Problems.ToList();
            if (name.IsWellFormed && !wellFormed)
                problems.Add("dosya adı değiştirildi → Calibration Library ad kuralına uymayabilir (önerilen: " + name.FileName + ")");
            return new ExportedCalibrationFile
            {
                Path = path,
                IsWellFormed = wellFormed,
                Problems = problems,
                PointCount = result.ValidCount,
                InvalidPointCount = result.Points.Count - result.ValidCount
            };
        }

        /// <summary>Kalibrasyon kök klasöründe hidrofon dosyalarının klasörü (varsa); yoksa kök.</summary>
        public static string DefaultFolder(string? calibrationRoot)
        {
            if (string.IsNullOrWhiteSpace(calibrationRoot) || !Directory.Exists(calibrationRoot)) return calibrationRoot ?? "";
            foreach (var sub in HydrophoneSubfolders)
            {
                string p = System.IO.Path.Combine(calibrationRoot!, sub);
                if (Directory.Exists(p)) return p;
            }
            return calibrationRoot!;
        }

        /// <summary>"D70 SN777" → ("D70", "777"); "TC4034 #1234" → ("TC4034", "1234"). Bulunamayan parça boş.</summary>
        public static void ParseLabel(string? label, out string shortName, out string serialDigits)
        {
            shortName = ""; serialDigits = "";
            if (string.IsNullOrWhiteSpace(label)) return;
            var tokens = label!.Trim().Split(new[] { ' ', '_', '/', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return;
            var sn = tokens.FirstOrDefault(t => Regex.IsMatch(t, @"^(SN|S/N|#)?\d+$", RegexOptions.IgnoreCase) && !ReferenceEquals(t, tokens[0]));
            shortName = Regex.Replace(tokens[0], @"[^A-Za-z0-9\-]", "");
            if (sn != null) serialDigits = Regex.Replace(sn, @"\D", "");
        }
    }
}
