using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OwnDaqIntegration
{
    /// <summary>
    /// SİZİN ürün / kullanıcı bilginiz (örnek). Kendi veri yapınızı kullanın; kayda yazmak için yalnız
    /// <see cref="MeasurementRunner"/>'a nesne olarak verilir (manifest "Dut" bloğu, JSON'a olduğu gibi).
    /// </summary>
    public sealed class ProductInfo
    {
        public string PartNumber { get; set; } = "";
        public string SerialNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public string Operator { get; set; } = "";
        public string WorkOrder { get; set; } = "";
    }

    /// <summary>Bir frekanstaki geçti/kaldı sınırı (dB). NaN = o yönde sınır yok.</summary>
    public sealed class LimitRow
    {
        public LimitRow() { }
        public LimitRow(double frequencyHz, double minDb, double maxDb) { FrequencyHz = frequencyHz; MinDb = minDb; MaxDb = maxDb; }
        public double FrequencyHz { get; set; }
        public double MinDb { get; set; } = double.NaN;
        public double MaxDb { get; set; } = double.NaN;
    }

    /// <summary>
    /// SİZİN geçti/kaldı tablonuz (örnek). Kütüphane limit bilmez; ölçülen değerleri (dB) siz karşılaştırırsınız.
    /// Frekans eşleme: ±%0,1 (en az 1 Hz). Tabloda olmayan frekans "sınırsız" sayılır.
    /// </summary>
    public sealed class LimitTable
    {
        public string Name { get; set; } = "";
        public List<LimitRow> Rows { get; } = new List<LimitRow>();

        public LimitRow? Find(double frequencyHz)
        {
            double tol = Math.Max(1.0, Math.Abs(frequencyHz) * 1e-3);
            return Rows.Where(r => Math.Abs(r.FrequencyHz - frequencyHz) <= tol)
                       .OrderBy(r => Math.Abs(r.FrequencyHz - frequencyHz)).FirstOrDefault();
        }

        /// <summary>null = sınır yok · true = geçti · false = kaldı (geçersiz nokta da kaldı sayılır).</summary>
        public bool? Check(double frequencyHz, double valueDb, bool valid)
        {
            var r = Find(frequencyHz);
            if (r == null) return null;
            if (!valid || double.IsNaN(valueDb)) return false;
            if (!double.IsNaN(r.MinDb) && valueDb < r.MinDb) return false;
            if (!double.IsNaN(r.MaxDb) && valueDb > r.MaxDb) return false;
            return true;
        }
    }

    /// <summary>Bir frekansın sonucu — SİZİN sonuç tablonuza / veritabanınıza yazacağınız satır.</summary>
    public sealed class PointResult
    {
        public double FrequencyHz { get; set; }

        /// <summary>TVR (dB re 1 µPa·m/V), RVS (dB re 1 V/µPa) ya da yerine koymada seviye L (dB) / sonuçta M_test.</summary>
        public double ValueDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }

        /// <summary>Geçersizse neden (ör. "Pulse bulunamadı", reçete kalite kuralı).</summary>
        public string Reason { get; set; } = "";

        /// <summary>"Ölçüm" (yeniden ölçün) ya da "Yöntem" (başka reçeteyle yeniden analiz edilebilir); geçerliyse boş.</summary>
        public string FaultSource { get; set; } = "";

        /// <summary>Yerine koymada test koşusunun M_test ön izlemesi (dB re 1 V/µPa); diğerlerinde NaN.</summary>
        public double PreviewDb { get; set; } = double.NaN;

        public double LimitMinDb { get; set; } = double.NaN;
        public double LimitMaxDb { get; set; } = double.NaN;

        /// <summary>null = sınır yok.</summary>
        public bool? Pass { get; set; }
    }

    /// <summary>Bir ölçümün (koşunun) sonucu.</summary>
    public sealed class MeasurementOutcome
    {
        /// <summary>"TVR" · "RVS — bilinen projektör" · "RVS — yerine koyma (referans)" · "… (test)" · "… sonuç".</summary>
        public string What { get; set; } = "";
        public string Unit { get; set; } = "";

        /// <summary>Koşu klasörü (Workbench "Kayıtlar" / Offline Analysis açar). Yerine koyma sonucunda test koşusu.</summary>
        public string RunFolder { get; set; } = "";

        /// <summary>Analiz yöntemi: "default/matched-filter" ya da reçete "Id@Sürüm".</summary>
        public string MethodKey { get; set; } = "";

        public List<PointResult> Points { get; } = new List<PointResult>();
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Yerine koymada sıradaki adım ("✓ Referans ölçümü kaydedildi. ŞİMDİ: …").</summary>
        public string? NextStep { get; set; }

        /// <summary>Yerine koyma sonucunda yazılan kalibrasyon dosyası.</summary>
        public string? CalibrationFile { get; set; }

        /// <summary>null = sınır uygulanmadı · true = tümü geçti · false = en az bir nokta kaldı.</summary>
        public bool? Passed => Points.Any(p => p.Pass.HasValue) ? Points.Where(p => p.Pass.HasValue).All(p => p.Pass == true) : (bool?)null;

        public int ValidCount => Points.Count(p => p.IsValid);

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{What} · {ValidCount}/{Points.Count} geçerli · yöntem {MethodKey}" +
                          (Passed.HasValue ? (Passed.Value ? " · GEÇTİ" : " · KALDI") : ""));
            if (!string.IsNullOrEmpty(RunFolder)) sb.AppendLine("Koşu: " + RunFolder);
            foreach (var p in Points)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,9:0.###} kHz  {1}{2}{3}",
                    p.FrequencyHz / 1000.0,
                    p.IsValid ? p.ValueDb.ToString("0.00", CultureInfo.InvariantCulture) + " " + Unit : "HATALI (" + p.FaultSource + "): " + p.Reason,
                    double.IsNaN(p.PreviewDb) ? "" : string.Format(CultureInfo.InvariantCulture, "  · M_test ön izleme {0:0.00} dB", p.PreviewDb),
                    p.Pass.HasValue ? (p.Pass.Value ? "  [GEÇTİ]" : "  [KALDI]") : ""));
            foreach (var w in Warnings) sb.AppendLine("Uyarı: " + w);
            if (NextStep != null) sb.AppendLine(NextStep);
            if (CalibrationFile != null) sb.AppendLine("Kalibrasyon dosyası: " + CalibrationFile);
            return sb.ToString();
        }
    }

    /// <summary>Örnek: sonucu KENDİ biçiminizde yazma (burada CSV). Veritabanı, rapor vb. aynı yerden beslenir.</summary>
    public static class ResultCsv
    {
        public static void Append(string path, ProductInfo product, MeasurementOutcome o)
        {
            bool header = !File.Exists(path);
            using var w = new StreamWriter(path, append: true, new UTF8Encoding(true));
            if (header) w.WriteLine("Zaman;ParçaNo;SeriNo;Ölçüm;FrekansHz;DeğerDb;Birim;Geçerli;Neden;Min;Max;Sonuç;Koşu");
            string F(double v) => double.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);
            foreach (var p in o.Points)
                w.WriteLine(string.Join(";", DateTime.Now.ToString("s", CultureInfo.InvariantCulture), product.PartNumber, product.SerialNumber,
                    o.What, F(p.FrequencyHz), F(p.ValueDb), o.Unit, p.IsValid ? "1" : "0", p.Reason.Replace(';', ','),
                    F(p.LimitMinDb), F(p.LimitMaxDb), p.Pass.HasValue ? (p.Pass.Value ? "GEÇTİ" : "KALDI") : "", o.RunFolder));
        }
    }
}
