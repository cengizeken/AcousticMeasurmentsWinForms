using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.ReferenceSets;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Recipes;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;
using AcousticMeasurements.WinForms.Calibration;
using AcousticMeasurements.WinForms.Common;
using AcousticMeasurements.WinForms.PoolGeometry;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;
using AcousticMeasurements.WinForms.RvsTxVp;
using AcousticMeasurements.WinForms.SignalEditor;
using CalPolicy = AcousticMeasurements.WinForms.Calibration.Logic.ExpiredCalibrationPolicy;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs
{
    /// <summary>
    /// Referans kalibrasyonlu RVS / TVR ölçümü — birleşik Toolbox kontrolü
    /// (tasarım: ReferenceKalibrasyonluRvsNet48UserControlDesign; eski adı ReferenceCalibrationRvsUserControl).
    /// Sekmeler: Tx Vp Hesaplaması · Kalibrasyon Arama/Gözlem · Signal Editor · Havuz / Konum. Hepsi aynı
    /// <see cref="MeasurementCalibrationContext"/> ve <see cref="SignalPlanContext"/>'i paylaşır.
    /// Ölçüm türü (RVS / TVR) ve RVS yöntemi (Bilinen projektör / Yerine koyma) seçilir; kalibrasyon, Tx Vp, pulse planı
    /// ve havuz geometrisi tek bir hazır olma durumunda toplanır (<see cref="Report"/>).
    /// <see cref="GetContext"/> ölçüm için gereken her şeyi verir.
    /// Her bölge ve her alt kontrolün bölgeleri Properties penceresinden gizlenip gösterilebilir.
    /// </summary>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(ReadinessChanged))]
    [Description("Referans kalibrasyonlu RVS / TVR ölçümü: Tx Vp + Kalibrasyon Arama + Signal Editor + Havuz / Konum, birleşik hazır olma durumu.")]
    public class ReferenceCalibrationMeasurementControl : UserControl, IMeasurementSummarySource
    {
        private const string LogSource = "Ref. Kal. Ölçüm";

        private readonly CalibrationBrowserControl _calibration;
        private readonly RvsTxVpControl _txVp;
        private readonly SignalEditorControl _signal;
        private readonly LogView _log;
        private readonly SignalPlanContext _signalPlan = new SignalPlanContext();

        private readonly TableLayoutPanel _root;
        private readonly HeaderFlowPanel _header;
        private readonly ToolTip _headerTip = new ToolTip();
        private readonly MeasurementSummaryStrip _strip;
        private bool _digitalRx;
        private bool _showStrip = true, _allowStripMenu = true, _stripTouched;
        private readonly Label _recipeLabel;
        private readonly ComboBox _recipeCombo;
        private string _recipeKey = "", _recipeFolder = "", _runRoot = "";
        private bool _showRecipeSelector = true, _recipeDirty = true;
        private RecipeChoice _recipe = RecipeChoice.Default;
        private readonly Label _kindLabel;
        private readonly ComboBox _kindCombo;
        private readonly Label _methodLabel;
        private readonly ComboBox _methodCombo;
        private readonly Label _stepLabel;
        private readonly ComboBox _stepCombo;
        private readonly Label _badge;
        private readonly Label _summary;
        private readonly Button _detailsButton;
        private readonly Button _startButton;
        private readonly ListView _readinessList;
        private readonly TabControl _tabs;
        private readonly TabPage _txVpPage;
        private readonly TabPage _calibrationPage;
        private readonly TabPage _signalPage;
        private readonly TabPage _poolPage;
        private readonly PoolGeometryControl _pool;
        private bool _showPoolTab = true, _usePoolGeometry = true;
        private readonly TabPage _subPage;
        private readonly SubstitutionPanel _subPanel;
        private SubstitutionSession? _session;
        private bool _showSubstitutionTab = true;
        private readonly ReferenceSetTabOptions _refSetsOptions = new ReferenceSetTabOptions();
        private readonly MainTabOptions _tabOptions = new MainTabOptions();
        private TabDecorator _tabDecorator = null!;
        // Klasörler: tasarımcı / kod değeri (_design*) ve kullanıcının ekrandan seçtiği (_*Override, kalıcı). Etkin = override ?? design.
        private string _designRunRoot = "", _designRefSetsFolder = "", _designHutSeriesFolder = "";
        private string _refSetsFolder = "", _hutSeriesFolder = "";
        private string? _runRootOverride, _refSetsOverride, _hutOverride;
        private readonly ReferenceSetBrowserPanel _refSets;
        private readonly TabPage _refSetsPage;
        private string? _selectedReferenceSetId;
        private readonly TabPage _testPage;
        private readonly TestSettingsControl _test;
        private bool _showTestTab = true;
        private readonly Timer _evalTimer;

        private AcousticMeasurementKind _kind = AcousticMeasurementKind.Rvs;
        private double _daqMaxOutputVp = 10.0;
        private bool _txDirty = true;
        private PulseSignalGenerator.Domain.Models.TxSignalPackage? _txPackage;
        private AcousticMeasurements.DaqSweep.DaqPulsePlan? _txPlan;
        private TxLimitResult? _txLimits;
        private bool _showKindSelector = true, _autoPositionLabels = true;
        private RvsCalibrationMethod _method = RvsCalibrationMethod.KnownProjector;
        private SubstitutionStep _step = SubstitutionStep.Reference;
        private ValidationReport _report = ValidationReport.Empty;
        private bool _initialized;
        private bool _suppressUi;
        private bool _closingHooked;

        // Görünüm
        private bool _showHeader = true, _showMethodSelector = true, _showBadge = true, _showStart = true;
        private bool _showReadiness = true, _readinessExpanded = true, _showInfoItems = true;
        private bool _showTxVpTab = true, _showCalibrationTab = true, _showSignalTab = true, _showLog = true;
        private int _readinessHeight = 130, _logHeight = 120;
        private ReferenceCalibrationTab _selectedTab = ReferenceCalibrationTab.RvsTxVp;

        private static readonly string[] RvsMethodItems = { "Bilinen projektör", "Referans hidrofon ile karşılaştırma (yerine koyma)" };
        private static readonly string[] TvrMethodItems = { "Referans hidrofon ile (doğrudan)" };

        public ReferenceCalibrationMeasurementControl()
        {
            SuspendLayout();

            // ── Alt kontroller + paylaşılan bağlamlar (DevHost'taki kablolamanın aynısı) ──
            _calibration = new CalibrationBrowserControl { Dock = DockStyle.Fill, AutoScanOnLoad = false };
            _txVp = new RvsTxVpControl { Dock = DockStyle.Fill };
            _signal = new SignalEditorControl { Dock = DockStyle.Fill, PersistSession = true };
            _log = new LogView { Dock = DockStyle.Fill };

            _txVp.Context = _calibration.Context;
            _signal.CalibrationContext = _calibration.Context;
            _signal.SignalPlan = _signalPlan;
            _txVp.SignalPlan = _signalPlan;
            _signal.CalculatedTxProvider = _txVp.Provider;

            // ── Başlık: ölçüm · yöntem · adım · rozet · özet · ayrıntı · başlat ──
            _kindLabel = new Label { Text = "Ölçüm:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) };
            _kindCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70, Anchor = AnchorStyles.Left };
            _kindCombo.Items.AddRange(new object[] { "RVS", "TVR" });
            _kindCombo.SelectedIndex = 0;
            _methodLabel = new Label { Text = "Yöntem:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 8, 3, 3) };
            _methodCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330, Anchor = AnchorStyles.Left };
            _methodCombo.Items.AddRange(RvsMethodItems);
            _methodCombo.SelectedIndex = 0;
            _stepLabel = new Label { Text = "Adım:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 8, 3, 3) };
            _stepCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Anchor = AnchorStyles.Left };
            _stepCombo.Items.AddRange(new object[] { "Referans koşusu", "Test koşusu" });
            _stepCombo.SelectedIndex = 0;
            _recipeLabel = new Label { Text = "Analiz:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 8, 3, 3) };
            _recipeCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Anchor = AnchorStyles.Left, DropDownWidth = 420 };
            _recipeCombo.Items.Add(new RecipeListItem(RecipeCatalog.DefaultKey, RecipeChoice.DefaultDisplayText));
            _recipeCombo.SelectedIndex = 0;
            _badge = new Label
            {
                AutoSize = false, Width = 150, Height = 26, TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font, FontStyle.Bold), ForeColor = Color.White, BackColor = Color.Gray,
                Margin = new Padding(12, 3, 3, 3), Anchor = AnchorStyles.Left, Text = "—"
            };
            _summary = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 8, 3, 3), AutoEllipsis = true };
            _detailsButton = new Button { Text = "Ayrıntılar ▾", AutoSize = true, Anchor = AnchorStyles.Right };
            _startButton = new Button { Text = "Ölçümü Başlat ▶", AutoSize = true, Anchor = AnchorStyles.Right, Enabled = false };

            // Daralınca: önce özet kısalır / gizlenir, sonra seçici grupları alt satıra iner; rozet ve düğmeler hep görünür.
            _header = new HeaderFlowPanel { Dock = DockStyle.Fill, Padding = new Padding(3), Margin = new Padding(0) };
            _header.AddGroup(_kindLabel, _kindCombo);
            _header.AddGroup(_methodLabel, _methodCombo);
            _header.AddGroup(_stepLabel, _stepCombo);
            _header.AddGroup(_recipeLabel, _recipeCombo);
            _header.SetStatus(_badge, _summary);
            _header.AddRight(_detailsButton);
            _header.AddRight(_startButton);

            // ── Hazır olma listesi ──
            _readinessList = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _readinessList.Columns.Add("", 34);
            _readinessList.Columns.Add("Kaynak", 100);
            _readinessList.Columns.Add("Kalem", 260);
            _readinessList.Columns.Add("Açıklama", 700);
            var listMenu = new ContextMenuStrip();
            listMenu.Items.Add("Raporu kopyala", null, (s, e) => { try { Clipboard.SetText(_report.ToText()); } catch { } });
            listMenu.Items.Add("Yeniden değerlendir", null, (s, e) => EvaluateNow());
            _readinessList.ContextMenuStrip = listMenu;
            _readinessList.DoubleClick += (s, e) => GoToSourceOfSelected();

            // ── Sekmeler (tasarım sırası) ──
            _txVpPage = new TabPage("RVS Tx Vp Hesaplaması");
            _txVpPage.Controls.Add(_txVp);
            _calibrationPage = new TabPage("Kalibrasyon Arama/Gözlem");
            _calibrationPage.Controls.Add(_calibration);
            // Referans Setleri: Kalibrasyon Arama'da ayrı sekme (gerçek kalibrasyon dosyalarıyla karışmaz).
            _refSets = new ReferenceSetBrowserPanel { Dock = DockStyle.Fill, StoreProvider = GetReferenceSetStore };
            _refSets.FoldersProvider = () => EffectiveFolders;
            _refSets.FolderChangeRequested = (kind, path) =>
            {
                if (kind == null) ResetFolders();
                else SetFolder(kind.Value, path, fromUi: true);
            };
            _refSets.Log = (warn, msg) => Log(warn ? LogLevel.Warning : LogLevel.Info, msg);
            _refSets.SelectedIdChanged += OnReferenceSetSelectionChanged;
            _refSets.Options = _refSetsOptions;
            _refSetsOptions.Changed += (s, e) => { _refSets.ApplyOptions(); ApplyVisibility(); };
            _refSetsPage = new TabPage("Referans Setleri") { UseVisualStyleBackColor = true };
            _refSetsPage.Controls.Add(_refSets);
            _refSetsPage.Enter += (s, e) => { if (_initialized) _refSets.Reload(); };
            _calibration.AddCustomTab(_refSetsPage);
            _signalPage = new TabPage("Signal Editor");
            _signalPage.Controls.Add(_signal);
            _pool = new PoolGeometryControl { Dock = DockStyle.Fill };
            _poolPage = new TabPage("Havuz / Konum");
            _poolPage.Controls.Add(_pool);
            _test = new TestSettingsControl { Dock = DockStyle.Fill };
            _testPage = new TabPage("Test Ayarları");
            _testPage.Controls.Add(_test);
            _subPanel = new SubstitutionPanel { Dock = DockStyle.Fill };
            _subPage = new TabPage("Yerine Koyma");
            _subPage.Controls.Add(_subPanel);
            _tabs = new TabControl { Dock = DockStyle.Fill };
            _tabs.TabPages.AddRange(new[] { _txVpPage, _calibrationPage, _signalPage, _poolPage });
            _tabDecorator = new TabDecorator(_tabs);
            _tabDecorator.SetIcon(_txVpPage, "\uE8EF");        // hesap makinesi
            _tabDecorator.SetIcon(_calibrationPage, "\uE8F1"); // kitaplık
            _tabDecorator.SetIcon(_signalPage, "\uE9E9");      // dalga / ekolayzer
            _tabDecorator.SetIcon(_poolPage, "\uE707");        // konum
            _tabDecorator.SetIcon(_testPage, "\uE9D5");        // kontrol listesi
            _tabDecorator.SetIcon(_subPage, "\uE8EE");         // döngü (referans → test)
            _calibration.SetCustomTabIcon(_refSetsPage, "\uE8FD"); // liste
            _tabOptions.Changed += (s, e) => { ApplyTabDecorations(); ApplyVisibility(); };
            _refSetsOptions.Changed += (s, e) => ApplyTabDecorations();
            ApplyTabDecorations();

            _strip = new MeasurementSummaryStrip { Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 0) };
            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, _strip.PreferredStripHeight + _strip.Margin.Vertical));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, _readinessHeight));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, _logHeight));
            _root.Controls.Add(_strip, 0, 0);
            _root.Controls.Add(_header, 0, 1);
            _root.Controls.Add(_readinessList, 0, 2);
            _root.Controls.Add(_tabs, 0, 3);
            _root.Controls.Add(_log, 0, 4);
            _strip.Source = this;
            var stripMenu = BuildStripMenu();
            _strip.ContextMenuStrip = stripMenu;
            _header.ContextMenuStrip = stripMenu;
            Controls.Add(_root);

            _evalTimer = new Timer { Interval = 150 };
            _evalTimer.Tick += (s, e) => { _evalTimer.Stop(); EvaluateNow(); };

            Size = new Size(1200, 800);
            ResumeLayout(false);

            WireEvents();
            ApplyKindToChildren();
            ApplyVisibility();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Hazır olma durumu veya kalemleri değişti.</summary>
        [Category("Ölçüm")]
        [Description("Hazır olma durumu (Hazır / Uyarılarla hazır / Eksik / Geçersiz) veya kalemleri değişti.")]
        public event EventHandler<ReadinessChangedEventArgs>? ReadinessChanged;

        /// <summary>Ölçüm türü (RVS / TVR), yöntem ya da yerine koyma adımı değişti.</summary>
        [Category("Ölçüm")]
        public event EventHandler? MethodChanged;

        /// <summary>Kullanıcı "Ölçümü Başlat"a bastı ve bilgi tam (W6 ölçüm motoru bu olayı dinler).</summary>
        [Category("Ölçüm")]
        public event EventHandler<MeasurementRequestedEventArgs>? MeasurementRequested;

        /// <summary>Aktif kalibrasyon bağlamı değişti (Kalibrasyon Arama).</summary>
        [Category("Ölçüm")]
        public event EventHandler? CalibrationContextChanged;

        /// <summary>RVS Tx Vp yeniden hesaplandı.</summary>
        [Category("Ölçüm")]
        public event EventHandler<RvsTxCalculatedEventArgs>? TxVpCalculated;

        /// <summary>Pulse planı değişti (Signal Editor).</summary>
        [Category("Ölçüm")]
        public event EventHandler? SignalPlanChanged;

        /// <summary>Tüm sekmelerden gelen kalibrasyon/ölçüm/uyarı/eksik bilgileri.</summary>
        [Category("Ölçüm")]
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        // ═══════════════════════════════════════════════════════════════════
        //  Çalışma anı
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Paylaşılan kalibrasyon bağlamı (ölçüm motoruna verilecek olan).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementCalibrationContext CalibrationContext => _calibration.Context;

        /// <summary>Paylaşılan sinyal planı (Signal Editor kaynağı).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SignalPlanContext SignalPlan => _signalPlan;

        /// <summary>Son hazır olma değerlendirmesi.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ValidationReport Report => _report;

        [Browsable(false)]
        public ReadinessState ReadinessState => _report.State;

        [Browsable(false)]
        public bool CanMeasure => _report.CanMeasure;

        /// <summary>İsteğe bağlı log alıcısı (LogMessage olayına ek olarak).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ILogSink LogSink { get; set; } = NullLogSink.Instance;

        // ── Çok konumlu yerine koyma serileri (docs/Referans-Seti-Senaryosu.md) ──────────────────────

        private RvsMeasurementSeries? _series;
        private bool _enabledBeforeSeries = true;

        /// <summary>Bir Referans Seti ya da HUT serisi sürüyor (kontrol kilitli).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSeriesActive => _series != null;

        /// <summary>Süren seri; yoksa null.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public RvsMeasurementSeries? ActiveSeries => _series;

        /// <summary>Referans Setlerinin deposu (&lt;RunRoot&gt;\ReferenceSets).</summary>
        public ReferenceSetStore GetReferenceSetStore()
        {
            var f = EffectiveFolders;
            return new ReferenceSetStore(f.Runs, f.ReferenceSets);
        }

        /// <summary>
        /// Referans Seti serisini başlatır (Y1 "Start Reference Calibration"). Ayarlar bu anda dondurulur, kontrol kilitlenir.
        /// Gereken: Ölçüm RVS, Yöntem referans hidrofonla karşılaştırma, referans hidrofon kalibrasyonu yüklü, TX dalgası hazır.
        /// RX DAQ AI'dan (DigitalRxSensor ayarı seri boyunca kullanılmaz). UI iş parçacığında çağırın.
        /// </summary>
        public ReferenceSetSeries BeginReferenceSet(ReferenceSetSeriesStart start)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            EnsureNoSeries();
            var ctx = GetContext();
            RvsMeasurementSeries.CheckContext(ctx);
            var series = new ReferenceSetSeries(ctx, start, EndSeries);
            series.Completed += (s, e) => RaiseOnUi(ReferenceSetCompleted, e);
            StartSeries(series);
            return series;
        }

        /// <summary>
        /// HUT serisini başlatır (Y1 "Start HUT Measurement"). Set denetimleri burada yapılır; engel varsa
        /// <see cref="ReferenceSetException"/>. RX sayısal (FTDI). UI iş parçacığında çağırın.
        /// </summary>
        public HutSeries BeginHutSeries(HutSeriesStart start)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            EnsureNoSeries();
            var ctx = GetContext();
            RvsMeasurementSeries.CheckContext(ctx);
            var set = start.ReferenceSet ?? GetSelectedReferenceSet()
                      ?? throw new InvalidOperationException("Kullanılabilir Referans Seti yok (geçerli ve süresi dolmamış). Önce bir referans seti ölçün.");
            var check = HutSeries.Check(ctx, set, start);
            if (check.IsBlocked) throw new ReferenceSetException("HUT serisi başlatılamaz.", check.Issues);
            var series = new HutSeries(ctx, set, start, check, EndSeries);
            series.Completed += (s, e) => RaiseOnUi(HutSeriesCompleted, e);
            StartSeries(series);
            return series;
        }

        private void EnsureNoSeries()
        {
            if (_series != null) throw new InvalidOperationException("Bir seri zaten sürüyor; önce Complete ya da Cancel çağırın.");
        }

        /// <summary>
        /// Referans Seti serisinde bir konum ölçüldü (L_ref, TVR_k). UI iş parçacığında gelir; <c>AddPositionAsync</c> dönüşünden
        /// biraz sonra olabilir. Çağıran iş parçacığında almak için <see cref="RvsMeasurementSeries.PositionMeasured"/>.
        /// </summary>
        [Category("Ölçüm"), Description("Referans Seti serisinde bir konum ölçüldü (L_ref, TVR_k). UI iş parçacığında.")]
        public event EventHandler<SeriesPositionEventArgs>? ReferencePositionMeasured;

        /// <summary>Referans Seti kaydedildi (UI iş parçacığında).</summary>
        [Category("Ölçüm"), Description("Referans Seti kaydedildi (reference-set.json). UI iş parçacığında.")]
        public event EventHandler<ReferenceSetCompletedEventArgs>? ReferenceSetCompleted;

        /// <summary>
        /// HUT serisinde bir konum ölçüldü: <c>e.Result.Points</c> → <c>FrequencyHz</c>, <c>ValueDb</c> = M_test (dB re 1 V/µPa),
        /// <c>IsValid</c>. UI iş parçacığında gelir: grafik formuna doğrudan verilebilir.
        /// </summary>
        [Category("Ölçüm"), Description("HUT serisinde bir konum ölçüldü (M_test). UI iş parçacığında.")]
        public event EventHandler<SeriesPositionEventArgs>? HutPositionMeasured;

        /// <summary>
        /// HUT serisi bitti ve hut-series.json yazıldı: <c>Complete</c> (Tamamlandı) ya da ölçülmüş konum varken <c>Cancel</c>
        /// (Eksik, <c>e.IsComplete == false</c>). UI iş parçacığında. Sonradan okumak için <see cref="HutSeriesResult.Load"/>.
        /// </summary>
        [Category("Ölçüm"), Description("HUT serisi bitti (hut-series.json yazıldı). UI iş parçacığında.")]
        public event EventHandler<HutSeriesCompletedEventArgs>? HutSeriesCompleted;

        /// <summary>Kayıt kökündeki HUT serileri (<c>&lt;RunRoot&gt;\HutSeries</c>), yeniden eskiye.</summary>
        public IReadOnlyList<HutSeriesEntry> ListHutSeries()
        {
            var f = EffectiveFolders;
            return HutSeriesResult.ListFolder(f.HutSeries, f.Runs);
        }

        private void RaiseOnUi<T>(EventHandler<T>? handler, T args) where T : EventArgs
        {
            if (handler == null || IsDisposed) return;
            void Fire() { if (!IsDisposed) handler(this, args); }
            if (IsHandleCreated && InvokeRequired) BeginInvoke((Action)Fire); else Fire();
        }

        private void StartSeries(RvsMeasurementSeries series)
        {
            series.PositionMeasured += (s, e) => RaiseOnUi(e.IsReference ? ReferencePositionMeasured : HutPositionMeasured, e);
            _series = series;
            _enabledBeforeSeries = Enabled;
            Enabled = false;                                             // seri boyunca ayarlar değişmesin
        }

        private void EndSeries(RvsMeasurementSeries series)
        {
            if (!ReferenceEquals(_series, series)) return;
            _series = null;
            bool newSet = series is ReferenceSetSeries;
            void Unlock()
            {
                if (IsDisposed) return;
                Enabled = _enabledBeforeSeries;
                if (newSet) { try { _refSets.Reload(); } catch { } }       // yeni set listede görünsün
            }
            if (IsHandleCreated && InvokeRequired) BeginInvoke((Action)Unlock); else Unlock();
        }

        /// <summary>Ölçüm için gereken her şeyin anlık görüntüsü (değerlendirme o an yenilenir).</summary>
        public RvsCalibrationContext GetContext()
        {
            _recipeDirty = true;        // reçete dosyası şimdi yeniden okunsun (bağlamdaki = doğrulanan)
            _txDirty = true;            // TX paketi şimdi üretilsin: bağlamdaki dalga = doğrulanan dalga
            var report = EvaluateNow();
            var calc = _txVp.Calculator;
            var ctx = new RvsCalibrationContext(
                _method, _step, _calibration.Context, CollectActiveFiles().Values,
                _txVp.Results, _txVp.IsReady, calc.Summary,
                _signal.Segments, _signal.SampleRate, _signal.OutputAmplitudeSource,
                _signalPlan, report, DateTime.Now);
            ctx.Kind = _kind;
            ctx.Substitution = _session;
            ctx.Comparison = IsSubstitution && _session != null ? _session.Snapshot(_calibration.Context) : null;
            if (_showTestTab)
            {
                ctx.Test = _test.CreateSnapshot();
                ctx.TestEvaluated = (ev, folder) => _test.ShowEvaluation(ev, RvsReadinessEvaluator.MethodDisplayName(_kind, _method, _step), folder);
                ctx.TestError = msg => Log(LogLevel.Warning, msg);
            }
            ctx.Recipe = _recipe;
            ctx.RunRoot = string.IsNullOrWhiteSpace(_runRoot) ? null : _runRoot;
            ctx.ReferenceSetsFolder = string.IsNullOrWhiteSpace(_refSetsFolder) ? null : _refSetsFolder;
            ctx.HutSeriesFolder = string.IsNullOrWhiteSpace(_hutSeriesFolder) ? null : _hutSeriesFolder;
            ctx.PoolName = string.IsNullOrWhiteSpace(_poolName) ? null : _poolName;
            ctx.DigitalRx = _digitalRx;
            ctx.TxPackage = _txPackage;
            ctx.DaqPlan = _txPlan;
            if (_usePoolGeometry)
            {
                ctx.Tank = _pool.BuildTank();
                ctx.GeometryValid = _pool.GeometryValid;
                ctx.TxRxDistanceM = _pool.TxRxDistanceM;
                ctx.EchoFreeTimeSec = _pool.EchoFreeTimeSec;
                ctx.Water = _pool.BuildWater();
            }
            return ctx;
        }

        /// <summary>Hazır olma durumunu hemen yeniden değerlendirir (normalde değişikliklerde kendiliğinden, gecikmeli).</summary>
        public ValidationReport EvaluateNow()
        {
            _evalTimer.Stop();
            var previous = _report;
            var report = RvsReadinessEvaluator.Evaluate(BuildInputs());
            _report = report;
            UpdateTabStatuses(report);
            if (IsSubstitution) _subPanel.RefreshGuidance();
            if (report.DiffersFrom(previous))
            {
                RefreshReadinessUi();
                LogReportChanges(previous, report);
                ReadinessChanged?.Invoke(this, new ReadinessChangedEventArgs(report, previous.State));
            }
            SummaryChanged?.Invoke(this, EventArgs.Empty);
            return report;
        }

        /// <summary>Alt kontrolleri başlatır (tarama, kalıcı durum, ilk hesap) ve ilk değerlendirmeyi yapar. Tekrar çağrılması zararsızdır.</summary>
        public void Start()
        {
            if (IsDesignTime || _initialized) return;
            _initialized = true;

            if (PersistState)
            {
                var st = ReferenceCalibrationRvsState.Load(StateKey);
                if (st != null)
                {
                    if (st.Kind.HasValue) _kind = st.Kind.Value;
                    _method = st.Method;
                    _step = st.Step;
                    _selectedTab = st.SelectedTab;
                    if (st.ReadinessExpanded.HasValue) _readinessExpanded = st.ReadinessExpanded.Value;
                    if (_allowStripMenu)
                    {
                        if (st.ShowSummaryStrip.HasValue) _showStrip = st.ShowSummaryStrip.Value;
                        if (st.SummaryStripStyle.HasValue) _strip.StripStyle = st.SummaryStripStyle.Value;
                        if (st.SummaryStripItems.HasValue) _strip.Items = st.SummaryStripItems.Value;
                    }
                    if (st.RecipeKey != null) { _recipeKey = RecipeCatalog.IsDefaultKey(st.RecipeKey) ? "" : st.RecipeKey; _recipeDirty = true; }
                    if (_selectedReferenceSetId == null && !string.IsNullOrWhiteSpace(st.ReferenceSetId)) SetSelectedReferenceSetSilently(st.ReferenceSetId);
                    _runRootOverride ??= st.RunRootOverride;
                    _refSetsOverride ??= st.ReferenceSetsFolderOverride;
                    _hutOverride ??= st.HutSeriesFolderOverride;
                    ApplyFolders();
                }
            }
            _session = PersistState ? SubstitutionSession.Load(StateKey) : new SubstitutionSession();
            _session.Changed += OnSessionChanged;
            _step = _session.Role == SubstitutionRole.Test ? SubstitutionStep.Test : SubstitutionStep.Reference;
            _subPanel.Calibration = _calibration.Context;
            _subPanel.Session = _session;
            _subPanel.ContextProvider = GetContext;
            _test.StateKey = StateKey;
            _test.PersistState = PersistState;
            _test.Host = new TestHost(this);
            _test.Start();

            SyncSelectorsFromFields();
            ApplyKindToChildren();
            ApplyVisibility();

            _calibration.Start();
            _refSets.Reload();
            _subPanel.CalibrationRootFolder = _calibration.RootFolder;
            _subPanel.RunRoot = _runRoot;
            _signal.Start();
            _txVp.Start();
            _pool.Start();
            UpdatePoolPlan();
            ApplyGeometryToTxVp();

            Log(LogLevel.Info, "Yöntem: " + RvsReadinessEvaluator.MethodDisplayName(_kind, _method, _step));
            ResolveRecipe();
            SyncRecipeCombo();
            Log(LogLevel.Info, "Analiz yöntemi: " + _recipe.DisplayText);
            EvaluateNow();
        }

        /// <summary>Kalıcı durumu ve Signal Editor oturumunu yazar (form kapanırken kendiliğinden).</summary>
        public void SaveState()
        {
            if (!_initialized || IsDesignTime) return;
            SaveOwnState();
            _signal.SaveSession();
            _test.SaveState();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Tasarımcı: RVS
        // ═══════════════════════════════════════════════════════════════════

        [Category("Ölçüm"), DefaultValue(AcousticMeasurementKind.Rvs)]
        [Description("Ölçüm türü: RVS (hidrofon ölçülür; bilinen projektör ya da yerine koyma) veya TVR (projektör ölçülür; referans hidrofon ile). " +
                     "İki türde de Signal Editor TX Source: Pulse Amplitude ya da Calculated Tx.")]
        public AcousticMeasurementKind Kind
        {
            get => _kind;
            set { if (_kind == value) return; _kind = value; OnMethodOrStepChanged(); }
        }

        [Category("Ölçüm"), DefaultValue(10.0)]
        [Description("DAQ analog çıkış sınırı (Vp). TX dalgasının tepesi bunu aşarsa hata, %95'ini aşarsa uyarı. 0 = denetleme.")]
        public double DaqMaxOutputVp
        {
            get => _daqMaxOutputVp;
            set { _daqMaxOutputVp = Math.Max(0.0, value); RequestEvaluate(); }
        }

        [Category("Ölçüm"), DefaultValue(RvsCalibrationMethod.KnownProjector)]
        [Description("RVS yöntemi: Bilinen projektör (varsayılan) veya Referans hidrofon ile karşılaştırma (yerine koyma). TVR'de kullanılmaz (saklanır).")]
        public RvsCalibrationMethod Method
        {
            get => _method;
            set { if (_method == value) return; _method = value; OnMethodOrStepChanged(); }
        }

        [Category("Ölçüm"), DefaultValue(SubstitutionStep.Reference)]
        [Description("Yerine koyma yönteminde hazırlanan koşu: Referans (referans hidrofon kalibrasyonu zorunlu) veya Test.")]
        public SubstitutionStep Step
        {
            get => _step;
            set
            {
                if (_step == value) return;
                _step = value;
                if (_session != null) _session.Role = value == SubstitutionStep.Test ? SubstitutionRole.Test : SubstitutionRole.Reference;
                OnMethodOrStepChanged();
            }
        }

        /// <summary>
        /// Yerine koyma oturumu (Start'tan sonra dolu): referans koşusu, test koşuları, etiketler, elektriksel yükleme.
        /// <c>GetContext().SaveRun(...)</c> koşuyu buna bağlar; sonuç <c>GetContext().ComputeSubstitution()</c>.
        /// </summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SubstitutionSession? Substitution => _session;

        /// <summary>RVS + "Referans hidrofon ile karşılaştırma (yerine koyma)" seçili mi.</summary>
        [Browsable(false)]
        public bool IsSubstitution => _kind == AcousticMeasurementKind.Rvs && _method == RvsCalibrationMethod.ReferenceSubstitution;

        [Category("Ölçüm"), DefaultValue(true)]
        [Description("Uyarılarla hazır durumda 'Ölçümü Başlat' öncesi onay sorulsun.")]
        public bool ConfirmWarningsBeforeStart { get; set; } = true;

        [Category("Davranış"), DefaultValue(true)]
        [Description("Yöntem/adım/sekme ve alt kontrollerin durumları %AppData%\\AcousticMeasurements.Production altında saklansın.")]
        public bool PersistState
        {
            get => _persist;
            set { _persist = value; _calibration.PersistState = value; _txVp.PersistState = value; _signal.PersistSession = value; _pool.PersistState = value; _test.PersistState = value; }
        }
        private bool _persist = true;

        [Category("Davranış"), DefaultValue("default")]
        [Description("Kalıcı durum anahtarı; alt kontrollere de aynen verilir (birden çok örnek için farklı anahtar).")]
        public string StateKey
        {
            get => _stateKey;
            set
            {
                _stateKey = string.IsNullOrWhiteSpace(value) ? "default" : value.Trim();
                _calibration.StateKey = _stateKey; _txVp.StateKey = _stateKey; _signal.StateKey = _stateKey; _pool.StateKey = _stateKey; _test.StateKey = _stateKey;
            }
        }
        private string _stateKey = "default";

        [Category("Kalibrasyon"), DefaultValue("")]
        [Description("Kalibrasyon kök klasörü (boş = son kullanılan / varsayılan).")]
        public string CalibrationRootFolder
        {
            get => _calibration.RootFolder;
            set => _calibration.RootFolder = value;
        }

        [Category("Kalibrasyon"), DefaultValue(CalPolicy.Warn)]
        [Description("Süresi geçmiş kalibrasyon: Warn = uyarı (Uyarılarla hazır), Block = hata (Geçersiz).")]
        public CalPolicy ExpiredCalibrationPolicy
        {
            get => _calibration.ExpiredCalibrationPolicy;
            set { _calibration.ExpiredCalibrationPolicy = value; RequestEvaluate(); }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Tasarımcı: Kalibrasyon Sekmeleri (göster / gizle · etkin / devre dışı)
        //  Kısayollardır: değer CalibrationBrowser.{TxProjektor, RxReferansHidrofon, …}'ya yazılır ve
        //  tasarımcı onu oradan iç içe kaydeder (aynı değer iki kez yazılmaz).
        // ═══════════════════════════════════════════════════════════════════

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ TX Projektör sekmesi görünsün.")]
        public bool ShowProjectorTab { get => _calibration.ShowProjectorTab; set => _calibration.ShowProjectorTab = value; }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ TX Projektör sekmesi etkin (kapalı: görünür, katalog gezilebilir ama seçim değiştirilemez).")]
        public bool ProjectorTabEnabled { get => _calibration.ProjectorTabEnabled; set { _calibration.ProjectorTabEnabled = value; } }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ RX Referans Hidrofon sekmesi görünsün.")]
        public bool ShowHydrophoneTab { get => _calibration.ShowHydrophoneTab; set => _calibration.ShowHydrophoneTab = value; }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ RX Referans Hidrofon sekmesi etkin (kapalı: görünür, katalog gezilebilir ama seçim değiştirilemez).")]
        public bool HydrophoneTabEnabled { get => _calibration.HydrophoneTabEnabled; set { _calibration.HydrophoneTabEnabled = value; } }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ Güç Amfisi sekmesi görünsün.")]
        public bool ShowPowerAmplifierTab { get => _calibration.ShowPowerAmplifierTab; set => _calibration.ShowPowerAmplifierTab = value; }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ Güç Amfisi sekmesi etkin (kapalı: görünür, katalog gezilebilir ama seçim değiştirilemez).")]
        public bool PowerAmplifierTabEnabled { get => _calibration.PowerAmplifierTabEnabled; set { _calibration.PowerAmplifierTabEnabled = value; } }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi sekmesi görünsün.")]
        public bool ShowFilterPreAmplifierTab { get => _calibration.ShowFilterPreAmplifierTab; set => _calibration.ShowFilterPreAmplifierTab = value; }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi sekmesi etkin (kapalı: görünür, katalog gezilebilir ama seçim değiştirilemez).")]
        public bool FilterPreAmplifierTabEnabled { get => _calibration.FilterPreAmplifierTabEnabled; set { _calibration.FilterPreAmplifierTabEnabled = value; } }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı sekmesi görünsün.")]
        public bool ShowReferenceHydrophoneTab { get => _calibration.ShowReferenceHydrophoneTab; set => _calibration.ShowReferenceHydrophoneTab = value; }

        [Category("Kalibrasyon Sekmeleri"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı sekmesi etkin (kapalı: görünür, katalog gezilebilir ama seçim değiştirilemez).")]
        public bool ReferenceHydrophoneTabEnabled { get => _calibration.ReferenceHydrophoneTabEnabled; set { _calibration.ReferenceHydrophoneTabEnabled = value; } }

        /// <summary>Çalışma anında rol sekmesini etkinleştirir / devre dışı bırakır (ör. yönteme göre kilitleme).</summary>
        public void SetCalibrationRoleEnabled(CalibrationRole role, bool enabled) => _calibration.SetRoleEnabled(role, enabled);

        // ═══════════════════════════════════════════════════════════════════
        //  Tasarımcı: Görünüm
        // ═══════════════════════════════════════════════════════════════════

        [Category("Görünüm"), DefaultValue(true), Description("Başlık şeridi (yöntem, rozet, başlat).")]
        public bool ShowHeader { get => _showHeader; set { _showHeader = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Ölçüm türü seçicisi RVS / TVR (gizliyken Kind özelliğiyle belirlenir).")]
        public bool ShowKindSelector { get => _showKindSelector; set { _showKindSelector = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Analiz yöntemi (reçete) seçicisi (gizliyken RecipeKey özelliğiyle belirlenir).")]
        public bool ShowRecipeSelector { get => _showRecipeSelector; set { _showRecipeSelector = value; ApplyVisibility(); } }

        [Category("Ölçüm"), DefaultValue("")]
        [Description("Analiz reçetesi anahtarı \"Id@Sürüm\" (C:\\Repos reçete kütüphanesi). Boş = varsayılan (matched-filter). " +
                     "Reçete: frekans başına genlik kestiricisi, ölçüm penceresi, kararlı rejim, kapı ve kalite kuralları.")]
        public string RecipeKey
        {
            get => _recipeKey;
            set
            {
                string v = string.IsNullOrWhiteSpace(value) || RecipeCatalog.IsDefaultKey(value) ? "" : value.Trim();
                if (v == _recipeKey) return;
                _recipeKey = v; _recipeDirty = true;
                SyncRecipeCombo();
                if (_initialized) { ResolveRecipe(); Log(LogLevel.Info, "Analiz yöntemi: " + _recipe.DisplayText); SaveOwnState(); RequestEvaluate(); }
            }
        }

        [Category("Ölçüm"), DefaultValue("")]
        [Description("Reçete kütüphanesi klasörü. Boş = C:\\Repos varsayılanı (%AppData%\\AcousticMeasurements\\Recipes).")]
        public string RecipeFolder
        {
            get => _recipeFolder;
            set { _recipeFolder = value?.Trim() ?? ""; _recipeDirty = true; if (_initialized) RequestEvaluate(); }
        }

        [Category("Ölçüm"), DefaultValue("")]
        [Description("Koşu klasörlerinin kökü (GetContext().SaveRun). Boş = C:\\Repos varsayılanı (%AppData%\\PulseSweep) — " +
                     "Workbench 'Kayıtlar' sekmesi ve Offline Analysis aynı yeri görür.")]
        public string RunRoot { get => _runRoot; set => SetFolder(ReferenceSetFolderKind.Runs, value, fromUi: false); }

        [Category("Ölçüm"), DefaultValue("")]
        [Description("Referans Setlerinin klasörü. Boş = <RunRoot>\\ReferenceSets. Aynı klasörü kullanan kontroller setleri paylaşır; " +
                     "her forma ayrı setler için farklı klasör verin. Kullanıcı Referans Setleri sekmesinden değiştirirse o değer (StateKey'e göre) kalıcıdır.")]
        public string ReferenceSetsFolder { get => _refSetsFolder; set => SetFolder(ReferenceSetFolderKind.ReferenceSets, value, fromUi: false); }

        [Category("Ölçüm"), DefaultValue("")]
        [Description("HUT serilerinin klasörü (hut-series.json, konum başına kalibrasyon dosyaları). Boş = <RunRoot>\\HutSeries.")]
        public string HutSeriesFolder { get => _hutSeriesFolder; set => SetFolder(ReferenceSetFolderKind.HutSeries, value, fromUi: false); }

        /// <summary>
        /// Referans ve HUT ölçümlerinin yapıldığı havuz (ör. "Havuz-1", "Büyük havuz"). Referans Setine ve HUT serisine yazılır;
        /// Referans Setleri listesinin ilk sütununda görünür. HUT serisi farklı havuzda ölçülmüş bir setle başlamaz (RS_POOL).
        /// </summary>
        [Category("Ölçüm"), DefaultValue("")]
        [Description("Ölçümün yapıldığı havuz. Referans Setine ve HUT serisine yazılır, Referans Setleri listesinin ilk sütununda görünür. " +
                     "HUT serisi farklı havuzda ölçülmüş setle başlamaz.")]
        public string PoolName
        {
            get => _poolName;
            set { _poolName = value?.Trim() ?? ""; }
        }
        private string _poolName = "";

        /// <summary>Kullanılan klasörler (boş ayarlar çözülmüş hâliyle).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ReferenceSetFolders EffectiveFolders
        {
            get
            {
                string runs = AcousticMeasurements.Ui.SweepCommon.Services.MeasurementRunStore.ResolveRoot(string.IsNullOrWhiteSpace(_runRoot) ? null : _runRoot);
                return new ReferenceSetFolders(
                    runs,
                    string.IsNullOrWhiteSpace(_refSetsFolder) ? System.IO.Path.Combine(runs, ReferenceSetStore.FolderName) : System.IO.Path.GetFullPath(_refSetsFolder),
                    string.IsNullOrWhiteSpace(_hutSeriesFolder) ? System.IO.Path.Combine(runs, "HutSeries") : System.IO.Path.GetFullPath(_hutSeriesFolder),
                    string.IsNullOrWhiteSpace(_runRoot), string.IsNullOrWhiteSpace(_refSetsFolder), string.IsNullOrWhiteSpace(_hutSeriesFolder),
                    _runRootOverride != null || _refSetsOverride != null || _hutOverride != null);
            }
        }

        /// <summary>Ekrandan seçilen klasörleri bırakır; tasarımcı / kod değerlerine döner.</summary>
        public void ResetFolders()
        {
            if (IsSeriesActive) throw new InvalidOperationException("Seri sürerken klasör değiştirilemez.");
            _runRootOverride = _refSetsOverride = _hutOverride = null;
            ApplyFolders();
            SaveOwnState();
        }

        /// <param name="fromUi">true = kullanıcı sekmeden seçti (kalıcı, tasarımcı değerinin önüne geçer).</param>
        private void SetFolder(ReferenceSetFolderKind kind, string? value, bool fromUi)
        {
            if (IsSeriesActive) throw new InvalidOperationException("Seri sürerken klasör değiştirilemez.");
            string v = value?.Trim() ?? "";
            if (fromUi || _initialized)
            {
                // Çalışırken ve ekrandan: kullanıcı / kod tercihi; kalıcı durumda saklanır.
                if (kind == ReferenceSetFolderKind.Runs) _runRootOverride = v;
                else if (kind == ReferenceSetFolderKind.ReferenceSets) _refSetsOverride = v;
                else _hutOverride = v;
            }
            else
            {
                if (kind == ReferenceSetFolderKind.Runs) _designRunRoot = v;
                else if (kind == ReferenceSetFolderKind.ReferenceSets) _designRefSetsFolder = v;
                else _designHutSeriesFolder = v;
            }
            ApplyFolders();
            if (_initialized) SaveOwnState();
        }

        private void ApplyFolders()
        {
            _runRoot = _runRootOverride ?? _designRunRoot;
            _refSetsFolder = _refSetsOverride ?? _designRefSetsFolder;
            _hutSeriesFolder = _hutOverride ?? _designHutSeriesFolder;
            _subPanel.RunRoot = _runRoot;
            if (_initialized) _refSets.Reload();
        }

        /// <summary>Çözülmüş analiz yöntemi (son değerlendirmedeki).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public RecipeChoice Recipe => _recipe;

        [Category("Havuz / Konum"), DefaultValue(true),
         Description("Havuz / Konum'daki TX/RX satır etiketleri ölçüm türüne göre kendiliğinden yazılsın " +
                     "(RVS: referans projektör / ölçülen hidrofon · TVR: ölçülen projektör / referans hidrofon).")]
        public bool AutoPositionLabels { get => _autoPositionLabels; set { _autoPositionLabels = value; ApplyKindToChildren(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Yöntem/adım seçicileri (gizliyken Method/Step özellikleriyle belirlenir).")]
        public bool ShowMethodSelector { get => _showMethodSelector; set { _showMethodSelector = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Hazır olma rozeti ve özet metni.")]
        public bool ShowReadinessBadge { get => _showBadge; set { _showBadge = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("'Ölçümü Başlat' düğmesi.")]
        public bool ShowStartButton { get => _showStart; set { _showStart = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Hazır olma kalemleri listesi (eksik / uyarı / hata).")]
        public bool ShowReadinessPanel { get => _showReadiness; set { _showReadiness = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Hazır olma listesi açık mı (başlıktaki 'Ayrıntılar' ile de açılıp kapanır).")]
        public bool ReadinessPanelExpanded { get => _readinessExpanded; set { _readinessExpanded = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(130), Description("Hazır olma listesinin yüksekliği (piksel).")]
        public int ReadinessPanelHeight { get => _readinessHeight; set { _readinessHeight = Math.Max(40, value); ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("Bilgi (✓) kalemleri de listelensin; kapalıyken yalnız eksik/uyarı/hata.")]
        public bool ReadinessShowInfoItems { get => _showInfoItems; set { _showInfoItems = value; RefreshReadinessUi(); } }

        [Category("Görünüm"), DefaultValue(true), Description("'RVS Tx Vp Hesaplaması' sekmesi.")]
        public bool ShowTxVpTab { get => _showTxVpTab; set { _showTxVpTab = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("'Kalibrasyon Arama/Gözlem' sekmesi.")]
        public bool ShowCalibrationTab { get => _showCalibrationTab; set { _showCalibrationTab = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("'Signal Editor' sekmesi.")]
        public bool ShowSignalEditorTab { get => _showSignalTab; set { _showSignalTab = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(true), Description("'Havuz / Konum' sekmesi.")]
        public bool ShowPoolGeometryTab { get => _showPoolTab; set { _showPoolTab = value; ApplyVisibility(); } }

        [Category("Ölçüm"), DefaultValue(false), Description("RX sayısal sensörden (Ethernet, FTDI …), TX DAQ'tan. Açıkken Filtre / Ön Amfi kalibrasyonu " +
            "zincire girmez (RX kazancı RxCapture.InputGainDb), hazır olma listesi bunu bilir; GetContext().ToMeasurementSetup() ve ctx.Acquisition buna göre.")]
        public bool DigitalRxSensor { get => _digitalRx; set { _digitalRx = value; RequestEvaluate(); } }

        [Category("Görünüm"), DefaultValue(true), Description("En üstteki özet şeridi (ölçüm, ürün, seri no, kriter, hazır olma, son sonuç).")]
        public bool ShowSummaryStrip { get => _showStrip; set { _showStrip = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(SummaryStripStyle.Tiles), Description("Özet şeridinin biçimi: Tiles (kutucuk), Compact (çip), StatusBar (ince çubuk).")]
        public SummaryStripStyle SummaryStripStyle
        {
            get => _strip.StripStyle;
            set { _strip.StripStyle = value; ApplyVisibility(); }
        }

        [Category("Görünüm"), DefaultValue(true), Description("Operatör özet şeridini sağ tık menüsüyle gizleyip biçimini / kalemlerini değiştirebilsin (seçim saklanır).")]
        public bool AllowSummaryStripMenu { get => _allowStripMenu; set => _allowStripMenu = value; }

        [Category("Görünüm"), DefaultValue(SummaryItems.All), Description("Özet şeridinde gösterilecek kalemler.")]
        public SummaryItems SummaryStripItems { get => _strip.Items; set => _strip.Items = value; }

        /// <summary>Kontrolün kendi özet şeridi (biçim, kalemler). Başka bir forma şerit koymak için yeni bir
        /// <see cref="MeasurementSummaryStrip"/> oluşturup <c>Source = bu kontrol</c> verin ve <see cref="ShowSummaryStrip"/>'i kapatın.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementSummaryStrip SummaryStrip => _strip;

        [Category("Görünüm"), DefaultValue(true), Description("'Test Ayarları' sekmesi: ürün şablonu, Ölçüm Bilgileri, cihazlar, geçti/kaldı kriterleri. Kapalıyken GetContext().Test null olur.")]
        public bool ShowTestSettingsTab { get => _showTestTab; set { _showTestTab = value; ApplyVisibility(); RequestEvaluate(); } }

        /// <summary>Test Ayarları kontrolü (ürün, Ölçüm Bilgileri, cihazlar, kriterler, son değerlendirme).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TestSettingsControl TestSettings => _test;

        /// <summary>
        /// Kalibrasyon Arama/Gözlem ▸ "Referans Setleri" sekmesi: görünürlük, etkinlik ve bölgeler (rol sekmelerindeki
        /// <c>CalibrationBrowser.TxProjektor</c> … ile aynı desen). Tasarımcı iç içe yazar: <c>ReferansSetleri.ShowChart = false</c>.
        /// </summary>
        [Category("Görünüm"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Kalibrasyon Arama/Gözlem ▸ 'Referans Setleri' sekmesi (yalnız RVS + referans hidrofonla karşılaştırma yönteminde görünür): " +
                     "görünürlük, etkinlik ve bölgeler (ShowSetList, ShowChart, ShowChartOptions, ShowDetails, düğmeler …).")]
        public ReferenceSetTabOptions ReferansSetleri => _refSetsOptions;

        /// <summary>
        /// Ana sekmelerin görünen adları, simgeleri ve durum noktaları. Rol sekmelerinin adları <c>CalibrationBrowser.&lt;Rol&gt;.Title</c>,
        /// Referans Setleri <c>ReferansSetleri.Title</c>, Havuz / Konum'un iç sekmeleri <c>PoolGeometry.SectionTabTitle</c> ….
        /// </summary>
        [Category("Görünüm"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Ana sekmeler: görünen adlar (boş = varsayılan), simgeler, durum noktaları (yeşil / sarı / kırmızı; ayrıntı sekme ipucunda).")]
        public MainTabOptions Sekmeler => _tabOptions;

        private TabPage PageOf(ReferenceCalibrationTab t) => t switch
        {
            ReferenceCalibrationTab.RvsTxVp => _txVpPage,
            ReferenceCalibrationTab.Calibration => _calibrationPage,
            ReferenceCalibrationTab.SignalEditor => _signalPage,
            ReferenceCalibrationTab.PoolGeometry => _poolPage,
            ReferenceCalibrationTab.TestSettings => _testPage,
            _ => _subPage
        };

        private void ApplyTabDecorations()
        {
            foreach (ReferenceCalibrationTab t in Enum.GetValues(typeof(ReferenceCalibrationTab)))
            {
                var p = PageOf(t);
                string title = _tabOptions.TitleOf(t);
                if (p.Text != title) p.Text = title;
            }
            string rs = _refSetsOptions.Title.Length > 0 ? _refSetsOptions.Title : "Referans Setleri";
            if (_refSetsPage.Text != rs) _refSetsPage.Text = rs;
            _tabDecorator.ShowIcons = _calibration.ShowTabIcons = _tabOptions.ShowIcons;
            _tabDecorator.ShowStatus = _calibration.ShowTabStatus = _tabOptions.ShowStatus;
        }

        private void UpdateTabStatuses(ValidationReport report)
        {
            try
            {
                var main = TabStatusMap.ForMainTabs(report);
                foreach (ReferenceCalibrationTab t in Enum.GetValues(typeof(ReferenceCalibrationTab)))
                {
                    var info = main.TryGetValue(t, out var v) ? v : new TabStatusInfo(TabStatus.None, "");
                    _tabDecorator.SetStatus(PageOf(t), info.Status, info.Tip.Length > 0 ? info.Tip : null);
                }
                bool direct = _kind == AcousticMeasurementKind.Tvr || _method == RvsCalibrationMethod.KnownProjector;
                var roles = TabStatusMap.ForRoles(report, direct, _signal.OutputAmplitudeSource == PulseSignalGenerator.Domain.Enums.TxAmplitudeSource.CalculatedTx);
                foreach (CalibrationRole r in new[] { CalibrationRole.Projector, CalibrationRole.Hydrophone, CalibrationRole.PowerAmplifier,
                                                      CalibrationRole.FilterPreAmplifier, CalibrationRole.ReferenceHydrophone })
                {
                    if (roles.TryGetValue(r, out var v)) _calibration.SetRoleTabStatus(r, v.Status, v.Tip);
                    else _calibration.SetRoleTabStatus(r, TabStatus.None, "Bu ölçümde kullanılmaz.");
                }
            }
            catch { /* sekme süsü değerlendirmeyi bozmaz */ }
        }

        /// <summary><see cref="ReferansSetleri"/>.ShowTab'ın kısa yolu (kodla). Tasarımcı yazmaz; değer iç içe serileştirilir.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowReferenceSetsTab { get => _refSetsOptions.ShowTab; set => _refSetsOptions.ShowTab = value; }

        /// <summary>Referans Setleri paneli (Kalibrasyon Arama/Gözlem ▸ Referans Setleri).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ReferenceSetBrowserPanel ReferenceSets => _refSets;

        /// <summary>
        /// HUT serisinde kullanılacak Referans Setinin kimliği (Kalibrasyon Arama ▸ Referans Setleri'nden seçilir, kalıcı).
        /// null = kullanılabilir en yeni set. <see cref="HutSeriesStart.ReferenceSet"/> doluysa o kullanılır.
        /// </summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? SelectedReferenceSetId
        {
            get => _selectedReferenceSetId;
            set => _refSets.SelectedId = value;          // olay OnReferenceSetSelectionChanged'e gelir
        }

        /// <summary><see cref="SelectedReferenceSetId"/> değişti (kullanıcı ya da kod).</summary>
        [Category("Ölçüm"), Description("HUT serisinde kullanılacak Referans Seti seçimi değişti.")]
        public event EventHandler? ReferenceSetSelectionChanged;

        /// <summary>
        /// HUT serisinde kullanılacak set: seçili set (kullanılabilir olmasa da; HUT denetimleri engeller) ya da kullanılabilir
        /// en yeni set; yoksa null. Seçili set diskte yoksa <see cref="InvalidOperationException"/>.
        /// </summary>
        public ReferenceSet? GetSelectedReferenceSet() => ReferenceSetView.Resolve(GetReferenceSetStore(), _selectedReferenceSetId);

        private void SetSelectedReferenceSetSilently(string id)
        {
            _refSets.SelectedIdChanged -= OnReferenceSetSelectionChanged;
            try { _refSets.SelectedId = id; _selectedReferenceSetId = _refSets.SelectedId; }
            finally { _refSets.SelectedIdChanged += OnReferenceSetSelectionChanged; }
        }

        private void OnReferenceSetSelectionChanged(object? sender, EventArgs e)
        {
            _selectedReferenceSetId = _refSets.SelectedId;
            SaveOwnState();
            ReferenceSetSelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        [Category("Görünüm"), DefaultValue(true), Description("'Yerine Koyma' sekmesi (yalnız RVS + yerine koyma yönteminde görünür).")]
        public bool ShowSubstitutionTab { get => _showSubstitutionTab; set { _showSubstitutionTab = value; ApplyVisibility(); } }

        [Category("Ölçüm"), DefaultValue(true),
         Description("Mesafe, su sıcaklığı, ortalama derinlik ve yankısız süre Havuz / Konum'dan alınsın. Kapalıyken RVS Tx Vp'de elle girilir " +
                     "ve hazır olma listesinde geometri kalemleri yer almaz.")]
        public bool UsePoolGeometry
        {
            get => _usePoolGeometry;
            set { _usePoolGeometry = value; ApplyGeometryToTxVp(); RequestEvaluate(); }
        }

        [Category("Görünüm"), DefaultValue(ReferenceCalibrationTab.RvsTxVp), Description("Açılışta seçili sekme.")]
        public ReferenceCalibrationTab SelectedTab
        {
            get => _selectedTab;
            set { _selectedTab = value; SelectTabPage(value); }
        }

        [Category("Görünüm"), DefaultValue(true), Description("Alttaki log görünümü.")]
        public bool ShowLog { get => _showLog; set { _showLog = value; ApplyVisibility(); } }

        [Category("Görünüm"), DefaultValue(120), Description("Log görünümünün yüksekliği (piksel).")]
        public int LogHeight { get => _logHeight; set { _logHeight = Math.Max(40, value); ApplyVisibility(); } }

        // ═══════════════════════════════════════════════════════════════════
        //  Tasarımcı: alt kontroller (iç içe özellik düzenleme)
        // ═══════════════════════════════════════════════════════════════════

        [Category("Alt Kontroller"), TypeConverter(typeof(ExpandableObjectConverter))]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Kalibrasyon Arama/Gözlem kontrolü — bölgelerinin Show* özellikleri burada.")]
        public CalibrationBrowserControl CalibrationBrowser => _calibration;

        [Category("Alt Kontroller"), TypeConverter(typeof(ExpandableObjectConverter))]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("RVS Tx Vp Hesaplaması kontrolü — zincir parametreleri ve Show* özellikleri burada.")]
        public RvsTxVpControl RvsTxVp => _txVp;

        [Category("Alt Kontroller"), TypeConverter(typeof(ExpandableObjectConverter))]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Signal Editor kontrolü (PSG sweep + pulse editörleri).")]
        public SignalEditorControl SignalEditor => _signal;

        [Category("Alt Kontroller"), TypeConverter(typeof(ExpandableObjectConverter))]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Havuz / Konum kontrolü — konum etiketleri ve Show* özellikleri burada.")]
        public PoolGeometryControl PoolGeometry => _pool;

        [Category("Alt Kontroller"), TypeConverter(typeof(ExpandableObjectConverter))]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Log görünümü (MinimumLevel, MaxEntries…).")]
        public LogView LogView => _log;

        // ═══════════════════════════════════════════════════════════════════
        //  Yaşam döngüsü
        // ═══════════════════════════════════════════════════════════════════

        private bool IsDesignTime =>
            DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime || (Site?.DesignMode ?? false);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Start();
            var form = FindForm();
            if (form != null && !_closingHooked && !IsDesignTime)
            {
                _closingHooked = true;
                form.FormClosing += (s, ev) => SaveState();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _evalTimer.Stop();
                _evalTimer.Dispose();
                _headerTip.Dispose();
                _calibration.Context.Changed -= OnCalibrationChanged;
                _signalPlan.Changed -= OnPlanChanged;
                if (_session != null) _session.Changed -= OnSessionChanged;
            }
            base.Dispose(disposing);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kablolama
        // ═══════════════════════════════════════════════════════════════════

        private void WireEvents()
        {
            _calibration.LogMessage += (s, e) => Forward(e.Entry);
            _txVp.LogMessage += (s, e) => Forward(e.Entry);
            _signal.LogMessage += (s, e) => Forward(e.Entry);
            _pool.LogMessage += (s, e) => Forward(e.Entry);
            _subPanel.LogMessage += (s, e) => Forward(e.Entry);
            _test.LogMessage += (s, e) => Forward(e.Entry);
            _test.Changed += (s, e) => RequestEvaluate();
            _test.EvaluationShown += (s, e) => SummaryChanged?.Invoke(this, EventArgs.Empty);
            _subPanel.CalibrationExported += (s, path) =>
            {
                try { _calibration.Rescan(); } catch (Exception ex) { Log(LogLevel.Warning, "Kalibrasyon klasörü yeniden taranamadı: " + ex.Message); }
            };
            _pool.GeometryChanged += (s, e) => { ApplyGeometryToTxVp(); RequestEvaluate(); };

            _calibration.Context.Changed += OnCalibrationChanged;
            _calibration.CalibrationContextChanged += (s, e) => { CalibrationContextChanged?.Invoke(this, EventArgs.Empty); RequestEvaluate(); };
            _calibration.CalibrationApplied += (s, e) => RequestEvaluate();

            _txVp.ProviderChanged += (s, e) => _signal.RefreshCalculatedTx();
            _txVp.Calculated += (s, e) => { TxVpCalculated?.Invoke(this, e); RequestEvaluate(); };

            _signal.PlanChanged += (s, e) => { SignalPlanChanged?.Invoke(this, EventArgs.Empty); UpdatePoolPlan(); RequestEvaluate(); };
            _signal.ValidationSummaryChanged += (s, e) => RequestEvaluate();
            _signalPlan.Changed += OnPlanChanged;

            _kindCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressUi) return;
                Kind = _kindCombo.SelectedIndex == 1 ? AcousticMeasurementKind.Tvr : AcousticMeasurementKind.Rvs;
            };
            _methodCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_kind == AcousticMeasurementKind.Tvr) return;
                if (_suppressUi) return;
                Method = _methodCombo.SelectedIndex == 1 ? RvsCalibrationMethod.ReferenceSubstitution : RvsCalibrationMethod.KnownProjector;
            };
            _stepCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressUi) return;
                Step = _stepCombo.SelectedIndex == 1 ? SubstitutionStep.Test : SubstitutionStep.Reference;
            };
            _recipeCombo.DropDown += (s, e) => ReloadRecipeList();
            _recipeCombo.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressUi || !(_recipeCombo.SelectedItem is RecipeListItem it)) return;
                RecipeKey = it.Key;
            };
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressUi) return;
                if (_tabs.SelectedTab == _txVpPage) _selectedTab = ReferenceCalibrationTab.RvsTxVp;
                else if (_tabs.SelectedTab == _calibrationPage) _selectedTab = ReferenceCalibrationTab.Calibration;
                else if (_tabs.SelectedTab == _signalPage) _selectedTab = ReferenceCalibrationTab.SignalEditor;
                else if (_tabs.SelectedTab == _poolPage) _selectedTab = ReferenceCalibrationTab.PoolGeometry;
                else if (_tabs.SelectedTab == _subPage) _selectedTab = ReferenceCalibrationTab.Substitution;
                else if (_tabs.SelectedTab == _testPage) _selectedTab = ReferenceCalibrationTab.TestSettings;
                SaveOwnState();
            };
            _detailsButton.Click += (s, e) => { ReadinessPanelExpanded = !ReadinessPanelExpanded; SaveOwnState(); };
            _startButton.Click += (s, e) => RequestMeasurement();
        }

        private void OnCalibrationChanged(object? sender, EventArgs e)
        {
            RequestEvaluate();
            if (_initialized) _test.RefreshCalibrationDevices();   // kendi içinde UI iş parçacığına geçer
        }
        private void OnPlanChanged(object? sender, EventArgs e) => RequestEvaluate();

        /// <summary>
        /// Oturum değişti (koşu kaydı, etiket, yükleme, yeni oturum …). Ölçüm iş parçacığından gelebilir (SaveRun):
        /// rol Referans → Test geçişi başlıktaki "Adım" seçicisine yansıtılır.
        /// </summary>
        private void OnSessionChanged(object? sender, EventArgs e)
        {
            if (IsDisposed || _session == null) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(() => OnSessionChanged(sender, e))); } catch (InvalidOperationException) { }
                return;
            }
            var step = _session.Role == SubstitutionRole.Test ? SubstitutionStep.Test : SubstitutionStep.Reference;
            if (step != _step)
            {
                _step = step;
                OnMethodOrStepChanged();
            }
            else RequestEvaluate();
        }

        private void RequestEvaluate()
        {
            if (!_initialized || IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(RequestEvaluate)); } catch (InvalidOperationException) { }
                return;
            }
            _txDirty = true;
            _evalTimer.Stop();
            _evalTimer.Start();
        }

        /// <summary>Signal Editor'den TX paketini üretir (değişiklik olduysa) ve DAQ / PA tepe değerlerini hesaplar.</summary>
        private void RefreshTxPackage()
        {
            if (!_txDirty) return;
            _txDirty = false;
            _txPackage = null; _txPlan = null; _txLimits = null;
            if (_signal.Segments.Count == 0) return;
            try
            {
                // YAN ETKİSİZ: BuildTxSignal() doğrulama olayı yayar → PlanChanged → yeniden değerlendirme → döngü
                // (Tx Vp tablosu her 150 ms'de yeniden kuruluyordu).
                _txPackage = _signal.TryPeekTxSignal();
                if (_txPackage == null) return;
                _txPlan = AcousticMeasurements.Ui.DaqSweep.Services.PsgDaqPlanMapper.Map(_txPackage);
                _txLimits = TxLimitCheck.Compute(_txPlan, _calibration.Context.PowerAmplifierGain, RvsCalibrationContext.DefaultPowerAmpGainDb);
            }
            catch (Exception)
            {
                // Geçersiz plan / Calculated Tx hazır değil: ilgili kalemler (SIG_ERRORS, TXVP_NOT_READY) zaten raporlar.
                _txPackage = null; _txPlan = null; _txLimits = null;
            }
        }

        private void OnMethodOrStepChanged()
        {
            SyncSelectorsFromFields();
            ApplyKindToChildren();
            ApplyVisibility();
            if (!_initialized) return;
            _test.RefreshCalibrationDevices();                   // ilgili kalibrasyon rolleri ölçüme göre değişir
            Log(LogLevel.Info, "Yöntem: " + RvsReadinessEvaluator.MethodDisplayName(_kind, _method, _step));
            MethodChanged?.Invoke(this, EventArgs.Empty);
            EvaluateNow();
            SaveOwnState();
        }

        private void SaveOwnState()
        {
            if (!_initialized || IsDesignTime || !PersistState) return;
            new ReferenceCalibrationRvsState
            {
                Kind = _kind,
                Method = _method,
                Step = _step,
                SelectedTab = _selectedTab,
                ReadinessExpanded = _readinessExpanded,
                ShowSummaryStrip = _stripTouched ? _showStrip : (bool?)null,
                SummaryStripStyle = _stripTouched ? _strip.StripStyle : (SummaryStripStyle?)null,
                SummaryStripItems = _stripTouched ? _strip.Items : (SummaryItems?)null,
                RecipeKey = string.IsNullOrWhiteSpace(_recipeKey) ? RecipeCatalog.DefaultKey : _recipeKey,
                ReferenceSetId = _selectedReferenceSetId,
                RunRootOverride = _runRootOverride,
                ReferenceSetsFolderOverride = _refSetsOverride,
                HutSeriesFolderOverride = _hutOverride
            }.Save(StateKey);
        }

        private void SyncSelectorsFromFields()
        {
            _suppressUi = true;
            try
            {
                _kindCombo.SelectedIndex = _kind == AcousticMeasurementKind.Tvr ? 1 : 0;
                var items = _kind == AcousticMeasurementKind.Tvr ? TvrMethodItems : RvsMethodItems;
                if (_methodCombo.Items.Count != items.Length || !Equals(_methodCombo.Items[0], items[0]))
                {
                    _methodCombo.Items.Clear();
                    _methodCombo.Items.AddRange(items);
                }
                _methodCombo.SelectedIndex = _kind == AcousticMeasurementKind.Tvr ? 0
                                           : _method == RvsCalibrationMethod.ReferenceSubstitution ? 1 : 0;
                _methodCombo.Enabled = _kind == AcousticMeasurementKind.Rvs;
                _stepCombo.SelectedIndex = _step == SubstitutionStep.Test ? 1 : 0;
            }
            finally { _suppressUi = false; }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Değerlendirme girdileri
        // ═══════════════════════════════════════════════════════════════════

        private RvsReadinessInputs BuildInputs()
        {
            var calc = _txVp.Calculator;
            var segments = _signal.Segments;
            RefreshTxPackage();
            if (_recipeDirty) ResolveRecipe();
            return new RvsReadinessInputs
            {
                DigitalRx = _digitalRx,
                TxLimits = _txLimits,
                EchoFreeTimeSec = _usePoolGeometry ? _pool.EchoFreeTimeSec : double.NaN,
                Recipe = _recipe,
                TestIssues = _showTestTab
                    ? TestSettingsCheck.Check(_test.CreateSnapshot(), RvsCalibrationContext.QuantityOf(_kind), segments.Select(s => s.Frequency),
                                              IsSubstitution, _step == SubstitutionStep.Reference, _test.RequireSerialNo,
                                              _test.BlockExpiredDevices || _calibration.ExpiredCalibrationPolicy == CalPolicy.Block)
                    : null,
                SubstitutionIssues = IsSubstitution && _session != null
                    ? _session.Check(_calibration.Context, segments.Select(s => s.Frequency),
                                     _usePoolGeometry && _pool.GeometryValid ? _pool.TxRxDistanceM : double.NaN,
                                     RxChainGainDb(), PaGainDb())
                    : null,
                SegmentSpecs = segments.Select(s => new SegmentSpec
                {
                    FrequencyHz = s.Frequency,
                    PulseWidthSec = s.PulseWidth / 1000.0,
                    // PSG'de TaperPercent adına rağmen ORANDIR (0–1): WindowFunctionService ve C:\Repos PsgSegmentMapper (WindowAlpha) böyle kullanır.
                    TaperFraction = s.WindowType == PulseSignalGenerator.Domain.Enums.WindowTypes.Tukey ? Math.Max(0.0, Math.Min(1.0, s.TaperPercent)) : 0.0,
                    SampleRateHz = s.SampleRate
                }).ToList(),
                DaqMaxOutputVp = _daqMaxOutputVp,
                PaMaxOutputVp = _calibration.Context.PowerAmplifierMaxOutputVp,
                Kind = _kind,
                Method = _method,
                Step = _step,
                Calibration = _calibration.Context,
                BlockExpiredCalibration = _calibration.ExpiredCalibrationPolicy == CalPolicy.Block,
                ActiveFiles = CollectActiveFiles(),
                UsesCalculatedTx = _signal.OutputAmplitudeSource == PulseSignalGenerator.Domain.Enums.TxAmplitudeSource.CalculatedTx,
                SegmentCount = segments.Count,
                SegmentFrequenciesHz = segments.Select(s => s.Frequency).ToList(),
                SignalErrorCount = _signal.ValidationErrorCount,
                SignalWarningCount = _signal.ValidationWarningCount,
                TxVpReady = _txVp.IsReady,
                TxVpSummaryLevel = calc.SummaryLevel,
                TxVpWarning = calc.WarningMessage,
                TxVpResultCount = _txVp.Results.Count,
                GeometryValid = _usePoolGeometry ? _pool.GeometryValid : (bool?)null,
                GeometryText = _pool.Model.GeometryText,
                EfzErrorCount = _usePoolGeometry ? _pool.Model.CountStatus(AcousticMeasurements.Physics.EfzStatus.Error) : 0,
                EfzWarningCount = _usePoolGeometry ? _pool.Model.CountStatus(AcousticMeasurements.Physics.EfzStatus.Warning) : 0,
                EfzWorstReason = _pool.Model.Timeline.OrderByDescending(t => t.Status).FirstOrDefault(t => t.Status != AcousticMeasurements.Physics.EfzStatus.Ok)?.Reason
            };
        }

        /// <summary>
        /// Bu koşunun RX zinciri kazancı (referans ↔ test karşılaştırması için): yalnız Filtre / Ön Amfi kalibrasyonu seçiliyse
        /// (analog zincir). Sayısal sensörde kazanç kayıtta bellidir; fark sonuç hesabında not olarak yazılır.
        /// </summary>
        private Func<double, double>? RxChainGainDb()
        {
            var g = _calibration.Context.FilterPreAmplifierGain;
            if (g == null) return null;
            return f => { try { double l = g.LinearGain(f); return l > 0 ? 20.0 * Math.Log10(l) : double.NaN; } catch { return double.NaN; } };
        }

        private Func<double, double> PaGainDb()
        {
            var g = _calibration.Context.PowerAmplifierGain;
            if (g == null) return f => RvsCalibrationContext.DefaultPowerAmpGainDb;
            return f => { try { double l = g.LinearGain(f); return l > 0 ? 20.0 * Math.Log10(l) : double.NaN; } catch { return double.NaN; } };
        }

        /// <summary>Signal Editor planını Havuz / Konum zamanlama değerlendirmesine verir (PSG PW/PRI ms → s).</summary>
        private void UpdatePoolPlan()
        {
            if (!_initialized) return;
            _pool.SetPlan(_signal.Segments.Select((s, i) => new AcousticMeasurements.Physics.EfzSegmentInput
            {
                SegmentIndex = i,
                FrequencyHz = s.Frequency,
                PulseWidthSec = s.PulseWidth / 1000.0,
                PriSec = s.PulseRepetitionInterval / 1000.0
            }));
        }

        /// <summary>Geçerli geometri → RVS Tx Vp (mesafe, su sıcaklığı, ortalama derinlik; alanlar kilitlenir).</summary>
        private void ApplyGeometryToTxVp()
        {
            if (!_initialized) return;
            if (_usePoolGeometry && _pool.GeometryValid)
                _txVp.ApplyGeometry(_pool.TxRxDistanceM, _pool.Model.TemperatureC, _pool.MeanDepthM);
            else
                _txVp.ReleaseGeometry();
        }

        /// <summary>Ölçüm türüne göre sekme başlığı ve Havuz / Konum TX/RX etiketleri.</summary>
        private void ApplyKindToChildren()
        {
            bool tvr = _kind == AcousticMeasurementKind.Tvr;
            _txVpPage.Text = tvr ? "TVR Tx Vp Hesaplaması" : "RVS Tx Vp Hesaplaması";
            _pool.LabelsManagedExternally = _autoPositionLabels;
            if (!_autoPositionLabels) return;
            if (tvr)
            {
                _pool.TxPositionLabel = "TX · ölçülen projektör (m)";
                _pool.RxPositionLabel = "RX · referans hidrofon (m)";
            }
            else if (_method == RvsCalibrationMethod.ReferenceSubstitution)
            {
                _pool.TxPositionLabel = "TX · projektör (m)";
                _pool.RxPositionLabel = "RX · referans / test hidrofonu (m)";
            }
            else
            {
                _pool.TxPositionLabel = "TX · referans projektör (m)";
                _pool.RxPositionLabel = "RX · ölçülen hidrofon (m)";
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Özet şeridi kaynağı
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Özet değişti (hazır olma değerlendirmesi, Test Ayarları, son sonuç).</summary>
        [Category("Ölçüm"), Description("Özet şeridinin içeriği değişti.")]
        public event EventHandler? SummaryChanged;

        /// <summary>Özet şeridinin kalemleri (sırasıyla).</summary>
        public IReadOnlyList<SummaryEntry> GetSummary()
        {
            var list = new List<SummaryEntry>();
            string kind = _kind == AcousticMeasurementKind.Tvr ? "TVR" : "RVS";
            list.Add(new SummaryEntry(SummaryItems.Measurement, "Ölçüm", kind, RvsReadinessEvaluator.MethodDisplayName(_kind, _method, _step)));
            if (_showTestTab)
            {
                var p = _test.Product;
                list.Add(p == null
                    ? new SummaryEntry(SummaryItems.Product, "Ürün", "—", "şablon uygulanmadı")
                    : new SummaryEntry(SummaryItems.Product, "Ürün", p.Id + (string.IsNullOrWhiteSpace(p.Model) ? "" : " · " + p.Model),
                                       string.IsNullOrWhiteSpace(p.Name) ? "Rev " + p.Revision : p.Name));
                var info = _test.GetInfo();
                bool serialMissing = string.IsNullOrWhiteSpace(info.SerialNo);
                bool serialNeeded = _test.RequireSerialNo && !(IsSubstitution && _step == SubstitutionStep.Reference);
                list.Add(new SummaryEntry(SummaryItems.SerialNo, "Seri No", serialMissing ? "girilmedi" : info.SerialNo,
                                          string.IsNullOrWhiteSpace(info.OperatorName) ? "" : "operatör: " + info.OperatorName,
                                          serialMissing && serialNeeded ? BadgeKind.Warning : BadgeKind.Neutral));
                var c = _test.Criteria;
                list.Add(c == null
                    ? new SummaryEntry(SummaryItems.Criteria, "Kriter", "yok", "değerlendirilmez")
                    : new SummaryEntry(SummaryItems.Criteria, "Kriter", (string.IsNullOrWhiteSpace(c.Name) ? "(adsız)" : c.Name) + (string.IsNullOrWhiteSpace(c.Version) ? "" : " v" + c.Version),
                                       c.Rules.Count + " kural" + (c.RequiredFrequenciesHz.Count > 0 ? " · " + c.RequiredFrequenciesHz.Count + " zorunlu f" : "")));
            }
            var r = _report;
            var rk = r == ValidationReport.Empty ? BadgeKind.Neutral
                   : r.State == ReadinessState.Ready ? BadgeKind.Success
                   : r.State == ReadinessState.ReadyWithWarnings || r.State == ReadinessState.Incomplete ? BadgeKind.Warning : BadgeKind.Danger;
            var counts = new List<string>();
            if (r.ErrorCount > 0) counts.Add(r.ErrorCount + " hata");
            if (r.MissingCount > 0) counts.Add(r.MissingCount + " eksik");
            if (r.WarningCount > 0) counts.Add(r.WarningCount + " uyarı");
            list.Add(new SummaryEntry(SummaryItems.Readiness, "Hazır olma", r == ValidationReport.Empty ? "—" : ValidationReport.StateText(r.State),
                                      counts.Count == 0 ? (r.CanMeasure ? "ölçüm yapılabilir" : "") : string.Join(" · ", counts), rk));
            if (_showTestTab)
            {
                var ev = _test.LastEvaluation;
                list.Add(ev == null
                    ? new SummaryEntry(SummaryItems.LastResult, "Son sonuç", "—", "henüz değerlendirme yok")
                    : new SummaryEntry(SummaryItems.LastResult, "Son sonuç", ev.OverallText,
                                       ev.PassCount + " geçti · " + ev.FailCount + " kaldı" + (ev.MissingFrequenciesHz.Count > 0 ? " · " + ev.MissingFrequenciesHz.Count + " eksik f" : ""),
                                       ev.Overall switch
                                       {
                                           TestOverall.Pass => BadgeKind.Success,
                                           TestOverall.Fail => BadgeKind.Danger,
                                           TestOverall.Incomplete => BadgeKind.Warning,
                                           _ => BadgeKind.Info
                                       }));
            }
            return list;
        }

        private ContextMenuStrip BuildStripMenu()
        {
            var menu = new ContextMenuStrip();
            var show = new ToolStripMenuItem("Özet şeridini göster") { CheckOnClick = false };
            var style = new ToolStripMenuItem("Biçim");
            var tiles = new ToolStripMenuItem("Kutucuk (Tiles)");
            var compact = new ToolStripMenuItem("Çip (Compact)");
            var bar = new ToolStripMenuItem("Durum çubuğu (StatusBar)");
            style.DropDownItems.AddRange(new ToolStripItem[] { tiles, compact, bar });
            var items = new ToolStripMenuItem("Kalemler");
            var itemDefs = new (SummaryItems Item, string Text)[]
            {
                (SummaryItems.Measurement, "Ölçüm"), (SummaryItems.Product, "Ürün"), (SummaryItems.SerialNo, "Seri No"),
                (SummaryItems.Criteria, "Kriter"), (SummaryItems.Readiness, "Hazır olma"), (SummaryItems.LastResult, "Son sonuç")
            };
            foreach (var d in itemDefs)
            {
                var mi = new ToolStripMenuItem(d.Text) { Tag = d.Item };
                mi.Click += (s, e) => { _strip.Items ^= d.Item; _stripTouched = true; SaveOwnState(); };
                items.DropDownItems.Add(mi);
            }
            void SetStyle(SummaryStripStyle st) { SummaryStripStyle = st; _stripTouched = true; SaveOwnState(); }
            tiles.Click += (s, e) => SetStyle(SummaryStripStyle.Tiles);
            compact.Click += (s, e) => SetStyle(SummaryStripStyle.Compact);
            bar.Click += (s, e) => SetStyle(SummaryStripStyle.StatusBar);
            show.Click += (s, e) => { ShowSummaryStrip = !_showStrip; _stripTouched = true; SaveOwnState(); };
            menu.Items.AddRange(new ToolStripItem[] { show, style, items });
            menu.Opening += (s, e) =>
            {
                if (!_allowStripMenu) { e.Cancel = true; return; }
                show.Checked = _showStrip;
                style.Enabled = items.Enabled = _showStrip;
                tiles.Checked = _strip.StripStyle == SummaryStripStyle.Tiles;
                compact.Checked = _strip.StripStyle == SummaryStripStyle.Compact;
                bar.Checked = _strip.StripStyle == SummaryStripStyle.StatusBar;
                foreach (ToolStripMenuItem mi in items.DropDownItems) mi.Checked = (_strip.Items & (SummaryItems)mi.Tag!) != 0;
            };
            return menu;
        }

        /// <summary>Özet kalemine tıklandı.</summary>
        public void NavigateTo(SummaryItems item)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => NavigateTo(item))); return; }
            switch (item)
            {
                case SummaryItems.Readiness:
                    if (_showReadiness) { ReadinessPanelExpanded = true; SaveOwnState(); }
                    break;
                case SummaryItems.Measurement:
                    if (_kindCombo.Visible) _kindCombo.Focus();
                    break;
                default:
                    if (_showTestTab) SelectedTab = ReferenceCalibrationTab.TestSettings;
                    break;
            }
        }

        /// <summary>Test Ayarları ↔ ölçüm ayarları köprüsü.</summary>
        private sealed class TestHost : ITestSettingsHost
        {
            private readonly ReferenceCalibrationMeasurementControl _c;
            public TestHost(ReferenceCalibrationMeasurementControl c) { _c = c; }

            public string CurrentQuantity => RvsCalibrationContext.QuantityOf(_c._kind);

            public IReadOnlyList<double> CurrentFrequenciesHz =>
                _c._signal.Segments.Select(s => s.Frequency).Where(f => f > 0).Distinct().OrderBy(f => f).ToList();

            public IReadOnlyList<TestDevice> GetCalibrationDevices() =>
                TestDeviceFactory.FromCalibration(_c.CollectActiveFiles().Values, TestDeviceFactory.RelevantRoles(_c._kind, _c._method));

            public ProductDefinition CaptureProduct()
            {
                System.Text.Json.JsonElement? signal = null;
                if (_c._signal.Segments.Count > 0)
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(_c._signal.ExportSignalPlanJson());
                    signal = doc.RootElement.Clone();
                }
                return new ProductDefinition
                {
                    Measurement = _c._kind == AcousticMeasurementKind.Tvr ? "TVR" : "RVS",
                    RvsMethod = _c._kind == AcousticMeasurementKind.Tvr ? null
                              : _c._method == RvsCalibrationMethod.ReferenceSubstitution ? "ReferenceSubstitution" : "KnownProjector",
                    RecipeKey = string.IsNullOrWhiteSpace(_c._recipeKey) ? null : _c._recipeKey,
                    Signal = signal
                };
            }

            public void ApplyProduct(ProductDefinition p)
            {
                _c.Kind = string.Equals(p.Measurement, "TVR", StringComparison.OrdinalIgnoreCase) ? AcousticMeasurementKind.Tvr : AcousticMeasurementKind.Rvs;
                if (_c._kind == AcousticMeasurementKind.Rvs && !string.IsNullOrWhiteSpace(p.RvsMethod))
                    _c.Method = p.RvsMethod == "ReferenceSubstitution" ? RvsCalibrationMethod.ReferenceSubstitution : RvsCalibrationMethod.KnownProjector;
                _c.RecipeKey = p.RecipeKey ?? "";
                if (p.Signal.HasValue) _c._signal.ImportSignalPlanJson(p.Signal.Value.GetRawText());
                _c.RequestEvaluate();
            }
        }

        private Dictionary<CalibrationRole, ActiveCalibrationInfo> CollectActiveFiles()
        {
            var cal = _calibration.Context;
            var map = new Dictionary<CalibrationRole, ActiveCalibrationInfo>();
            void Add(CalibrationRole role, bool loaded, string source)
            {
                if (!loaded) return;
                var entry = _calibration.GetActiveEntry(role);
                var info = entry != null
                    ? new ActiveCalibrationInfo(role, entry.DosyaIsmi, entry.SeriNo, entry.Validity.State, entry.Validity.DisplayText)
                    : ActiveCalibrationInfo.FromFileName(role, source);
                if (info != null) map[role] = info;
            }
            Add(CalibrationRole.Projector, cal.ProjectorResponse != null, cal.ProjectorSource);
            Add(CalibrationRole.Hydrophone, cal.HydrophoneSensitivity != null, cal.HydrophoneSource);
            Add(CalibrationRole.ReferenceHydrophone, cal.ReferenceHydrophoneSensitivity != null, cal.ReferenceHydrophoneSource);
            Add(CalibrationRole.PowerAmplifier, cal.PowerAmplifierGain != null, cal.PowerAmplifierSource);
            Add(CalibrationRole.FilterPreAmplifier, cal.FilterPreAmplifierGain != null, cal.FilterPreAmplifierSource);
            return map;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Sunum
        // ═══════════════════════════════════════════════════════════════════

        private static readonly Color BadgeReady = Color.FromArgb(46, 125, 50);
        private static readonly Color BadgeWarn = Color.FromArgb(230, 140, 0);
        private static readonly Color BadgeMissing = Color.FromArgb(198, 40, 40);
        private static readonly Color BadgeInvalid = Color.FromArgb(120, 20, 20);

        private void RefreshReadinessUi()
        {
            var r = _report;
            switch (r.State)
            {
                case ReadinessState.Ready: _badge.BackColor = BadgeReady; break;
                case ReadinessState.ReadyWithWarnings: _badge.BackColor = BadgeWarn; break;
                case ReadinessState.Incomplete: _badge.BackColor = BadgeMissing; break;
                default: _badge.BackColor = BadgeInvalid; break;
            }
            _badge.Text = r == ValidationReport.Empty ? "—" : ValidationReport.StateText(r.State);
            _summary.Text = r == ValidationReport.Empty ? string.Empty : r.Summary;
            _headerTip.SetToolTip(_badge, _summary.Text);              // dar başlıkta özet gizlenince tam metin burada
            _headerTip.SetToolTip(_summary, _summary.Text);
            _header.SummaryChanged();
            _startButton.Enabled = r.CanMeasure;

            _readinessList.BeginUpdate();
            try
            {
                _readinessList.Items.Clear();
                foreach (var item in r.Items)
                {
                    if (!_showInfoItems && item.Severity == ValidationSeverity.Info) continue;
                    var lvi = new ListViewItem(new[] { item.Glyph, item.Source, item.Title, item.Message }) { Tag = item };
                    switch (item.Severity)
                    {
                        case ValidationSeverity.Error: lvi.ForeColor = BadgeInvalid; lvi.Font = new Font(_readinessList.Font, FontStyle.Bold); break;
                        case ValidationSeverity.Missing: lvi.ForeColor = BadgeMissing; break;
                        case ValidationSeverity.Warning: lvi.ForeColor = Color.FromArgb(160, 95, 0); break;
                        default: lvi.ForeColor = Color.FromArgb(70, 70, 70); break;
                    }
                    _readinessList.Items.Add(lvi);
                }
            }
            finally { _readinessList.EndUpdate(); }
        }

        private void ApplyVisibility()
        {
            _header.Visible = _showHeader;
            _header.SetShown(_kindLabel, _showKindSelector); _header.SetShown(_kindCombo, _showKindSelector);
            _header.SetShown(_recipeLabel, _showRecipeSelector); _header.SetShown(_recipeCombo, _showRecipeSelector);
            _header.SetShown(_methodLabel, _showMethodSelector); _header.SetShown(_methodCombo, _showMethodSelector);
            bool step = _showMethodSelector && _kind == AcousticMeasurementKind.Rvs && _method == RvsCalibrationMethod.ReferenceSubstitution;
            _header.SetShown(_stepLabel, step); _header.SetShown(_stepCombo, step);
            _header.SetShown(_badge, _showBadge); _header.SetShown(_summary, _showBadge);
            _header.SetShown(_startButton, _showStart);
            _header.SetShown(_detailsButton, _showReadiness);
            _detailsButton.Text = _readinessExpanded ? "Ayrıntılar ▴" : "Ayrıntılar ▾";

            bool listVisible = _showReadiness && _readinessExpanded;
            _readinessList.Visible = listVisible;
            _root.RowStyles[2] = new RowStyle(SizeType.Absolute, listVisible ? _readinessHeight : 0);
            _log.Visible = _showLog;
            _root.RowStyles[4] = new RowStyle(SizeType.Absolute, _showLog ? _logHeight : 0);
            _strip.Visible = _showStrip;
            _root.RowStyles[0] = new RowStyle(SizeType.Absolute, _showStrip ? _strip.PreferredStripHeight + _strip.Margin.Vertical : 0);

            // Sekmeler: tasarım sırasını koruyarak ekle/çıkar.
            _suppressUi = true;
            try
            {
                var wanted = new List<TabPage>();
                if (_showTxVpTab) wanted.Add(_txVpPage);
                if (_showCalibrationTab) wanted.Add(_calibrationPage);
                if (_showSignalTab) wanted.Add(_signalPage);
                if (_showPoolTab) wanted.Add(_poolPage);
                if (_showSubstitutionTab && IsSubstitution) wanted.Add(_subPage);
                _calibration.SetCustomTabVisible(_refSetsPage, _refSetsOptions.ShowTab && IsSubstitution);
                if (_showTestTab) wanted.Add(_testPage);
                bool same = _tabs.TabPages.Count == wanted.Count && wanted.Select((p, i) => _tabs.TabPages[i] == p).All(x => x);
                if (!same)
                {
                    _tabs.TabPages.Clear();
                    foreach (var p in wanted) _tabs.TabPages.Add(p);
                }
                _tabs.Visible = wanted.Count > 0;
            }
            finally { _suppressUi = false; }
            SelectTabPage(_selectedTab);
        }

        private void SelectTabPage(ReferenceCalibrationTab tab)
        {
            var page = tab == ReferenceCalibrationTab.Calibration ? _calibrationPage
                     : tab == ReferenceCalibrationTab.SignalEditor ? _signalPage
                     : tab == ReferenceCalibrationTab.PoolGeometry ? _poolPage
                     : tab == ReferenceCalibrationTab.Substitution ? _subPage
                     : tab == ReferenceCalibrationTab.TestSettings ? _testPage : _txVpPage;
            if (_tabs.TabPages.Contains(page))
            {
                _suppressUi = true;
                try { _tabs.SelectedTab = page; } finally { _suppressUi = false; }
            }
        }

        // ── Reçete seçici ──

        private sealed class RecipeListItem
        {
            public RecipeListItem(string key, string text) { Key = key; Text = text; }
            public string Key { get; }
            public string Text { get; }
            public override string ToString() => Text;
        }

        private void ResolveRecipe()
        {
            _recipeDirty = false;
            _recipe = RecipeChoice.Resolve(_recipeKey, _recipeFolder);
        }

        /// <summary>Kütüphaneyi yeniden tarar (açılır liste açılırken) — sonradan eklenen reçeteler görünür.</summary>
        private void ReloadRecipeList()
        {
            if (IsDesignTime) return;
            _suppressUi = true;
            try
            {
                _recipeCombo.BeginUpdate();
                _recipeCombo.Items.Clear();
                _recipeCombo.Items.Add(new RecipeListItem(RecipeCatalog.DefaultKey, RecipeChoice.DefaultDisplayText));
                foreach (var e in RecipeChoice.List(_recipeFolder))
                    _recipeCombo.Items.Add(new RecipeListItem(e.Key ?? e.FileName,
                        e.IsValid ? $"{e.Name} v{e.Version}  [{e.Key}]" : $"⚠ {e.FileName} — okunamıyor"));
                SelectRecipeItem();
            }
            finally { _recipeCombo.EndUpdate(); _suppressUi = false; }
        }

        private void SyncRecipeCombo()
        {
            _suppressUi = true;
            try
            {
                if (!SelectRecipeItem() && !string.IsNullOrEmpty(_recipeKey))
                {
                    // Listede yok (henüz taranmadı ya da kütüphanede yok): anahtarı göster; hazır olma listesi hatayı söyler.
                    _recipeCombo.Items.Add(new RecipeListItem(_recipeKey, _recipeKey));
                    SelectRecipeItem();
                }
            }
            finally { _suppressUi = false; }
        }

        private bool SelectRecipeItem()
        {
            string key = string.IsNullOrEmpty(_recipeKey) ? RecipeCatalog.DefaultKey : _recipeKey;
            for (int i = 0; i < _recipeCombo.Items.Count; i++)
                if (_recipeCombo.Items[i] is RecipeListItem it && string.Equals(it.Key, key, StringComparison.OrdinalIgnoreCase))
                { _recipeCombo.SelectedIndex = i; return true; }
            return false;
        }

        private void GoToSourceOfSelected()
        {
            if (_readinessList.SelectedItems.Count == 0 || !(_readinessList.SelectedItems[0].Tag is ValidationItem item)) return;
            if (item.Source == RvsReadinessEvaluator.SrcCalibration) SelectedTab = ReferenceCalibrationTab.Calibration;
            else if (item.Source == RvsReadinessEvaluator.SrcSignal) SelectedTab = ReferenceCalibrationTab.SignalEditor;
            else if (item.Source == RvsReadinessEvaluator.SrcTxVp) SelectedTab = ReferenceCalibrationTab.RvsTxVp;
            else if (item.Source == RvsReadinessEvaluator.SrcPool) SelectedTab = ReferenceCalibrationTab.PoolGeometry;
            else if (item.Source == RvsReadinessEvaluator.SrcTx) SelectedTab = ReferenceCalibrationTab.SignalEditor;
            else if (item.Source == RvsReadinessEvaluator.SrcSubstitution && IsSubstitution) SelectedTab = ReferenceCalibrationTab.Substitution;
            else if (item.Source == RvsReadinessEvaluator.SrcTest && _showTestTab) SelectedTab = ReferenceCalibrationTab.TestSettings;
            else if (item.Source == RvsReadinessEvaluator.SrcRecipe && _recipeCombo.Visible) { _recipeCombo.Focus(); _recipeCombo.DroppedDown = true; }
        }

        private void RequestMeasurement()
        {
            var ctx = GetContext();
            if (!ctx.CanMeasure)
            {
                Log(LogLevel.Missing, "Ölçüm başlatılamadı — " + ctx.Validation.Summary);
                return;
            }
            if (ctx.State == ReadinessState.ReadyWithWarnings && ConfirmWarningsBeforeStart)
            {
                string text = string.Join(Environment.NewLine, ctx.Validation.Problems.Select(p => "• " + p.Title + ": " + p.Message));
                if (MessageBox.Show(FindForm(), "Uyarılar var:" + Environment.NewLine + Environment.NewLine + text +
                        Environment.NewLine + Environment.NewLine + "Ölçüme yine de başlansın mı?",
                        "Ölçümü Başlat", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    Log(LogLevel.Info, "Ölçüm başlatma kullanıcı tarafından iptal edildi (uyarılar).");
                    return;
                }
            }
            Log(LogLevel.Info, $"Ölçüm istendi: {ctx.MethodDisplayName} · analiz {ctx.MethodKey}, {ctx.Segments.Count} pulse, {ctx.TxVpRows.Count} Tx Vp satırı — {ctx.Validation.Summary}");
            MeasurementRequested?.Invoke(this, new MeasurementRequestedEventArgs(ctx));
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Log
        // ═══════════════════════════════════════════════════════════════════

        private void LogReportChanges(ValidationReport previous, ValidationReport report)
        {
            var before = new HashSet<string>(previous.Problems.Select(p => p.Code + "|" + p.Severity + "|" + p.Message));
            foreach (var p in report.Problems)
            {
                if (before.Contains(p.Code + "|" + p.Severity + "|" + p.Message)) continue;
                var level = p.Severity == ValidationSeverity.Error ? LogLevel.Error
                          : p.Severity == ValidationSeverity.Missing ? LogLevel.Missing : LogLevel.Warning;
                Log(level, $"{p.Title}: {p.Message}");
            }
            if (previous.State != report.State || previous == ValidationReport.Empty)
            {
                var level = report.State == ReadinessState.Ready ? LogLevel.Info
                          : report.State == ReadinessState.ReadyWithWarnings ? LogLevel.Warning
                          : report.State == ReadinessState.Incomplete ? LogLevel.Missing : LogLevel.Error;
                Log(level, "Hazır olma: " + report.Summary);
            }
        }

        private void Log(LogLevel level, string message) => Forward(new LogEntry(level, LogSource, message));

        private void Forward(LogEntry entry)
        {
            _log.Write(entry);
            try { LogSink.Write(entry); } catch { }
            LogMessage?.Invoke(this, new LogMessageEventArgs(entry));
        }
    }

    /// <summary>Hazır olma değişti.</summary>
    public sealed class ReadinessChangedEventArgs : EventArgs
    {
        public ReadinessChangedEventArgs(ValidationReport report, ReadinessState previousState)
        {
            Report = report;
            PreviousState = previousState;
        }

        public ValidationReport Report { get; }
        public ReadinessState State => Report.State;
        public ReadinessState PreviousState { get; }
        public bool CanMeasure => Report.CanMeasure;
    }

    /// <summary>Ölçüm istendi (bilgi tam).</summary>
    public sealed class MeasurementRequestedEventArgs : EventArgs
    {
        public MeasurementRequestedEventArgs(RvsCalibrationContext context) => Context = context;
        public RvsCalibrationContext Context { get; }
    }
}
