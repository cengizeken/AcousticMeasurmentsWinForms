using System;
using System.Threading;
using System.Threading.Tasks;
using AcousticMeasurements.Measurement;               // RxCapture
using AcousticMeasurements.Measurement.Acquisition;   // TxRxData, ExternalRxSource, TxRxAcquisition
using DaqTxSayisalRx;                                 // SimulatedWater, SimulatedDaqTx, SimulatedSensor (Simulation.cs, bağlantılı)

namespace DisTxRxOlay
{
    /// <summary>
    /// SİZİN dış sisteminizin ölçüme açılan yüzü: TX'i gönderen ve RX'i alan şey (DAQ + FTDI sürücünüz, ayrı bir süreç,
    /// ağdaki bir cihaz …). Gönder / al bittiğinde TX ve RX dizilerini <see cref="DataReady"/> olayıyla verir.
    ///
    /// Gerçek sistemde bu arayüzü kendi sınıfınız uygular. Olay herhangi bir iş parçacığından gelebilir.
    /// </summary>
    public interface IExternalTxRxSystem
    {
        /// <summary>Kayıt ve rapor için ad.</summary>
        string Name { get; }

        /// <summary>
        /// Ölçümü başlatır ve HEMEN döner: RX almayı başlat → TX dalgasını gönder → son pulse'tan sonra RX'i durdur.
        /// Bitince <see cref="DataReady"/>, hata olursa <see cref="Failed"/> tetiklenir.
        /// </summary>
        /// <param name="txVolts">Kontrolün ürettiği TX dalgası (ctx.TxPackage.Samples), VOLT.</param>
        /// <param name="txSampleRateHz">ctx.TxPackage.SampleRate.</param>
        /// <param name="acousticDelaySec">Projektör → hidrofon yayılma süresi (d / c): RX en az bu kadar uzun sürmeli.</param>
        void StartMeasurement(double[] txVolts, double txSampleRateHz, double acousticDelaySec);

        /// <summary>Gönder / al bitti: TX ve RX dizileri.</summary>
        event EventHandler<TxRxData>? DataReady;

        /// <summary>Gönder / al yapılamadı.</summary>
        event EventHandler<Exception>? Failed;
    }

    /// <summary>
    /// DONANIMSIZ DENEME: dış sistemi benzetir. İçeride DaqTxSayisalRx örneğinin benzetimini kullanır (DAQ AO + kendi saati olan
    /// 250 kHz sayısal sensör, 20 dB iç kazanç), gönder / al bitince <see cref="DataReady"/>'yi ARKA PLAN iş parçacığından tetikler.
    /// </summary>
    public sealed class SimulatedExternalSystem : IExternalTxRxSystem
    {
        private readonly SimulatedDaqTx _ao;
        private readonly SimulatedSensor _sensor;

        public SimulatedExternalSystem(SimulatedWater water)
        {
            _ao = new SimulatedDaqTx(water);
            _sensor = new SimulatedSensor(water) { SampleRateHz = 250_000, SensorGainDb = 20 };
        }

        public string Name => "Benzetim dış sistem";

        /// <summary>Dış sistemin sensörü (deneme için: iç kazanç, gürültü …).</summary>
        public SimulatedSensor Sensor => _sensor;

        /// <summary>Deneme için: dış sistemin TX'i kontrolün dalgasından farklı göndermesi (genlik çarpanı).</summary>
        public double TxScale { get; set; } = 1.0;

        public event EventHandler<TxRxData>? DataReady;
        public event EventHandler<Exception>? Failed;

        public void StartMeasurement(double[] txVolts, double txSampleRateHz, double acousticDelaySec)
        {
            double[] sent = (double[])txVolts.Clone();
            if (TxScale != 1.0) for (int i = 0; i < sent.Length; i++) sent[i] *= TxScale;

            Task.Run(() =>
            {
                try
                {
                    // Dış sistemin kendi gönder / al sırası (burada kütüphanenin yardımcısıyla benzetildi):
                    // RX başlar → 50 ms → TX → d/c + 20 ms → RX durur.
                    var rx = new ExternalRxSource(_sensor);
                    RxCapture cap = TxRxAcquisition.Acquire(_ao, rx, sent, txSampleRateHz, acousticDelaySec);

                    DataReady?.Invoke(this, new TxRxData
                    {
                        Tx = sent,                              // gönderilen dalga (volt)
                        TxSampleRateHz = txSampleRateHz,
                        Rx = cap.Samples,                       // alınan kayıt (volt)
                        RxSampleRateHz = cap.SampleRateHz,      // sensörün GERÇEK hızı
                        RxInputGainDb = cap.InputGainDb,        // sensör iç kazancı
                        RxFullScaleVolts = cap.FullScaleVolts,
                        SourceName = Name + " · " + _sensor.Name,
                        SerialNumber = _sensor.SerialNumber,
                        StartedUtc = cap.StartedUtc,
                        StoppedUtc = cap.StoppedUtc
                    });
                }
                catch (Exception ex) { Failed?.Invoke(this, ex); }
            });
        }
    }
}
