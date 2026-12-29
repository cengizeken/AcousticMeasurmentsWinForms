using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using AcousticMeasurements.Physics;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.WinForms.PoolGeometry.Logic;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.PoolGeometry
{
    /// <summary>
    /// Havuz / Konum — tank boyutları, TX/RX konumları, robot orijini ve su. Mesafe, doğrudan yol gecikmesi,
    /// yankısız süre (EFZ), pulse zamanlaması ve yansımalar hesaplanır (C:\Repos TankGeometryCard + EfzPanel mantığı).
    /// Sonuç RVS Tx Vp'ye (mesafe, derinlik, sıcaklık), hazır olma listesine ve ölçüme (GetContext) gider.
    /// </summary>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(GeometryChanged))]
    [Description("Havuz geometrisi ve TX/RX konumları: mesafe, yankısız süre, pulse zamanlaması, yansımalar.")]
    public class PoolGeometryControl : UserControl
    {
        private const string LogSource = "Havuz / Konum";
        private static readonly CultureInfo Ci = CultureInfo.CurrentCulture;

        private readonly TankGeometryModel _model = new TankGeometryModel();
        private IReadOnlyList<EfzSegmentInput> _segments = Array.Empty<EfzSegmentInput>();

        private readonly TableLayoutPanel _root;
        private readonly Label _info;
        private readonly GroupBox _positionsCard, _waterCard;
        private readonly TableLayoutPanel _positionsGrid, _waterGrid;
        private readonly Label _txLabel, _rxLabel;
        private readonly TextBox _tbL, _tbD, _tbW, _tbTxX, _tbTxY, _tbTxZ, _tbRxX, _tbRxY, _tbRxZ, _tbC, _tbT, _tbS, _tbPh;
        private readonly ComboBox _cbOrigin;
        private readonly TableLayoutPanel _left;
        private readonly ToolTip _originTip = new ToolTip { AutoPopDelay = 15000 };
        private const int GridRowHeight = 30;
        private readonly Label _summary;
        private readonly TabControl _tabs;
        private readonly TabPage _pageSection, _pageTiming, _pageReflections;
        private readonly FormsPlot _plot;
        private readonly RadioButton _rbSide, _rbTop;
        private readonly DataGridView _gridTiming, _gridReflections;
        private readonly ErrorProvider _err = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

        private bool _suppress, _initialized;
        private bool _showInfo = true, _showPositions = true, _showWater = true, _showSummary = true;
        private bool _showSection = true, _showTiming = true, _showReflections = true;
        private int _inputsWidth = 430;

        public PoolGeometryControl()
        {
            SuspendLayout();

            _info = new Label
            {
                Dock = DockStyle.Fill, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(2, 2, 2, 6),
                Text = "Tank-mutlak koordinat (m): X = boy, Y = derinlik (0 = yüzey), Z = en."
            };

            // ── KONUMLAR (m) ──
            _positionsGrid = FixedGrid(4, 4);   // [AM] sabit satır yükseklikleri: AutoSize GroupBox tasarımcıda/çalışmada çöküyordu
            _positionsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            for (int i = 0; i < 3; i++) _positionsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
            _positionsGrid.Controls.Add(new Label(), 0, 0);
            AddHeader(_positionsGrid, "X / boy", 1);
            AddHeader(_positionsGrid, "Y / derinlik", 2);
            AddHeader(_positionsGrid, "Z / en", 3);
            // C:\Repos kartındaki sıra: Tank satırı L, D, W (X, Y, Z sütunlarına göre)
            AddRowLabel(_positionsGrid, "Tank (m)", 1);
            _tbL = Num(_positionsGrid, 1, 1); _tbD = Num(_positionsGrid, 2, 1); _tbW = Num(_positionsGrid, 3, 1);
            _txLabel = AddRowLabel(_positionsGrid, _model.TxPositionLabel, 2);
            _tbTxX = Num(_positionsGrid, 1, 2); _tbTxY = Num(_positionsGrid, 2, 2); _tbTxZ = Num(_positionsGrid, 3, 2);
            _rxLabel = AddRowLabel(_positionsGrid, _model.RxPositionLabel, 3);
            _tbRxX = Num(_positionsGrid, 1, 3); _tbRxY = Num(_positionsGrid, 2, 3); _tbRxZ = Num(_positionsGrid, 3, 3);
            _positionsCard = Card("KONUMLAR (m)", _positionsGrid);

            // ── ORİJİN + SU ──
            _waterGrid = FixedGrid(4, 3);
            _waterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            _waterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            _waterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            _waterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            AddRowLabel(_waterGrid, "Robot orijini", 0);
            _cbOrigin = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            foreach (var oc in Enum.GetValues(typeof(TankOriginCorner))) _cbOrigin.Items.Add(oc);
            _waterGrid.Controls.Add(_cbOrigin, 1, 0);
            _waterGrid.SetColumnSpan(_cbOrigin, 3);
            // Robot orijini yalnız kayda/rapora yazılır; TX/RX tank-mutlak girildiği için mesafe, yankısız süre ve
            // yansımalar ondan bağımsızdır (C:\Repos ile aynı). Robot koordinatı dönüşümü W8'de (NEOS) kullanılacak.
            _originTip.SetToolTip(_cbOrigin,
                "Robot koordinat sisteminin sıfır noktasının bulunduğu tank köşesi.\n" +
                "Yalnız kayda ve rapora yazılır; hesaplara girmez.\n" +
                "TX/RX konumları tank-mutlak girilir (X = boy, Y = derinlik, 0 = yüzey, Z = en).");
            AddCell(_waterGrid, "c (m/s)", 0, 1); _tbC = Num(_waterGrid, 1, 1);
            AddCell(_waterGrid, "T (°C)", 2, 1); _tbT = Num(_waterGrid, 3, 1);
            AddCell(_waterGrid, "Tuzluluk (ppt)", 0, 2); _tbS = Num(_waterGrid, 1, 2);
            AddCell(_waterGrid, "pH", 2, 2); _tbPh = Num(_waterGrid, 3, 2);
            _waterCard = Card("ORİJİN + SU", _waterGrid);

            _summary = new Label { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(4), Font = new Font(Font, FontStyle.Bold) };

            // ── Sağ: Kesit / Zamanlama / Yansımalar ──
            _plot = new FormsPlot { Dock = DockStyle.Fill };
            _rbSide = new RadioButton { Text = "Yan (X – derinlik)", AutoSize = true, Checked = true };
            _rbTop = new RadioButton { Text = "Üst (X – Z)", AutoSize = true };
            var viewBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            viewBar.Controls.AddRange(new Control[] { new Label { Text = "Görünüm:", AutoSize = true, Margin = new Padding(3, 6, 3, 3) }, _rbSide, _rbTop });
            _pageSection = new TabPage("Kesit");
            _pageSection.Controls.Add(_plot);
            _pageSection.Controls.Add(viewBar);

            _gridTiming = Grid(("Durum", 60), ("Grup", 230), ("Ayrıntı", 480));
            _pageTiming = new TabPage("Zamanlama");
            _pageTiming.Controls.Add(_gridTiming);

            _gridReflections = Grid(("Yüzey", 130), ("Yol", 80), ("Gecikme", 90), ("Fazla", 90), ("", 60));
            var reflNote = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = true, ForeColor = SystemColors.GrayText, Padding = new Padding(2),
                Text = "Birinci derece yansımalar (görüntü kaynağı yöntemi, 6 yüzey). Fazla = yansıma − direkt gecikme; en küçüğü yankısız süredir. " +
                       "Satır seçimi Kesit sekmesindeki yolu değiştirir."
            };
            _pageReflections = new TabPage("Yansımalar");
            _pageReflections.Controls.Add(_gridReflections);
            _pageReflections.Controls.Add(reflNote);

            _tabs = new TabControl { Dock = DockStyle.Fill };
            _tabs.TabPages.AddRange(new[] { _pageSection, _pageTiming, _pageReflections });

            // Sol kolon: kartlar sabit yükseklikli satırlarda (gizlenince satır 0'a iner).
            _left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, AutoScroll = true };
            _left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _left.RowStyles.Add(new RowStyle(SizeType.Absolute, CardHeight(4)));
            _left.RowStyles.Add(new RowStyle(SizeType.Absolute, CardHeight(3)));
            _left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _left.Controls.Add(_positionsCard, 0, 0);
            _left.Controls.Add(_waterCard, 0, 1);
            var left = _left;

            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _inputsWidth));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.Controls.Add(_info, 0, 0); _root.SetColumnSpan(_info, 2);
            _root.Controls.Add(_summary, 0, 1); _root.SetColumnSpan(_summary, 2);
            _root.Controls.Add(left, 0, 2);
            _root.Controls.Add(_tabs, 1, 2);
            Controls.Add(_root);

            Size = new Size(1100, 600);
            ResumeLayout(false);

            WireInputs();
            SyncFromModel();
            _model.Edited += (s, e) => OnModelEdited();
            _rbSide.CheckedChanged += (s, e) => { if (_rbSide.Checked) DrawSection(); };
            _rbTop.CheckedChanged += (s, e) => { if (_rbTop.Checked) DrawSection(); };
            _gridReflections.SelectionChanged += (s, e) => { if (!_suppress) DrawSection(); };
            Recompute();
            ApplyVisibility();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar ve çalışma anı
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Geometri, su ya da plan değişti ve yeniden hesaplandı.</summary>
        [Category("Havuz / Konum")]
        public event EventHandler? GeometryChanged;

        [Category("Havuz / Konum")]
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        /// <summary>Hesap modeli (C:\Repos TankGeometryViewModel'in UI'sız karşılığı).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TankGeometryModel Model => _model;

        [Browsable(false)] public bool GeometryValid => _model.GeometryValid;
        [Browsable(false)] public double TxRxDistanceM => _model.TxRxDistanceM;
        [Browsable(false)] public double EchoFreeTimeSec => _model.EchoFree?.EchoFreeTimeSec ?? double.NaN;
        [Browsable(false)] public double MeanDepthM => _model.MeanDepthM;
        [Browsable(false)] public TankGeometry BuildTank() => _model.BuildTank();
        [Browsable(false)] public WaterConditions BuildWater() => _model.BuildWater();

        /// <summary>Signal Editor planı (zamanlama değerlendirmesi için). PW/PRI saniye.</summary>
        public void SetPlan(IEnumerable<EfzSegmentInput>? segments)
        {
            _segments = segments?.ToList() ?? (IReadOnlyList<EfzSegmentInput>)Array.Empty<EfzSegmentInput>();
            Recompute();
        }

        /// <summary>Kalıcı durumu yükler. Tekrar çağrılması zararsızdır.</summary>
        public void Start()
        {
            if (IsDesignTime || _initialized) return;
            _initialized = true;
            if (PersistState)
            {
                var s = LoadSettings();
                if (s != null) { _model.LoadFrom(s); SyncFromModel(); }
            }
            Recompute();
            Log(LogLevel.Info, _model.GeometryValid ? _model.GeometryText : "Geometri geçersiz: " + _model.GeometryText);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Tasarımcı
        // ═══════════════════════════════════════════════════════════════════

        [Category("Görünüm"), DefaultValue(""), Description("'Kesit' sekmesinin görünen adı (boş = Kesit).")]
        public string SectionTabTitle { get => _sectionTitle; set { _sectionTitle = value?.Trim() ?? ""; _pageSection.Text = _sectionTitle.Length > 0 ? _sectionTitle : "Kesit"; } }

        [Category("Görünüm"), DefaultValue(""), Description("'Zamanlama' sekmesinin görünen adı (boş = Zamanlama).")]
        public string TimingTabTitle { get => _timingTitle; set { _timingTitle = value?.Trim() ?? ""; _pageTiming.Text = _timingTitle.Length > 0 ? _timingTitle : "Zamanlama"; } }

        [Category("Görünüm"), DefaultValue(""), Description("'Yansımalar' sekmesinin görünen adı (boş = Yansımalar).")]
        public string ReflectionsTabTitle { get => _reflTitle; set { _reflTitle = value?.Trim() ?? ""; _pageReflections.Text = _reflTitle.Length > 0 ? _reflTitle : "Yansımalar"; } }

        private string _sectionTitle = "", _timingTitle = "", _reflTitle = "";

        [Category("Davranış"), DefaultValue(true), Description("Geometri %AppData%\\AcousticMeasurements.Production altında saklansın.")]
        public bool PersistState { get; set; } = true;

        [Category("Davranış"), DefaultValue("default"), Description("Kalıcı durum anahtarı.")]
        public string StateKey { get; set; } = "default";

        private const string DefaultTxLabel = "TX · projektör (m)", DefaultRxLabel = "RX · hidrofon (m)";

        /// <summary>
        /// true: etiketleri üst kontrol (ör. ReferenceCalibrationMeasurementControl, ölçüm türüne göre) yazar;
        /// tasarımcı bu durumda etiketleri forma kaydetmez.
        /// </summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool LabelsManagedExternally { get; set; }

        private bool ShouldSerializeTxPositionLabel() => !LabelsManagedExternally && TxPositionLabel != DefaultTxLabel;
        private void ResetTxPositionLabel() => TxPositionLabel = DefaultTxLabel;
        private bool ShouldSerializeRxPositionLabel() => !LabelsManagedExternally && RxPositionLabel != DefaultRxLabel;
        private void ResetRxPositionLabel() => RxPositionLabel = DefaultRxLabel;

        [Category("Havuz / Konum"), Description("TX satır etiketi (ölçüm türüne göre).")]
        public string TxPositionLabel
        {
            get => _model.TxPositionLabel;
            set { _model.TxPositionLabel = value ?? ""; _txLabel.Text = _model.TxPositionLabel; }
        }

        [Category("Havuz / Konum"), Description("RX satır etiketi (ölçüm türüne göre).")]
        public string RxPositionLabel
        {
            get => _model.RxPositionLabel;
            set { _model.RxPositionLabel = value ?? ""; _rxLabel.Text = _model.RxPositionLabel; }
        }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("Koordinat açıklaması.")]
        public bool ShowInfo { get => _showInfo; set { _showInfo = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("KONUMLAR (m) kartı.")]
        public bool ShowPositions { get => _showPositions; set { _showPositions = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("ORİJİN + SU kartı.")]
        public bool ShowWater { get => _showWater; set { _showWater = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("Özet satırı (mesafe, gecikme, yankısız süre, pulse durumu).")]
        public bool ShowSummary { get => _showSummary; set { _showSummary = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("Kesit (yan / üst görünüş) sekmesi.")]
        public bool ShowSection { get => _showSection; set { _showSection = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("Zamanlama sekmesi (pulse grupları).")]
        public bool ShowTiming { get => _showTiming; set { _showTiming = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(true), Description("Yansımalar sekmesi (6 yüzey).")]
        public bool ShowReflections { get => _showReflections; set { _showReflections = value; ApplyVisibility(); } }

        [Category("Görünüm – Havuz / Konum"), DefaultValue(430), Description("Giriş kolonunun genişliği (piksel).")]
        public int InputsPanelWidth { get => _inputsWidth; set { _inputsWidth = Math.Max(250, value); ApplyVisibility(); } }

        // ═══════════════════════════════════════════════════════════════════
        //  Yaşam döngüsü
        // ═══════════════════════════════════════════════════════════════════

        private bool IsDesignTime =>
            DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime || (Site?.DesignMode ?? false);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Start();
        }

        private void OnModelEdited()
        {
            Recompute();
            if (_initialized && PersistState && !IsDesignTime) SaveSettings();
        }

        private void Recompute()
        {
            _model.Recompute(_segments);
            RefreshUi();
            GeometryChanged?.Invoke(this, EventArgs.Empty);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Girişler
        // ═══════════════════════════════════════════════════════════════════

        private void WireInputs()
        {
            Bind(_tbL, v => _model.TankLengthM = v, positive: true);
            Bind(_tbD, v => _model.TankDepthM = v, positive: true);
            Bind(_tbW, v => _model.TankWidthM = v, positive: true);
            Bind(_tbTxX, v => _model.TxX = v); Bind(_tbTxY, v => _model.TxY = v); Bind(_tbTxZ, v => _model.TxZ = v);
            Bind(_tbRxX, v => _model.RxX = v); Bind(_tbRxY, v => _model.RxY = v); Bind(_tbRxZ, v => _model.RxZ = v);
            Bind(_tbC, v => _model.SoundSpeedMps = v, positive: true);
            Bind(_tbT, v => _model.TemperatureC = v);
            Bind(_tbS, v => _model.SalinityPpt = v);
            Bind(_tbPh, v => _model.Ph = v);
            _cbOrigin.SelectedIndexChanged += (s, e) =>
            {
                if (_suppress || !(_cbOrigin.SelectedItem is TankOriginCorner oc)) return;
                _model.OriginCorner = oc;
            };
        }

        private void Bind(TextBox tb, Action<double> apply, bool positive = false)
        {
            void Commit()
            {
                if (_suppress) return;
                if (double.TryParse(tb.Text.Trim(), NumberStyles.Float, Ci, out double v) &&
                    !double.IsNaN(v) && !double.IsInfinity(v) && (!positive || v > 0.0))
                {
                    _err.SetError(tb, string.Empty);
                    apply(v);
                }
                else _err.SetError(tb, positive ? "Pozitif bir sayı girin." : "Geçerli bir sayı girin.");
            }
            tb.Leave += (s, e) => Commit();
            tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); } };
        }

        private void SyncFromModel()
        {
            _suppress = true;
            try
            {
                Set(_tbL, _model.TankLengthM); Set(_tbD, _model.TankDepthM); Set(_tbW, _model.TankWidthM);
                Set(_tbTxX, _model.TxX); Set(_tbTxY, _model.TxY); Set(_tbTxZ, _model.TxZ);
                Set(_tbRxX, _model.RxX); Set(_tbRxY, _model.RxY); Set(_tbRxZ, _model.RxZ);
                Set(_tbC, _model.SoundSpeedMps); Set(_tbT, _model.TemperatureC); Set(_tbS, _model.SalinityPpt); Set(_tbPh, _model.Ph);
                _cbOrigin.SelectedItem = _model.OriginCorner;
            }
            finally { _suppress = false; }
        }

        private static void Set(TextBox tb, double v) => tb.Text = v.ToString("G", Ci);

        // ═══════════════════════════════════════════════════════════════════
        //  Sunum
        // ═══════════════════════════════════════════════════════════════════

        private static readonly Color OkColor = Color.FromArgb(46, 125, 50);
        private static readonly Color WarnColor = Color.FromArgb(180, 100, 0);
        private static readonly Color ErrColor = Color.FromArgb(198, 40, 40);

        private void RefreshUi()
        {
            var m = _model;
            _summary.Text = m.GeometryValid ? m.GeometryText + Environment.NewLine + m.SummaryText : "Geçersiz: " + m.GeometryText;
            _summary.ForeColor = !m.GeometryValid || m.WorstStatus == EfzStatus.Error ? ErrColor
                               : m.WorstStatus == EfzStatus.Warning || !m.ReadinessReady ? WarnColor : OkColor;

            _suppress = true;
            try
            {
                _gridTiming.Rows.Clear();
                foreach (var g in m.TimingGroups)
                {
                    int i = _gridTiming.Rows.Add(g.StatusText, g.Label, g.Detail);
                    _gridTiming.Rows[i].Cells[0].Style.ForeColor = g.Status == EfzStatus.Ok ? OkColor : g.Status == EfzStatus.Warning ? WarnColor : ErrColor;
                }
                if (m.TimingGroups.Count == 0)
                    _gridTiming.Rows.Add("", m.EchoFree == null ? "Geometri geçersiz." : "Plan yok (Signal Editor ▸ Üret).", "");

                string? keep = SelectedSurface();
                _gridReflections.Rows.Clear();
                var efz = m.EchoFree;
                if (efz?.AllReflections != null)
                    foreach (var r in efz.AllReflections)
                    {
                        int i = _gridReflections.Rows.Add(
                            r.Surface,
                            (r.PathLengthMeters * 100).ToString("F1", Ci) + " cm",
                            (r.DelaySeconds * 1e6).ToString("F1", Ci) + " µs",
                            (r.ExtraDelaySeconds * 1e6).ToString("F1", Ci) + " µs",
                            ReferenceEquals(r, efz.FirstReflection) ? "← ilk" : "");
                        _gridReflections.Rows[i].Tag = r;
                    }
                _gridReflections.ClearSelection();
                foreach (DataGridViewRow row in _gridReflections.Rows)
                    if ((row.Tag as ReflectionPath)?.Surface == keep || (keep == null && ReferenceEquals(row.Tag, efz?.FirstReflection)))
                    { row.Selected = true; break; }
            }
            finally { _suppress = false; }
            DrawSection();
        }

        private string? SelectedSurface() =>
            _gridReflections.SelectedRows.Count > 0 ? (_gridReflections.SelectedRows[0].Tag as ReflectionPath)?.Surface : null;

        /// <summary>Kesit: tank, TX/RX, direkt yol ve seçili yansıma yolu. Derinlik aşağı doğru (eksen etiketi mutlak değer).</summary>
        private void DrawSection()
        {
            if (IsDesignTime) return;
            var plot = _plot.Plot;
            plot.Clear();
            var tank = _model.BuildTank();
            bool side = _rbSide.Checked;
            // Yan: (X, −Y) · Üst: (X, Z)
            double V(Point3D p) => side ? -p.Y : p.Z;
            double vMax = side ? 0 : tank.Width, vMin = side ? -tank.Depth : 0;

            var border = plot.Add.Scatter(new[] { 0, tank.Length, tank.Length, 0, 0 }, new[] { vMin, vMin, vMax, vMax, vMin });
            border.Color = ScottPlot.Colors.Gray; border.MarkerSize = 0; border.LineWidth = 2; border.LegendText = "Tank";

            var path = SelectedReflectionPath() ?? _model.EchoFree?.FirstReflection;
            if (_model.GeometryValid && path != null)
            {
                if (TankGeometryModel.ReflectionPoint(tank, path) is Point3D p)   // Point3D bir struct
                {
                    var refl = plot.Add.Scatter(new[] { tank.TxPosition.X, p.X, tank.RxPosition.X }, new[] { V(tank.TxPosition), V(p), V(tank.RxPosition) });
                    refl.Color = ScottPlot.Colors.Orange; refl.MarkerSize = 0; refl.LineWidth = 1.5f;
                    refl.LegendText = $"Yansıma: {path.Surface} (+{path.ExtraDelaySeconds * 1e6:F0} µs)";
                }
            }
            var direct = plot.Add.Scatter(new[] { tank.TxPosition.X, tank.RxPosition.X }, new[] { V(tank.TxPosition), V(tank.RxPosition) });
            direct.Color = ScottPlot.Colors.Green; direct.MarkerSize = 0; direct.LineWidth = 2;
            direct.LegendText = $"Direkt {_model.TxRxDistanceM.ToString("F3", Ci)} m";

            var tx = plot.Add.Scatter(new[] { tank.TxPosition.X }, new[] { V(tank.TxPosition) });
            tx.Color = ScottPlot.Colors.Red; tx.LineWidth = 0; tx.MarkerSize = 11; tx.LegendText = "TX";
            var rx = plot.Add.Scatter(new[] { tank.RxPosition.X }, new[] { V(tank.RxPosition) });
            rx.Color = ScottPlot.Colors.Blue; rx.LineWidth = 0; rx.MarkerSize = 11; rx.LegendText = "RX";

            plot.Axes.Bottom.Label.Text = "X / boy (m)";
            plot.Axes.Left.Label.Text = side ? "Y / derinlik (m) ↓" : "Z / en (m)";
            plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic
            {
                LabelFormatter = v => Math.Abs(v).ToString("0.##", Ci)
            };
            plot.ShowLegend();
            plot.Axes.AutoScale();
            _plot.Refresh();
        }

        private ReflectionPath? SelectedReflectionPath() =>
            _gridReflections.SelectedRows.Count > 0 ? _gridReflections.SelectedRows[0].Tag as ReflectionPath : null;

        private void ApplyVisibility()
        {
            _info.Visible = _showInfo;
            _summary.Visible = _showSummary;
            _positionsCard.Visible = _showPositions;
            _waterCard.Visible = _showWater;
            _left.RowStyles[0] = new RowStyle(SizeType.Absolute, _showPositions ? CardHeight(4) : 0);
            _left.RowStyles[1] = new RowStyle(SizeType.Absolute, _showWater ? CardHeight(3) : 0);
            bool left = _showPositions || _showWater;
            _root.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, left ? _inputsWidth : 0);

            var wanted = new List<TabPage>();
            if (_showSection) wanted.Add(_pageSection);
            if (_showTiming) wanted.Add(_pageTiming);
            if (_showReflections) wanted.Add(_pageReflections);
            if (!_tabs.TabPages.Cast<TabPage>().SequenceEqual(wanted))
            {
                _tabs.TabPages.Clear();
                _tabs.TabPages.AddRange(wanted.ToArray());
            }
            _tabs.Visible = wanted.Count > 0;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kalıcılık
        // ═══════════════════════════════════════════════════════════════════

        private string StatePath
        {
            get
            {
                string safe = string.IsNullOrWhiteSpace(StateKey) ? "default" : StateKey.Trim();
                foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "AcousticMeasurements.Production", $"PoolGeometry.{safe}.json");
            }
        }

        private TankGeometrySettings? LoadSettings()
        {
            try
            {
                if (File.Exists(StatePath))
                    return JsonSerializer.Deserialize<TankGeometrySettings>(File.ReadAllText(StatePath));
            }
            catch (Exception ex) { Log(LogLevel.Warning, "Havuz geometrisi okunamadı: " + ex.Message); }
            return null;
        }

        private void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
                File.WriteAllText(StatePath, JsonSerializer.Serialize(_model.ToSettings(), new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void Log(LogLevel level, string message) =>
            LogMessage?.Invoke(this, new LogMessageEventArgs(new LogEntry(level, LogSource, message)));

        // ═══════════════════════════════════════════════════════════════════
        //  Yerleşim yardımcıları
        // ═══════════════════════════════════════════════════════════════════

        private static GroupBox Card(string title, Control content)
        {
            var g = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 4) };
            content.Dock = DockStyle.Fill;
            g.Controls.Add(content);
            return g;
        }

        /// <summary>Kart yüksekliği: başlık + satırlar + kenar boşlukları.</summary>
        private int CardHeight(int rows) => rows * GridRowHeight + Font.Height + 22;

        private static TableLayoutPanel FixedGrid(int columns, int rows)
        {
            var g = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows };
            for (int i = 0; i < rows; i++) g.RowStyles.Add(new RowStyle(SizeType.Absolute, GridRowHeight));
            return g;
        }

        private static void AddHeader(TableLayoutPanel grid, string text, int col) =>
            grid.Controls.Add(new Label { Text = text, AutoSize = true, ForeColor = SystemColors.GrayText, Anchor = AnchorStyles.Left }, col, 0);

        private static Label AddRowLabel(TableLayoutPanel grid, string text, int row)
        {
            var l = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3) };
            grid.Controls.Add(l, 0, row);
            return l;
        }

        private static void AddCell(TableLayoutPanel grid, string text, int col, int row) =>
            grid.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3) }, col, row);

        private static TextBox Num(TableLayoutPanel grid, int col, int row)
        {
            var tb = new TextBox { Dock = DockStyle.Fill, TextAlign = HorizontalAlignment.Right };
            grid.Controls.Add(tb, col, row);
            return tb;
        }

        private static DataGridView Grid(params (string Header, int Width)[] cols)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false, BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.None
            };
            foreach (var (h, w) in cols) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, Width = w, SortMode = DataGridViewColumnSortMode.NotSortable });
            g.Columns[g.Columns.Count - 1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            return g;
        }
    }
}
