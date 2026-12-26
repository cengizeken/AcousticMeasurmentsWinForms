using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AcousticMeasurements.Measurement.Acquisition;   // TxRxData, TxRxAcquisition, DaqRxSource, ExternalRxSource
using DaqTxSayisalRx;                                 // SimulatedWater, SimulatedDaqTx, SimulatedSensor (Simulation.cs, bağlantılı)
using OwnDaqIntegration;                              // SimulatedDaq (SimulatedDaq.cs, bağlantılı)

namespace ReferansSetiY1Benzetim
{
    /// <summary>Y1'in bir konumu.</summary>
    public sealed record Y1Position(string Id, double DistanceM);

    /// <summary>
    /// Y1'İN BENZETİMİ: robot kolu + DAQ (TX ve referans RX) + FTDI (HUT, sayısal hidrofon).
    ///
    /// Gerçek Y1'de bu sınıfın yerini robot, DAQ ve FTDI sürücüleri alır; ölçüm akışı (MainForm) aynı kalır.
    ///
    /// Benzetimin "fiziği" (sabit, frekanstan bağımsız):
    ///   hidrofon çıkışı / DAQ AO çıkışı = −60 dB − 20·lg d          (projektör TVR + referans M + PA, birlikte)
    ///   referans RX (DAQ AI)  = hidrofon çıkışı + PreampGainDb       (Filtre / Ön Amfi)
    ///   HUT RX (FTDI, volt)   = hidrofon çıkışı + HutOffsetDb        (HUT, referanstan HutOffsetDb daha duyarlı)
    /// Beklenen: M_test(f) = M_ref(f) + HutOffsetDb, her konumda.
    /// Kontrolde Filtre / Ön Amfi kalibrasyonu SEÇİLMEMELİ (varsayılan 20 dB) ya da PreampGainDb'ye eşit sabit olmalı.
    /// </summary>
    public sealed class Y1Simulator
    {
        private readonly SimulatedDaq _daq = new SimulatedDaq { NoiseVrms = 1e-5 };
        private readonly SimulatedWater _water = new SimulatedWater();
        private readonly SimulatedDaqTx _ao;
        private readonly SimulatedSensor _hut;

        public Y1Simulator()
        {
            _ao = new SimulatedDaqTx(_water);
            // Sayısal hidrofon: kendi saati (+80 ppm), 250 kHz, iç kazanç 0 dB, 16 bit ±20 mV.
            _hut = new SimulatedSensor(_water) { SampleRateHz = 250_000, ClockOffsetPpm = 80, SensorGainDb = 0, NoiseVrms = 2e-6, FullScaleVolts = 0.02 };
        }

        /// <summary>Referans RX zincirinin (Filtre / Ön Amfi) kazancı (dB). Kontroldeki değerle aynı olmalı.</summary>
        public double PreampGainDb { get; set; } = 20.0;

        /// <summary>HUT'un referanstan ne kadar daha duyarlı olduğu (dB). Sonuç M_ref + bu değer çıkmalı.</summary>
        public double HutOffsetDb { get; set; } = 5.0;

        /// <summary>Robotun şu anki konumu.</summary>
        public Y1Position? Current { get; private set; }

        /// <summary>"K1 1.0" satırlarından konum listesi (kimlik ve d, m). Boş ve # ile başlayan satırlar atlanır.</summary>
        public static List<Y1Position> ParsePositions(string text)
        {
            var list = new List<Y1Position>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var parts = line.Split(new[] { ' ', '\t', ';', '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2 || !double.TryParse(parts[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || !(d > 0))
                    throw new FormatException($"Konum satırı okunamadı: \"{line}\" (biçim: K1 1.0).");
                list.Add(new Y1Position(parts[0], d));
            }
            if (list.Count == 0) throw new FormatException("Konum listesi boş.");
            if (list.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                throw new FormatException("Konum kimlikleri tekrarlı.");
            return list;
        }

        /// <summary>Robotu konuma götürür (benzetimde anında).</summary>
        public void MoveTo(Y1Position p) => Current = p;

        private double HydrophoneGainDb => -60.0 - 20 * Math.Log10(Current?.DistanceM ?? 1.0);
        private double DelaySec => (Current?.DistanceM ?? 1.0) / 1480.0;

        /// <summary>REFERANS hidrofon: DAQ AO ile gönder, DAQ AI ile al.</summary>
        public TxRxData SendAndReceiveDaq(double[] txVolts, double txSampleRateHz)
        {
            if (Current == null) throw new InvalidOperationException("Önce MoveTo.");
            _daq.AcousticGainDb = HydrophoneGainDb + PreampGainDb;
            _daq.DelaySec = DelaySec;
            var cap = TxRxAcquisition.Acquire(_daq, new DaqRxSource(_daq, "ai0", 0, 10.0), txVolts, txSampleRateHz, DelaySec);
            return new TxRxData(txVolts, cap.Samples, cap.SampleRateHz, 0, 10.0) { SourceName = "Y1 DAQ AI (benzetim)", SerialNumber = _daq.SerialNumber };
        }

        /// <summary>HUT (sayısal hidrofon): DAQ AO ile gönder, FTDI'dan volt olarak al.</summary>
        public TxRxData SendAndReceiveFtdi(double[] txVolts, double txSampleRateHz)
        {
            if (Current == null) throw new InvalidOperationException("Önce MoveTo.");
            _water.AcousticGainDb = HydrophoneGainDb + HutOffsetDb;
            _water.DelaySec = DelaySec;
            var cap = TxRxAcquisition.Acquire(_ao, new ExternalRxSource(_hut), txVolts, txSampleRateHz, DelaySec);
            return new TxRxData(txVolts, cap.Samples, cap.SampleRateHz, cap.InputGainDb, cap.FullScaleVolts)
            { SourceName = "Y1 FTDI (benzetim)", SerialNumber = _hut.SerialNumber };
        }
    }
}
