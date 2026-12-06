using System;
using System.Threading;

namespace OwnDaqIntegration
{
    /// <summary>
    /// SİZİN DAQ sürücünüzün ölçüme açılan yüzü. Kendi sürücünüzü bu arayüzle sarın (adaptör); ölçüm kodu yalnız bunu görür.
    ///
    /// Sözleşme:
    ///  • Tüm değerler VOLT. AO örnekleri DAQ çıkış gerilimi (= güç amfisi girişi), AI örnekleri DAQ giriş gerilimi.
    ///  • AI kaydı AO'dan ÖNCE başlar, AO bittikten SONRA durur; arada KESİNTİSİZ örnek alınır.
    ///  • TX ile RX arasında ortak saat / tetik GEREKMEZ: pulse'lar RX kaydında sinyalin kendisinden bulunur.
    /// </summary>
    public interface IMeasurementDaq
    {
        /// <summary>Kayıtta görünür (manifest "Acquisition" bloğu).</summary>
        string Model { get; }
        string SerialNumber { get; }

        /// <summary>AI kaydını başlatır: kesintisiz, <paramref name="sampleRateHz"/> hızında, ±<paramref name="rangeVolts"/> aralığında.</summary>
        void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts);

        /// <summary>AO'ya dalgayı bir kez (sonlu) yazar ve gönderimi BAŞLATIR. Beklemez.</summary>
        void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz);

        /// <summary>AO gönderimi bitene kadar bekler.</summary>
        void WaitGenerationDone(TimeSpan timeout);

        /// <summary>AI kaydını durdurur ve başlangıçtan beri alınan TÜM örnekleri (volt) döner.</summary>
        double[] StopAcquisition();
    }

    /// <summary>Kanal ve zamanlama ayarları (sizin donanımınıza göre).</summary>
    public sealed class DaqChannels
    {
        public string AoChannel { get; set; } = "ao0";
        public string AiChannel { get; set; } = "ai0";

        /// <summary>AI örnekleme hızı (Hz). 0 = AO ile aynı. Farklı olabilir; analiz AI hızını kullanır.</summary>
        public double AiSampleRateHz { get; set; }

        /// <summary>AI aralığı (±V). Analiz kırpılan pulse'ları "HATALI (Ölçüm)" sayar.</summary>
        public double AiRangeVolts { get; set; } = 10.0;

        /// <summary>AO'dan önce sessiz ön kayıt (s) — gürültü tabanı için gerekir (10–50 ms).</summary>
        public double PreRecordSec { get; set; } = 0.02;

        /// <summary>Son pulse'un varışından sonra ek kayıt payı (s).</summary>
        public double TailMarginSec { get; set; } = 0.005;
    }

    /// <summary>
    /// DONANIMSIZ DENEME için benzetim DAQ'ı: AI = AO × 10^(AcousticGainDb/20), DelaySec gecikmeli, + gürültü.
    /// Gerçek sürücünüz hazır olana kadar akışı uçtan uca denemek için kullanın; ölçümde KULLANMAYIN.
    ///
    /// Beklenen sonuç (frekanstan bağımsız kazanç verildiği için):
    ///   TVR (dB re 1 µPa·m/V) = AcousticGainDb − PA(dB) − RX zinciri(dB) − M_ref(f) + 20·log10(d)
    ///   RVS (dB re 1 V/µPa)   = AcousticGainDb − PA(dB) − RX zinciri(dB) − S(f)     + 20·log10(d)
    /// </summary>
    public sealed class SimulatedDaq : IMeasurementDaq
    {
        private double[] _ao = Array.Empty<double>();
        private double _aoRate, _aiRate;
        private DateTime _aiStart, _aoStart;
        private readonly Random _rnd = new Random(1);

        /// <summary>DAQ çıkışından DAQ girişine toplam kazanç (dB): PA + akustik yol + hidrofon + RX zinciri.</summary>
        public double AcousticGainDb { get; set; } = -40.0;

        /// <summary>Akustik gecikme (s) — d / c. Havuz / Konum mesafesiyle uyumlu verin (ör. 1 m / 1480 m/s).</summary>
        public double DelaySec { get; set; } = 1.0 / 1480.0;

        /// <summary>Gürültü (V rms).</summary>
        public double NoiseVrms { get; set; } = 1e-5;

        public string Model => "Benzetim DAQ";
        public string SerialNumber => "SIM-0001";

        public void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts)
        {
            _aiRate = sampleRateHz;
            _aiStart = DateTime.UtcNow;
        }

        public void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz)
        {
            _ao = samplesVolts ?? Array.Empty<double>();
            _aoRate = sampleRateHz;
            _aoStart = DateTime.UtcNow;
        }

        public void WaitGenerationDone(TimeSpan timeout)
        {
            double sec = _aoRate > 0 ? _ao.Length / _aoRate : 0;
            Thread.Sleep(TimeSpan.FromSeconds(Math.Min(sec, timeout.TotalSeconds)));
        }

        public double[] StopAcquisition()
        {
            double total = (DateTime.UtcNow - _aiStart).TotalSeconds;
            double aoOffset = (_aoStart - _aiStart).TotalSeconds + DelaySec;     // AO'nun AI kaydındaki başlangıcı + akustik gecikme
            int n = (int)(total * _aiRate);
            var x = new double[n];
            double g = Math.Pow(10, AcousticGainDb / 20.0);
            for (int i = 0; i < n; i++)
            {
                double u1 = 1.0 - _rnd.NextDouble(), u2 = _rnd.NextDouble();
                double noise = NoiseVrms * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
                double tAo = (i / _aiRate - aoOffset) * _aoRate;                  // AO örnek indeksi (kesirli)
                double s = 0;
                if (tAo >= 0 && tAo < _ao.Length - 1)
                {
                    int k = (int)tAo; double a = tAo - k;
                    s = _ao[k] * (1 - a) + _ao[k + 1] * a;
                }
                x[i] = g * s + noise;
            }
            return x;
        }
    }
}
