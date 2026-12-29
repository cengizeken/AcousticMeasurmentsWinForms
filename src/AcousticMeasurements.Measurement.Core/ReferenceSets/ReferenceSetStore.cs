using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AcousticMeasurements.Measurement.ReferenceSets
{
    /// <summary>Listede bir set (ya da okunamayan bir klasör).</summary>
    public sealed class ReferenceSetEntry
    {
        public string Folder { get; set; } = "";
        public ReferenceSet? Set { get; set; }
        /// <summary>Okunamadıysa nedeni.</summary>
        public string? Error { get; set; }
    }

    /// <summary>
    /// Referans Setlerinin diskteki yeri:
    /// <code>
    /// &lt;RunRoot&gt;\ReferenceSets\RS_&lt;referans&gt;_&lt;projektör&gt;_&lt;yyyyMMdd_HHmmss&gt;\reference-set.json
    /// </code>
    /// Koşu klasörleri (RO) RunRoot altındaysa GÖRELİ yazılır: RunRoot taşınınca set bozulmaz.
    /// Gerçek kalibrasyon dosyalarıyla (Calibration Library) karışmaz.
    /// </summary>
    public sealed class ReferenceSetStore
    {
        public const string FolderName = "ReferenceSets";
        public const string FileName = "reference-set.json";

        public ReferenceSetStore(string runRoot) : this(runRoot, null) { }

        /// <param name="runRoot">Ölçüm koşularının kökü (setteki koşu klasörleri buna göre göreli yazılır).</param>
        /// <param name="setsFolder">Setlerin klasörü; boş = &lt;runRoot&gt;\ReferenceSets.</param>
        public ReferenceSetStore(string runRoot, string? setsFolder)
        {
            if (string.IsNullOrWhiteSpace(runRoot)) throw new ArgumentException("Koşu kök klasörü boş.", nameof(runRoot));
            RunRoot = Path.GetFullPath(runRoot);
            Root = string.IsNullOrWhiteSpace(setsFolder) ? Path.Combine(RunRoot, FolderName) : Path.GetFullPath(setsFolder!.Trim());
        }

        public string RunRoot { get; }

        /// <summary>Setlerin klasörü (her set bir alt klasör).</summary>
        public string Root { get; }

        /// <summary>Setler varsayılan yerde mi (&lt;RunRoot&gt;\ReferenceSets).</summary>
        public bool IsDefaultRoot => string.Equals(Root.TrimEnd('\\', '/'), Path.Combine(RunRoot, FolderName).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Seti kaydeder (aynı kimlikli set varsa üzerine yazar). Dönüş: set klasörü.</summary>
        public string Save(ReferenceSet set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (string.IsNullOrWhiteSpace(set.Id)) throw new ArgumentException("Set kimliği boş.", nameof(set));
            string folder = Path.Combine(Root, set.Id);
            Directory.CreateDirectory(folder);

            // Koşu klasörlerini RunRoot'a göre göreli yaz (kopya üzerinde; çağıranın nesnesi değişmez).
            var copy = JsonSerializer.Deserialize<ReferenceSet>(JsonSerializer.Serialize(set, ReferenceSetJson.Options), ReferenceSetJson.Options)!;
            foreach (var p in copy.Positions) p.RunFolder = ToStored(p.RunFolder);
            copy.RunFoldersBase = RunFoldersBaseFor(folder, RunRoot);

            string file = Path.Combine(folder, FileName), tmp = file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(copy, ReferenceSetJson.Options), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
            return folder;
        }

        /// <summary>Kimlikle okur (koşu klasörleri mutlak yola çevrilir).</summary>
        public ReferenceSet Load(string id) => LoadFile(Path.Combine(Root, id, FileName));

        /// <summary>Bir set klasörünü ya da reference-set.json dosyasını okur. Koşu klasörleri bu deponun RunRoot'una göre çözülür.</summary>
        public ReferenceSet LoadFile(string folderOrFile)
        {
            string file = Directory.Exists(folderOrFile) ? Path.Combine(folderOrFile, FileName) : folderOrFile;
            if (!File.Exists(file)) throw new FileNotFoundException("Referans Seti bulunamadı.", file);
            ReferenceSet? set;
            try { set = JsonSerializer.Deserialize<ReferenceSet>(File.ReadAllText(file), ReferenceSetJson.Options); }
            catch (JsonException ex) { throw new InvalidDataException("Referans Seti okunamadı (" + file + "): " + ex.Message, ex); }
            if (set == null || set.Schema != ReferenceSet.SchemaName)
                throw new InvalidDataException("Referans Seti dosyası değil: " + file);
            if (set.SchemaVersion > ReferenceSet.CurrentSchemaVersion)
                throw new InvalidDataException($"Referans Seti şema sürümü {set.SchemaVersion}; bu sürüm en çok {ReferenceSet.CurrentSchemaVersion} okur: {file}");
            string baseRoot = ResolveRunFoldersBase(Path.GetDirectoryName(Path.GetFullPath(file))!, set.RunFoldersBase, RunRoot);
            foreach (var p in set.Positions) p.RunFolder = ToFull(p.RunFolder, baseRoot);
            set.RunFoldersBase = null;
            return set;
        }

        /// <summary>Bütün setler (yeniden eskiye; tamamlanma anına göre). Okunamayanlar <see cref="ReferenceSetEntry.Error"/> ile.</summary>
        public IReadOnlyList<ReferenceSetEntry> List()
        {
            var list = new List<ReferenceSetEntry>();
            if (!Directory.Exists(Root)) return list;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                if (!File.Exists(Path.Combine(dir, FileName))) continue;
                try { list.Add(new ReferenceSetEntry { Folder = dir, Set = LoadFile(dir) }); }
                catch (Exception ex) { list.Add(new ReferenceSetEntry { Folder = dir, Error = ex.Message }); }
            }
            return list.OrderByDescending(e => e.Set?.CompletedUtc ?? DateTime.MinValue).ToList();
        }

        /// <summary>Kullanılabilir (geçerli işaretli, süresi dolmamış) en yeni set; yoksa null.</summary>
        public ReferenceSet? Latest(DateTime? nowUtc = null)
        {
            var now = nowUtc ?? DateTime.UtcNow;
            return List().Select(e => e.Set).FirstOrDefault(s => s != null && s.Status == ReferenceSetStatus.Valid && s.ExpiresUtc > now);
        }

        /// <summary>Seti geçersiz işaretler (ör. kurulum değişti). Geri alınamaz değil: <see cref="Revalidate"/>.</summary>
        public ReferenceSet Invalidate(string id, string reason, DateTime? nowUtc = null)
        {
            var set = Load(id);
            set.Status = ReferenceSetStatus.Invalidated;
            set.InvalidatedReason = string.IsNullOrWhiteSpace(reason) ? "Kurulum değişti." : reason.Trim();
            set.InvalidatedUtc = nowUtc ?? DateTime.UtcNow;
            Save(set);
            return set;
        }

        /// <summary>Geçersiz işaretini kaldırır (yanlışlıkla işaretlendiyse).</summary>
        public ReferenceSet Revalidate(string id)
        {
            var set = Load(id);
            set.Status = ReferenceSetStatus.Valid;
            set.InvalidatedReason = null;
            set.InvalidatedUtc = null;
            Save(set);
            return set;
        }

        /// <summary>Set kimliği: RS_&lt;referans adı-SN&gt;_&lt;projektör adı-SN&gt;_&lt;yerel tarih saat&gt;.</summary>
        public static string MakeId(DeviceIdentity reference, DeviceIdentity projector, DateTime completedUtc)
        {
            string Part(DeviceIdentity d)
            {
                string s = Safe(d?.Name);
                string sn = Safe(d?.SerialNumber);
                // Ad seri noyu zaten içeriyorsa (ör. kalibrasyon etiketinden "D140H-SN50412") ikinci kez eklenmez.
                if (sn.Length > 0 && s.IndexOf(sn, StringComparison.OrdinalIgnoreCase) < 0) s += "-SN" + sn;
                return s.Length == 0 ? "X" : s;
            }
            return "RS_" + Part(reference) + "_" + Part(projector) + "_" +
                   completedUtc.ToLocalTime().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        }

        private static string Safe(string? s)
        {
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '-') sb.Append(c);
                else if (c == ' ' || c == '_' || c == '.') sb.Append('-');   // diğer karakterler atılır
            }
            return sb.ToString().Trim('-');
        }

        private string ToStored(string runFolder)
        {
            if (string.IsNullOrWhiteSpace(runFolder) || !Path.IsPathRooted(runFolder)) return runFolder ?? "";
            string full = Path.GetFullPath(runFolder);
            string root = RunRoot.EndsWith(Path.DirectorySeparatorChar.ToString()) ? RunRoot : RunRoot + Path.DirectorySeparatorChar;
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? Path.GetRelativePath(RunRoot, full) : full;
        }

        private static string ToFull(string stored, string baseRoot) =>
            string.IsNullOrWhiteSpace(stored) || Path.IsPathRooted(stored) ? stored ?? "" : Path.GetFullPath(Path.Combine(baseRoot, stored));

        /// <summary>
        /// Dosyanın klasöründen koşu köküne göreli yol (aynı sürücüde) ya da kökün mutlak yolu. Dosyaya yazılır: set klasörü ve
        /// koşular birlikte taşınınca göreli yollar yine çözülür.
        /// </summary>
        public static string RunFoldersBaseFor(string fileFolder, string runRoot)
        {
            try
            {
                string rel = Path.GetRelativePath(Path.GetFullPath(fileFolder), Path.GetFullPath(runRoot));
                return Path.IsPathRooted(rel) ? Path.GetFullPath(runRoot) : rel;
            }
            catch { return runRoot; }
        }

        /// <summary>
        /// Göreli koşu yollarının kökü: dosyadaki <paramref name="stored"/> (dosya klasörüne göre) varsa ve klasör varsa o,
        /// yoksa <paramref name="fallbackRoot"/> (bu deponun / kontrolün koşu kökü).
        /// </summary>
        public static string ResolveRunFoldersBase(string fileFolder, string? stored, string fallbackRoot)
        {
            if (!string.IsNullOrWhiteSpace(stored))
                try
                {
                    string b = Path.IsPathRooted(stored) ? Path.GetFullPath(stored!) : Path.GetFullPath(Path.Combine(fileFolder, stored!));
                    if (Directory.Exists(b)) return b;
                }
                catch { /* geçersiz yol: yedeğe düş */ }
            return fallbackRoot;
        }
    }
}
