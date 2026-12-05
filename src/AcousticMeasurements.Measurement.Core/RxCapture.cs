using System;

namespace AcousticMeasurements.Measurement
{
    /// <summary>
    /// SAYISAL SENSÖR VERİ SÖZLEŞMESİ — dış geliştiricinin bize verdiği tek nesne.
    ///
    /// Akış (sensör tarafı):
    ///   1. Sensörde almayı BAŞLAT.
    ///   2. DAQ pulse katarını gönderir (bizim taraf).
    ///   3. Katar bitince almayı DURDUR.
    ///   4. Alınan byte katarını kendi dönüşümünüzle VOLTA çevirin ve tek bir <see cref="RxCapture"/> olarak verin.
    ///
    /// DAQ ile sensör arasında ortak zaman tabanı GEREKMEZ: her pulse'un kayıttaki yeri, bilinen pulse planından
    /// sinyalin kendisinden bulunur (<see cref="RxPulseLocator"/>). Bu yüzden almanın katardan ÖNCE başlaması ve
    /// SONRA bitmesi yeterlidir; tam başlama anı önemli değildir.
    /// </summary>
    public sealed class RxCapture
    {
        /// <summary>
        /// Tüm katar boyunca kesintisiz örnekler, VOLT. Hangi noktanın gerilimi olduğu <see cref="InputGainDb"/> ile
        /// tanımlanır: sensörün iç (analog) kazancı varsa ya burada verin ya da örnekleri hidrofon çıkışına indirgeyin.
        /// </summary>
        public double[] Samples { get; set; } = Array.Empty<double>();

        /// <summary>Örnekleme hızı (Hz). Sensörün GERÇEK hızı; küçük saat sapmaları (ppm) konum bulmada izlenir.</summary>
        public double SampleRateHz { get; set; }

        /// <summary>
        /// Hidrofon çıkışı ile <see cref="Samples"/> arasındaki kazanç (dB, V/V). RX ön amfisi gibi BÖLÜNÜR.
        /// Örnekler zaten hidrofon çıkışı gerilimi ise 0.
        /// </summary>
        public double InputGainDb { get; set; }

        /// <summary>ADC tam ölçek (V, tepe). Verilirse kırpma denetlenir; null = denetlenmez.</summary>
        public double? FullScaleVolts { get; set; }

        /// <summary>Sensör adı / modeli (rapor için).</summary>
        public string? SensorName { get; set; }

        /// <summary>Sensör seri numarası (rapor için).</summary>
        public string? SerialNumber { get; set; }

        /// <summary>Almanın başladığı an (yalnız bilgi; hesapta KULLANILMAZ).</summary>
        public DateTime? StartedUtc { get; set; }

        /// <summary>Almanın bittiği an (yalnız bilgi).</summary>
        public DateTime? StoppedUtc { get; set; }

        public double DurationSec => SampleRateHz > 0 ? Samples.Length / SampleRateHz : 0;

        /// <summary>Sözleşme denetimi: sorun yoksa boş.</summary>
        public string[] Validate()
        {
            var p = new System.Collections.Generic.List<string>();
            if (Samples == null || Samples.Length == 0) p.Add("Samples boş.");
            if (!(SampleRateHz > 0) || double.IsInfinity(SampleRateHz)) p.Add("SampleRateHz pozitif ve sonlu olmalı.");
            if (double.IsNaN(InputGainDb) || double.IsInfinity(InputGainDb)) p.Add("InputGainDb sonlu olmalı.");
            if (FullScaleVolts.HasValue && !(FullScaleVolts.Value > 0)) p.Add("FullScaleVolts pozitif olmalı.");
            if (Samples != null)
                foreach (double v in Samples)
                    if (double.IsNaN(v) || double.IsInfinity(v)) { p.Add("Samples içinde NaN/sonsuz değer var."); break; }
            return p.ToArray();
        }
    }
}
