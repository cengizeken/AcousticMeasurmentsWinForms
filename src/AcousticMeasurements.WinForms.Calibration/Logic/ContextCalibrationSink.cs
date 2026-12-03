using System;
using System.Globalization;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.CalibrationBrowser.Services;
using AcousticMeasurements.Ui.Shared;
using TvrDashboard.App.Calibration;

namespace AcousticMeasurements.WinForms.Calibration.Logic
{
    /// <summary>
    /// Tarayıcı seçimini <see cref="MeasurementCalibrationContext"/>'e uygular.
    /// C:\Repos TvrDashboard.App CalibrationLibraryViewModel(.SelectionSink) ile BİREBİR aynı yol:
    /// dosya → <see cref="CalibrationFileAdapter"/> → bağlam; sabit kazanç kaynağı "Constant {db:F2} dB".
    /// </summary>
    public sealed class ContextCalibrationSink : ICalibrationSelectionSink
    {
        public ContextCalibrationSink(MeasurementCalibrationContext context)
        {
            Context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public MeasurementCalibrationContext Context { get; }

        /// <summary>Son yükleme özeti (log için): "Projector: dosya · 1.000–100.000 kHz · 97 points · F=kHz".</summary>
        public string LastLoadSummary { get; private set; } = string.Empty;

        public void ApplyFile(CalibrationRole role, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Dosya yolu boş.", nameof(filePath));

            switch (role)
            {
                case CalibrationRole.Projector:
                {
                    var loaded = CalibrationFileAdapter.LoadProjector(filePath);
                    Context.SetProjector(loaded.Response, loaded.Source, loaded.FrequencyUnitUsed);
                    LastLoadSummary = $"Projektör: {loaded.Source} · {Range(loaded.Response.MinFrequencyHz, loaded.Response.MaxFrequencyHz)} · " +
                                      $"{loaded.ActualPointCount} nokta · F={loaded.FrequencyUnitUsed}";
                    break;
                }
                case CalibrationRole.Hydrophone:
                {
                    var loaded = CalibrationFileAdapter.LoadHydrophone(filePath);
                    Context.SetHydrophone(loaded.Response, loaded.Source, loaded.FrequencyUnitUsed);
                    LastLoadSummary = $"Hidrofon: {loaded.Source} · {Range(loaded.Response.MinFrequencyHz, loaded.Response.MaxFrequencyHz)} · " +
                                      $"{loaded.ActualPointCount} nokta · F={loaded.FrequencyUnitUsed}";
                    break;
                }
                case CalibrationRole.ReferenceHydrophone:
                {
                    var loaded = CalibrationFileAdapter.LoadHydrophone(filePath);
                    Context.SetReferenceHydrophone(loaded.Response, loaded.Source, loaded.FrequencyUnitUsed);
                    LastLoadSummary = $"RVS referans hidrofon: {loaded.Source} · {Range(loaded.Response.MinFrequencyHz, loaded.Response.MaxFrequencyHz)} · " +
                                      $"{loaded.ActualPointCount} nokta · F={loaded.FrequencyUnitUsed}";
                    break;
                }
                case CalibrationRole.PowerAmplifier:
                {
                    var loaded = CalibrationFileAdapter.LoadGain(filePath, "Power Amplifier");
                    Context.SetPowerAmplifier(loaded.Response, loaded.Source, loaded.FrequencyUnitUsed);
                    LastLoadSummary = $"Güç amfisi: {loaded.Source} · frekansa bağlı · {loaded.ActualPointCount} nokta · F={loaded.FrequencyUnitUsed}";
                    break;
                }
                case CalibrationRole.FilterPreAmplifier:
                {
                    var loaded = CalibrationFileAdapter.LoadGain(filePath, "Filter / PreAmplifier");
                    Context.SetFilterPreAmplifier(loaded.Response, loaded.Source, loaded.FrequencyUnitUsed);
                    LastLoadSummary = $"Filtre/Ön amfi: {loaded.Source} · frekansa bağlı · {loaded.ActualPointCount} nokta · F={loaded.FrequencyUnitUsed}";
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Bilinmeyen kalibrasyon rolü.");
            }
        }

        public void ApplyConstantGain(CalibrationRole role, double gainDb)
        {
            switch (role)
            {
                case CalibrationRole.PowerAmplifier:
                    Context.SetPowerAmplifier(CalibrationFileAdapter.CreateConstantGain(gainDb), $"Constant {gainDb:F2} dB", "all frequencies");
                    LastLoadSummary = $"Güç amfisi: sabit {gainDb:F2} dB";
                    break;
                case CalibrationRole.FilterPreAmplifier:
                    Context.SetFilterPreAmplifier(CalibrationFileAdapter.CreateConstantGain(gainDb), $"Constant {gainDb:F2} dB", "all frequencies");
                    LastLoadSummary = $"Filtre/Ön amfi: sabit {gainDb:F2} dB";
                    break;
                default:
                    throw new InvalidOperationException("Sabit kazanç yalnız Güç Amfisi ve Filtre/Ön Amfi rolleri için geçerlidir.");
            }
        }

        private static string Range(double minHz, double maxHz) =>
            (minHz / 1000.0).ToString("F3", CultureInfo.CurrentCulture) + "–" +
            (maxHz / 1000.0).ToString("F3", CultureInfo.CurrentCulture) + " kHz";
    }
}
