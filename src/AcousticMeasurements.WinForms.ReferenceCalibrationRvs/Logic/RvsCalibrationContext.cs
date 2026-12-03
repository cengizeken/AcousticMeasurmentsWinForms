using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.RvsTxCalc.ViewModels;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Models;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>
    /// <c>GetContext()</c> çıktısı: RVS ölçümünün ihtiyaç duyduğu her şeyin o anki görüntüsü.
    /// Yöntem, aktif kalibrasyonlar (kaynak + geçerlilik), RVS Tx Vp satırları, pulse planı ve doğrulama raporu.
    /// Listeler kopyadır; <see cref="Calibration"/> ve <see cref="SignalPlan"/> CANLI bağlamlardır
    /// (ölçüm motoru W6'da bunlardan okur).
    /// </summary>
    public sealed class RvsCalibrationContext
    {
        public RvsCalibrationContext(
            RvsCalibrationMethod method,
            SubstitutionStep step,
            MeasurementCalibrationContext calibration,
            IEnumerable<ActiveCalibrationInfo> activeFiles,
            IEnumerable<RvsTxResultRow> txVpRows,
            bool txVpReady,
            string txVpSummary,
            IEnumerable<PulseSegment> segments,
            double sampleRate,
            TxAmplitudeSource outputAmplitudeSource,
            SignalPlanContext? signalPlan,
            ValidationReport validation,
            DateTime createdAt)
        {
            Method = method;
            Step = step;
            Calibration = calibration ?? throw new ArgumentNullException(nameof(calibration));
            ActiveFiles = (activeFiles ?? Enumerable.Empty<ActiveCalibrationInfo>()).ToList().AsReadOnly();
            TxVpRows = (txVpRows ?? Enumerable.Empty<RvsTxResultRow>()).ToList().AsReadOnly();
            TxVpReady = txVpReady;
            TxVpSummary = txVpSummary ?? string.Empty;
            Segments = (segments ?? Enumerable.Empty<PulseSegment>()).ToList().AsReadOnly();
            SampleRate = sampleRate;
            OutputAmplitudeSource = outputAmplitudeSource;
            SignalPlan = signalPlan;
            Validation = validation ?? ValidationReport.Empty;
            CreatedAt = createdAt;
        }

        public RvsCalibrationMethod Method { get; }
        public SubstitutionStep Step { get; }
        public string MethodDisplayName => RvsReadinessEvaluator.MethodDisplayName(Method, Step);

        /// <summary>Manifest/kayıt kodu — iki yöntemde de "RVS".</summary>
        public string MeasurementCode => RvsReadinessEvaluator.ProfileFor(Method).Code;

        // ── Kalibrasyon ──
        public MeasurementCalibrationContext Calibration { get; }
        public IReadOnlyList<ActiveCalibrationInfo> ActiveFiles { get; }
        public string ProjectorSource => Calibration.ProjectorResponse != null ? Calibration.ProjectorSource : string.Empty;
        public string HydrophoneSource => Calibration.HydrophoneSensitivity != null ? Calibration.HydrophoneSource : string.Empty;
        public string ReferenceHydrophoneSource => Calibration.ReferenceHydrophoneSensitivity != null ? Calibration.ReferenceHydrophoneSource : string.Empty;
        public string PowerAmplifierSource => Calibration.PowerAmplifierGain != null ? Calibration.PowerAmplifierSource : string.Empty;
        public string FilterPreAmplifierSource => Calibration.FilterPreAmplifierGain != null ? Calibration.FilterPreAmplifierSource : string.Empty;

        public ActiveCalibrationInfo? GetActiveFile(CalibrationRole role) => ActiveFiles.FirstOrDefault(a => a.Role == role);

        // ── RVS Tx Vp ──
        public IReadOnlyList<RvsTxResultRow> TxVpRows { get; }
        public bool TxVpReady { get; }
        public string TxVpSummary { get; }

        // ── Signal Editor ──
        public IReadOnlyList<PulseSegment> Segments { get; }
        public double SampleRate { get; }
        public TxAmplitudeSource OutputAmplitudeSource { get; }
        public SignalPlanContext? SignalPlan { get; }

        // ── Doğrulama ──
        public ValidationReport Validation { get; }
        public ReadinessState State => Validation.State;
        public bool CanMeasure => Validation.CanMeasure;
        public DateTime CreatedAt { get; }
    }
}
