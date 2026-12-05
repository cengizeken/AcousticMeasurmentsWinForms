using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.SignalChain.Propagation;
using AcousticMeasurements.Ui.RvsTxCalc.Calculation;
using AcousticMeasurements.Ui.RvsTxCalc.ViewModels;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;
using AcousticMeasurements.WinForms.RvsTxVp.Logic;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.RvsTxVp
{
    /// <summary>
    /// RVS için TX Vp Hesaplaması — Toolbox'tan sürükle-bırak WinForms kontrolü.
    /// C:\Repos Ui.RvsTxCalc (Avalonia) ile aynı davranış: zincir parametreleri, kalibrasyon durumu,
    /// özet rozeti, uyarı şeridi, Calculated Tx(f) grafiği, sonuç tablosu, seçili satırın tam hesaplama izi,
    /// metin rapor. Kalibrasyon <see cref="Context"/>'ten (MeasurementCalibrationContext) CANLI okunur;
    /// <see cref="Provider"/> Signal Editor'e enjekte edilir. Her bölge Properties penceresinden gizlenebilir.
    /// </summary>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(Calculated))]
    [Description("RVS için TX Vp hesaplaması (SignalChain motoru): grafik, sonuç tablosu, hesaplama izi, metin rapor.")]
    public class RvsTxVpControl : UserControl
    {
        private const string LogSource = "RVS Tx Vp";
        private static readonly CultureInfo Ci = CultureInfo.CurrentCulture;

        private static readonly Color BadgeOk = Color.FromArgb(0x16, 0xA3, 0x4A);
        private static readonly Color BadgeWarn = Color.FromArgb(0xD9, 0x77, 0x06);
        private static readonly Color BadgeError = Color.FromArgb(0xDC, 0x26, 0x26);
        private static readonly Color RowWarn = Color.FromArgb(0xFE, 0xF9, 0xC3);
        private static readonly Color RowError = Color.FromArgb(0xFE, 0xE2, 0xE2);
        private static readonly Color SectionColor = Color.FromArgb(0x02, 0x84, 0xC7);
        private static readonly Color Subtle = Color.FromArgb(0x64, 0x74, 0x8B);

        private MeasurementCalibrationContext _context = new MeasurementCalibrationContext();
        private readonly RvsTxCalculator _calc;
        private bool _initialized;
        private bool _suppress;
        private string _lastLoggedSummary = string.Empty;

        // Kök
        private readonly TableLayoutPanel _root;
        private readonly Panel _settingsHost;
        private readonly Button _rail;

        // Sol kartlar
        private readonly Panel _cardSummary, _cardCalibration, _cardChain;
        private readonly Label _badge;
        private readonly Button _btnCalculate;
        private readonly Label _status;
        private readonly Label _calProjector, _calHydrophone, _calPa, _calFilter;
        private readonly TableLayoutPanel _chainGrid;
        private readonly Panel _freqBlock;
        private readonly TextBox _tbVrx, _tbDist, _tbTemp, _tbDepth, _tbDaqOut, _tbDaqIn, _tbPa, _tbFiltIn, _tbFiltOut;
        private readonly ComboBox _cbSpreading, _cbFreqSource;
        private readonly ErrorProvider _err;

        // Sağ
        private readonly TableLayoutPanel _right;
        private readonly Label _warning;
        private readonly FormsPlot _plot;
        private readonly DataGridView _grid;
        private readonly Panel _tracePanel, _reportPanel;
        private readonly CheckBox _traceToggle, _reportToggle;
        private readonly Panel _traceBody, _reportBody;
        private readonly TextBox _traceText, _reportText;

        public RvsTxVpControl()
        {
            _calc = new RvsTxCalculator(_context);
            _err = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

            // ── Sol: özet kartı ─────────────────────────────────────────────
            _badge = new Label
            {
                AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White, BackColor = BadgeError, Height = 34, Text = "HAZIR DEĞİL"
            };
            _badge.Font = new Font(_badge.Font, FontStyle.Bold);
            _btnCalculate = new Button { Text = "Hesapla", Dock = DockStyle.Fill, Height = 34 };
            var summaryRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 38, ColumnCount = 2 };
            summaryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
            summaryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            summaryRow.Controls.Add(_badge, 0, 0);
            summaryRow.Controls.Add(_btnCalculate, 1, 0);
            _status = WrapLabel(Subtle);
            _cardSummary = Card(summaryRow, _status);

            // ── Sol: kalibrasyon kartı ──────────────────────────────────────
            _calProjector = WrapLabel(SystemColors.ControlText);
            _calHydrophone = WrapLabel(SystemColors.ControlText);
            _calPa = WrapLabel(SystemColors.ControlText);
            _calFilter = WrapLabel(SystemColors.ControlText);
            var calNote = WrapLabel(Subtle);
            calNote.Text = "Seçimler Kalibrasyon Arama kontrolünden (aynı MeasurementCalibrationContext) yapılır. " +
                           "Projektör + Hidrofon + PA zorunlu; Filtre/Ön Yükselteç boşsa sabit 20 dB kabul edilir (diğer ekranlarla aynı).";
            _cardCalibration = Card(Section("KALİBRASYON"), _calProjector, _calHydrophone, _calPa, _calFilter, calNote);

            // ── Sol: zincir parametreleri ───────────────────────────────────
            _chainGrid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            _chainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            _chainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            _tbVrx = AddField("Hedef Vrx (Vp)");
            _tbDist = AddField("TX–RX mesafesi (m)");
            _tbTemp = AddField("Su sıcaklığı (°C)");
            _tbDepth = AddField("Ortalama derinlik (m)");
            _cbSpreading = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _cbSpreading.Items.AddRange(new object[] { "Küresel (20·log r)", "Silindirik (10·log r)" });
            AddRow("Yayılım tipi", _cbSpreading);
            _tbDaqOut = AddField("DAQ çıkış max (Vp)");
            _tbDaqIn = AddField("DAQ giriş max (Vp)");
            _tbPa = AddField("PA max çıkış (Vp)");
            _tbFiltIn = AddField("Filtre giriş klip (Vp, boş=∞)", "∞");
            _tbFiltOut = AddField("Filtre çıkış klip (Vp, boş=∞)", "∞");

            _cbFreqSource = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
            _cbFreqSource.Items.AddRange(new object[] { "Sinyal planı segmentleri", "Ortak bant taraması (önizleme)" });
            var freqNote = WrapLabel(Subtle);
            freqNote.Text = "Segmentler: Signal Editor'deki pulse planının taşıyıcı frekansları. Her segmentin Calculated Tx(Vp)'si ayrıca otomatik türetilir.";
            var freqLabel = new Label { Text = "Frekans kaynağı", AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 8, 0, 2) };
            _freqBlock = new Panel { Dock = DockStyle.Top, AutoSize = true };
            _freqBlock.Controls.Add(freqNote);
            _freqBlock.Controls.Add(_cbFreqSource);
            _freqBlock.Controls.Add(freqLabel);

            _cardChain = Card(Section("ZİNCİR PARAMETRELERİ"), _chainGrid, _freqBlock);

            // Sol panel (kaydırılabilir)
            _settingsHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(4) };
            _settingsHost.Controls.Add(_cardChain);
            _settingsHost.Controls.Add(_cardCalibration);
            _settingsHost.Controls.Add(_cardSummary);

            _rail = new Button { Text = "◀", Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Margin = new Padding(0) };
            _rail.FlatAppearance.BorderSize = 0;

            // ── Sağ ─────────────────────────────────────────────────────────
            _warning = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, BackColor = BadgeWarn, ForeColor = Color.White,
                Padding = new Padding(8, 6, 8, 6), Margin = new Padding(0, 0, 0, 6), Visible = false
            };
            _plot = new FormsPlot { Dock = DockStyle.Fill };
            _grid = NewGrid();
            AddGridColumns();

            _traceText = MonoBox();
            var copy = new Button { Text = "Panoya kopyala", AutoSize = true, Dock = DockStyle.Top };
            copy.Click += (s, e) => { try { if (!string.IsNullOrEmpty(_traceText.Text)) Clipboard.SetText(_traceText.Text); } catch { } };
            _traceBody = new Panel { Dock = DockStyle.Fill, Visible = false };
            _traceBody.Controls.Add(_traceText);
            _traceBody.Controls.Add(copy);
            _traceToggle = ExpanderHeader();
            _tracePanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
            _tracePanel.Controls.Add(_traceBody);
            _tracePanel.Controls.Add(_traceToggle);

            _reportText = MonoBox();
            _reportBody = new Panel { Dock = DockStyle.Fill, Visible = false };
            _reportBody.Controls.Add(_reportText);
            _reportToggle = ExpanderHeader();
            _reportPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
            _reportPanel.Controls.Add(_reportBody);
            _reportPanel.Controls.Add(_reportToggle);

            _right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0), Padding = new Padding(4) };
            _right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++) _right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _right.Controls.Add(_warning, 0, 0);
            _right.Controls.Add(_plot, 0, 1);
            _right.Controls.Add(_grid, 0, 2);
            _right.Controls.Add(_tracePanel, 0, 3);
            _right.Controls.Add(_reportPanel, 0, 4);

            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 18));
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.Controls.Add(_settingsHost, 0, 0);
            _root.Controls.Add(_rail, 1, 0);
            _root.Controls.Add(_right, 2, 0);
            Controls.Add(_root);
            Size = new Size(1100, 760);

            WireEvents();
            LoadFieldsFromCalculator();
            ApplyVisibility();
            RefreshAll();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar (dışa açık)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Hesap yenilendi (zincir/kalibrasyon/plan/girdi değişimi veya Hesapla).</summary>
        [Category("RVS Tx Vp")]
        public event EventHandler<RvsTxCalculatedEventArgs>? Calculated;

        /// <summary>Calculated Tx sağlayıcısı değişti → Signal Editor segmentleri yeniden hesaplatmalı.</summary>
        [Category("RVS Tx Vp")]
        public event EventHandler? ProviderChanged;

        /// <summary>Özet / uyarı / eksik bilgileri (log'a yazılabilir).</summary>
        [Category("RVS Tx Vp")]
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        // ═══════════════════════════════════════════════════════════════════
        //  Çalışma anı
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Aktif kalibrasyon bağlamı. Kalibrasyon Arama kontrolüyle paylaşmak için onun Context'ini verin.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementCalibrationContext Context
        {
            get => _context;
            set
            {
                _context = value ?? throw new ArgumentNullException(nameof(value));
                _calc.Calibration = value;
            }
        }

        /// <summary>Signal Editor'ün sinyal planı (frekans kaynağı "Sinyal planı segmentleri" için).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SignalPlanContext? SignalPlan
        {
            get => _calc.SignalPlan;
            set => _calc.SignalPlan = value;
        }

        /// <summary>Signal Editor'e enjekte edilecek kararlı Calculated Tx sağlayıcısı.</summary>
        [Browsable(false)]
        public EngineCalculatedTxProvider Provider => _calc.Provider;

        /// <summary>UI'sız hesaplayıcı (gelişmiş kullanım: ham VtxResult'lar, son zincir).</summary>
        [Browsable(false)]
        public RvsTxCalculator Calculator => _calc;

        [Browsable(false)]
        public bool IsReady => _calc.IsReady;

        // ── Havuz / Konum bağlantısı: mesafe, su sıcaklığı ve ortalama derinlik geometriden gelir ──

        private readonly ToolTip _geomTip = new ToolTip();
        private bool _geometryLocked;

        /// <summary>Mesafe / sıcaklık / derinlik Havuz / Konum'dan mı geliyor (alanlar salt-okunur).</summary>
        [Browsable(false)]
        public bool GeometryFromPool => _geometryLocked;

        /// <summary>
        /// Havuz geometrisinden gelen değerleri uygular ve üç alanı kilitler (elle değiştirilemez).
        /// Değer değişmediyse yeniden hesaplamaz.
        /// </summary>
        public void ApplyGeometry(double distanceM, double temperatureC, double meanDepthM, string source = "Havuz / Konum")
        {
            if (!(distanceM > 0) || double.IsNaN(temperatureC) || double.IsNaN(meanDepthM)) { ReleaseGeometry(); return; }
            bool changed = !_calc.DistanceM.Equals(distanceM) || !_calc.TemperatureC.Equals(temperatureC) || !_calc.DepthM.Equals(meanDepthM);
            if (changed)
                _calc.Batch(c => { c.DistanceM = distanceM; c.TemperatureC = temperatureC; c.DepthM = meanDepthM; });
            SetGeometryLock(true, source);
            if (changed) LoadFieldsFromCalculator();
        }

        /// <summary>Kilidi kaldırır (geometri geçersiz / bağlantı yok): alanlar yeniden elle girilebilir.</summary>
        public void ReleaseGeometry() => SetGeometryLock(false, null);

        private void SetGeometryLock(bool locked, string? source)
        {
            if (_tbDist == null) return;
            _geometryLocked = locked;
            foreach (var tb in new[] { _tbDist, _tbTemp, _tbDepth })
            {
                tb.ReadOnly = locked;
                tb.BackColor = locked ? Color.FromArgb(232, 240, 254) : SystemColors.Window;
                _geomTip.SetToolTip(tb, locked ? $"{source}'dan (havuz geometrisi ve su). Değiştirmek için o sekmeyi kullanın." : string.Empty);
            }
        }

        [Browsable(false)]
        public System.Collections.Generic.IReadOnlyList<RvsTxResultRow> Results => _calc.Results;

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ILogSink LogSink { get; set; } = NullLogSink.Instance;

        /// <summary>"Hesapla" ile aynı.</summary>
        public void Recalculate() => _calc.Calculate();

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Zincir Parametreleri (ilk değerler; kalıcı durum varsa o kullanılır)
        // ═══════════════════════════════════════════════════════════════════

        [Category("Zincir Parametreleri"), DefaultValue(1.5), Description("Hedef Vrx (Vp).")]
        public double TargetVrxVp { get => _calc.TargetVrxVp; set { _calc.TargetVrxVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(1.0), Description("TX–RX mesafesi (m).")]
        public double DistanceM { get => _calc.DistanceM; set { _calc.DistanceM = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(20.0), Description("Su sıcaklığı (°C).")]
        public double TemperatureC { get => _calc.TemperatureC; set { _calc.TemperatureC = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(1.0), Description("Ortalama derinlik (m).")]
        public double DepthM { get => _calc.DepthM; set { _calc.DepthM = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(SpreadingType.Spherical), Description("Yayılım tipi.")]
        public SpreadingType Spreading { get => _calc.Spreading; set { _calc.Spreading = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(2.0), Description("DAQ çıkış max (Vp).")]
        public double DaqOutVp { get => _calc.DaqOutVp; set { _calc.DaqOutVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(10.0), Description("DAQ giriş max (Vp).")]
        public double DaqInVp { get => _calc.DaqInVp; set { _calc.DaqInVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(200.0), Description("PA max çıkış (Vp).")]
        public double PaMaxOutVp { get => _calc.PaMaxOutVp; set { _calc.PaMaxOutVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(double.PositiveInfinity), Description("Filtre giriş klip (Vp); ∞ = sınırsız.")]
        public double FilterMaxInVp { get => _calc.FilterMaxInVp; set { _calc.FilterMaxInVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(double.PositiveInfinity), Description("Filtre çıkış klip (Vp); ∞ = sınırsız.")]
        public double FilterMaxOutVp { get => _calc.FilterMaxOutVp; set { _calc.FilterMaxOutVp = value; LoadFieldsFromCalculator(); } }

        [Category("Zincir Parametreleri"), DefaultValue(RvsTxFrequencySource.SignalPlanSegments), Description("Hesaplanacak frekansların kaynağı.")]
        public RvsTxFrequencySource FrequencySource { get => _calc.FrequencySource; set { _calc.FrequencySource = value; LoadFieldsFromCalculator(); } }

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Davranış
        // ═══════════════════════════════════════════════════════════════════

        [Category("Davranış"), DefaultValue(true), Description("Zincir parametreleri kalıcı olsun (%AppData%\\AcousticMeasurements.Production).")]
        public bool PersistState { get; set; } = true;

        [Category("Davranış"), DefaultValue("default"), Description("Kalıcı durum dosyasının anahtarı.")]
        public string StateKey { get; set; } = "default";

        [Category("Davranış"), DefaultValue(true), Description("Kontrol yüklenince hesapla.")]
        public bool AutoCalculateOnLoad { get; set; } = true;

        [Category("Davranış"), DefaultValue(true), Description("Sol ayar panelini gizle/göster rayı (◀ / ▶) kullanılabilsin.")]
        public bool AllowSettingsCollapse { get => _allowCollapse; set { _allowCollapse = value; ApplyVisibility(); } }
        private bool _allowCollapse = true;

        [Category("Davranış"), DefaultValue(380), Description("Sol ayar panelinin genişliği (px).")]
        public int SettingsPanelWidth { get => _settingsWidth; set { _settingsWidth = Math.Max(220, value); ApplyVisibility(); } }
        private int _settingsWidth = 380;

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Görünüm – RVS Tx Vp (göster / gizle)
        // ═══════════════════════════════════════════════════════════════════

        private bool _showSettings = true, _settingsCollapsed, _showSummary = true, _showCal = true, _showChain = true,
                     _showFreq = true, _showWarning = true, _showChart = true, _showGrid = true, _showTrace = true,
                     _showReport = true, _traceExpanded, _reportExpanded;
        private int _chartPercent = 40;

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Sol ayar paneli (özet, kalibrasyon, zincir parametreleri).")]
        public bool ShowSettingsPanel { get => _showSettings; set { _showSettings = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(false), Description("Sol panel daraltılmış başlasın.")]
        public bool SettingsCollapsed { get => _settingsCollapsed; set { _settingsCollapsed = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Özet rozeti + Hesapla + durum kartı.")]
        public bool ShowSummaryCard { get => _showSummary; set { _showSummary = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Kalibrasyon durum kartı.")]
        public bool ShowCalibrationCard { get => _showCal; set { _showCal = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Zincir parametreleri kartı.")]
        public bool ShowChainParameters { get => _showChain; set { _showChain = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Frekans kaynağı seçimi.")]
        public bool ShowFrequencySource { get => _showFreq; set { _showFreq = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Turuncu uyarı şeridi (\"1 frekansta marjin 6 dB altında.\").")]
        public bool ShowWarningBanner { get => _showWarning; set { _showWarning = value; ApplyVisibility(); RefreshResults(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Calculated Tx grafiği.")]
        public bool ShowChart { get => _showChart; set { _showChart = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(40), Description("Grafik ile sonuç tablosu arasında grafiğin yüzdesi (10–90).")]
        public int ChartPercent { get => _chartPercent; set { _chartPercent = Math.Max(10, Math.Min(90, value)); ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Sonuç (Calculated Tx) tablosu.")]
        public bool ShowResultsGrid { get => _showGrid; set { _showGrid = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Seçili satırın tam hesaplama izi.")]
        public bool ShowCalculationTrace { get => _showTrace; set { _showTrace = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(false), Description("Hesaplama izi açık başlasın.")]
        public bool TraceExpanded { get => _traceExpanded; set { _traceExpanded = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(true), Description("Metin rapor (özet).")]
        public bool ShowTextReport { get => _showReport; set { _showReport = value; ApplyVisibility(); } }

        [Category("Görünüm – RVS Tx Vp"), DefaultValue(false), Description("Metin rapor açık başlasın.")]
        public bool ReportExpanded { get => _reportExpanded; set { _reportExpanded = value; ApplyVisibility(); } }

        private void ApplyVisibility()
        {
            if (_root == null) return;
            bool settingsVisible = _showSettings && !_settingsCollapsed;
            _settingsHost.Visible = settingsVisible;
            _rail.Visible = _showSettings && _allowCollapse;
            _rail.Text = settingsVisible ? "◀" : "▶";

            _root.SuspendLayout();
            _root.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, settingsVisible ? _settingsWidth : 0);
            _root.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, _showSettings && _allowCollapse ? 18 : 0);
            _root.ResumeLayout(true);

            _cardSummary.Visible = _showSummary;
            _cardCalibration.Visible = _showCal;
            _cardChain.Visible = _showChain;
            _freqBlock.Visible = _showFreq;

            _plot.Visible = _showChart;
            _grid.Visible = _showGrid;
            _tracePanel.Visible = _showTrace;
            _reportPanel.Visible = _showReport;

            _suppress = true;
            try
            {
                _traceToggle.Checked = _traceExpanded;
                _reportToggle.Checked = _reportExpanded;
            }
            finally { _suppress = false; }
            UpdateExpanders();
        }

        private void UpdateExpanders()
        {
            _traceBody.Visible = _traceToggle.Checked;
            _reportBody.Visible = _reportToggle.Checked;
            _traceToggle.Text = (_traceToggle.Checked ? "▾  " : "▸  ") + _calc.TraceHeader;
            _reportToggle.Text = (_reportToggle.Checked ? "▾  " : "▸  ") + "Metin rapor (özet)";
            UpdateRightRows();
        }

        private void UpdateRightRows()
        {
            // DİKKAT: Control.Visible OKUNMAZ — kontrol henüz gösterilmemiş bir sekmedeyken (veya form açılmadan)
            // false döner ve satırlar 0 yükseklikte kalırdı (gözlem: açılışta yalnız "Metin rapor" görünüyordu).
            int chartPct = _chartPercent;
            bool chart = _showChart, grid = _showGrid;
            bool traceOpen = _showTrace && _traceToggle.Checked;
            bool reportOpen = _showReport && _reportToggle.Checked;

            _right.SuspendLayout();
            _right.RowStyles[0] = new RowStyle(SizeType.AutoSize);
            _right.RowStyles[1] = chart ? new RowStyle(SizeType.Percent, grid ? chartPct : 100) : new RowStyle(SizeType.Absolute, 0);
            _right.RowStyles[2] = grid ? new RowStyle(SizeType.Percent, chart ? 100 - chartPct : 100) : new RowStyle(SizeType.Absolute, 0);
            _right.RowStyles[3] = _showTrace ? new RowStyle(SizeType.Absolute, traceOpen ? 260 : 36) : new RowStyle(SizeType.Absolute, 0);
            _right.RowStyles[4] = _showReport ? new RowStyle(SizeType.Absolute, reportOpen ? 260 : 36) : new RowStyle(SizeType.Absolute, 0);
            // Grafik ve tablo ikisi de gizliyse açık izler kalan alanı doldursun.
            if (!chart && !grid)
            {
                if (traceOpen) _right.RowStyles[3] = new RowStyle(SizeType.Percent, 50);
                if (reportOpen) _right.RowStyles[4] = new RowStyle(SizeType.Percent, 50);
            }
            _right.ResumeLayout(true);
        }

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

        /// <summary>
        /// Kalıcı durumu yükler ve ilk hesabı yapar. Load'da kendiliğinden çağrılır; kontrol henüz görünmeyen bir
        /// sekmedeyse (Load gecikir) host erken çağırabilir. Tekrar çağrılması zararsızdır.
        /// </summary>
        public void Start()
        {
            if (IsDesignTime || _initialized) return;
            _initialized = true;

            if (PersistState)
            {
                var state = RvsTxState.Load(StateKey);
                if (state != null)
                {
                    _calc.Batch(c => state.ApplyTo(c), recompute: false);
                    if (state.SettingsCollapsed.HasValue) _settingsCollapsed = state.SettingsCollapsed.Value && _allowCollapse;
                    if (state.TraceExpanded.HasValue) _traceExpanded = state.TraceExpanded.Value;
                    if (state.ReportExpanded.HasValue) _reportExpanded = state.ReportExpanded.Value;
                    ApplyVisibility();
                }
            }
            LoadFieldsFromCalculator();
            if (AutoCalculateOnLoad) _calc.Calculate();
            else RefreshAll();
        }

        private void SaveState()
        {
            if (!_initialized || !PersistState) return;
            var st = RvsTxState.From(_calc);
            st.SettingsCollapsed = _settingsCollapsed;
            st.TraceExpanded = _traceExpanded;
            st.ReportExpanded = _reportExpanded;
            st.Save(StateKey);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kablolama
        // ═══════════════════════════════════════════════════════════════════

        private void WireEvents()
        {
            _calc.ResultsUpdated += (s, e) => UiInvoke(OnResultsUpdated);
            _calc.TraceUpdated += (s, e) => UiInvoke(RefreshTrace);
            _calc.CalibrationStatusChanged += (s, e) => UiInvoke(RefreshCalibrationStatus);
            _calc.ProviderChanged += (s, e) => ProviderChanged?.Invoke(this, EventArgs.Empty);
            _calc.InputsChanged += (s, e) => SaveState();

            _btnCalculate.Click += (s, e) => { CommitAllFields(); _calc.Calculate(); };
            _rail.Click += (s, e) => { _settingsCollapsed = !_settingsCollapsed; ApplyVisibility(); SaveState(); };

            BindNumber(_tbVrx, v => _calc.TargetVrxVp = v, positive: true);
            BindNumber(_tbDist, v => _calc.DistanceM = v, positive: true);
            BindNumber(_tbTemp, v => _calc.TemperatureC = v, positive: false);
            BindNumber(_tbDepth, v => _calc.DepthM = v, positive: false);
            BindNumber(_tbDaqOut, v => _calc.DaqOutVp = v, positive: true);
            BindNumber(_tbDaqIn, v => _calc.DaqInVp = v, positive: true);
            BindNumber(_tbPa, v => _calc.PaMaxOutVp = v, positive: true);
            BindLimit(_tbFiltIn, v => _calc.FilterMaxInVp = v);
            BindLimit(_tbFiltOut, v => _calc.FilterMaxOutVp = v);

            _cbSpreading.SelectedIndexChanged += (s, e) =>
            {
                if (_suppress) return;
                _calc.Spreading = _cbSpreading.SelectedIndex == 1 ? SpreadingType.Cylindrical : SpreadingType.Spherical;
            };
            _cbFreqSource.SelectedIndexChanged += (s, e) =>
            {
                if (_suppress) return;
                _calc.FrequencySource = _cbFreqSource.SelectedIndex == 1 ? RvsTxFrequencySource.CommonBandSweep : RvsTxFrequencySource.SignalPlanSegments;
            };

            _grid.SelectionChanged += (s, e) =>
            {
                if (_suppress) return;
                _calc.SelectedResultIndex = _grid.CurrentRow?.Index ?? -1;
                Redraw();
            };

            _traceToggle.CheckedChanged += (s, e) => { if (!_suppress) { _traceExpanded = _traceToggle.Checked; SaveState(); } UpdateExpanders(); };
            _reportToggle.CheckedChanged += (s, e) => { if (!_suppress) { _reportExpanded = _reportToggle.Checked; SaveState(); } UpdateExpanders(); };
        }

        private void BindNumber(TextBox tb, Action<double> apply, bool positive)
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
                else
                {
                    _err.SetError(tb, positive ? "Pozitif bir sayı girin." : "Geçerli bir sayı girin.");
                }
            }
            tb.Leave += (s, e) => Commit();
            tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); } };
            tb.Tag = (Action)Commit;
        }

        private void BindLimit(TextBox tb, Action<double> apply)
        {
            void Commit()
            {
                if (_suppress) return;
                string t = tb.Text.Trim();
                double v = RvsTxCalculator.ParseLimit(t);
                _err.SetError(tb, t.Length > 0 && double.IsPositiveInfinity(v) ? "Pozitif sayı girin ya da boş bırakın (∞)." : string.Empty);
                apply(v);
            }
            tb.Leave += (s, e) => Commit();
            tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(); } };
            tb.Tag = (Action)Commit;
        }

        private void CommitAllFields()
        {
            foreach (var tb in new[] { _tbVrx, _tbDist, _tbTemp, _tbDepth, _tbDaqOut, _tbDaqIn, _tbPa, _tbFiltIn, _tbFiltOut })
                (tb.Tag as Action)?.Invoke();
        }

        private void LoadFieldsFromCalculator()
        {
            if (_tbVrx == null) return;
            _suppress = true;
            try
            {
                _tbVrx.Text = _calc.TargetVrxVp.ToString("G", Ci);
                _tbDist.Text = _calc.DistanceM.ToString("G", Ci);
                _tbTemp.Text = _calc.TemperatureC.ToString("G", Ci);
                _tbDepth.Text = _calc.DepthM.ToString("G", Ci);
                _tbDaqOut.Text = _calc.DaqOutVp.ToString("G", Ci);
                _tbDaqIn.Text = _calc.DaqInVp.ToString("G", Ci);
                _tbPa.Text = _calc.PaMaxOutVp.ToString("G", Ci);
                _tbFiltIn.Text = RvsTxCalculator.FormatLimit(_calc.FilterMaxInVp);
                _tbFiltOut.Text = RvsTxCalculator.FormatLimit(_calc.FilterMaxOutVp);
                _cbSpreading.SelectedIndex = _calc.Spreading == SpreadingType.Cylindrical ? 1 : 0;
                _cbFreqSource.SelectedIndex = (int)_calc.FrequencySource;
            }
            finally { _suppress = false; }
        }

        private void UiInvoke(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Yenileme
        // ═══════════════════════════════════════════════════════════════════

        private void RefreshAll()
        {
            RefreshCalibrationStatus();
            RefreshResults();
            RefreshTrace();
        }

        private void OnResultsUpdated()
        {
            RefreshResults();
            RefreshTrace();
            LogSummaryIfChanged();
            Calculated?.Invoke(this, new RvsTxCalculatedEventArgs(_calc.IsReady, _calc.Summary, _calc.SummaryLevel,
                                                                   _calc.WarningMessage, _calc.Results.Count));
        }

        private void RefreshCalibrationStatus()
        {
            _calProjector.Text = _calc.ProjectorStatus;
            _calHydrophone.Text = _calc.HydrophoneStatus;
            _calPa.Text = _calc.PowerAmplifierStatus;
            _calFilter.Text = _calc.FilterPreAmplifierStatus;
        }

        private void RefreshResults()
        {
            _badge.Text = _calc.Summary;
            _badge.BackColor = _calc.SummaryLevel == 0 ? BadgeOk : _calc.SummaryLevel == 1 ? BadgeWarn : BadgeError;
            _status.Text = _calc.Status;

            _warning.Text = _calc.WarningMessage ?? string.Empty;
            _warning.BackColor = _calc.SummaryLevel >= 2 ? BadgeError : BadgeWarn;
            _warning.Visible = _showWarning && _calc.HasWarning;

            _suppress = true;
            // Kaydırma konumu korunur; satır sayısı aynıysa hücreler YERİNDE güncellenir (Rows.Clear kaydırma
            // çubuğunu kaldırıp geri getiriyor, Fill kolonları sağa sola oynatıyordu).
            int firstRow = _grid.FirstDisplayedScrollingRowIndex;
            int hOffset = _grid.HorizontalScrollingOffset;
            _grid.SuspendLayout();
            try
            {
                var results = _calc.Results;
                if (_grid.Rows.Count != results.Count)
                {
                    _grid.Rows.Clear();
                    if (results.Count > 0) _grid.Rows.Add(results.Count);
                }
                for (int i = 0; i < results.Count; i++)
                {
                    var r = results[i];
                    var row = _grid.Rows[i];
                    SetCells(row,
                        r.FrequencyKHz.ToString("F3", Ci), r.CalculatedTxVp.ToString("F4", Ci), r.AmplifierOutputVp.ToString("F2", Ci),
                        r.ActualVrxVp.ToString("F4", Ci), r.DeviationDb.ToString("F2", Ci), r.TvrDb.ToString("F1", Ci),
                        r.RvsDb.ToString("F1", Ci), r.TotalLossDb.ToString("F1", Ci), r.DaqOutputMargin, r.AmplifierMargin, r.Status);
                    var back = !r.Status.StartsWith("Uygun", StringComparison.Ordinal) ? RowError
                             : r.Status.Contains("[") ? RowWarn : Color.Empty;
                    if (row.DefaultCellStyle.BackColor != back) row.DefaultCellStyle.BackColor = back;
                }
                int sel = _calc.SelectedResultIndex;
                if (sel >= 0 && sel < _grid.Rows.Count)
                {
                    if (_grid.CurrentCell == null || _grid.CurrentCell.RowIndex != sel) _grid.CurrentCell = _grid.Rows[sel].Cells[0];
                }
                else _grid.ClearSelection();

                if (firstRow >= 0 && _grid.Rows.Count > 0)
                    _grid.FirstDisplayedScrollingRowIndex = Math.Min(firstRow, _grid.Rows.Count - 1);
                if (hOffset > 0) _grid.HorizontalScrollingOffset = hOffset;
            }
            catch (InvalidOperationException) { /* kaydırma konumu geri yüklenemedi (görünmeyen ızgara) */ }
            finally { _grid.ResumeLayout(); _suppress = false; }

            _reportText.Text = _calc.ReportText;
            Redraw();
            UpdateRightRows();
        }

        private static void SetCells(DataGridViewRow row, params string[] values)
        {
            for (int c = 0; c < values.Length && c < row.Cells.Count; c++)
                if (!Equals(row.Cells[c].Value, values[c])) row.Cells[c].Value = values[c];
        }

        private void RefreshTrace()
        {
            _traceText.Text = _calc.TraceText;
            UpdateExpanders();
        }

        private void LogSummaryIfChanged()
        {
            string key = _calc.Summary + "|" + _calc.WarningMessage;
            if (key == _lastLoggedSummary) return;
            _lastLoggedSummary = key;

            LogLevel level;
            if (!_calc.IsReady && _calc.Summary == "HAZIR DEĞİL") level = LogLevel.Missing;
            else if (_calc.SummaryLevel >= 2) level = LogLevel.Error;
            else if (_calc.SummaryLevel == 1) level = LogLevel.Warning;
            else level = LogLevel.Info;

            string msg = _calc.Summary + (_calc.HasWarning ? " — " + _calc.WarningMessage : string.Empty);
            var entry = new LogEntry(level, LogSource, msg);
            try { LogSink?.Write(entry); } catch { }
            LogMessage?.Invoke(this, new LogMessageEventArgs(entry));
        }

        // ── Grafik: Calculated Tx (Vp) – Frekans (kHz) ──────────────────────
        private void Redraw()
        {
            try
            {
                var plot = _plot.Plot;
                plot.Clear();

                var rows = _calc.Results;
                if (rows.Count > 0)
                {
                    double[] xs = rows.Select(r => r.FrequencyKHz).ToArray();
                    double[] ys = rows.Select(r => r.CalculatedTxVp).ToArray();
                    var sc = plot.Add.Scatter(xs, ys);
                    sc.LineWidth = 2;
                    sc.MarkerSize = 5;

                    int sel = _calc.SelectedResultIndex;
                    if (sel >= 0 && sel < xs.Length)
                    {
                        var hi = plot.Add.Scatter(new[] { xs[sel] }, new[] { ys[sel] });
                        hi.Color = ScottPlot.Colors.Red;
                        hi.MarkerSize = 11;
                        hi.LineWidth = 0;
                    }
                }

                plot.XLabel("Frekans (kHz)");
                plot.YLabel("Calculated Tx (Vp)");
                plot.Axes.AutoScale();
                _plot.Refresh();
            }
            catch
            {
                // Grafik çizimi akışı bloklamaz.
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Yardımcılar (sunum)
        // ═══════════════════════════════════════════════════════════════════

        private TextBox AddField(string label, string? placeholder = null)
        {
            var tb = new TextBox { Dock = DockStyle.Fill, TextAlign = HorizontalAlignment.Left };
            if (placeholder != null) tb.PlaceholderText = placeholder;
            AddRow(label, tb);
            return tb;
        }

        private void AddRow(string label, Control editor)
        {
            int r = _chainGrid.RowCount;
            _chainGrid.RowCount = r + 1;
            _chainGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _chainGrid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 4, 3) }, 0, r);
            editor.Margin = new Padding(0, 3, 0, 3);
            _chainGrid.Controls.Add(editor, 1, r);
        }

        private static Label WrapLabel(Color color) =>
            new Label { AutoSize = true, Dock = DockStyle.Top, ForeColor = color, MaximumSize = new Size(340, 0), Padding = new Padding(0, 2, 0, 2) };

        private static Label Section(string text)
        {
            var l = new Label { Text = text, AutoSize = true, Dock = DockStyle.Top, ForeColor = SectionColor, Padding = new Padding(0, 0, 0, 4) };
            l.Font = new Font(l.Font, FontStyle.Bold);
            return l;
        }

        /// <summary>Kart: kenarlıklı panel; içerik yukarıdan aşağı sırayla.</summary>
        private static Panel Card(params Control[] content)
        {
            var card = new Panel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(10, 8, 10, 10),
                Margin = new Padding(0, 0, 0, 8), BackColor = SystemColors.Window
            };
            // Dock=Top kontrolleri ters sırada eklenir.
            for (int i = content.Length - 1; i >= 0; i--) card.Controls.Add(content[i]);
            var spacer = new Panel { Dock = DockStyle.Bottom, Height = 8 };
            var host = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            host.Controls.Add(card);
            host.Controls.Add(spacer);
            return host;
        }

        private static TextBox MonoBox() => new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
            WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 9f), BackColor = SystemColors.Window
        };

        private static CheckBox ExpanderHeader() => new CheckBox
        {
            Appearance = Appearance.Button, Dock = DockStyle.Top, Height = 32,
            TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.System
        };

        private static DataGridView NewGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.FixedSingle
            };
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            return g;
        }

        private void AddGridColumns()
        {
            (string header, float weight)[] cols =
            {
                ("Freq (kHz)", 80), ("Calc Tx (Vp)", 90), ("Vamp (Vp)", 80), ("Vrx (Vp)", 80), ("Sapma (dB)", 80),
                ("TVR (dB)", 70), ("RVS (dB)", 70), ("Kayıp (dB)", 75), ("MarjDAQ", 80), ("MarjAmfi", 80), ("Durum", 170)
            };
            foreach (var (h, w) in cols)
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _calc.Dispose();
                _err.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary><see cref="RvsTxVpControl.Calculated"/> argümanı.</summary>
    public sealed class RvsTxCalculatedEventArgs : EventArgs
    {
        public RvsTxCalculatedEventArgs(bool isReady, string summary, int summaryLevel, string? warning, int resultCount)
        {
            IsReady = isReady;
            Summary = summary;
            SummaryLevel = summaryLevel;
            Warning = warning;
            ResultCount = resultCount;
        }

        /// <summary>Zincir kuruldu ve sağlayıcı hazır.</summary>
        public bool IsReady { get; }
        public string Summary { get; }

        /// <summary>0 = uygun, 1 = düşük marjin / uyarı, 2 = ulaşılamıyor / hata / hazır değil.</summary>
        public int SummaryLevel { get; }
        public string? Warning { get; }
        public int ResultCount { get; }
    }
}
