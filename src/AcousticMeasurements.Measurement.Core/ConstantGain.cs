using System;
using AcousticMeasurements.Contracts;

namespace AcousticMeasurements.Measurement
{
    /// <summary>Frekanstan bağımsız sabit kazanç (dB).</summary>
    public sealed class ConstantGain : IGainResponse
    {
        public ConstantGain(double gainDb)
        {
            if (double.IsNaN(gainDb) || double.IsInfinity(gainDb)) throw new ArgumentOutOfRangeException(nameof(gainDb));
            GainDb = gainDb;
            _linear = Math.Pow(10.0, gainDb / 20.0);
        }

        private readonly double _linear;

        public double GainDb { get; }
        public double LinearGain(double frequencyHz) => _linear;
        public bool IsInBand(double frequencyHz) => true;
        public double MinFrequencyHz => 0.0;
        public double MaxFrequencyHz => double.MaxValue;

        public static ConstantGain Unity { get; } = new ConstantGain(0.0);

        public override string ToString() => $"Constant {GainDb:F2} dB";
    }
}
