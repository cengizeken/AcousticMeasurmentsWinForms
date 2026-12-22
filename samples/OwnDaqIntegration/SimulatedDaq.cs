using System;
using System.Threading;
using AcousticMeasurements.Measurement.Acquisition;   // IMeasurementDaq (kütüphanede)

namespace OwnDaqIntegration
{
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
