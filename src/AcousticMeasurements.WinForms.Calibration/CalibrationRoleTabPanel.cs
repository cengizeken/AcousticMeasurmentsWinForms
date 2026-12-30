using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Calibration.Catalog.Units;
using AcousticMeasurements.Ui.CalibrationBrowser.ViewModels;
using AcousticMeasurements.WinForms.Calibration.Logic;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.Calibration
{
    /// <summary>Rol sekmesinde hangi bölgelerin görüneceği (üst kontrolün Show* özelliklerinden gelir).</summary>
    internal sealed class RoleTabLayout
    {
        public bool ShowSearchBar = true;
        public bool ShowSetActiveButton = true;
        public bool ShowGainModeBar = true;
        public bool ShowCatalogGrid = true;
        public bool ShowChart = true;
        public bool ShowChartOptions = true;
        public bool ShowDataGrid = true;
        public bool ShowStatusLine = true;
        public bool ShowDetails = true;
        public bool DetailsExpanded;
        public int CatalogPercent = 40;
    }

    /// <summary>
    /// Tek rolün sekme içeriği (WinForms sunumu). Mantık <see cref="CalibrationRoleBrowser"/>'da;
    /// burada yalnız çizim, tablolar ve olay aktarımı. C:\Repos CalibrationRoleTabView'ın WinForms karşılığı.
    /// </summary>
    [ToolboxItem(false)]
    internal sealed class CalibrationRoleTabPanel : UserControl
    {
        private static readonly CultureInfo Ci = CultureInfo.CurrentCulture;

        private readonly CalibrationRoleBrowser _browser;
        private RoleTabLayout _layout = new RoleTabLayout();
        private bool _suppress;

        // Bölgeler
        private readonly TableLayoutPanel _root;
        private readonly TableLayoutPanel _searchBar;
        private readonly FlowLayoutPanel _gainBar;
        private readonly DataGridView _catalogGrid;
        private readonly SplitContainer _split;
        private readonly TableLayoutPanel _chartPanel;
        private readonly FlowLayoutPanel _chartOptions;
        private readonly TableLayoutPanel _statusBar;
        private readonly Panel _details;

        // Kontroller
        private readonly TextBox _search;
        private readonly Label _count;
        private readonly Button _setActive;
        private readonly RadioButton _rbFile;
        private readonly RadioButton _rbConst;
        private readonly NumericUpDown _gainDb;
        private readonly Button _applyConst;
        private readonly ComboBox _cbSeries;
        private readonly ComboBox _cbYUnit;
        private readonly CheckBox _chkLog;
        private readonly CheckBox _chkMarkers;
        private readonly ComboBox _cbXUnit;
        private readonly FormsPlot _plot;
        private readonly DataGridView _dataGrid;
        private readonly Label _status;
        private readonly Label _pointCount;
        private readonly CheckBox _detailsToggle;
        private readonly SplitContainer _detailsBody;
        private readonly TextBox _metadata;
        private readonly TextBox _diagnostics;
        private readonly ToolTip _tip = new ToolTip();

        private const string ColActive = "colActive";
        private const string ColGlyph = "colGlyph";
        private const string ColValidity = "colValidity";

        public CalibrationRoleTabPanel(CalibrationRoleBrowser browser)
        {
            _browser = browser ?? throw new ArgumentNullException(nameof(browser));
            Dock = DockStyle.Fill;
            Padding = new Padding(4);

            // ── Arama çubuğu ────────────────────────────────────────────────
            _searchBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, 4) };
            _searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _searchBar.Controls.Add(new Label { Text = "Ara:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(2, 6, 6, 0) }, 0, 0);
            _search = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Dosya adı, sensör tipi, MS-PE No veya seri no" };
            _searchBar.Controls.Add(_search, 1, 0);
            _count = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = BrowserColors.Subtle, Margin = new Padding(8, 6, 8, 0) };
            _searchBar.Controls.Add(_count, 2, 0);
            _setActive = new Button { Text = "Seçiliyi aktif yap", AutoSize = true, Anchor = AnchorStyles.Left };
            _searchBar.Controls.Add(_setActive, 3, 0);

            // ── Kazanç kaynağı (yalnız Amfi / Filtre) ───────────────────────
            _gainBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 4) };
            _gainBar.Controls.Add(new Label { Text = "Kazanç kaynağı:", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(2, 6, 8, 0) });
            _rbFile = new RadioButton { Text = "Klasördeki dosyadan (frekans–kazanç)", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 12, 0) };
            _rbConst = new RadioButton { Text = "Sabit kazanç (tüm frekanslar)", AutoSize = true, Margin = new Padding(0, 4, 6, 0) };
            _gainDb = new NumericUpDown { Minimum = -100, Maximum = 150, Increment = 0.5m, DecimalPlaces = 2, Width = 80, TextAlign = HorizontalAlignment.Right };
            _applyConst = new Button { Text = "Sabiti uygula", AutoSize = true, Margin = new Padding(8, 2, 0, 0) };
            _gainBar.Controls.Add(_rbFile);
            _gainBar.Controls.Add(_rbConst);
            _gainBar.Controls.Add(_gainDb);
            _gainBar.Controls.Add(new Label { Text = "dB", AutoSize = true, Margin = new Padding(2, 6, 0, 0) });
            _gainBar.Controls.Add(_applyConst);

            // ── Katalog tablosu ─────────────────────────────────────────────
            _catalogGrid = NewGrid();
            _catalogGrid.MultiSelect = false;
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = ColActive, HeaderText = "●", Width = 30, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = ColGlyph, HeaderText = "", Width = 28, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dosya İsmi", FillWeight = 300 });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sensör Tipi", FillWeight = 130 });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "MS-PE No", FillWeight = 100 });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Seri No", FillWeight = 90 });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Due Date", FillWeight = 100 });
            _catalogGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = ColValidity, HeaderText = "Geçerlilik Durumu", FillWeight = 190 });

            // ── Grafik + veri tablosu ───────────────────────────────────────
            _chartOptions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            _chartOptions.Controls.Add(new Label { Text = "Y", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(2, 6, 4, 0) });
            _cbSeries = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            _cbYUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
            _chkLog = new CheckBox { Text = "Log frekans ekseni", AutoSize = true, Margin = new Padding(8, 5, 8, 0) };
            _chkMarkers = new CheckBox { Text = "Nokta işaretleri", AutoSize = true, Margin = new Padding(0, 5, 8, 0) };
            _cbXUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
            _chartOptions.Controls.Add(_cbSeries);
            _chartOptions.Controls.Add(_cbYUnit);
            _chartOptions.Controls.Add(_chkLog);
            _chartOptions.Controls.Add(_chkMarkers);
            _chartOptions.Controls.Add(new Label { Text = "f birimi", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            _chartOptions.Controls.Add(_cbXUnit);

            _plot = new FormsPlot { Dock = DockStyle.Fill };

            _chartPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
            _chartPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _chartPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _chartPanel.Controls.Add(_chartOptions, 0, 0);
            _chartPanel.Controls.Add(_plot, 0, 1);

            _dataGrid = NewGrid();

            _split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6 };
            _split.Panel1.Controls.Add(_chartPanel);
            _split.Panel2.Controls.Add(_dataGrid);

            // ── Durum satırı ────────────────────────────────────────────────
            _statusBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 0) };
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Height = 20, TextAlign = ContentAlignment.MiddleLeft };
            _pointCount = new Label { AutoSize = true, ForeColor = BrowserColors.Subtle, Anchor = AnchorStyles.Right, Margin = new Padding(12, 3, 2, 0) };
            _statusBar.Controls.Add(_status, 0, 0);
            _statusBar.Controls.Add(_pointCount, 1, 0);

            // ── Dosya ayrıntıları (açılır) ──────────────────────────────────
            _detailsToggle = new CheckBox
            {
                Appearance = Appearance.Button,
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                FlatStyle = FlatStyle.System
            };
            _metadata = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 9f) };
            _diagnostics = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
            _detailsBody = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, Visible = false };
            _detailsBody.Panel1.Controls.Add(_metadata);
            _detailsBody.Panel2.Controls.Add(_diagnostics);
            _details = new Panel { Dock = DockStyle.Fill, Height = 30, Margin = new Padding(0, 4, 0, 0) };
            _details.Controls.Add(_detailsBody);
            _details.Controls.Add(_detailsToggle);

            // ── Kök düzen ───────────────────────────────────────────────────
            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = new Padding(0) };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 6; i++) _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.Controls.Add(_searchBar, 0, 0);
            _root.Controls.Add(_gainBar, 0, 1);
            _root.Controls.Add(_catalogGrid, 0, 2);
            _root.Controls.Add(_split, 0, 3);
            _root.Controls.Add(_statusBar, 0, 4);
            _root.Controls.Add(_details, 0, 5);
            Controls.Add(_root);

            WireEvents();
            ApplyLayout(_layout);
            RefreshAll();
        }

        public CalibrationRoleBrowser Browser => _browser;

        // ═══════════════════════════════════════════════════════════════════
        //  Düzen (göster / gizle)
        // ═══════════════════════════════════════════════════════════════════

        public void ApplyLayout(RoleTabLayout layout)
        {
            _layout = layout ?? new RoleTabLayout();

            _searchBar.Visible = _layout.ShowSearchBar;
            _setActive.Visible = _layout.ShowSetActiveButton;
            _gainBar.Visible = _layout.ShowGainModeBar && _browser.IsGainRole;
            _catalogGrid.Visible = _layout.ShowCatalogGrid;
            _chartOptions.Visible = _layout.ShowChartOptions;
            _split.Visible = _layout.ShowChart || _layout.ShowDataGrid;
            _split.Panel1Collapsed = !_layout.ShowChart;
            _split.Panel2Collapsed = !_layout.ShowDataGrid;
            _statusBar.Visible = _layout.ShowStatusLine;
            _details.Visible = _layout.ShowDetails;

            // Tasarım özelliği (DetailsExpanded) yalnız ilk kez veya DEĞİŞTİĞİNDE uygulanır; aksi hâlde kullanıcının
            // bu sekmede açıp kapattığı durum (kalıcı durumdan da gelebilir) korunur.
            if (_lastLayoutDetailsExpanded != _layout.DetailsExpanded)
            {
                _lastLayoutDetailsExpanded = _layout.DetailsExpanded;
                _suppress = true;
                try { _detailsToggle.Checked = _layout.DetailsExpanded; }
                finally { _suppress = false; }
            }
            UpdateDetailsExpansion();

            UpdateRowStyles();
        }

        private void UpdateRowStyles()
        {
            int catalogPct = Math.Max(10, Math.Min(90, _layout.CatalogPercent));
            // DİKKAT: Control.Visible OKUNMAZ — gösterilmemiş sekmede false döner, satırlar 0 kalırdı
            // (gözlem: katalog/grafik ancak "Dosya ayrıntıları"na tıklayınca görünüyordu).
            bool grid = _layout.ShowCatalogGrid;
            bool split = _layout.ShowChart || _layout.ShowDataGrid;

            _root.SuspendLayout();
            _root.RowStyles[0] = new RowStyle(SizeType.AutoSize);
            _root.RowStyles[1] = new RowStyle(SizeType.AutoSize);
            _root.RowStyles[2] = grid
                ? new RowStyle(SizeType.Percent, split ? catalogPct : 100)
                : new RowStyle(SizeType.Absolute, 0);
            _root.RowStyles[3] = split
                ? new RowStyle(SizeType.Percent, grid ? 100 - catalogPct : 100)
                : new RowStyle(SizeType.Absolute, 0);
            _root.RowStyles[4] = new RowStyle(SizeType.AutoSize);
            _root.RowStyles[5] = _layout.ShowDetails
                ? new RowStyle(SizeType.Absolute, _detailsToggle.Checked ? 200 : 34)
                : new RowStyle(SizeType.Absolute, 0);
            _root.ResumeLayout(true);
        }

        private void UpdateDetailsExpansion()
        {
            _detailsToggle.Text = (_detailsToggle.Checked ? "▾  " : "▸  ") + "Dosya ayrıntıları — üst veri ve tüm tanılar";
            _detailsBody.Visible = _detailsToggle.Checked;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar
        // ═══════════════════════════════════════════════════════════════════

        private void WireEvents()
        {
            _browser.RowsChanged += (s, e) => UiInvoke(RefreshCatalogGrid);
            _browser.DocumentChanged += (s, e) => UiInvoke(RefreshDocumentUi);
            _browser.DataTableChanged += (s, e) => UiInvoke(RefreshDataGrid);
            _browser.PlotInvalidated += (s, e) => UiInvoke(Redraw);
            _browser.PlotPreferencesChanged += (s, e) => UiInvoke(RefreshDocumentUi);
            _browser.StatusChanged += (s, e) => UiInvoke(RefreshStatus);
            _browser.GainModeChanged += (s, e) => UiInvoke(RefreshGainBar);

            _search.TextChanged += (s, e) => { if (!_suppress) _browser.SearchText = _search.Text; };
            _setActive.Click += (s, e) => _browser.ApplySelected();

            _catalogGrid.SelectionChanged += (s, e) =>
            {
                if (_suppress) return;
                if (_catalogGrid.CurrentRow?.Tag is CatalogRow row) _browser.SelectByUser(row);
            };
            _catalogGrid.SortCompare += OnCatalogSortCompare;

            _rbConst.CheckedChanged += (s, e) =>
            {
                if (_suppress || !_rbConst.Checked) return;
                _browser.ConstantGainDb = (double)_gainDb.Value;
                _browser.SetUseConstantGain(true);
            };
            _rbFile.CheckedChanged += (s, e) =>
            {
                if (_suppress || !_rbFile.Checked) return;
                _browser.SetUseConstantGain(false);
            };
            _gainDb.ValueChanged += (s, e) => { if (!_suppress) _browser.ConstantGainDb = (double)_gainDb.Value; };
            _applyConst.Click += (s, e) =>
            {
                _browser.ConstantGainDb = (double)_gainDb.Value;
                _browser.ApplyConstant();
            };

            _cbSeries.SelectedIndexChanged += (s, e) => { if (!_suppress) _browser.SelectSeries(_cbSeries.SelectedItem as PlotSeriesOption); };
            _cbYUnit.SelectedIndexChanged += (s, e) => { if (!_suppress) _browser.SelectYUnit(_cbYUnit.SelectedItem as UnitDefinition); };
            _cbXUnit.SelectedIndexChanged += (s, e) => { if (!_suppress) _browser.SelectXUnit(_cbXUnit.SelectedItem as UnitDefinition); };
            _chkLog.CheckedChanged += (s, e) => { if (!_suppress) { _browser.LogXUserSet = true; _browser.LogX = _chkLog.Checked; } };
            _chkMarkers.CheckedChanged += (s, e) => { if (!_suppress) _browser.ShowMarkers = _chkMarkers.Checked; };

            _dataGrid.SelectionChanged += (s, e) =>
            {
                if (_suppress) return;
                _browser.SelectedDataRowIndex = _dataGrid.CurrentRow?.Tag is DataRow r ? r.Index : -1;
            };

            _detailsToggle.CheckedChanged += (s, e) =>
            {
                UpdateDetailsExpansion();
                UpdateRowStyles();
                // Paylaşılan _layout DEĞİŞTİRİLMEZ (tüm rol sekmeleri aynı nesneyi kullanır).
                if (!_suppress) DetailsExpandedChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        private bool? _lastLayoutDetailsExpanded;

        /// <summary>Kullanıcı "Dosya ayrıntıları"nı açtı/kapattı.</summary>
        public event EventHandler? DetailsExpandedChanged;

        /// <summary>"Dosya ayrıntıları" şu an açık mı.</summary>
        public bool DetailsExpandedNow => _detailsToggle.Checked;

        /// <summary>Kalıcı durumdan: olay üretmeden aç/kapat.</summary>
        public void SetDetailsExpanded(bool open)
        {
            _lastLayoutDetailsExpanded ??= _layout.DetailsExpanded;   // tasarım değeri sonradan bunu ezmesin
            _suppress = true;
            try { _detailsToggle.Checked = open; }
            finally { _suppress = false; }
            UpdateDetailsExpansion();
            UpdateRowStyles();
        }

        /// <summary>
        /// Seçim yapılabilir mi. Kapalıyken katalog gezilebilir ve önizlenebilir; ancak "Seçiliyi aktif yap"
        /// ve kazanç kaynağı (dosya / sabit) değiştirilemez.
        /// </summary>
        public void SetEditingEnabled(bool enabled)
        {
            _setActive.Enabled = enabled;
            _gainBar.Enabled = enabled;
            _tip.SetToolTip(_setActive, enabled ? string.Empty : "Bu rol sekmesi devre dışı (salt-okunur).");
        }

        private void UiInvoke(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }

        private void RefreshAll()
        {
            RefreshCatalogGrid();
            RefreshDocumentUi();
            RefreshDataGrid();
            RefreshStatus();
            RefreshGainBar();
            Redraw();
        }

        // ── Katalog tablosu ─────────────────────────────────────────────────

        private void RefreshCatalogGrid()
        {
            _suppress = true;
            try
            {
                if (!string.Equals(_search.Text, _browser.SearchText, StringComparison.Ordinal))
                    _search.Text = _browser.SearchText;
                _count.Text = _browser.CountText;

                var rows = _browser.Rows;
                bool sameSet = _catalogGrid.Rows.Count == rows.Count &&
                               _catalogGrid.Rows.Cast<DataGridViewRow>().All(r => r.Tag is CatalogRow cr && rows.Contains(cr));

                if (!sameSet)
                {
                    _catalogGrid.Rows.Clear();
                    foreach (var row in rows)
                    {
                        int i = _catalogGrid.Rows.Add();
                        _catalogGrid.Rows[i].Tag = row;
                    }
                }

                foreach (DataGridViewRow gr in _catalogGrid.Rows)
                {
                    if (!(gr.Tag is CatalogRow row)) continue;
                    gr.Cells[0].Value = row.ActiveMark;
                    gr.Cells[1].Value = row.SeverityGlyph;
                    gr.Cells[2].Value = row.FileName;
                    gr.Cells[3].Value = row.SensorType;
                    gr.Cells[4].Value = row.MsPeNo;
                    gr.Cells[5].Value = row.SerialNo;
                    gr.Cells[6].Value = row.DueDate;
                    gr.Cells[7].Value = row.Validity;

                    var back = BrowserColors.ForRow(row.Severity);
                    gr.DefaultCellStyle.BackColor = back.IsEmpty ? _catalogGrid.DefaultCellStyle.BackColor : back;
                    gr.Cells[7].Style.ForeColor = BrowserColors.ForValidity(row.ValidityState);
                    gr.Cells[7].Style.Font = BrowserColors.BoldForValidity(row.ValidityState) ? new Font(_catalogGrid.Font, FontStyle.Bold) : null;
                    gr.Cells[0].Style.ForeColor = BrowserColors.Ok;
                    string tip = row.Tooltip ?? string.Empty;
                    foreach (DataGridViewCell c in gr.Cells) c.ToolTipText = tip;
                }

                // Seçili satır
                var sel = _browser.SelectedRow;
                var target = _catalogGrid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ReferenceEquals(r.Tag, sel));
                if (target != null)
                {
                    if (!ReferenceEquals(_catalogGrid.CurrentRow, target))
                        _catalogGrid.CurrentCell = target.Cells[2];
                    target.Selected = true;
                }
                else
                {
                    _catalogGrid.ClearSelection();
                }
            }
            finally
            {
                _suppress = false;
            }
        }

        private void OnCatalogSortCompare(object? sender, DataGridViewSortCompareEventArgs e)
        {
            if (e.Column.Name != ColValidity) return;
            var r1 = _catalogGrid.Rows[e.RowIndex1].Tag as CatalogRow;
            var r2 = _catalogGrid.Rows[e.RowIndex2].Tag as CatalogRow;
            e.SortResult = (r1?.RemainingDays ?? int.MaxValue).CompareTo(r2?.RemainingDays ?? int.MaxValue);
            e.Handled = true;
        }

        // ── Belge: seri/birim seçenekleri + ayrıntılar ──────────────────────

        private void RefreshDocumentUi()
        {
            _suppress = true;
            try
            {
                Fill(_cbSeries, _browser.SeriesOptions.Cast<object>().ToArray(), _browser.SelectedSeries);
                Fill(_cbYUnit, _browser.YUnits.Cast<object>().ToArray(), _browser.SelectedYUnit);
                Fill(_cbXUnit, _browser.XUnits.Cast<object>().ToArray(), _browser.SelectedXUnit);
                _chkLog.Checked = _browser.LogX;
                _chkMarkers.Checked = _browser.ShowMarkers;

                _metadata.Text = _browser.MetadataText.Replace("\n", Environment.NewLine).Replace("\r\r", "\r");
                _diagnostics.Text = string.IsNullOrWhiteSpace(_browser.DiagnosticsText) ? "Tanı yok." : _browser.DiagnosticsText;
                _pointCount.Text = _browser.PointCountText;
            }
            finally
            {
                _suppress = false;
            }
        }

        private static void Fill(ComboBox cb, object[] items, object? selected)
        {
            cb.BeginUpdate();
            try
            {
                cb.Items.Clear();
                cb.Items.AddRange(items);
                cb.SelectedItem = selected;
                cb.Enabled = items.Length > 0;
            }
            finally
            {
                cb.EndUpdate();
            }
        }

        // ── Veri tablosu ────────────────────────────────────────────────────

        private void RefreshDataGrid()
        {
            _suppress = true;
            try
            {
                var headers = _browser.DataHeaders;
                bool sameHeaders = _dataGrid.Columns.Count == headers.Count &&
                                   _dataGrid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText).SequenceEqual(headers);
                _dataGrid.Rows.Clear();
                if (!sameHeaders)
                {
                    _dataGrid.Columns.Clear();
                    foreach (var h in headers)
                        _dataGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, SortMode = DataGridViewColumnSortMode.NotSortable });
                }

                foreach (var row in _browser.DataRows)
                {
                    int i = _dataGrid.Rows.Add(row.Cells);
                    var gr = _dataGrid.Rows[i];
                    gr.Tag = row;
                    var back = BrowserColors.ForRow(row.Severity);
                    if (!back.IsEmpty) gr.DefaultCellStyle.BackColor = back;
                    if (row.Tooltip != null)
                        foreach (DataGridViewCell c in gr.Cells) c.ToolTipText = row.Tooltip;
                }

                int sel = _browser.SelectedDataRowIndex;
                if (sel >= 0 && sel < _dataGrid.Rows.Count)
                    _dataGrid.CurrentCell = _dataGrid.Rows[sel].Cells[0];
                else
                    _dataGrid.ClearSelection();
            }
            finally
            {
                _suppress = false;
            }
        }

        // ── Durum / kazanç ──────────────────────────────────────────────────

        private void RefreshStatus()
        {
            _status.Text = _browser.StatusText;
            _status.ForeColor = BrowserColors.ForStatus(_browser.StatusLevel);
            _tip.SetToolTip(_status, string.IsNullOrWhiteSpace(_browser.DiagnosticsText) ? _browser.StatusText : _browser.DiagnosticsText);
            _pointCount.Text = _browser.PointCountText;
        }

        private void RefreshGainBar()
        {
            _suppress = true;
            try
            {
                _rbConst.Checked = _browser.UseConstantGain;
                _rbFile.Checked = !_browser.UseConstantGain;
                decimal v = (decimal)_browser.ConstantGainDb;
                _gainDb.Value = Math.Max(_gainDb.Minimum, Math.Min(_gainDb.Maximum, v));
            }
            finally
            {
                _suppress = false;
            }
        }

        // ── Grafik ──────────────────────────────────────────────────────────

        private void Redraw()
        {
            try
            {
                var plot = _plot.Plot;
                plot.Clear();

                var data = _browser.BuildPlotData();
                if (data.X.Length == 0)
                {
                    plot.Title(data.Title ?? string.Empty);
                    plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic();
                    _plot.Refresh();
                    return;
                }

                double[] px = data.LogX ? data.X.Select(Math.Log10).ToArray() : data.X;

                var scatter = plot.Add.Scatter(px, data.Y);
                scatter.LineWidth = 2;
                scatter.MarkerSize = data.Markers ? 5 : 0;

                if (data.HighlightIndex >= 0 && data.HighlightIndex < px.Length)
                {
                    var hi = plot.Add.Scatter(new[] { px[data.HighlightIndex] }, new[] { data.Y[data.HighlightIndex] });
                    hi.Color = ScottPlot.Colors.Red;
                    hi.MarkerSize = 11;
                    hi.LineWidth = 0;
                }

                plot.Title(data.Title, 12f);
                plot.Axes.Bottom.Label.Text = data.XLabel;
                plot.Axes.Bottom.Label.FontSize = 12;
                plot.Axes.Left.Label.Text = data.YLabel;
                plot.Axes.Left.Label.FontSize = 12;

                if (data.LogX)
                {
                    // ScottPlot 5: log eksen = log10 veri + log minor tick + 10^v etiket (C:\Repos ile aynı).
                    plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic
                    {
                        MinorTickGenerator = new ScottPlot.TickGenerators.LogMinorTickGenerator(),
                        IntegerTicksOnly = true,
                        LabelFormatter = v => Math.Pow(10, v).ToString("G4", Ci)
                    };
                }
                else
                {
                    plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic();
                }

                plot.Axes.AutoScale();
                _plot.Refresh();
            }
            catch
            {
                // Grafik çizimi tarayıcı akışını bloklamaz.
            }
        }

        private static DataGridView NewGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                ShowCellToolTips = true
            };
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            return g;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }
    }
}
