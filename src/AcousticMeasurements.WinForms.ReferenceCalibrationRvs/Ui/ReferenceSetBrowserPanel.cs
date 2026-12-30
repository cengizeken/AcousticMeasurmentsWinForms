using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.ReferenceSets;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Kalibrasyon Arama/Gözlem ▸ "Referans Setleri" sekmesi: kayıtlı setlerin listesi, seçilen setin L_ref / TVR_k
    /// eğrileri ve ayrıntısı, HUT serisinde kullanılacak setin seçimi, geçersiz işaretleme.
    /// Gerçek kalibrasyon dosyalarıyla karışmaz (setler &lt;RunRoot&gt;\ReferenceSets altında).
    /// Mantık <see cref="ReferenceSetView"/>'da (Measurement.Core); burası yalnız sunum.
    /// </summary>
    [ToolboxItem(false)]
    public sealed class ReferenceSetBrowserPanel : UserControl
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        private static readonly Color RowInvalid = Color.FromArgb(0xFE, 0xE2, 0xE2);
        private static readonly Color RowExpired = Color.FromArgb(0xF1, 0xF5, 0xF9);
        private static readonly Color Subtle = Color.FromArgb(0x64, 0x74, 0x8B);
        private static readonly Color Ok = Color.FromArgb(0x16, 0xA3, 0x4A);
        private static readonly Color Bad = Color.FromArgb(0xB9, 0x1C, 0x1C);

        private readonly Label _useLabel;
        private readonly TableLayoutPanel _folders;
        private readonly Dictionary<ReferenceSetFolderKind, (Label Caption, TextBox Path, Label Note, Button Change, Button Default)> _folderRows =
            new Dictionary<ReferenceSetFolderKind, (Label, TextBox, Label, Button, Button)>();
        private bool _logAxisApplied;
        private AcousticMeasurements.WinForms.Common.FrequencyAxisScale _appliedAxis;
        private readonly LinkLabel _resetFolders;
        private readonly Button _refresh, _use, _auto, _invalidate, _revalidate, _openFolder;
        private readonly ListView _list;
        private readonly RadioButton _rbLevel, _rbTvr, _rbSpread;
        private readonly CheckBox _chkLog;
        private readonly FormsPlot _plot;
        private readonly TextBox _details;
        private readonly SplitContainer _split, _bottom;
        private readonly TableLayoutPanel _top;
        private readonly FlowLayoutPanel _buttons, _chartOptions;
        private ReferenceSetTabOptions _options = new ReferenceSetTabOptions();

        private IReadOnlyList<ReferenceSetRow> _rows = Array.Empty<ReferenceSetRow>();
        private string? _selectedId;
        private bool _suppress;

        public ReferenceSetBrowserPanel()
        {
            // ── Üst: kayıt kökü + HUT'ta kullanılacak set + düğmeler ──
            _folders = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, Margin = new Padding(0, 2, 0, 2) };
            _folders.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folders.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _folders.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folders.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folders.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            AddFolderRow(ReferenceSetFolderKind.ReferenceSets, "Referans Setleri:");
            AddFolderRow(ReferenceSetFolderKind.HutSeries, "HUT serileri:");
            AddFolderRow(ReferenceSetFolderKind.Runs, "Ölçüm koşuları:");
            _resetFolders = new LinkLabel { Text = "Ekrandan seçilen klasörleri bırak (tasarım değerlerine dön)", AutoSize = true, Margin = new Padding(3, 2, 3, 4) };
            _resetFolders.LinkClicked += (s, e) => RequestFolder(null, null);
            _folders.Controls.Add(_resetFolders, 0, _folders.RowCount);
            _folders.SetColumnSpan(_resetFolders, 5);
            _folders.RowCount++;
            _useLabel = new Label { AutoSize = true, Margin = new Padding(3, 2, 3, 4), Font = new Font(Font, FontStyle.Bold) };
            _refresh = Btn("Yenile");
            _use = Btn("HUT ölçümünde bunu kullan");
            _auto = Btn("Otomatik (en yeni geçerli)");
            _invalidate = Btn("Geçersiz işaretle…");
            _revalidate = Btn("Geçerli yap");
            _openFolder = Btn("Klasörü aç");
            _buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            _buttons.Controls.AddRange(new Control[] { _refresh, _use, _auto, _invalidate, _revalidate, _openFolder });

            _top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
            _top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _top.Controls.Add(_folders, 0, 0);
            _top.Controls.Add(_useLabel, 0, 1);
            _top.Controls.Add(_buttons, 0, 2);

            // ── Liste ──
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _list.Columns.Add("Havuz", 90);
            _list.Columns.Add("HUT", 40);
            _list.Columns.Add("Durum", 170);
            _list.Columns.Add("Tamamlandı", 115);
            _list.Columns.Add("Referans hidrofon", 140);
            _list.Columns.Add("Projektör", 120);
            _list.Columns.Add("Konum", 150);
            _list.Columns.Add("Frekans", 170);
            _list.Columns.Add("TVR farkı", 75);
            _list.Columns.Add("Geçerlilik", 85);
            _list.Columns.Add("Kimlik", 330);
            _list.SelectedIndexChanged += (s, e) => { if (!_suppress) ShowSelected(); };
            _list.DoubleClick += (s, e) => { if (_options.Enabled && _options.ShowSelectButtons) UseSelected(); };

            // ── Alt: grafik + ayrıntı ──
            _rbLevel = new RadioButton { Text = "L_ref", AutoSize = true, Margin = new Padding(3, 3, 6, 0) };
            _rbTvr = new RadioButton { Text = "TVR_k", AutoSize = true, Checked = true, Margin = new Padding(3, 3, 6, 0) };
            _rbSpread = new RadioButton { Text = "Konumlar arası TVR farkı", AutoSize = true, Margin = new Padding(3, 3, 12, 0) };
            _chkLog = new CheckBox { Text = "Log frekans ekseni", AutoSize = true, Margin = new Padding(3, 3, 3, 0) };
            foreach (var rb in new[] { _rbLevel, _rbTvr, _rbSpread }) rb.CheckedChanged += (s, e) => { if (((RadioButton)s!).Checked) Redraw(); };
            _chkLog.CheckedChanged += (s, e) => Redraw();
            _chartOptions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            _chartOptions.Controls.AddRange(new Control[] { _rbLevel, _rbTvr, _rbSpread, _chkLog });
            _plot = new FormsPlot { Dock = DockStyle.Fill };
            var chart = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            chart.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            chart.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            chart.Controls.Add(_chartOptions, 0, 0);
            chart.Controls.Add(_plot, 0, 1);

            _details = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 8.5f), BackColor = SystemColors.Window
            };

            _bottom = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
            _bottom.Panel1.Controls.Add(chart);
            _bottom.Panel2.Controls.Add(_details);

            _split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            _split.Panel1.Controls.Add(_list);
            _split.Panel2.Controls.Add(_bottom);

            Controls.Add(_split);
            Controls.Add(_top);
            Resize += (s, e) => ApplySplitters();

            _refresh.Click += (s, e) => Reload();
            _use.Click += (s, e) => UseSelected();
            _auto.Click += (s, e) => SelectedId = null;
            _invalidate.Click += (s, e) => InvalidateSelected();
            _revalidate.Click += (s, e) => RevalidateSelected();
            _openFolder.Click += (s, e) => OpenFolder();

            Size = new Size(900, 600);
            UpdateButtons();
            UpdateUseLabel();
        }

        private void AddFolderRow(ReferenceSetFolderKind kind, string caption)
        {
            int row = _folders.RowCount;
            var cap = new Label { Text = caption, AutoSize = true, ForeColor = Subtle, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 3, 2) };
            var path = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = SystemColors.Window, Margin = new Padding(3, 2, 3, 2) };
            var note = new Label { AutoSize = true, ForeColor = Subtle, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 3, 2) };
            var change = new Button { Text = "Değiştir…", AutoSize = true, Margin = new Padding(3, 1, 3, 1) };
            var def = new Button { Text = "Varsayılan", AutoSize = true, Margin = new Padding(3, 1, 3, 1) };
            change.Click += (s, e) => ChooseFolder(kind, caption.TrimEnd(':'));
            def.Click += (s, e) => RequestFolder(kind, "");
            _folders.Controls.Add(cap, 0, row);
            _folders.Controls.Add(path, 1, row);
            _folders.Controls.Add(note, 2, row);
            _folders.Controls.Add(change, 3, row);
            _folders.Controls.Add(def, 4, row);
            _folders.RowCount = row + 1;
            _folderRows[kind] = (cap, path, note, change, def);
        }

        private void ShowFolders(string? error)
        {
            ReferenceSetFolders? f = null;
            try { f = FoldersProvider?.Invoke(); } catch { /* aşağıda boş gösterilir */ }
            foreach (var kv in _folderRows)
            {
                kv.Value.Path.Text = f?.Get(kv.Key) ?? (kv.Key == ReferenceSetFolderKind.ReferenceSets && error != null ? "— " + error : "");
                kv.Value.Note.Text = f == null ? "" : f.IsDefault(kv.Key) ? "(varsayılan)" : "";
                kv.Value.Default.Enabled = f != null && !f.IsDefault(kv.Key);
            }
            _resetFolders.Visible = _options.AllowFolderChange && (f?.HasUserChoice ?? false);
        }

        private void ChooseFolder(ReferenceSetFolderKind kind, string caption)
        {
            string? current = null;
            try { current = FoldersProvider?.Invoke().Get(kind); } catch { }
            using var dlg = new FolderBrowserDialog
            {
                Description = caption + " klasörü. Seçim bu kontrol için (StateKey) kalıcıdır.",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };
            if (!string.IsNullOrEmpty(current) && System.IO.Directory.Exists(current)) dlg.SelectedPath = current;
            if (dlg.ShowDialog(this) == DialogResult.OK) RequestFolder(kind, dlg.SelectedPath);
        }

        private void RequestFolder(ReferenceSetFolderKind? kind, string? path)
        {
            try
            {
                FolderChangeRequested?.Invoke(kind, path);
                Log?.Invoke(false, kind == null ? "Klasörler tasarım değerlerine döndü."
                                 : $"{(kind == ReferenceSetFolderKind.Runs ? "Ölçüm koşuları" : kind == ReferenceSetFolderKind.ReferenceSets ? "Referans Setleri" : "HUT serileri")} klasörü: " +
                                   (string.IsNullOrEmpty(path) ? "varsayılan" : path));
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Klasör", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            Reload();
        }

        private const int ColUse = 1, ColStatus = 2;      // 0 = Havuz

        private static Button Btn(string text) => new Button { Text = text, AutoSize = true, Margin = new Padding(3, 2, 3, 2) };

        // ═══════════════════════════════════════════════════════════════════
        //  Dışa açık
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Depoyu veren işlev (kontrolün RunRoot'u değişebildiği için her yenilemede çağrılır).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<ReferenceSetStore>? StoreProvider { get; set; }

        /// <summary>Kullanılan klasörler (kontrol verir).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<ReferenceSetFolders>? FoldersProvider { get; set; }

        /// <summary>Kullanıcı bir klasör seçti (kind null = hepsini tasarım değerine döndür; path "" = varsayılan).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<ReferenceSetFolderKind?, string?>? FolderChangeRequested { get; set; }

        /// <summary>Günlük satırı (bilgi / uyarı).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Action<bool, string>? Log { get; set; }

        /// <summary>HUT serisinde kullanılacak setin kimliği; null = kullanılabilir en yeni set.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? SelectedId
        {
            get => _selectedId;
            set
            {
                string? v = string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
                if (string.Equals(_selectedId, v, StringComparison.Ordinal)) return;
                _selectedId = v;
                RefreshUseMarks();
                if (!_options.ShowSetList) SelectUseRow();               // liste gizliyken grafik / ayrıntı kullanılacak seti izler
                UpdateUseLabel();
                UpdateButtons();
                SelectedIdChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Bölgelerin göster/gizle ayarları (kontrolün <c>ReferansSetleri</c> özelliği).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ReferenceSetTabOptions Options
        {
            get => _options;
            set { _options = value ?? new ReferenceSetTabOptions(); ApplyOptions(); }
        }

        /// <summary><see cref="Options"/>'ı yerleşime uygular (ayar değişince kontrol çağırır).</summary>
        public void ApplyOptions()
        {
            var o = _options;
            SuspendLayout();
            try
            {
                foreach (var kv in _folderRows)
                {
                    bool show = kv.Key == ReferenceSetFolderKind.ReferenceSets ? o.ShowReferenceSetsFolder
                              : kv.Key == ReferenceSetFolderKind.HutSeries ? o.ShowHutSeriesFolder : o.ShowRunsFolder;
                    var r = kv.Value;
                    r.Caption.Visible = r.Path.Visible = r.Note.Visible = show;
                    r.Change.Visible = r.Default.Visible = show && o.AllowFolderChange;
                }
                _folders.Visible = o.ShowStorePath && (o.ShowReferenceSetsFolder || o.ShowHutSeriesFolder || o.ShowRunsFolder);
                // Frekans ekseni: seçenek değişince kutu ona göre (kullanıcı sonra yine değiştirebilir).
                if (!_logAxisApplied || _appliedAxis != o.FrequencyAxis)
                {
                    _logAxisApplied = true;
                    _appliedAxis = o.FrequencyAxis;
                    _chkLog.Checked = o.FrequencyAxis == AcousticMeasurements.WinForms.Common.FrequencyAxisScale.Logarithmic;
                }
                _resetFolders.Visible = o.AllowFolderChange && (FoldersProvider?.Invoke().HasUserChoice ?? false);
                _useLabel.Visible = o.ShowSelectionLine;
                _refresh.Visible = o.ShowRefreshButton;
                _use.Visible = _auto.Visible = o.ShowSelectButtons;
                _invalidate.Visible = _revalidate.Visible = o.ShowValidityButtons;
                _openFolder.Visible = o.ShowOpenFolderButton;
                _buttons.Visible = o.ShowRefreshButton || o.ShowSelectButtons || o.ShowValidityButtons || o.ShowOpenFolderButton;
                _top.Visible = o.ShowStorePath || o.ShowSelectionLine || _buttons.Visible;

                _chartOptions.Visible = o.ShowChartOptions;
                bool bottom = o.ShowChart || o.ShowDetails;
                if (bottom)
                {
                    _bottom.Panel1Collapsed = !o.ShowChart;
                    _bottom.Panel2Collapsed = !o.ShowDetails;
                }
                _split.Visible = o.ShowSetList || bottom;
                if (o.ShowSetList && bottom) { _split.Panel1Collapsed = false; _split.Panel2Collapsed = false; }
                else if (o.ShowSetList) _split.Panel2Collapsed = true;
                else if (bottom) _split.Panel1Collapsed = true;
            }
            finally { ResumeLayout(true); }
            ApplySplitters();
            UpdateButtons();
        }

        private void ApplySplitters()
        {
            SetSplit(_split, _split.Height, _options.SetListPercent);
            SetSplit(_bottom, _bottom.Width, _options.ChartPercent);
        }

        private static void SetSplit(SplitContainer sc, int length, int percent)
        {
            if (sc.Panel1Collapsed || sc.Panel2Collapsed || length <= sc.SplitterWidth + 2) return;
            int d = (int)Math.Round(length * percent / 100.0);
            d = Math.Max(sc.Panel1MinSize, Math.Min(length - sc.Panel2MinSize - sc.SplitterWidth, d));
            if (d <= 0) return;
            try { if (sc.SplitterDistance != d) sc.SplitterDistance = d; } catch (InvalidOperationException) { } catch (ArgumentOutOfRangeException) { }
        }

        /// <summary><see cref="SelectedId"/> değişti.</summary>
        public event EventHandler? SelectedIdChanged;

        /// <summary>Listeyi diskten yeniden okur (seçili satır korunur).</summary>
        public void Reload()
        {
            string? keep = CurrentRow?.Id;
            var store = TryStore(out string? err);
            ShowFolders(err);
            try { _rows = store != null ? ReferenceSetView.Rows(store.List(), DateTime.UtcNow) : Array.Empty<ReferenceSetRow>(); }
            catch (Exception ex) { _rows = Array.Empty<ReferenceSetRow>(); Log?.Invoke(true, "Referans Setleri okunamadı: " + ex.Message); }

            _suppress = true;
            try
            {
                _list.BeginUpdate();
                _list.Items.Clear();
                foreach (var r in _rows)
                {
                    var it = new ListViewItem(new[]
                    {
                        r.PoolText, "", r.StatusText, r.CompletedText, r.ReferenceText, r.ProjectorText, r.PositionsText,
                        r.FrequenciesText, r.SpreadText, r.ExpiresText, r.Id
                    }) { Tag = r, UseItemStyleForSubItems = false };
                    var back = r.Usability == ReferenceSetUsability.Usable ? SystemColors.Window
                             : r.Usability == ReferenceSetUsability.Expired ? RowExpired : RowInvalid;
                    foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.BackColor = back;
                    it.SubItems[ColStatus].ForeColor = r.Usability == ReferenceSetUsability.Usable ? Ok : Bad;
                    if (!string.IsNullOrEmpty(r.Label)) it.ToolTipText = r.Label;
                    _list.Items.Add(it);
                }
                RefreshUseMarks();
                string? useId = _selectedId ?? _rows.FirstOrDefault(r => r.Usability == ReferenceSetUsability.Usable)?.Id;
                var sel = (_options.ShowSetList ? _list.Items.Cast<ListViewItem>().FirstOrDefault(i => ((ReferenceSetRow)i.Tag!).Id == keep) : null)
                       ?? _list.Items.Cast<ListViewItem>().FirstOrDefault(i => ((ReferenceSetRow)i.Tag!).Id == useId)
                       ?? (_list.Items.Count > 0 ? _list.Items[0] : null);
                if (sel != null) { sel.Selected = true; sel.EnsureVisible(); }
            }
            finally { _list.EndUpdate(); _suppress = false; }
            ShowSelected();
            UpdateUseLabel();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  İç
        // ═══════════════════════════════════════════════════════════════════

        private void SelectUseRow()
        {
            string? useId = _selectedId ?? _rows.FirstOrDefault(r => r.Usability == ReferenceSetUsability.Usable)?.Id;
            var it = _list.Items.Cast<ListViewItem>().FirstOrDefault(i => ((ReferenceSetRow)i.Tag!).Id == useId);
            if (it != null && !it.Selected) it.Selected = true;          // SelectedIndexChanged → ShowSelected
        }

        private ReferenceSetRow? CurrentRow => _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as ReferenceSetRow : null;

        private ReferenceSetStore? TryStore(out string? error)
        {
            error = null;
            try { return StoreProvider?.Invoke(); }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        private void RefreshUseMarks()
        {
            foreach (ListViewItem it in _list.Items)
                it.SubItems[ColUse].Text = ((ReferenceSetRow)it.Tag!).Id == _selectedId ? "✓" : "";
        }

        private void UpdateUseLabel()
        {
            if (_selectedId != null)
            {
                var row = _rows.FirstOrDefault(r => r.Id == _selectedId);
                if (row == null)
                {
                    _useLabel.ForeColor = Bad;
                    _useLabel.Text = "HUT serisinde kullanılacak: " + _selectedId + " — BULUNAMADI (başka bir set seçin ya da Otomatik'e dönün)";
                }
                else
                {
                    bool ok = row.Usability == ReferenceSetUsability.Usable;
                    _useLabel.ForeColor = ok ? SystemColors.ControlText : Bad;
                    _useLabel.Text = "HUT serisinde kullanılacak (seçili): " + row.Id + (ok ? "" : " — " + row.StatusText + "; HUT serisi başlamaz");
                }
                return;
            }
            var latest = _rows.FirstOrDefault(r => r.Usability == ReferenceSetUsability.Usable);
            _useLabel.ForeColor = latest != null ? SystemColors.ControlText : Bad;
            _useLabel.Text = latest != null
                ? "HUT serisinde kullanılacak (otomatik, en yeni geçerli): " + latest.Id
                : "HUT serisinde kullanılacak: kullanılabilir set yok. Önce bir referans seti ölçün.";
        }

        private void UpdateButtons()
        {
            var r = CurrentRow;
            bool has = r?.Set != null && _options.Enabled;
            _use.Enabled = has && r!.Id != _selectedId;
            _auto.Enabled = _options.Enabled && _selectedId != null;
            _invalidate.Enabled = has && r!.Set!.Status == ReferenceSetStatus.Valid;
            _revalidate.Enabled = has && r!.Set!.Status == ReferenceSetStatus.Invalidated;
            _openFolder.Enabled = r != null;
        }

        private void ShowSelected()
        {
            UpdateButtons();
            var r = CurrentRow;
            _details.Text = r == null ? (_rows.Count == 0 ? "Kayıtlı Referans Seti yok." : "")
                          : r.Set == null ? r.Folder + "\r\n\r\n" + r.StatusText
                          : ReferenceSetView.Describe(r.Set, DateTime.UtcNow);
            Redraw();
        }

        private ReferenceSetCurveKind Kind =>
            _rbLevel.Checked ? ReferenceSetCurveKind.ReferenceLevel : _rbSpread.Checked ? ReferenceSetCurveKind.TvrSpread : ReferenceSetCurveKind.Tvr;

        private void Redraw()
        {
            try
            {
                var plot = _plot.Plot;
                plot.Clear();
                var set = CurrentRow?.Set;
                var kind = Kind;
                var curves = set != null ? ReferenceSetView.Curves(set, kind) : Array.Empty<ReferenceSetCurve>();
                bool log = _chkLog.Checked;
                foreach (var c in curves)
                {
                    double[] x = log ? c.FrequencyHz.Select(f => Math.Log10(Math.Max(f, 1e-9))).ToArray() : c.FrequencyHz.Select(f => f / 1e3).ToArray();
                    var sc = plot.Add.Scatter(x, c.ValueDb);
                    sc.LineWidth = 2;
                    sc.MarkerSize = c.FrequencyHz.Length <= 12 ? 6 : 0;
                    sc.LegendText = c.Label;
                }
                plot.Title(set == null ? "" : ReferenceSetView.CurveTitle(kind), 12f);
                plot.Axes.Left.Label.Text = ReferenceSetView.CurveYLabel(kind);
                plot.Axes.Left.Label.FontSize = 12;
                plot.Axes.Bottom.Label.Text = log ? "Frekans (Hz)" : "Frekans (kHz)";
                plot.Axes.Bottom.Label.FontSize = 12;
                if (log)
                    plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic
                    {
                        MinorTickGenerator = new ScottPlot.TickGenerators.LogMinorTickGenerator(),
                        IntegerTicksOnly = true,
                        LabelFormatter = v => Math.Pow(10, v).ToString("G4", Ci)
                    };
                else
                    plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic();
                if (curves.Count > 1) plot.ShowLegend(); else plot.HideLegend();
                plot.Axes.AutoScale();
                _plot.Refresh();
            }
            catch
            {
                // Grafik çizimi listeyi bloklamaz.
            }
        }

        private void UseSelected()
        {
            var r = CurrentRow;
            if (r?.Set == null) return;
            if (r.Usability != ReferenceSetUsability.Usable &&
                MessageBox.Show(this, $"Bu set şu an kullanılamaz ({r.StatusText}). HUT serisi bu setle başlamaz.\r\n\r\nYine de seçilsin mi?",
                    "Referans Seti", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            SelectedId = r.Id;
            Log?.Invoke(false, "HUT serisinde kullanılacak Referans Seti: " + r.Id);
        }

        private void InvalidateSelected()
        {
            var r = CurrentRow;
            if (r?.Set == null) return;
            string? reason = AskReason(r.Id);
            if (reason == null) return;
            Change(r, s => s.Invalidate(r.Id, reason), "geçersiz işaretlendi: " + reason);
        }

        private void RevalidateSelected()
        {
            var r = CurrentRow;
            if (r?.Set == null) return;
            if (MessageBox.Show(this, r.Id + " yeniden geçerli yapılsın mı?\r\n\r\nYalnız yanlışlıkla geçersiz işaretlendiyse yapın.",
                    "Referans Seti", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Change(r, s => s.Revalidate(r.Id), "yeniden geçerli yapıldı");
        }

        private void Change(ReferenceSetRow r, Action<ReferenceSetStore> action, string what)
        {
            var store = TryStore(out string? err);
            if (store == null) { MessageBox.Show(this, "Kayıt yeri açılamadı: " + err, "Referans Seti", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            try
            {
                action(store);
                Log?.Invoke(false, "Referans Seti " + r.Id + " " + what);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Referans Seti", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Log?.Invoke(true, "Referans Seti " + r.Id + " değiştirilemedi: " + ex.Message);
            }
            Reload();
        }

        private string? AskReason(string id)
        {
            using var f = new Form
            {
                Text = "Geçersiz işaretle", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10)
            };
            var t = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
            t.Controls.Add(new Label { Text = id + "\r\nBu set HUT serisinde kullanılamayacak. Neden (ör. kurulum değişti):", AutoSize = true, MaximumSize = new Size(460, 0) });
            var box = new TextBox { Width = 460, Text = "Kurulum değişti." };
            t.Controls.Add(box);
            var ok = new Button { Text = "Geçersiz işaretle", AutoSize = true, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Vazgeç", AutoSize = true, DialogResult = DialogResult.Cancel };
            var b = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
            b.Controls.Add(cancel);
            b.Controls.Add(ok);
            t.Controls.Add(b);
            f.Controls.Add(t);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            return f.ShowDialog(this) == DialogResult.OK ? (string.IsNullOrWhiteSpace(box.Text) ? "Kurulum değişti." : box.Text.Trim()) : null;
        }

        private void OpenFolder()
        {
            var r = CurrentRow;
            if (r == null) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + r.Folder + "\"") { UseShellExecute = true }); }
            catch (Exception ex) { Log?.Invoke(true, "Klasör açılamadı: " + ex.Message); }
        }
    }
}
