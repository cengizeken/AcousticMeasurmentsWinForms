// ─────────────────────────────────────────────────────────────────────────────
// PSG WinForms FORK (C seçeneği, 2026-12-05). Kaynak: C:\Repos …\PulseSignalGenerator\src\WinForms\Services\\PulsePlotService.cs
// Kopyalanan sürüm: 2026-08-14 13:22 UTC · SHA-256 144ea5d95ca1866a…  (tam liste: docs/PSG-Fork.md)
// Bu dosya artık BU REPODA geliştirilir; C:\Repos'taki PSG değişiklikleri kendiliğinden gelmez.
// Fork sonrası değişiklikler "[AM]" ile işaretlidir.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using PulseSignalGenerator.App.Services;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Interfaces;
using PulseSignalGenerator.Domain.Models;
using ScottPlot;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.Psg.Services
{
    /// <summary>
    /// ScottPlot 5 preview servisi. Pulse Amp. ve Calculated Tx waveform'larını birlikte
    /// cache'ler; TX output/preview seçimine göre Time Domain, Frequency Plan,
    /// Pulse Envelope ve Tx Amplitude Profile görünümlerini üretir.
    /// </summary>
    public sealed class PulsePlotService : IPulsePlotService
    {
        private sealed class PlotEntry
        {
            public PulseSegment Segment { get; set; }
            public double[] PulseAmplitudeSamples { get; set; }
            public double[] CalculatedTxSamples { get; set; }
            public double StartTimeSec { get; set; }
        }

        private readonly FormsPlot _formsPlot;
        private readonly WindowFunctionService _windowService = new WindowFunctionService();
        private readonly Dictionary<Guid, PlotEntry> _entries = new Dictionary<Guid, PlotEntry>();

        private PulsePlotViewMode _viewMode = PulsePlotViewMode.TimeDomain;
        private TxAmplitudeSource _outputSource = TxAmplitudeSource.PulseAmplitude;
        private TxPreviewSource _previewSource = TxPreviewSource.Output;
        private Guid? _selectedSegmentId;
        private Guid? _selectedSweepId;
        private bool _showSelectedSweepOnly;
        private bool _showPulseGuides;

        public event EventHandler<PulsePlotSelectionRequestedEventArgs> PulseSelectionRequested;

        public PulsePlotService(FormsPlot formsPlot)
        {
            _formsPlot = formsPlot ?? throw new ArgumentNullException(nameof(formsPlot));
            _formsPlot.MouseDown += OnPlotMouseDown;
            _formsPlot.MouseDoubleClick += OnPlotMouseDoubleClick;
            RenderCurrentView(autoScale: true);
        }

        public object AddToPlot(PulseSegment segment, double[] samples, double startTimeSec)
        {
            return AddToPlot(segment, samples, samples, startTimeSec);
        }

        public object AddToPlot(PulseSegment segment, double[] pulseAmplitudeSamples,
                                double[] calculatedTxSamples, double startTimeSec)
        {
            if (segment == null) throw new ArgumentNullException(nameof(segment));

            _entries[segment.Id] = new PlotEntry
            {
                Segment = segment,
                PulseAmplitudeSamples = pulseAmplitudeSamples ?? new double[0],
                CalculatedTxSamples = calculatedTxSamples ?? new double[0],
                StartTimeSec = startTimeSec
            };

            return segment.Id;
        }

        public void RemovePlot(object plotItem)
        {
            if (plotItem is Guid id)
                _entries.Remove(id);
        }

        public void UpdatePlotOffset(object plotItem, double newStartTimeSec)
        {
            if (plotItem is Guid id && _entries.TryGetValue(id, out var entry))
                entry.StartTimeSec = newStartTimeSec;
        }

        public void ApplySelection(Guid? selectedSegmentId, Guid? selectedSweepId, bool showSelectedSweepOnly)
        {
            _selectedSegmentId = selectedSegmentId;
            _selectedSweepId = selectedSweepId;
            _showSelectedSweepOnly = showSelectedSweepOnly;
            RenderCurrentView(autoScale: false);
        }

        public void SetAmplitudeSources(TxAmplitudeSource outputSource, TxPreviewSource previewSource)
        {
            _outputSource = outputSource;
            _previewSource = previewSource;
            RenderCurrentView(autoScale: true);
        }

        public void SetPulseGuidesVisible(bool visible)
        {
            _showPulseGuides = visible;
            RenderCurrentView(autoScale: false);
        }

        public void SetViewMode(PulsePlotViewMode viewMode)
        {
            _viewMode = viewMode;
            RenderCurrentView(autoScale: true);
        }

        public void ZoomToSelectedPulse()
        {
            if (!_selectedSegmentId.HasValue ||
                !_entries.TryGetValue(_selectedSegmentId.Value, out var entry))
            {
                AutoScale();
                return;
            }

            if (_viewMode == PulsePlotViewMode.TxAmplitudeProfile)
            {
                double f = entry.Segment.Frequency;
                double pad = Math.Max(1.0, Math.Abs(f) * 0.08);
                _formsPlot.Plot.Axes.SetLimitsX(f - pad, f + pad);
                _formsPlot.Plot.Axes.AutoScaleY();
                _formsPlot.Refresh();
                return;
            }

            double priSec = Math.Max(1.0 / Math.Max(1.0, entry.Segment.SampleRate),
                entry.Segment.PulseRepetitionInterval / 1000.0);
            double left = Math.Max(0.0, entry.StartTimeSec - priSec * 0.08);
            double right = entry.StartTimeSec + priSec * 1.08;

            _formsPlot.Plot.Axes.SetLimitsX(left, right);
            _formsPlot.Plot.Axes.AutoScaleY();
            _formsPlot.Refresh();
        }

        public void AutoScale()
        {
            _formsPlot.Plot.Axes.AutoScale();
            _formsPlot.Refresh();
        }

        public void Refresh()
        {
            RenderCurrentView(autoScale: false);
        }

        public void ClearAll()
        {
            _entries.Clear();
            RenderCurrentView(autoScale: true);
        }

        private void RenderCurrentView(bool autoScale)
        {
            _formsPlot.Plot.Clear();

            switch (_viewMode)
            {
                case PulsePlotViewMode.FrequencyPlan:
                    RenderFrequencyPlan();
                    break;
                case PulsePlotViewMode.PulseEnvelope:
                    RenderEnvelope();
                    break;
                case PulsePlotViewMode.TxAmplitudeProfile:
                    RenderTxAmplitudeProfile();
                    break;
                default:
                    RenderTimeDomain();
                    break;
            }

            // Zaman işaretleri yalnız gerçek zaman tabanlı görünümlerde anlamlıdır.
            if (_showPulseGuides &&
                (_viewMode == PulsePlotViewMode.TimeDomain ||
                 _viewMode == PulsePlotViewMode.PulseEnvelope))
                RenderSelectedPulseGuides();

            UpdateTitle();

            if (autoScale)
                _formsPlot.Plot.Axes.AutoScale();

            _formsPlot.Refresh();
        }

        private IEnumerable<PlotEntry> VisibleEntries()
        {
            foreach (var entry in _entries.Values.OrderBy(e => e.StartTimeSec))
            {
                bool inSelectedSweep = !_selectedSweepId.HasValue ||
                    entry.Segment.SourceSweepId == _selectedSweepId.Value;
                if (_showSelectedSweepOnly && !inSelectedSweep)
                    continue;
                yield return entry;
            }
        }

        private IEnumerable<TxAmplitudeSource> PreviewSources()
        {
            switch (_previewSource)
            {
                case TxPreviewSource.PulseAmplitude:
                    yield return TxAmplitudeSource.PulseAmplitude;
                    yield break;
                case TxPreviewSource.CalculatedTx:
                    yield return TxAmplitudeSource.CalculatedTx;
                    yield break;
                case TxPreviewSource.Both:
                    yield return TxAmplitudeSource.PulseAmplitude;
                    yield return TxAmplitudeSource.CalculatedTx;
                    yield break;
                default:
                    yield return _outputSource;
                    yield break;
            }
        }

        private double[] SamplesFor(PlotEntry entry, TxAmplitudeSource source)
        {
            return source == TxAmplitudeSource.CalculatedTx
                ? entry.CalculatedTxSamples
                : entry.PulseAmplitudeSamples;
        }

        private double AmplitudeFor(PulseSegment segment, TxAmplitudeSource source)
        {
            return source == TxAmplitudeSource.CalculatedTx
                ? segment.CalculatedTxVp
                : segment.Amplitude;
        }

        private void RenderTimeDomain()
        {
            _formsPlot.Plot.XLabel("Zaman (s)");
            _formsPlot.Plot.YLabel("Genlik (Vp)");

            // 100+ pulse'ta kaynak başına yüzlerce legend satırı oluşmasın.
            _formsPlot.Plot.HideLegend();

            foreach (var entry in VisibleEntries())
            {
                if (entry.Segment.SampleRate <= 0) continue;

                foreach (var source in PreviewSources())
                {
                    var samples = SamplesFor(entry, source);
                    if (samples == null || samples.Length == 0) continue;

                    var sig = _formsPlot.Plot.Add.Signal(samples, 1.0 / entry.Segment.SampleRate);
                    sig.Data.XOffset = entry.StartTimeSec;
                    sig.LegendText = SourceLabel(source);
                    sig.Color = SourceColor(entry.Segment, source);
                    sig.LineWidth = GetLineWidth(entry.Segment, source);
                }
            }
        }

        private void RenderEnvelope()
        {
            _formsPlot.Plot.XLabel("Zaman (s)");
            _formsPlot.Plot.YLabel("Envelope (Vp)");

            // 100+ pulse'ta kaynak başına yüzlerce legend satırı oluşmasın.
            _formsPlot.Plot.HideLegend();

            foreach (var entry in VisibleEntries())
            {
                if (entry.Segment.SampleRate <= 0) continue;

                foreach (var source in PreviewSources())
                {
                    var samples = SamplesFor(entry, source);
                    if (samples == null || samples.Length == 0) continue;

                    var envelope = BuildPulseEnvelope(entry, source, samples.Length);
                    var sig = _formsPlot.Plot.Add.Signal(envelope, 1.0 / entry.Segment.SampleRate);
                    sig.Data.XOffset = entry.StartTimeSec;
                    sig.LegendText = SourceLabel(source);
                    sig.Color = SourceColor(entry.Segment, source);
                    sig.LineWidth = GetLineWidth(entry.Segment, source);
                }
            }
        }

        private double[] BuildPulseEnvelope(PlotEntry entry, TxAmplitudeSource source, int totalLength)
        {
            var envelope = new double[Math.Max(0, totalLength)];
            if (entry.Segment.SampleRate <= 0.0 || envelope.Length == 0)
                return envelope;

            int pwSamples = (int)(entry.Segment.SampleRate * entry.Segment.PulseWidth / 1000.0);
            pwSamples = Math.Max(0, Math.Min(pwSamples, envelope.Length));
            if (pwSamples == 0) return envelope;

            double[] window = _windowService.CreateWindow(
                pwSamples, entry.Segment.WindowType, entry.Segment.TaperPercent);
            double amplitude = Math.Abs(AmplitudeFor(entry.Segment, source));

            for (int i = 0; i < pwSamples; i++)
                envelope[i] = amplitude * window[i];

            return envelope;
        }

        private void RenderFrequencyPlan()
        {
            _formsPlot.Plot.XLabel("Pulse Başlangıç Zamanı (s)");
            _formsPlot.Plot.YLabel("Frekans (Hz)");
            _formsPlot.Plot.ShowLegend();

            var visible = VisibleEntries().ToList();
            foreach (var bandGroup in visible.GroupBy(e => e.Segment.BandNo))
            {
                double[] xs = bandGroup.Select(e => e.StartTimeSec).ToArray();
                double[] ys = bandGroup.Select(e => e.Segment.Frequency).ToArray();
                if (xs.Length == 0) continue;

                var scatter = _formsPlot.Plot.Add.Scatter(xs, ys);
                scatter.LineWidth = 0;
                scatter.MarkerSize = 7;
                scatter.LegendText = "Band " + bandGroup.Key;
                scatter.Color = GenerateColor(bandGroup.Key, ys[0]);
            }

            RenderSelectedFrequencyPoint(visible);
        }

        private void RenderTxAmplitudeProfile()
        {
            _formsPlot.Plot.XLabel("Frekans (Hz)");
            _formsPlot.Plot.YLabel("TX Genlik (Vp)");
            _formsPlot.Plot.ShowLegend();

            var visible = VisibleEntries().OrderBy(e => e.Segment.Frequency).ToList();
            foreach (var source in PreviewSources())
            {
                foreach (var bandGroup in visible.GroupBy(e => e.Segment.BandNo))
                {
                    var ordered = bandGroup
                        .Where(e => IsPlottableAmplitude(AmplitudeFor(e.Segment, source)))
                        .OrderBy(e => e.Segment.Frequency)
                        .ToList();
                    double[] xs = ordered.Select(e => e.Segment.Frequency).ToArray();
                    double[] ys = ordered.Select(e => AmplitudeFor(e.Segment, source)).ToArray();
                    if (xs.Length == 0) continue;

                    var scatter = _formsPlot.Plot.Add.Scatter(xs, ys);
                    scatter.LineWidth = 1.5f;
                    scatter.MarkerSize = 5;
                    scatter.LegendText = string.Format("Band {0} • {1}", bandGroup.Key, SourceLabel(source));
                    scatter.Color = SourceColor(ordered[0].Segment, source);
                }
            }

            if (_selectedSegmentId.HasValue &&
                _entries.TryGetValue(_selectedSegmentId.Value, out var selected) &&
                visible.Contains(selected))
            {
                foreach (var source in PreviewSources())
                {
                    double selectedAmplitude = AmplitudeFor(selected.Segment, source);
                    if (!IsPlottableAmplitude(selectedAmplitude)) continue;
                    var selectedPoint = _formsPlot.Plot.Add.Scatter(
                        new[] { selected.Segment.Frequency },
                        new[] { selectedAmplitude });
                    selectedPoint.LineWidth = 0;
                    selectedPoint.MarkerSize = 12;
                    selectedPoint.Color = SourceColor(selected.Segment, source);
                    selectedPoint.LegendText = "Seçili • " + SourceLabel(source);
                }
            }
        }

        private void RenderSelectedFrequencyPoint(IReadOnlyCollection<PlotEntry> visible)
        {
            if (!_selectedSegmentId.HasValue ||
                !_entries.TryGetValue(_selectedSegmentId.Value, out var selected) ||
                !visible.Contains(selected))
                return;

            var selectedPoint = _formsPlot.Plot.Add.Scatter(
                new[] { selected.StartTimeSec },
                new[] { selected.Segment.Frequency });
            selectedPoint.LineWidth = 0;
            selectedPoint.MarkerSize = 13;
            selectedPoint.Color = GenerateColor(selected.Segment.BandNo, selected.Segment.Frequency);
            selectedPoint.LegendText = "Seçili Pulse";
        }

        private float GetLineWidth(PulseSegment segment, TxAmplitudeSource source)
        {
            bool inSelectedSweep = !_selectedSweepId.HasValue ||
                segment.SourceSweepId == _selectedSweepId.Value;
            bool isSelectedPulse = _selectedSegmentId.HasValue && segment.Id == _selectedSegmentId.Value;
            bool isOutput = source == _outputSource;

            if (isSelectedPulse) return isOutput ? 3.5f : 2.4f;
            if (_selectedSweepId.HasValue && inSelectedSweep) return isOutput ? 1.8f : 1.3f;
            return isOutput ? 1.2f : 1.0f;
        }

        private void RenderSelectedPulseGuides()
        {
            if (!_selectedSegmentId.HasValue ||
                !_entries.TryGetValue(_selectedSegmentId.Value, out var selected))
                return;

            double start = selected.StartTimeSec;
            double pwEnd = start + Math.Max(0.0, selected.Segment.PulseWidth) / 1000.0;
            double priEnd = start + Math.Max(0.0, selected.Segment.PulseRepetitionInterval) / 1000.0;

            var startLine = _formsPlot.Plot.Add.VerticalLine(start);
            startLine.LabelText = "Start";
            startLine.LineWidth = 1.0f;
            startLine.ExcludeFromLegend = true;
            startLine.LabelOppositeAxis = true;
            startLine.LabelFontSize = 8f;

            var pwLine = _formsPlot.Plot.Add.VerticalLine(pwEnd);
            pwLine.LabelText = "PW End";
            pwLine.LineWidth = 1.0f;
            pwLine.ExcludeFromLegend = true;
            pwLine.LabelOppositeAxis = true;
            pwLine.LabelFontSize = 8f;

            var priLine = _formsPlot.Plot.Add.VerticalLine(priEnd);
            priLine.LabelText = "PRI End";
            priLine.LineWidth = 1.0f;
            priLine.ExcludeFromLegend = true;
            priLine.LabelOppositeAxis = true;
            priLine.LabelFontSize = 8f;
        }

        private void OnPlotMouseDown(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left) return;
            RequestPulseSelection(e.X, e.Y, false);
        }

        private void OnPlotMouseDoubleClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left) return;
            RequestPulseSelection(e.X, e.Y, true);
        }

        private void RequestPulseSelection(int xPixel, int yPixel, bool zoomRequested)
        {
            if (_entries.Count == 0) return;

            var dataRect = _formsPlot.Plot.LastRender.DataRect;
            if (xPixel < dataRect.Left || xPixel > dataRect.Right ||
                yPixel < dataRect.Top || yPixel > dataRect.Bottom)
                return;

            var mousePixel = new Pixel(xPixel, yPixel);
            var mouseCoordinates = _formsPlot.Plot.GetCoordinates(mousePixel);
            PlotEntry candidate;

            if (_viewMode == PulsePlotViewMode.FrequencyPlan)
                candidate = FindNearestFrequencyPlanEntry(mousePixel);
            else if (_viewMode == PulsePlotViewMode.TxAmplitudeProfile)
                candidate = FindNearestAmplitudeProfileEntry(mousePixel);
            else
                candidate = FindTimeEntry(mouseCoordinates.X, mousePixel);

            if (candidate == null) return;

            PulseSelectionRequested?.Invoke(this,
                new PulsePlotSelectionRequestedEventArgs(candidate.Segment.Id, zoomRequested));
        }

        private PlotEntry FindTimeEntry(double xCoordinate, Pixel mousePixel)
        {
            var visible = VisibleEntries().ToList();
            foreach (var entry in visible)
            {
                double priSec = Math.Max(1.0 / Math.Max(1.0, entry.Segment.SampleRate),
                    entry.Segment.PulseRepetitionInterval / 1000.0);
                double end = entry.StartTimeSec + priSec;
                if (xCoordinate >= entry.StartTimeSec && xCoordinate <= end)
                    return entry;
            }

            PlotEntry nearest = null;
            double best = 12.0;
            foreach (var entry in visible)
            {
                Pixel px = _formsPlot.Plot.GetPixel(new Coordinates(entry.StartTimeSec, 0));
                double dx = Math.Abs(px.X - mousePixel.X);
                if (dx < best)
                {
                    best = dx;
                    nearest = entry;
                }
            }
            return nearest;
        }

        private PlotEntry FindNearestFrequencyPlanEntry(Pixel mousePixel)
        {
            PlotEntry nearest = null;
            double bestDistance = 18.0;

            foreach (var entry in VisibleEntries())
            {
                Pixel point = _formsPlot.Plot.GetPixel(
                    new Coordinates(entry.StartTimeSec, entry.Segment.Frequency));
                double dx = point.X - mousePixel.X;
                double dy = point.Y - mousePixel.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = entry;
                }
            }

            return nearest;
        }

        private PlotEntry FindNearestAmplitudeProfileEntry(Pixel mousePixel)
        {
            PlotEntry nearest = null;
            double bestDistance = 18.0;

            foreach (var entry in VisibleEntries())
            {
                foreach (var source in PreviewSources())
                {
                    double amplitude = AmplitudeFor(entry.Segment, source);
                    if (!IsPlottableAmplitude(amplitude)) continue;
                    Pixel point = _formsPlot.Plot.GetPixel(new Coordinates(
                        entry.Segment.Frequency, amplitude));
                    double dx = point.X - mousePixel.X;
                    double dy = point.Y - mousePixel.Y;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        nearest = entry;
                    }
                }
            }

            return nearest;
        }

        private void UpdateTitle()
        {
            string modeText;
            switch (_viewMode)
            {
                case PulsePlotViewMode.FrequencyPlan:
                    modeText = "Frequency Plan";
                    break;
                case PulsePlotViewMode.PulseEnvelope:
                    modeText = "Pulse Envelope";
                    break;
                case PulsePlotViewMode.TxAmplitudeProfile:
                    modeText = "Tx Amplitude Profile";
                    break;
                default:
                    modeText = "Time Domain";
                    break;
            }

            string sourceText = " • Preview: " + PreviewLabel();

            if (_selectedSegmentId.HasValue &&
                _entries.TryGetValue(_selectedSegmentId.Value, out var selected))
            {
                _formsPlot.Plot.Title(string.Format(
                    "{0} • Band {1} • {2:N0} Hz • PW {3:G4} ms • PRI {4:G4} ms{5}",
                    modeText, selected.Segment.BandNo, selected.Segment.Frequency,
                    selected.Segment.PulseWidth, selected.Segment.PulseRepetitionInterval,
                    sourceText));
                return;
            }

            if (_selectedSweepId.HasValue)
            {
                var first = _entries.Values.FirstOrDefault(x =>
                    x.Segment.SourceSweepId == _selectedSweepId.Value);
                _formsPlot.Plot.Title(first == null
                    ? modeText + " • Selected band has no generated pulses" + sourceText
                    : string.Format("{0} • Band {1}{2}", modeText, first.Segment.BandNo, sourceText));
                return;
            }

            _formsPlot.Plot.Title(modeText + sourceText);
        }

        private static bool IsPlottableAmplitude(double value)
        {
            return value > 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private string PreviewLabel()
        {
            switch (_previewSource)
            {
                case TxPreviewSource.PulseAmplitude: return "Pulse Amp";
                case TxPreviewSource.CalculatedTx: return "Calculated Tx";
                case TxPreviewSource.Both: return "Both";
                default: return "Output (" + SourceLabel(_outputSource) + ")";
            }
        }

        private static string SourceLabel(TxAmplitudeSource source)
        {
            return source == TxAmplitudeSource.CalculatedTx ? "Calculated Tx" : "Pulse Amp";
        }

        private static ScottPlot.Color SourceColor(PulseSegment segment, TxAmplitudeSource source)
        {
            double hueOffset = source == TxAmplitudeSource.CalculatedTx ? 155.0 : 0.0;
            double hue = ((segment.BandNo * 37 + segment.Frequency * 0.001 + hueOffset) % 360.0 + 360.0) % 360.0;
            return ScottPlot.Color.FromHSL((float)hue / 360f, 0.75f, 0.45f);
        }

        private static ScottPlot.Color GenerateColor(int bandNo, double frequency)
        {
            double hue = ((bandNo * 37 + frequency * 0.001) % 360.0 + 360.0) % 360.0;
            return ScottPlot.Color.FromHSL((float)hue / 360f, 0.75f, 0.45f);
        }
    }
}
