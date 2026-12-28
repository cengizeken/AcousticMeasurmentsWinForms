using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;
using ScottPlot.WinForms;

namespace ReferansSetiY1Benzetim
{
    /// <summary>
    /// "Başka bir form"da sonuç çizimi örneği: konum başına M_test(f) eğrileri ve konumlar arası ortalama.
    /// Canlı: kontrolün <c>HutPositionMeasured</c> / <c>HutSeriesCompleted</c> olayları (UI iş parçacığında gelir).
    /// Sonradan: <c>HutSeriesResult.Load(hut-series.json)</c>.
    /// </summary>
    public sealed class SonucGrafikForm : Form
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        private readonly FormsPlot _plot = new FormsPlot { Dock = DockStyle.Fill };
        private readonly Label _title = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 22, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) };
        private readonly CheckBox _chkMean = new CheckBox { Text = "Ortalama", AutoSize = true, Checked = true, Margin = new Padding(6, 6, 6, 0) };
        private readonly CheckBox _chkLog = new CheckBox { Text = "Log frekans", AutoSize = true, Margin = new Padding(6, 6, 6, 0) };

        // Konum kimliği → (f, M_test) geçerli noktalar; aynı konum yeniden ölçülürse yerine geçer.
        private readonly SortedDictionary<string, (double D, double[] F, double[] M)> _curves = new SortedDictionary<string, (double, double[], double[])>(StringComparer.OrdinalIgnoreCase);
        private (double[] F, double[] M)? _mean;
        private string? _seriesId;

        public SonucGrafikForm()
        {
            Text = "Sonuç: M_test (dB re 1 V/µPa)";
            Size = new Size(900, 560);
            StartPosition = FormStartPosition.CenterParent;
            var clear = new Button { Text = "Temizle", AutoSize = true };
            clear.Click += (s, e) => Clear();
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(2) };
            bar.Controls.AddRange(new Control[] { clear, _chkMean, _chkLog });
            _chkMean.CheckedChanged += (s, e) => Redraw();
            _chkLog.CheckedChanged += (s, e) => Redraw();
            Controls.Add(_plot);
            Controls.Add(bar);
            Controls.Add(_title);
            Redraw();
        }

        /// <summary>Bir konumun sonucu (HutPositionMeasured). Başka bir serinin konumu gelirse grafik o seriye geçer.</summary>
        public void AddPosition(string seriesId, SeriesPositionResult r)
        {
            if (_seriesId != seriesId) { Clear(); _seriesId = seriesId; }
            AddPositionCore(r);
            _title.Text = $"Seri {seriesId} · {_curves.Count} konum (sürüyor)";
            Redraw();
        }

        /// <summary>Bütün seri (HutSeriesCompleted ya da HutSeriesResult.Load).</summary>
        public void ShowSeries(HutSeriesResult res)
        {
            Clear();
            _seriesId = res.SeriesId;
            foreach (var p in res.Positions) AddPositionCore(p);
            var sm = res.Summary.Where(s => s.Count > 0 && !double.IsNaN(s.MeanDb)).OrderBy(s => s.FrequencyHz).ToList();
            _mean = (sm.Select(s => s.FrequencyHz).ToArray(), sm.Select(s => s.MeanDb).ToArray());
            _title.Text = $"{res.HutLabel} · r{res.Repeat} · {res.Positions.Count} konum · {res.Status} · set {res.ReferenceSetId} · " +
                          res.StartedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", Ci);
            Redraw();
        }

        private void AddPositionCore(SeriesPositionResult r)
        {
            var pts = r.Points.Where(p => p.IsValid && !double.IsNaN(p.ValueDb)).OrderBy(p => p.FrequencyHz).ToList();
            _curves[r.PositionId] = (r.DistanceM, pts.Select(p => p.FrequencyHz).ToArray(), pts.Select(p => p.ValueDb).ToArray());
        }

        private void Clear()
        {
            _curves.Clear();
            _mean = null;
            _seriesId = null;
            _title.Text = "";
            Redraw();
        }

        private double[] X(double[] f) => _chkLog.Checked ? f.Select(v => Math.Log10(Math.Max(v, 1e-9))).ToArray() : f.Select(v => v / 1e3).ToArray();

        private void Redraw()
        {
            var plot = _plot.Plot;
            plot.Clear();
            foreach (var kv in _curves)
            {
                if (kv.Value.F.Length == 0) continue;
                var sc = plot.Add.Scatter(X(kv.Value.F), kv.Value.M);
                sc.LegendText = $"{kv.Key} · {kv.Value.D.ToString("0.000", Ci)} m";
                sc.MarkerSize = kv.Value.F.Length <= 12 ? 6 : 0;
            }
            if (_chkMean.Checked && _mean is { } m && m.F.Length > 0)
            {
                var sc = plot.Add.Scatter(X(m.F), m.M);
                sc.LegendText = "Ortalama";
                sc.LineWidth = 3;
                sc.Color = ScottPlot.Colors.Black;
            }
            plot.Axes.Left.Label.Text = "M_test (dB re 1 V/µPa)";
            plot.Axes.Bottom.Label.Text = _chkLog.Checked ? "log10 f (Hz)" : "Frekans (kHz)";
            if (_curves.Count > 0) plot.ShowLegend(); else plot.HideLegend();
            plot.Axes.AutoScale();
            _plot.Refresh();
        }
    }
}
