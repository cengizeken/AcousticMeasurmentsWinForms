using System;
using System.Collections.Generic;
using AcousticMeasurements.Calibration;
using AcousticMeasurements.Contracts;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Models;

namespace AcousticMeasurements.WinForms.SignalEditor.Logic
{
    /// <summary>
    /// MeasurementCalibrationContext'teki PA / Filtre-Ön Amfi yanıtını (IGainResponse) PSG WinForms editörünün
    /// beklediği <see cref="FrequencyGainProfile"/>'a çevirir. C:\Repos Avalonia Signal Editor'ün kuralları:
    /// bağlamda seçim yoksa PA = sabit 40 dB, Filtre/Ön Amfi = sabit 20 dB; tablo dışı frekansta kazanç kenara
    /// kenetlenir (PSG GainResponseFactory varsayılanı Clamp — aynı davranış).
    /// </summary>
    public static class GainProfileBridge
    {
        public const double DefaultPowerAmplifierGainDb = 40.0;
        public const double DefaultFilterPreAmplifierGainDb = 20.0;

        private const int PointsPerDecade = 48;
        private const int MaxPoints = 512;

        /// <param name="response">Bağlamdaki yanıt (null = seçim yok).</param>
        /// <param name="source">Bağlamdaki kaynak adı (dosya adı ya da "Constant x dB").</param>
        /// <param name="defaultGainDb">Seçim yokken kullanılacak sabit kazanç.</param>
        /// <param name="defaultName">Seçim yokken profil adı.</param>
        public static FrequencyGainProfile ToProfile(IGainResponse? response, string? source, double defaultGainDb, string defaultName)
        {
            if (response == null)
                return FrequencyGainProfile.Constant(defaultGainDb, defaultName);

            string name = string.IsNullOrWhiteSpace(source) ? defaultName : source!;

            if (response is UnityGain)
                return FrequencyGainProfile.Unity(name);

            if (response is ConstantGain ||
                (source != null && source.StartsWith("Constant", StringComparison.OrdinalIgnoreCase)))
                return FrequencyGainProfile.Constant(SafeGainDb(response, 1000.0, 0.0), name);

            var points = new List<CalibrationPoint>();
            if (response is TabulatedGainResponse tab && tab.CalibrationFrequenciesHz != null && tab.CalibrationFrequenciesHz.Count >= 2)
            {
                foreach (double f in tab.CalibrationFrequenciesHz)
                    AddPoint(points, response, f);
            }

            if (points.Count < 2)
                SampleLog(points, response);

            if (points.Count == 0)
                return FrequencyGainProfile.Constant(SafeGainDb(response, 1000.0, 0.0), name);
            if (points.Count == 1)
                return FrequencyGainProfile.Constant(points[0].Kazanc, name);

            return new FrequencyGainProfile
            {
                Name = name,
                Mode = GainProfileMode.CalibrationTable,
                Data = points
            };
        }

        private static void AddPoint(List<CalibrationPoint> points, IGainResponse response, double fHz)
        {
            if (!(fHz > 0.0) || double.IsInfinity(fHz)) return;
            double db = SafeGainDb(response, fHz, double.NaN);
            if (double.IsNaN(db) || double.IsInfinity(db)) return;
            points.Add(new CalibrationPoint { Frekans = fHz, Kazanc = db });
        }

        private static void SampleLog(List<CalibrationPoint> points, IGainResponse response)
        {
            points.Clear();
            double min = response.MinFrequencyHz, max = response.MaxFrequencyHz;
            if (double.IsNaN(min) || double.IsNaN(max) || double.IsInfinity(min) || double.IsInfinity(max) || min <= 0.0 || max <= min)
            {
                AddPoint(points, response, 1000.0);
                return;
            }

            double decades = Math.Log10(max / min);
            int count = Math.Min(MaxPoints, Math.Max(2, (int)Math.Ceiling(decades * PointsPerDecade) + 1));
            double lmin = Math.Log10(min), step = (Math.Log10(max) - lmin) / (count - 1);
            for (int i = 0; i < count; i++)
                AddPoint(points, response, i == count - 1 ? max : Math.Pow(10.0, lmin + i * step));
        }

        private static double SafeGainDb(IGainResponse response, double fHz, double fallback)
        {
            try { return response.GainDb(fHz); }
            catch { return fallback; }
        }
    }
}
