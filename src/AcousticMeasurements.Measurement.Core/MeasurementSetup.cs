using System;
using AcousticMeasurements.Contracts;
using AcousticMeasurements.DaqSweep;
using AcousticMeasurements.Physics;
using AcousticMeasurements.Recipes;

namespace AcousticMeasurements.Measurement
{
    /// <summary>Ölçüm türü.</summary>
    public enum AcousticMeasurementKind
    {
        /// <summary>Hidrofon alma duyarlılığı, dB re 1 V/µPa. Bilinen taraf: projektör S(f).</summary>
        Rvs,

        /// <summary>Projektör gönderme gerilim yanıtı, dB re 1 µPa·m/V. Bilinen taraf: referans hidrofon M(f).</summary>
        Tvr
    }

    /// <summary>Akustik kurulum: TX–RX mesafesi, ses hızı, yansımasız süre, su.</summary>
    public sealed class AcousticSetup
    {
        /// <summary>Geometrik TX–RX mesafesi (m).</summary>
        public double TxRxDistanceM { get; set; } = double.NaN;

        /// <summary>Ses hızı (m/s).</summary>
        public double SoundSpeedMps { get; set; } = 1480.0;

        /// <summary>Yansımasız süre (s): ilk yansıma − direkt varış. NaN = bilinmiyor.</summary>
        public double EchoFreeTimeSec { get; set; } = double.NaN;

        /// <summary>Su koşulları (absorpsiyon için; null = uygulanmaz).</summary>
        public WaterConditions? Water { get; set; }

        /// <summary>Havuz geometrisinden (C:\Repos TankGeometry + EchoFreeZoneCalculator).</summary>
        public static AcousticSetup FromTank(TankGeometry tank, WaterConditions? water = null)
        {
            if (tank == null) throw new ArgumentNullException(nameof(tank));
            var efz = EchoFreeZoneCalculator.Compute(tank);
            return new AcousticSetup
            {
                TxRxDistanceM = tank.TxRxDistanceMeters,
                SoundSpeedMps = tank.SoundSpeed,
                EchoFreeTimeSec = efz.EchoFreeTimeSec,
                Water = water
            };
        }

        public double DirectDelaySec => TxRxDistanceM / SoundSpeedMps;
    }

    /// <summary>Kalibrasyonlar (C:\Repos Contracts arayüzleri).</summary>
    public sealed class CalibrationSet
    {
        /// <summary>RVS'de bilinen projektör S(f). TVR'de bilgi amaçlı (verilmezse kullanılmaz).</summary>
        public IProjectorResponse? Projector { get; set; }

        /// <summary>TVR'de bilinen referans hidrofon M(f). RVS'de bilgi amaçlı.</summary>
        public IHydrophoneSensitivity? Hydrophone { get; set; }

        /// <summary>Güç amfisi kazancı (TX komutu → projektör sürüşü). Zorunlu.</summary>
        public IGainResponse? PowerAmplifier { get; set; }

        /// <summary>
        /// RX zinciri kazancı (hidrofon → edinim). null ise <see cref="RxCapture.InputGainDb"/> sabit kazancı kullanılır
        /// (sayısal sensör); analog zincirde Filtre / Ön Amfi kalibrasyonu.
        /// </summary>
        public IGainResponse? RxChain { get; set; }
    }

    /// <summary>Bir RVS/TVR ölçümünün tam tanımı — analog (DAQ) ve sayısal sensör yolları ORTAK.</summary>
    public sealed class MeasurementSetup
    {
        public AcousticMeasurementKind Kind { get; set; } = AcousticMeasurementKind.Rvs;

        /// <summary>
        /// Gönderilen pulse katarı (C:\Repos DaqPulsePlan): her pulse'un şekli (frekans, PW, pencere, genlik Vp)
        /// ve katar içindeki başlangıç örneği. Signal Editor'den PsgDaqPlanMapper.Describe ile üretilir.
        /// </summary>
        public DaqPulsePlan? Plan { get; set; }

        public CalibrationSet Calibrations { get; set; } = new CalibrationSet();

        public AcousticSetup Acoustics { get; set; } = new AcousticSetup();

        /// <summary>
        /// Reçete (null = C:\Repos varsayılan matched-filter analizörleri). Verilirse her pulse frekansı için reçetenin
        /// profili (ya da varsayılan profili) kullanılır: genlik kestiricisi, ölçüm penceresi, kararlı rejim, kapı,
        /// kalite kuralları, mesafe kuralı, yansıma kaynağı, emilim — C:\Repos RecipePulseAnalyzer (Offline ile aynı çekirdek).
        /// Yükleme: <c>MeasurementRecipeRepository.Load(path)</c> ya da <c>new RecipeCatalog().Find(key).Recipe</c>.
        /// </summary>
        public MeasurementRecipe? Recipe { get; set; }

        /// <summary>İzlenebilirlik: reçete dosyası ve SHA-256 (RecipeCatalogEntry'den; isteğe bağlı).</summary>
        public string? RecipeFile { get; set; }
        public string? RecipeSha256 { get; set; }

        /// <summary>Yöntem damgası: reçete "Id@Sürüm" ya da "default/matched-filter" (C:\Repos manifest ile aynı).</summary>
        public string MethodKey => Recipe?.Key ?? RecipeCatalog.DefaultKey;

        /// <summary>TVR/RVS normalizasyon mesafesi (m).</summary>
        public double ReferenceDistanceM { get; set; } = 1.0;
    }
}
