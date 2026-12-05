using System;
using AcousticMeasurements.Contracts;
using AcousticMeasurements.DaqSweep;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>TX dalgasının tepe değerleri: DAQ çıkışı (PA girişi) ve beklenen PA çıkışı (projektör uçları).</summary>
    public sealed class TxLimitResult
    {
        /// <summary>DAQ'a yazılacak dalganın en büyük |V| değeri (Vp).</summary>
        public double DaqPeakVp { get; init; }
        public double DaqPeakFrequencyHz { get; init; }

        /// <summary>Beklenen en büyük PA çıkışı = dilim tepesi × PA kazancı(f) (Vp).</summary>
        public double PaPeakVp { get; init; }
        public double PaPeakFrequencyHz { get; init; }

        /// <summary>PA kalibrasyonu seçili değil; varsayılan sabit kazançla hesaplandı.</summary>
        public bool PaGainAssumed { get; init; }
    }

    /// <summary>
    /// DAQ çıkış sınırı ve PA en büyük çıkışı denetimi için tepe değerler. Dalga Signal Editor'ün ürettiği TX paketidir
    /// (Pulse Amplitude ya da Calculated Tx — ikisinde de AO'ya giden gerçek örnekler).
    /// C:\Repos DaqSweepRunner'ın ölçüm sırasında yaptığı PA sınırı kontrolünün ölçüm ÖNCESİ karşılığı.
    /// </summary>
    public static class TxLimitCheck
    {
        public static TxLimitResult? Compute(DaqPulsePlan? plan, IGainResponse? powerAmplifier, double defaultPaGainDb)
        {
            if (plan == null || !plan.HasSamples || plan.Ao == null || plan.Slots.Count == 0) return null;
            var ao = plan.Ao;
            double defaultLinear = Math.Pow(10.0, defaultPaGainDb / 20.0);
            double daqPeak = 0, daqF = double.NaN, paPeak = 0, paF = double.NaN;

            foreach (var slot in plan.Slots)
            {
                int start = Math.Max(0, slot.StartSample);
                int end = Math.Min(ao.Length, slot.StartSample + slot.Length);
                double peak = 0;
                for (int i = start; i < end; i++)
                {
                    double a = Math.Abs(ao[i]);
                    if (a > peak) peak = a;
                }
                if (peak > daqPeak) { daqPeak = peak; daqF = slot.FrequencyHz; }

                double g = powerAmplifier != null ? powerAmplifier.LinearGain(slot.FrequencyHz) : defaultLinear;
                double pa = peak * (double.IsNaN(g) || g <= 0 ? defaultLinear : g);
                if (pa > paPeak) { paPeak = pa; paF = slot.FrequencyHz; }
            }

            return new TxLimitResult
            {
                DaqPeakVp = daqPeak, DaqPeakFrequencyHz = daqF,
                PaPeakVp = paPeak, PaPeakFrequencyHz = paF,
                PaGainAssumed = powerAmplifier == null
            };
        }
    }
}
