using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace AcousticMeasurements.Measurement.Testing
{
    /// <summary>
    /// Ölçüm başında dondurulan test bilgisi: ürün, Ölçüm Bilgileri, kullanılan cihazlar, kriterler.
    /// Kontrolün <c>GetContext().Test</c>'i; koşu kaydında manifest "Test" bloğu olur.
    /// </summary>
    public sealed class TestSnapshot
    {
        public ProductDefinition? Product { get; set; }
        public TestInfo Info { get; set; } = new TestInfo();
        public List<TestDevice> Devices { get; set; } = new List<TestDevice>();
        public LimitCriteria? Criteria { get; set; }
        public DateTime TakenAt { get; set; } = DateTime.Now;

        /// <summary>Kriterle değerlendirir; kriter yoksa DEĞERLENDİRİLMEDİ.</summary>
        public TestEvaluation Evaluate(string quantity, IEnumerable<TestPointInput> points, string unit = "") =>
            Criteria != null ? Criteria.Evaluate(quantity, points, unit) : LimitCriteria.NotEvaluated(quantity, points, unit);

        /// <summary>Manifest "Test" bloğu (C:\Repos okuyucuları bilinmeyen blokları yok sayar).</summary>
        public object ManifestBlock() => new
        {
            Schema = TestResultDocument.SchemaName,
            Product = Product == null ? null : new { Product.Id, Product.Name, Product.Model, Product.Revision, File = FileName(Product.SourceFile) },
            Info,
            Devices = Devices.Where(d => d.Used).Select(d => new
            {
                d.Name, d.TypeNo, d.MsNo, d.SerialNo, d.CalibrationDate, d.CalibrationDueDate,
                CalibrationValid = d.IsCalibrationValid(TakenAt), Source = d.Source.ToString(), d.Role, d.CalibrationFile, d.Note
            }).ToList(),
            Criteria = Criteria == null ? null : new { Criteria.Name, Criteria.Version, File = FileName(Criteria.SourceFile), Criteria.SourceSha256 }
        };

        public TestSnapshot Clone() => new TestSnapshot
        {
            Product = Product, Info = Info.Clone(), Devices = Devices.Select(d => d.Clone()).ToList(), Criteria = Criteria, TakenAt = TakenAt
        };

        internal static string? FileName(string? p) => string.IsNullOrWhiteSpace(p) ? null : Path.GetFileName(p);
    }

    /// <summary>test-result.json (şema "AcousticMeasurements.TestResult" 1.0).</summary>
    public sealed class TestResultDocument
    {
        public const string SchemaName = "AcousticMeasurements.TestResult";
        public const string FileName = "test-result.json";

        public string Schema { get; set; } = SchemaName;
        public string SchemaVersion { get; set; } = "1.0";
        public Guid TestId { get; set; } = Guid.NewGuid();
        public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
        public string Software { get; set; } = "";
        public string Machine { get; set; } = "";

        public TestResultProduct? Product { get; set; }
        public TestInfo Info { get; set; } = new TestInfo();
        public List<TestResultDevice> Devices { get; set; } = new List<TestResultDevice>();
        public TestResultCriteria? Criteria { get; set; }

        /// <summary>"TVR" · "RVS — bilinen projektör" · "RVS — yerine koyma sonucu" …</summary>
        public string Measurement { get; set; } = "";
        public string Quantity { get; set; } = "";
        public string Unit { get; set; } = "";
        public string? MethodKey { get; set; }

        /// <summary>Ölçüm koşusu (yerine koymada test koşusu).</summary>
        public string? RunFolder { get; set; }

        /// <summary>Yerine koymada referans koşusu.</summary>
        public string? ReferenceRunFolder { get; set; }

        /// <summary>Yerine koymada yazılan kalibrasyon dosyası.</summary>
        public string? CalibrationFile { get; set; }

        /// <summary>Ekrandaki metin: GEÇTİ / KALDI / EKSİK / DEĞERLENDİRİLMEDİ.</summary>
        public string Overall { get; set; } = "";

        /// <summary>Makine için: pass / fail / incomplete / notEvaluated.</summary>
        public TestOverall OverallCode { get; set; }

        public int PassCount { get; set; }
        public int FailCount { get; set; }
        public int InfoCount { get; set; }
        public List<double> MissingFrequenciesHz { get; set; } = new List<double>();
        public List<string> UnmetRequiredRules { get; set; } = new List<string>();
        public List<TestPointResult> Points { get; set; } = new List<TestPointResult>();

        /// <summary>Etiketler: "urun:…", "seri:…", "sonuc:…" (aramalar için).</summary>
        public List<string> Tags { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
    }

    public sealed class TestResultProduct
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Model { get; set; } = "";
        public string Revision { get; set; } = "";
        public string? File { get; set; }
    }

    public sealed class TestResultDevice
    {
        public string Name { get; set; } = "";
        public string TypeNo { get; set; } = "";
        public string MsNo { get; set; } = "";
        public string SerialNo { get; set; } = "";
        public DateTime? CalibrationDate { get; set; }
        public DateTime? CalibrationDueDate { get; set; }
        public bool? CalibrationValid { get; set; }
        public string Source { get; set; } = "";
        public string? Role { get; set; }
        public string? CalibrationFile { get; set; }
        public string? Note { get; set; }
    }

    public sealed class TestResultCriteria
    {
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string? File { get; set; }
        public string? Sha256 { get; set; }
    }

    /// <summary>Test sonucunu yazar / okur.</summary>
    public static class TestResultWriter
    {
        /// <summary>Belge oluşturur (yazmaz).</summary>
        public static TestResultDocument Create(TestSnapshot test, TestEvaluation evaluation, string measurement,
                                                string? runFolder, string? methodKey = null, string? referenceRunFolder = null,
                                                string? calibrationFile = null, IEnumerable<string>? warnings = null)
        {
            if (test == null) throw new ArgumentNullException(nameof(test));
            if (evaluation == null) throw new ArgumentNullException(nameof(evaluation));
            var at = test.TakenAt;
            var doc = new TestResultDocument
            {
                Software = "AcousticMeasurements " + (typeof(TestResultWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                                                      ?? typeof(TestResultWriter).Assembly.GetName().Version?.ToString() ?? ""),
                Machine = Environment.MachineName,
                Product = test.Product == null ? null : new TestResultProduct
                {
                    Id = test.Product.Id, Name = test.Product.Name, Model = test.Product.Model, Revision = test.Product.Revision,
                    File = TestSnapshot.FileName(test.Product.SourceFile)
                },
                Info = test.Info.Clone(),
                Devices = test.Devices.Where(d => d.Used).Select(d => new TestResultDevice
                {
                    Name = d.Name, TypeNo = d.TypeNo, MsNo = d.MsNo, SerialNo = d.SerialNo, CalibrationDate = d.CalibrationDate,
                    CalibrationDueDate = d.CalibrationDueDate, CalibrationValid = d.IsCalibrationValid(at), Source = d.Source.ToString(),
                    Role = d.Role, CalibrationFile = d.CalibrationFile, Note = string.IsNullOrWhiteSpace(d.Note) ? null : d.Note
                }).ToList(),
                Criteria = test.Criteria == null ? null : new TestResultCriteria
                {
                    Name = test.Criteria.Name, Version = test.Criteria.Version, File = TestSnapshot.FileName(test.Criteria.SourceFile), Sha256 = test.Criteria.SourceSha256
                },
                Measurement = measurement ?? "",
                Quantity = evaluation.Quantity,
                Unit = evaluation.Unit,
                MethodKey = methodKey,
                RunFolder = runFolder,
                ReferenceRunFolder = referenceRunFolder,
                CalibrationFile = calibrationFile,
                Overall = evaluation.OverallText,
                OverallCode = evaluation.Overall,
                PassCount = evaluation.PassCount,
                FailCount = evaluation.FailCount,
                InfoCount = evaluation.InfoCount,
                MissingFrequenciesHz = evaluation.MissingFrequenciesHz.ToList(),
                UnmetRequiredRules = evaluation.UnmetRequiredRules.ToList(),
                Points = evaluation.Points.ToList()
            };
            if (doc.Product != null) doc.Tags.Add("urun:" + doc.Product.Id);
            if (!string.IsNullOrWhiteSpace(test.Info.SerialNo)) doc.Tags.Add("seri:" + test.Info.SerialNo.Trim());
            if (!string.IsNullOrWhiteSpace(test.Info.ProjectNo)) doc.Tags.Add("proje:" + test.Info.ProjectNo.Trim());
            doc.Tags.Add("olcum:" + evaluation.Quantity);
            doc.Tags.Add("sonuc:" + evaluation.OverallText);
            if (warnings != null) doc.Warnings.AddRange(warnings);
            if (test.Devices.Any(d => d.Used && d.IsCalibrationValid(at) == false))
                doc.Warnings.Add("Kalibrasyon süresi geçmiş cihaz: " + string.Join(", ", test.Devices.Where(d => d.Used && d.IsCalibrationValid(at) == false).Select(d => d.ToString())));
            return doc;
        }

        /// <summary>&lt;klasör&gt;\test-result.json'a yazar (klasör genellikle koşu klasörü), yolu döner.</summary>
        public static string Write(string folder, TestResultDocument doc)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentNullException(nameof(folder));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, TestResultDocument.FileName);
            File.WriteAllText(path, JsonSerializer.Serialize(doc, TestJson.Options), new UTF8Encoding(false));
            return path;
        }

        public static TestResultDocument Read(string pathOrFolder)
        {
            string p = Directory.Exists(pathOrFolder) ? Path.Combine(pathOrFolder, TestResultDocument.FileName) : pathOrFolder;
            return JsonSerializer.Deserialize<TestResultDocument>(File.ReadAllBytes(p), TestJson.Options)
                   ?? throw new InvalidDataException("test-result.json boş.");
        }
    }
}
