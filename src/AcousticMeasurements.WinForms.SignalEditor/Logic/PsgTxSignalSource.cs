using System;
using System.Collections.Generic;
using AcousticMeasurements.Ui.Shared.Signals;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Models;
using AcousticMeasurements.WinForms.Psg.Controls;

namespace AcousticMeasurements.WinForms.SignalEditor.Logic
{
    /// <summary>
    /// PSG WinForms <see cref="PulseSegmentEditorControl"/>'ü ölçüm modüllerinin okuduğu <see cref="ITxSignalSource"/>
    /// sözleşmesine bağlar (C:\Repos'ta Avalonia PulseSegmentEditorViewModel'in yaptığı iş).
    /// <see cref="SignalPlanContext.Attach"/> ile paylaşılır → RVS Tx Vp "Sinyal planı segmentleri", ölçüm motoru.
    /// </summary>
    public sealed class PsgTxSignalSource : ITxSignalSource, IDisposable
    {
        private readonly PulseSegmentEditorControl _editor;

        public PsgTxSignalSource(PulseSegmentEditorControl editor)
        {
            _editor = editor ?? throw new ArgumentNullException(nameof(editor));
            _editor.SegmentListChanged += OnEditorChanged;
            _editor.WaveformChanged += OnEditorChanged;
            _editor.ValidationChanged += OnEditorChanged;
        }

        public IReadOnlyList<PulseSegment> Segments => _editor.Segments;
        public double SampleRate => _editor.SampleRate;
        public TxAmplitudeSource OutputAmplitudeSource => _editor.OutputAmplitudeSource;
        public ValidationResult ValidationResult => _editor.ValidationResult;

        public TxSignalPackage BuildTxSignal() => _editor.BuildTxSignal();
        public TxSignalPackage BuildTxSignal(TxAmplitudeSource source) => _editor.BuildTxSignal(source);

        public event EventHandler? Changed;

        /// <summary>Editör dışı bir değişiklik (ör. TX kaynağı, Calculated Tx yenilemesi) sonrası bildirmek için.</summary>
        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        private void OnEditorChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            _editor.SegmentListChanged -= OnEditorChanged;
            _editor.WaveformChanged -= OnEditorChanged;
            _editor.ValidationChanged -= OnEditorChanged;
        }
    }
}
