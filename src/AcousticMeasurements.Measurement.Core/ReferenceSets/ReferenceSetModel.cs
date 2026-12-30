using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcousticMeasurements.Measurement.ReferenceSets
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  REFERANS SETİ — çok konumlu yerine koyma (docs/Referans-Seti-Senaryosu.md)
    //
    //  Referans hidrofon bir kez daldırılır, n konumda ölçülür → Referans Seti (RS) kaydedilir.
    //  Sonra (1 yıl içinde) HUT aynı konumlarda ölçülür; her konum kendi referans ölçümüyle (RO) eşleşir.
    //
    //  Bu dosya yalnız VERİ modelidir (UI'sız). Kayıt: ReferenceSetStore · denetim / eşleştirme: ReferenceSetChecks ·
    //  set oluşturma: ReferenceSetBuilder.
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Setin durumu. Yalnız TAMAMLANMIŞ setler kaydedilir; kurulum değişince set geçersiz işaretlenir.</summary>
    public enum ReferenceSetStatus
    {
        /// <summary>Kullanılabilir (yaşı ayrıca denetlenir).</summary>
        Valid,
        /// <summary>Kullanıcı geçersiz işaretledi (ör. projektör söküldü). HUT ölçümünde kullanılamaz.</summary>
        Invalidated
    }

    /// <summary>Bir cihazın kimliği (referans hidrofon, projektör, HUT).</summary>
    public sealed class DeviceIdentity
    {
        public string Name { get; set; } = "";
        public string SerialNumber { get; set; } = "";

        /// <summary>Ad ve seri no aynı mı (büyük / küçük harf ve baş / son boşluklar yok sayılır).</summary>
        public bool SameAs(DeviceIdentity? other) =>
            other != null && Norm(Name) == Norm(other.Name) && Norm(SerialNumber) == Norm(other.SerialNumber);

        public override string ToString() =>
            string.IsNullOrWhiteSpace(SerialNumber) || (Name ?? "").IndexOf(SerialNumber.Trim(), StringComparison.OrdinalIgnoreCase) >= 0
                ? Name ?? "" : Name + " SN" + SerialNumber;

        internal static string Norm(string? s) => (s ?? "").Trim().ToUpperInvariant();
    }

    /// <summary>
    /// Bir kalibrasyonun kimliği (referans hidrofon M(f), güç amfisi, Filtre / Ön Amfi). Dosya içeriğinin SHA-256'sı
    /// verildiyse karşılaştırma ona göre yapılır; yoksa etiket + dosya yolu.
    /// </summary>
    public sealed class CalibrationFingerprint
    {
        /// <summary>Ekranda görünen ad (ör. "D140H_MS-PE-63879_SN57771…json", "Sabit 40 dB").</summary>
        public string Label { get; set; } = "";
        public string? FilePath { get; set; }
        /// <summary>Dosya içeriğinin SHA-256'sı (küçük harf onaltılık). Sabit değerli kalibrasyonlarda null.</summary>
        public string? Sha256 { get; set; }

        /// <summary>Aynı kalibrasyon mu. İkisinde de SHA varsa SHA; yoksa etiket ve dosya yolu.</summary>
        public bool SameAs(CalibrationFingerprint? other)
        {
            if (other == null) return false;
            if (!string.IsNullOrEmpty(Sha256) && !string.IsNullOrEmpty(other.Sha256))
                return string.Equals(Sha256, other.Sha256, StringComparison.OrdinalIgnoreCase);
            return DeviceIdentity.Norm(Label) == DeviceIdentity.Norm(other.Label)
                && string.Equals((FilePath ?? "").Trim(), (other.FilePath ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString() => Label;
    }

    /// <summary>Sinyal planının bir pulse'u (setin kimliğinin parçası).</summary>
    public sealed class PlanPulse
    {
        public double FrequencyHz { get; set; }
        public double PulseWidthSec { get; set; }
        public double PriSec { get; set; }
    }

    /// <summary>Sinyal planının parmak izi: pulse'lar (sırayla), TX genliği, örnekleme hızı.</summary>
    public sealed class SignalPlanFingerprint
    {
        public List<PlanPulse> Pulses { get; set; } = new List<PlanPulse>();
        /// <summary>TX tepe genliği (V, DAQ çıkışı).</summary>
        public double TxVp { get; set; }
        public double TxSampleRateHz { get; set; }

        [JsonIgnore]
        public IEnumerable<double> Frequencies => Pulses.Select(p => p.FrequencyHz);
    }

    /// <summary>Bir frekansta referans ölçümünün sonucu.</summary>
    public sealed class ReferencePoint
    {
        public double FrequencyHz { get; set; }

        /// <summary>L_ref = 20·lg(U_hidrofon / V_sürüş), dB (koşu satırındaki LevelDb).</summary>
        public double LevelDb { get; set; } = double.NaN;

        /// <summary>Referans hidrofonun kalibrasyonu M_ref(f), dB re 1 V/µPa (set oluşturulurken).</summary>
        public double ReferenceSensitivityDb { get; set; } = double.NaN;

        /// <summary>Projektörün bu konumdan türetilen TVR'ı: L_ref − M_ref + 20·lg d, dB re 1 µPa·m/V. Yalnız gösterim ve denetim.</summary>
        public double TvrDb { get; set; } = double.NaN;

        public bool IsValid { get; set; }
        public string Reason { get; set; } = "";
    }

    /// <summary>Bir konumdaki referans ölçümü (RO).</summary>
    public sealed class ReferencePosition
    {
        /// <summary>Y1'in konum kimliği (ör. "K3"). Eşleştirme bununla yapılır (büyük / küçük harf yok sayılır).</summary>
        public string Id { get; set; } = "";

        /// <summary>TX–RX mesafesi (m), Y1'den.</summary>
        public double DistanceM { get; set; } = double.NaN;

        /// <summary>İsteğe bağlı koordinatlar (m), Y1'den. Yalnız bilgi.</summary>
        public double? X { get; set; }
        public double? Y { get; set; }
        public double? Z { get; set; }

        /// <summary>Koşu klasörü (C:\Repos biçimi, …_DAQ-RVS). Yerine koyma hesabı bu koşuyu kullanır.</summary>
        public string RunFolder { get; set; } = "";

        public DateTime MeasuredUtc { get; set; }

        public List<ReferencePoint> Points { get; set; } = new List<ReferencePoint>();

        [JsonIgnore]
        public bool AllValid => Points.Count > 0 && Points.All(p => p.IsValid);

        /// <summary>Bu frekanstaki nokta (±tolerans).</summary>
        public ReferencePoint? PointAt(double frequencyHz, double toleranceHz = 0.5) =>
            Points.FirstOrDefault(p => Math.Abs(p.FrequencyHz - frequencyHz) <= toleranceHz);

        internal static string NormId(string? id) => (id ?? "").Trim().ToUpperInvariant();
    }

    /// <summary>Konumlar arası TVR tutarlılığı (uzak alanda, yansımasız: bütün konumlarda aynı olmalı).</summary>
    public sealed class TvrConsistency
    {
        /// <summary>Frekans başına en büyük − en küçük TVR farkının en kötüsü (dB).</summary>
        public double MaxSpreadDb { get; set; } = double.NaN;
        public double WorstFrequencyHz { get; set; } = double.NaN;
        /// <summary>En kötü frekansta ortalamadan en uzak konum.</summary>
        public string WorstPositionId { get; set; } = "";
        /// <summary>Frekans başına fark (dB).</summary>
        public List<TvrSpreadPoint> PerFrequency { get; set; } = new List<TvrSpreadPoint>();
    }

    public sealed class TvrSpreadPoint
    {
        public double FrequencyHz { get; set; }
        public double SpreadDb { get; set; }
        public double MeanTvrDb { get; set; }
    }

    /// <summary>Referans Seti — reference-set.json'ın içeriği.</summary>
    public sealed class ReferenceSet
    {
        public const string SchemaName = "AcousticMeasurements.ReferenceSet";
        public const int CurrentSchemaVersion = 1;

        public string Schema { get; set; } = SchemaName;
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        /// <summary>
        /// Göreli koşu yollarının kökü (dosya klasörüne göre, ör. "..\.."; farklı sürücüde mutlak). Depo yazar ve okur;
        /// okunduktan sonra null'dır (yollar mutlak).
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RunFoldersBase { get; set; }

        /// <summary>Kimlik = klasör adı (RS_&lt;referans&gt;_&lt;projektör&gt;_&lt;tarih&gt;).</summary>
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";

        public ReferenceSetStatus Status { get; set; } = ReferenceSetStatus.Valid;
        public string? InvalidatedReason { get; set; }
        public DateTime? InvalidatedUtc { get; set; }

        public DateTime CreatedUtc { get; set; }
        public DateTime CompletedUtc { get; set; }

        /// <summary>Geçerlilik süresi (gün). Set bu süre sonunda HUT ölçümünde kullanılamaz.</summary>
        public int ValidityDays { get; set; } = 365;

        [JsonIgnore]
        public DateTime ExpiresUtc => CompletedUtc.AddDays(ValidityDays);

        public DeviceIdentity ReferenceHydrophone { get; set; } = new DeviceIdentity();
        public CalibrationFingerprint ReferenceCalibration { get; set; } = new CalibrationFingerprint();
        public DeviceIdentity Projector { get; set; } = new DeviceIdentity();
        public CalibrationFingerprint? PowerAmplifier { get; set; }
        /// <summary>Referans ölçümlerinin RX zinciri (DAQ AI → Filtre / Ön Amfi).</summary>
        public CalibrationFingerprint? FilterPreAmplifier { get; set; }

        public SignalPlanFingerprint SignalPlan { get; set; } = new SignalPlanFingerprint();

        public double? WaterTemperatureC { get; set; }
        public double? SoundSpeedMps { get; set; }

        public string? Operator { get; set; }

        /// <summary>Ölçümün yapıldığı havuz (kontrolün <c>PoolName</c>'i); boş = belirtilmedi.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Pool { get; set; }
        public string? Notes { get; set; }

        public List<ReferencePosition> Positions { get; set; } = new List<ReferencePosition>();
        public TvrConsistency? TvrConsistency { get; set; }

        /// <summary>Konum kimliğiyle (büyük / küçük harf yok sayılır).</summary>
        public ReferencePosition? Position(string id)
        {
            string n = ReferencePosition.NormId(id);
            return Positions.FirstOrDefault(p => ReferencePosition.NormId(p.Id) == n);
        }

        public override string ToString() => $"{Id} · {Label} · {Positions.Count} konum · {CompletedUtc:yyyy-MM-dd}";
    }

    /// <summary>reference-set.json için JSON ayarları.</summary>
    public static class ReferenceSetJson
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,   // NaN
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };
    }
}
