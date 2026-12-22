using System;
using System.Threading;
using AcousticMeasurements.Measurement.Acquisition;   // IDaqTx, IDigitalSensor (kütüphanede)

namespace DaqTxSayisalRx
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  DONANIMSIZ DENEME — gerçek ölçümde KULLANMAYIN.
    //
    //  SimulatedWater   : DAQ AO'nun gönderdiği dalgayı ve gönderim anını tutar ("su").
    //  SimulatedDaqTx   : IDaqTx — dalgayı suya bırakır (gerçek zamanlı bekler).
    //  SimulatedSensor  : IDigitalSensor — suyu KENDİ saatiyle örnekler: farklı hız, ppm saat kayması, kendi başlama anı,
    //                     iç kazanç, gürültü, ADC nicemleme ve kırpma. Yani DAQ ile ortak saat YOK (gerçek durum gibi).
    //
    //  Beklenen sonuç (kazançlar frekanstan bağımsız verildiği için, d = Havuz / Konum mesafesi):
    //    hidrofon çıkışı = AO × 10^(AcousticGainDb/20)          (AcousticGainDb: DAQ AO → HİDROFON ÇIKIŞI toplam kazanç)
    //    TVR = AcousticGainDb − PA(dB) − M_ref(f) + 20·log10(d)   [dB re 1 µPa·m/V]
    //    RVS = AcousticGainDb − PA(dB) − S(f)     + 20·log10(d)   [dB re 1 V/µPa]
    //  Sensörün iç kazancı (SensorGainDb) sonuca GİRMEZ, çünkü InputGainDb olarak bildirilir ve analizde bölünür.
    // ═══════════════════════════════════════════════════════════════════════════

    public sealed class SimulatedWater
    {
        private readonly object _lock = new object();
        private double[] _ao = Array.Empty<double>();
        private double _aoRate;
        private DateTime _aoStartUtc = DateTime.MinValue;

        /// <summary>DAQ AO → hidrofon çıkışı toplam kazanç (dB): PA + projektör + yayılım + hidrofon.</summary>
        public double AcousticGainDb { get; set; } = -10.0;

        /// <summary>Akustik gecikme (s) = d / c. Havuz / Konum'daki mesafeyle uyumlu verin.</summary>
        public double DelaySec { get; set; } = 1.0 / 1480.0;

        internal void Emit(double[] ao, double rate)
        {
            lock (_lock) { _ao = ao ?? Array.Empty<double>(); _aoRate = rate; _aoStartUtc = DateTime.UtcNow; }
        }

        /// <summary>Hidrofon çıkışı (V), mutlak zamanda (UTC saniye). AO gönderilmediyse 0.</summary>
        internal double HydrophoneVolts(double utcSeconds)
        {
            double[] ao; double rate; DateTime start;
            lock (_lock) { ao = _ao; rate = _aoRate; start = _aoStartUtc; }
            if (ao.Length == 0 || rate <= 0) return 0;
            double t = utcSeconds - (start - DateTime.UnixEpoch).TotalSeconds - DelaySec;   // AO zamanı
            double k = t * rate;
            if (k < 0 || k >= ao.Length - 1) return 0;
            int i = (int)k; double a = k - i;
            return Math.Pow(10, AcousticGainDb / 20.0) * (ao[i] * (1 - a) + ao[i + 1] * a);
        }
    }

    public sealed class SimulatedDaqTx : IDaqTx
    {
        private readonly SimulatedWater _water;
        private double _sec;
        public SimulatedDaqTx(SimulatedWater water) => _water = water;
        public string Model => "Benzetim DAQ (AO)";
        public string SerialNumber => "SIM-AO-01";

        public void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz)
        {
            _sec = sampleRateHz > 0 ? samplesVolts.Length / sampleRateHz : 0;
            _water.Emit(samplesVolts, sampleRateHz);
        }

        public void WaitGenerationDone(TimeSpan timeout) => Thread.Sleep(TimeSpan.FromSeconds(Math.Min(_sec, timeout.TotalSeconds)));
    }

    public sealed class SimulatedSensor : IDigitalSensor
    {
        private readonly SimulatedWater _water;
        private readonly Random _rnd = new Random(7);
        private DateTime _startUtc;

        public SimulatedSensor(SimulatedWater water) => _water = water;

        public string Name => "Benzetim sayısal sensör";
        public string SerialNumber => "SIM-RX-01";

        /// <summary>Bildirilen (nominal) örnekleme hızı.</summary>
        public double SampleRateHz { get; set; } = 250_000;

        /// <summary>Sensör saatinin DAQ'a göre kayması (ppm). Gerçekte bilinmez; analiz izler.</summary>
        public double ClockOffsetPpm { get; set; } = 80;

        /// <summary>Sensörün iç ön yükselteç kazancı (dB). InputGainDb olarak bildirilir.</summary>
        public double SensorGainDb { get; set; } = 20.0;

        /// <summary>Hidrofon çıkışındaki gürültü (V rms).</summary>
        public double NoiseVrms { get; set; } = 2e-5;

        /// <summary>ADC bit sayısı ve tam ölçek (V tepe).</summary>
        public int AdcBits { get; set; } = 16;
        public double? FullScaleVolts { get; set; } = 2.5;

        public double InputGainDb => SensorGainDb;

        public void StartCapture() => _startUtc = DateTime.UtcNow;

        public double[] StopCapture()
        {
            double t0 = (_startUtc - DateTime.UnixEpoch).TotalSeconds;
            double dur = (DateTime.UtcNow - _startUtc).TotalSeconds;
            double trueRate = SampleRateHz * (1 + ClockOffsetPpm * 1e-6);          // sensörün GERÇEK hızı
            int n = (int)(dur * trueRate);
            var x = new double[n];
            double g = Math.Pow(10, SensorGainDb / 20.0);
            double fs = FullScaleVolts ?? double.PositiveInfinity;
            double lsb = FullScaleVolts.HasValue ? 2 * FullScaleVolts.Value / Math.Pow(2, AdcBits) : 0;
            for (int i = 0; i < n; i++)
            {
                double u1 = 1.0 - _rnd.NextDouble(), u2 = _rnd.NextDouble();
                double noise = NoiseVrms * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
                double v = g * (_water.HydrophoneVolts(t0 + i / trueRate) + noise);   // sensör girişi × iç kazanç
                v = Math.Max(-fs, Math.Min(fs, v));                                     // kırpma
                if (lsb > 0) v = Math.Round(v / lsb) * lsb;                             // nicemleme
                x[i] = v;
            }
            return x;                                                                    // VOLT (sensör çıkışı)
        }
    }
}
