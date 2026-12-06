using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcousticMeasurements.Measurement.Testing
{
    /// <summary>
    /// Ürün tipi şablonu (şema "AcousticMeasurements.Product" 1.0, uzantı .mproduct): parça no / model başına ölçüm türü,
    /// RVS yöntemi, analiz reçetesi, Signal Editor planı, geçti/kaldı kriterleri ve varsayılan Ölçüm Bilgileri.
    /// Seçilince kontrol bunlara göre ayarlanır; operatör yalnız seri no (ve değişen bilgileri) girer.
    /// </summary>
    public sealed class ProductDefinition
    {
        public const string SchemaName = "AcousticMeasurements.Product";
        public const string CurrentVersion = "1.0";
        public const string FileExtension = ".mproduct";

        public string Schema { get; set; } = SchemaName;
        public string SchemaVersion { get; set; } = CurrentVersion;

        /// <summary>Kimlik — genellikle stok / parça no (benzersiz; dosya adı da bundan).</summary>
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Model { get; set; } = "";
        public string Revision { get; set; } = "";
        public string Description { get; set; } = "";
        public string Author { get; set; } = "";
        public DateTimeOffset? ModifiedUtc { get; set; }

        /// <summary>"RVS" ya da "TVR".</summary>
        public string Measurement { get; set; } = "RVS";

        /// <summary>RVS yöntemi: "KnownProjector" (bilinen projektör) ya da "ReferenceSubstitution" (yerine koyma). TVR'de kullanılmaz.</summary>
        public string? RvsMethod { get; set; }

        /// <summary>Analiz reçetesi anahtarı ("Id@Sürüm"); boş = varsayılan analiz.</summary>
        public string? RecipeKey { get; set; }

        /// <summary>
        /// Signal Editor planı (pulse listesi + sweep satırları), kontrolün <c>SignalEditorControl.ExportSignalPlanJson()</c>
        /// çıktısı. null = sinyal ayarına dokunulmaz.
        /// </summary>
        public JsonElement? Signal { get; set; }

        /// <summary>Geçti/kaldı kriterleri (gömülü). <see cref="CriteriaFile"/>'dan önce gelir.</summary>
        public LimitCriteria? Criteria { get; set; }

        /// <summary>Kriter dosyası (göreli yol → ürün dosyasının klasörüne göre). Gömülü kriter yoksa kullanılır.</summary>
        public string? CriteriaFile { get; set; }

        /// <summary>Varsayılan Ölçüm Bilgileri (Proje No, Stok No, Revizyon, Açıklama, Kablo Uzunluğu …). Seri no / operatör genelde boş.</summary>
        public TestInfo? DefaultInfo { get; set; }

        public string? Notes { get; set; }

        /// <summary>Yüklendiği dosya (JSON'a yazılmaz).</summary>
        [JsonIgnore] public string? SourceFile { get; set; }

        /// <summary>Listede görünen ad.</summary>
        [JsonIgnore]
        public string DisplayName => string.Join(" · ", new[] { Id, Name, string.IsNullOrWhiteSpace(Revision) ? "" : "Rev " + Revision }
                                                           .Where(s => !string.IsNullOrWhiteSpace(s)));

        // ── Dosya ─────────────────────────────────────────────────────────

        public static ProductDefinition Load(string path)
        {
            ProductDefinition? p;
            try { p = JsonSerializer.Deserialize<ProductDefinition>(File.ReadAllBytes(path), TestJson.Options); }
            catch (JsonException ex) { throw new InvalidDataException("Ürün dosyası okunamadı: " + ex.Message, ex); }
            if (p == null) throw new InvalidDataException("Ürün dosyası boş.");
            p.SourceFile = path;
            var problems = p.Problems();
            if (problems.Count > 0) throw new InvalidDataException("Ürün dosyasında sorun:\n• " + string.Join("\n• ", problems));
            if (p.Criteria != null) p.Criteria.SourceFile = path + "#criteria";
            return p;
        }

        public void Save(string path)
        {
            var problems = Problems();
            if (problems.Count > 0) throw new InvalidDataException("Ürün kaydedilemez:\n• " + string.Join("\n• ", problems));
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            ModifiedUtc = DateTimeOffset.UtcNow;
            File.WriteAllText(path, JsonSerializer.Serialize(this, TestJson.Options), new UTF8Encoding(false));
            SourceFile = path;
        }

        public List<string> Problems()
        {
            var p = new List<string>();
            if (!string.Equals(Schema, SchemaName, StringComparison.Ordinal)) p.Add($"schema \"{SchemaName}\" olmalı.");
            if (string.IsNullOrWhiteSpace(Id)) p.Add("id (stok / parça no) boş.");
            if (!string.Equals(Measurement, "RVS", StringComparison.OrdinalIgnoreCase) && !string.Equals(Measurement, "TVR", StringComparison.OrdinalIgnoreCase))
                p.Add($"measurement \"{Measurement}\" — RVS ya da TVR olmalı.");
            if (!string.IsNullOrWhiteSpace(RvsMethod) && RvsMethod != "KnownProjector" && RvsMethod != "ReferenceSubstitution")
                p.Add($"rvsMethod \"{RvsMethod}\" — KnownProjector ya da ReferenceSubstitution olmalı.");
            if (Criteria != null) p.AddRange(Criteria.Problems().Select(x => "criteria: " + x));
            return p;
        }

        /// <summary>
        /// Kriterleri çözer: gömülü varsa o; yoksa <see cref="CriteriaFile"/> (göreli yol ürün dosyasının klasörüne göre).
        /// Hiçbiri yoksa null. Dosya okunamazsa <see cref="InvalidDataException"/> / <see cref="FileNotFoundException"/>.
        /// </summary>
        public LimitCriteria? ResolveCriteria()
        {
            if (Criteria != null) return Criteria;
            if (string.IsNullOrWhiteSpace(CriteriaFile)) return null;
            string path = CriteriaFile!;
            if (!Path.IsPathRooted(path) && !string.IsNullOrEmpty(SourceFile))
                path = Path.Combine(Path.GetDirectoryName(SourceFile)!, path);
            if (!File.Exists(path)) throw new FileNotFoundException("Ürünün kriter dosyası bulunamadı: " + path, path);
            return LimitCriteria.Load(path);
        }

        /// <summary>Dosya adı için güvenli kimlik.</summary>
        public static string SafeFileName(string id)
        {
            string s = string.IsNullOrWhiteSpace(id) ? "urun" : id.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        public override string ToString() => DisplayName;
    }

    /// <summary>Ürün şablonu kütüphanesi: bir klasördeki *.mproduct dosyaları.</summary>
    public static class ProductCatalog
    {
        /// <summary>Varsayılan: %AppData%\AcousticMeasurements\Products (reçete kütüphanesinin yanında).</summary>
        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AcousticMeasurements", "Products");

        public static string Resolve(string? folder) => string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder!.Trim();

        /// <summary>Okunabilen ürünler (ada göre) ve okunamayanların hataları.</summary>
        public static IReadOnlyList<ProductDefinition> List(string? folder, List<string>? errors = null)
        {
            string dir = Resolve(folder);
            var list = new List<ProductDefinition>();
            if (!Directory.Exists(dir)) return list;
            foreach (var f in Directory.GetFiles(dir, "*" + ProductDefinition.FileExtension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try { list.Add(ProductDefinition.Load(f)); }
                catch (Exception ex) { errors?.Add(Path.GetFileName(f) + ": " + ex.Message); }
            }
            return list.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Kimliğe göre bulur (yoksa null).</summary>
        public static ProductDefinition? Find(string? folder, string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return List(folder).FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>&lt;klasör&gt;\&lt;Id&gt;.mproduct olarak kaydeder, yolu döner.</summary>
        public static string Save(string? folder, ProductDefinition product)
        {
            string path = Path.Combine(Resolve(folder), ProductDefinition.SafeFileName(product.Id) + ProductDefinition.FileExtension);
            product.Save(path);
            return path;
        }
    }
}
