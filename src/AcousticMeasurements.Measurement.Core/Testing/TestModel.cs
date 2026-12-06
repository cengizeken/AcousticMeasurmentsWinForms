using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcousticMeasurements.Measurement.Testing
{
    /// <summary>Test dosyalarının ortak JSON ayarları (camelCase, enum metin, yorum ve sondaki virgül kabul).</summary>
    public static class TestJson
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        /// <summary>Aynısı, ama boş (null) alanlar da yazılır (şablonlar için).</summary>
        public static readonly JsonSerializerOptions WithNulls = new JsonSerializerOptions(Options) { DefaultIgnoreCondition = JsonIgnoreCondition.Never };
    }

    /// <summary>
    /// Ölçüm Bilgileri (raporun ilk tablosu) — C:\Repos-CIA "Test Ayarları" alanları; Derinlik ve Kablo Uzunluğu YOK
    /// (Uretim-Ekranlari.md S-E3, S-E4: derinlik havuz geometrisinden gelir, kablo uzunluğu kullanılmaz). Serbest metin.
    /// </summary>
    public sealed class TestInfo
    {
        public string OperatorName { get; set; } = "";
        public string ProjectNo { get; set; } = "";
        public string StockNo { get; set; } = "";
        public string SerialNo { get; set; } = "";
        public string RevisionNo { get; set; } = "";
        public string WorkOrder { get; set; } = "";
        public string TestTemperature { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>Ek alanlar (kayda ve sonuca aynen yazılır).</summary>
        public Dictionary<string, string> Extra { get; set; } = new Dictionary<string, string>();

        public TestInfo Clone()
        {
            var c = (TestInfo)MemberwiseClone();
            c.Extra = new Dictionary<string, string>(Extra ?? new Dictionary<string, string>());
            return c;
        }

        /// <summary>Okunur sıra: (etiket, değer).</summary>
        public IReadOnlyList<KeyValuePair<string, string>> ToRows()
        {
            var rows = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Operatör Adı", OperatorName),
                new KeyValuePair<string, string>("Proje No", ProjectNo),
                new KeyValuePair<string, string>("Stok No", StockNo),
                new KeyValuePair<string, string>("Seri No", SerialNo),
                new KeyValuePair<string, string>("Revizyon No", RevisionNo),
                new KeyValuePair<string, string>("İş Emri", WorkOrder),
                new KeyValuePair<string, string>("Test Sıcaklığı (°C)", TestTemperature),
                new KeyValuePair<string, string>("Açıklama", Description)
            };
            if (Extra != null) rows.AddRange(Extra);
            return rows;
        }
    }

    /// <summary>Cihaz satırının kaynağı.</summary>
    public enum TestDeviceSource
    {
        /// <summary>Elle girildi (DAQ, osiloskop, termometre …).</summary>
        Manual,

        /// <summary>Seçili kalibrasyon dosyasından (Güç Amfisi, Filtre / Ön Amfi, hidrofon, projektör); adından ad / MS-PE / SN / tarihler.</summary>
        Calibration
    }

    /// <summary>Testte kullanılan ölçüm cihazı.</summary>
    public sealed class TestDevice
    {
        /// <summary>Rapora girer mi.</summary>
        public bool Used { get; set; } = true;
        public string Name { get; set; } = "";
        public string TypeNo { get; set; } = "";
        public string MsNo { get; set; } = "";
        public string SerialNo { get; set; } = "";
        public DateTime? CalibrationDate { get; set; }
        public DateTime? CalibrationDueDate { get; set; }
        public string Note { get; set; } = "";
        public TestDeviceSource Source { get; set; } = TestDeviceSource.Manual;

        /// <summary>Kalibrasyon kaynağında: rol ("Güç Amfisi", "RX Referans Hidrofon" …) ve dosya adı.</summary>
        public string? Role { get; set; }
        public string? CalibrationFile { get; set; }

        /// <summary><paramref name="at"/> tarihinde kalibrasyon geçerli mi (bitiş tarihi yoksa null).</summary>
        public bool? IsCalibrationValid(DateTime at) => CalibrationDueDate.HasValue ? at.Date <= CalibrationDueDate.Value.Date : (bool?)null;

        /// <summary>"Geçerli" · "Geçerli (≤ 30 gün)" · "SÜRESİ GEÇMİŞ" · "Bitiş tarihi yok".</summary>
        public string CalibrationStatus(DateTime at) => IsCalibrationValid(at) switch
        {
            true => (CalibrationDueDate!.Value.Date - at.Date).TotalDays <= 30 ? "Geçerli (≤ 30 gün)" : "Geçerli",
            false => "SÜRESİ GEÇMİŞ",
            _ => "Bitiş tarihi yok"
        };

        public TestDevice Clone() => (TestDevice)MemberwiseClone();

        public override string ToString() => string.Join(" ", new[] { Name, TypeNo, SerialNo.Length > 0 ? "SN " + SerialNo : "" }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>Bir noktanın kritere göre durumu.</summary>
    public enum TestVerdict
    {
        /// <summary>Uyan kural yok: yalnız bilgi.</summary>
        Info,
        Pass,
        Fail
    }

    /// <summary>Testin genel sonucu.</summary>
    public enum TestOverall
    {
        /// <summary>Kriter yok ya da hiçbir nokta bir kurala uymadı.</summary>
        NotEvaluated,
        Pass,
        Fail,

        /// <summary>Kalan nokta yok ama zorunlu bir frekans / kural ölçülmedi.</summary>
        Incomplete
    }

    /// <summary>Değerlendirilecek bir nokta (ölçüm sonucu).</summary>
    public sealed class TestPointInput
    {
        public TestPointInput() { }
        public TestPointInput(double frequencyHz, double valueDb, bool isValid, string? reason = null, string? faultSource = null)
        {
            FrequencyHz = frequencyHz; ValueDb = valueDb; IsValid = isValid; Reason = reason; FaultSource = faultSource;
        }

        public double FrequencyHz { get; set; }
        public double ValueDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }
        public string? Reason { get; set; }

        /// <summary>"Ölçüm" / "Yöntem" (geçersizse).</summary>
        public string? FaultSource { get; set; }
    }

    /// <summary>Değerlendirilmiş nokta.</summary>
    public sealed class TestPointResult
    {
        public double FrequencyHz { get; set; }
        public double ValueDb { get; set; } = double.NaN;
        public bool IsValid { get; set; }
        public string? Reason { get; set; }
        public string? FaultSource { get; set; }

        /// <summary>Bu frekansta geçerli sınırlar (uyan kuralların en dar birleşimi); yoksa NaN.</summary>
        public double MinDb { get; set; } = double.NaN;
        public double MaxDb { get; set; } = double.NaN;

        public TestVerdict Verdict { get; set; } = TestVerdict.Info;

        /// <summary>Uyan kural kimlikleri ("RVS-1, RVS-2").</summary>
        public string? RuleIds { get; set; }

        /// <summary>Kaldıysa neden ("−2,1 dB alt sınırın altında").</summary>
        public string? Note { get; set; }

        [JsonIgnore]
        public string LimitText => TestFormat.Limit(MinDb, MaxDb);
    }

    /// <summary>Bir ölçümün (ya da yerine koyma sonucunun) değerlendirmesi.</summary>
    public sealed class TestEvaluation
    {
        /// <summary>"TVR" ya da "RVS".</summary>
        public string Quantity { get; set; } = "";
        public string Unit { get; set; } = "";
        public List<TestPointResult> Points { get; set; } = new List<TestPointResult>();
        public TestOverall Overall { get; set; } = TestOverall.NotEvaluated;

        /// <summary>Ölçülmeyen (ya da geçersiz kalan) zorunlu frekanslar (Hz).</summary>
        public List<double> MissingFrequenciesHz { get; set; } = new List<double>();

        /// <summary>Hiç uygulanamayan zorunlu kurallar.</summary>
        public List<string> UnmetRequiredRules { get; set; } = new List<string>();

        public string? CriteriaName { get; set; }
        public string? CriteriaVersion { get; set; }

        public int PassCount => Points.Count(p => p.Verdict == TestVerdict.Pass);
        public int FailCount => Points.Count(p => p.Verdict == TestVerdict.Fail);
        public int InfoCount => Points.Count(p => p.Verdict == TestVerdict.Info);

        public string OverallText => TestFormat.Overall(Overall);

        public string Summary =>
            $"{OverallText} · {PassCount} geçti, {FailCount} kaldı, {InfoCount} sınırsız" +
            (MissingFrequenciesHz.Count > 0 ? " · eksik: " + string.Join(", ", MissingFrequenciesHz.Select(f => TestFormat.Khz(f) + " kHz")) : "") +
            (UnmetRequiredRules.Count > 0 ? " · uygulanamayan kural: " + string.Join(", ", UnmetRequiredRules) : "");
    }

    /// <summary>Okunur metinler.</summary>
    public static class TestFormat
    {
        public static string Overall(TestOverall o) => o switch
        {
            TestOverall.Pass => "GEÇTİ",
            TestOverall.Fail => "KALDI",
            TestOverall.Incomplete => "EKSİK",
            _ => "DEĞERLENDİRİLMEDİ"
        };

        public static string Verdict(TestVerdict v) => v switch
        {
            TestVerdict.Pass => "GEÇTİ",
            TestVerdict.Fail => "KALDI",
            _ => "—"
        };

        public static string Khz(double hz) => (hz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);

        public static string Db(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "—" : v.ToString("0.00", CultureInfo.InvariantCulture);

        public static string Limit(double min, double max)
        {
            bool hasMin = !double.IsNaN(min), hasMax = !double.IsNaN(max);
            if (hasMin && hasMax) return $"{Db(min)} … {Db(max)}";
            if (hasMin) return "≥ " + Db(min);
            if (hasMax) return "≤ " + Db(max);
            return "";
        }
    }
}
