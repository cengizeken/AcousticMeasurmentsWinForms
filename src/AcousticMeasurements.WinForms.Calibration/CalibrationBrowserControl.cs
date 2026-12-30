using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Calibration.Catalog.Catalog;
using AcousticMeasurements.Calibration.Catalog.FileNaming;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.CalibrationBrowser.Services;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.WinForms.Calibration.Logic;
using AcousticMeasurements.WinForms.Common;

namespace AcousticMeasurements.WinForms.Calibration
{
    /// <summary>
    /// Kalibrasyon Arama / Gözlemleme — Toolbox'tan sürükle-bırak WinForms kontrolü.
    /// C:\Repos Ui.CalibrationBrowser (Avalonia) ile aynı davranış: kök klasör, rol sekmeleri
    /// (TX Projektör / RX Referans Hidrofon / Güç Amfisi / Filtre-Ön Amfi / RVS Karşılaştırma Referansı),
    /// arama, geçerlilik renkleri, eğri grafiği + veri tablosu, tanılar, sabit kazanç, kalıcı seçim.
    /// Seçimler <see cref="Context"/>'e (MeasurementCalibrationContext) uygulanır; özet şeridi bağlamdan türetilir.
    /// Her bölge Properties penceresinden gizlenip gösterilebilir.
    /// </summary>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(CalibrationApplied))]
    [Description("Kalibrasyon dosyası arama/gözlemleme ve aktif kalibrasyon seçimi (TX / RX / Amfi / Filtre / RVS Ref).")]
    public class CalibrationBrowserControl : UserControl
    {
        public const string BuiltInDefaultRootFolder = @"C:\Repos\KalibrasyonDosyalari";
        private const string LogSource = "Kalibrasyon";

        private static readonly CalibrationRole[] AllRoles =
        {
            CalibrationRole.Projector, CalibrationRole.Hydrophone, CalibrationRole.PowerAmplifier,
            CalibrationRole.FilterPreAmplifier, CalibrationRole.ReferenceHydrophone
        };

        private MeasurementCalibrationContext _context = new MeasurementCalibrationContext();
        private ContextCalibrationSink _sink;
        private readonly Dictionary<CalibrationRole, CalibrationRoleBrowser> _browsers = new Dictionary<CalibrationRole, CalibrationRoleBrowser>();
        private readonly Dictionary<CalibrationRole, CalibrationRoleTabPanel> _panels = new Dictionary<CalibrationRole, CalibrationRoleTabPanel>();
        private readonly Dictionary<CalibrationRole, TabPage> _pages = new Dictionary<CalibrationRole, TabPage>();
        private readonly Dictionary<CalibrationRole, CalibrationRoleTabOptions> _roleOptions = new Dictionary<CalibrationRole, CalibrationRoleTabOptions>();
        private readonly List<TabPage> _customPages = new List<TabPage>();
        private readonly HashSet<TabPage> _hiddenCustomPages = new HashSet<TabPage>();
        private readonly Dictionary<CalibrationRole, SummarySegment> _summary = new Dictionary<CalibrationRole, SummarySegment>();
        private readonly HashSet<CalibrationRole> _unrestored = new HashSet<CalibrationRole>();
        private CalibrationBrowserState _state = new CalibrationBrowserState();
        private bool _initialized;
        private bool _restoring;
        private string _rootFolder = string.Empty;

        // Bölgeler
        private readonly TableLayoutPanel _root;
        private readonly FlowLayoutPanel _summaryBar;
        private readonly TableLayoutPanel _folderBar;
        private readonly TextBox _folderBox;
        private readonly Label _folderStatus;
        private readonly TabControl _tabs;

        public CalibrationBrowserControl()
        {
            _sink = new ContextCalibrationSink(_context);

            // ── Özet şeridi ─────────────────────────────────────────────────
            _summaryBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(4, 4, 4, 2),
                Margin = new Padding(0, 0, 0, 6),
                BackColor = SystemColors.Window
            };

            // ── Klasör çubuğu ───────────────────────────────────────────────
            _folderBar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 2, Margin = new Padding(0, 0, 0, 4) };
            _folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _folderBar.Controls.Add(new Label { Text = "Kalibrasyon klasörü:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(2, 7, 6, 0) }, 0, 0);
            _folderBox = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 3) };
            _folderBar.Controls.Add(_folderBox, 1, 0);
            var browse = new Button { Text = "Gözat…", AutoSize = true, Margin = new Padding(6, 2, 0, 2) };
            var refresh = new Button { Text = "Yenile", AutoSize = true, Margin = new Padding(6, 2, 0, 2) };
            var useDefault = new Button { Text = "Varsayılan", AutoSize = true, Margin = new Padding(6, 2, 0, 2) };
            _folderBar.Controls.Add(browse, 2, 0);
            _folderBar.Controls.Add(refresh, 3, 0);
            _folderBar.Controls.Add(useDefault, 4, 0);
            _folderStatus = new Label { AutoSize = true, ForeColor = BrowserColors.Subtle, Margin = new Padding(2, 0, 0, 2) };
            _folderBar.Controls.Add(_folderStatus, 0, 1);
            _folderBar.SetColumnSpan(_folderStatus, 5);

            browse.Click += (s, e) => BrowseFolder();
            refresh.Click += (s, e) => { if (!string.IsNullOrWhiteSpace(_folderBox.Text)) RootFolder = _folderBox.Text.Trim(); else Rescan(); };
            useDefault.Click += (s, e) => RootFolder = DefaultRootFolder;
            _folderBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                RootFolder = _folderBox.Text.Trim();
            };

            // ── Rol sekmeleri ───────────────────────────────────────────────
            _tabs = new TabControl { Dock = DockStyle.Fill };
            _tabs.SelectedIndexChanged += (s, e) => { if (!_restoring && !_applyingVisibility) SaveState(); };
            _decorator = new TabDecorator(_tabs);
            foreach (var role in AllRoles)
            {
                var browser = new CalibrationRoleBrowser(role, new ForwardingSink(this));
                if (role == CalibrationRole.PowerAmplifier) browser.SetConstantModeSilently(false, 40.0);
                if (role == CalibrationRole.FilterPreAmplifier) browser.SetConstantModeSilently(false, 0.0);
                browser.Applied += OnBrowserApplied;
                browser.PlotPreferencesChanged += (s, e) => { if (!_restoring) SaveState(); };
                browser.StatusChanged += OnBrowserStatusChanged;
                _browsers[role] = browser;

                var options = new CalibrationRoleTabOptions(role);
                options.Changed += (s, e) => ApplyVisibility();
                _roleOptions[role] = options;

                var panel = new CalibrationRoleTabPanel(browser);
                panel.DetailsExpandedChanged += (s, e) => { if (!_restoring) SaveState(); };
                _panels[role] = panel;
                var page = new TabPage(CalibrationRoleInfo.Header(role)) { UseVisualStyleBackColor = true };
                page.Controls.Add(panel);
                _pages[role] = page;
                _decorator.SetIcon(page, RoleGlyph(role));

                var seg = new SummarySegment(CalibrationRoleInfo.ShortLabel(role));
                _summary[role] = seg;
                _summaryBar.Controls.Add(seg);
            }

            // ── Kök ─────────────────────────────────────────────────────────
            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.Controls.Add(_summaryBar, 0, 0);
            _root.Controls.Add(_folderBar, 0, 1);
            _root.Controls.Add(_tabs, 0, 2);
            Controls.Add(_root);

            Size = new Size(1000, 760);
            _context.Changed += OnContextChanged;
            ApplyVisibility();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Dışa açık: olaylar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Bir rol için dosya ya da sabit kazanç AKTİF yapıldı (kullanıcı, geri yükleme veya kurulum).</summary>
        [Category("Kalibrasyon")]
        [Description("Bir rol için dosya ya da sabit kazanç aktif yapıldı.")]
        public event EventHandler<CalibrationAppliedEventArgs>? CalibrationApplied;

        /// <summary>Klasör tarandı (rol başına dosya sayıları).</summary>
        [Category("Kalibrasyon")]
        public event EventHandler<CalibrationFolderScannedEventArgs>? CalibrationFolderScanned;

        /// <summary>Aktif kalibrasyon bağlamı değişti (özet yeniden hesaplandı).</summary>
        [Category("Kalibrasyon")]
        public event EventHandler? CalibrationContextChanged;

        /// <summary>Kalibrasyon/ölçüm/uyarı/eksik bilgileri (log'a yazılabilir).</summary>
        [Category("Kalibrasyon")]
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        // ═══════════════════════════════════════════════════════════════════
        //  Dışa açık: çalışma anı özellikleri
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>
        /// Seçimlerin uygulandığı aktif kalibrasyon bağlamı. Varsayılan: kontrolün kendi bağlamı.
        /// Host kendi bağlamını verirse (örn. ölçüm motoruyla paylaşmak için) kontrol ona bağlanır.
        /// </summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementCalibrationContext Context
        {
            get => _context;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                if (ReferenceEquals(value, _context)) return;
                _context.Changed -= OnContextChanged;
                _context = value;
                _sink = new ContextCalibrationSink(_context);
                _context.Changed += OnContextChanged;
                if (_initialized) SyncFromContext();
            }
        }

        /// <summary>İsteğe bağlı log alıcısı (LogMessage olayına ek olarak).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ILogSink LogSink { get; set; } = NullLogSink.Instance;

        /// <summary>Rolün o an aktif olan katalog kaydı (sabit kazanç veya yüklü değilse null).</summary>
        public CatalogEntry? GetActiveEntry(CalibrationRole role) =>
            _browsers.TryGetValue(role, out var b) ? b.FindEntry(b.ActiveFileName) : null;

        /// <summary>Rolün tarayıcısı (gelişmiş kullanım: katalog kayıtları, önizleme belgesi).</summary>
        public CalibrationRoleBrowser GetRoleBrowser(CalibrationRole role) => _browsers[role];

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Kalibrasyon Klasörleri
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Kök kalibrasyon klasörü. Boşsa (ve kalıcı durumda da yoksa) <see cref="DefaultRootFolder"/>.</summary>
        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("Kök kalibrasyon klasörü. Rol alt klasörleri kurala göre (veya aşağıdaki rol klasörü özellikleriyle) çözülür.")]
        public string RootFolder
        {
            get => _rootFolder;
            set
            {
                _rootFolder = value?.Trim() ?? string.Empty;
                _folderBox.Text = _rootFolder;
                if (_initialized) { Rescan(); SaveState(); }
            }
        }

        [Category("Kalibrasyon Klasörleri"), DefaultValue(BuiltInDefaultRootFolder)]
        [Description("\"Varsayılan\" düğmesinin ve ilk açılışın kök klasörü.")]
        public string DefaultRootFolder { get; set; } = BuiltInDefaultRootFolder;

        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("TX projektör klasörü (mutlak ya da köke göre göreli). Boşsa SensorKalibrasyonDosyalari\\ProjektorKalibrasyonDosyalari kuralı.")]
        public string ProjectorFolder { get => GetOverride(CalibrationRole.Projector); set => SetOverride(CalibrationRole.Projector, value); }

        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("RX referans hidrofon klasörü. Boşsa SensorKalibrasyonDosyalari\\HidrofonKalibrasyonDosyalari kuralı.")]
        public string HydrophoneFolder { get => GetOverride(CalibrationRole.Hydrophone); set => SetOverride(CalibrationRole.Hydrophone, value); }

        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("Güç amfisi klasörü. Boşsa AmplifierKalibrasyonDosyalari kuralı.")]
        public string PowerAmplifierFolder { get => GetOverride(CalibrationRole.PowerAmplifier); set => SetOverride(CalibrationRole.PowerAmplifier, value); }

        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("Filtre / ön amfi klasörü. Boşsa FilterPreAmplifierKalibrasyonDosyalari kuralı.")]
        public string FilterPreAmplifierFolder { get => GetOverride(CalibrationRole.FilterPreAmplifier); set => SetOverride(CalibrationRole.FilterPreAmplifier, value); }

        [Category("Kalibrasyon Klasörleri"), DefaultValue("")]
        [Description("RVS karşılaştırma referans hidrofonu klasörü. Boşsa hidrofon kuralı.")]
        public string ReferenceHydrophoneFolder { get => GetOverride(CalibrationRole.ReferenceHydrophone); set => SetOverride(CalibrationRole.ReferenceHydrophone, value); }

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Davranış
        // ═══════════════════════════════════════════════════════════════════

        [Category("Davranış"), DefaultValue(true)]
        [Description("Yüklenince klasörü tara ve kalıcı seçimleri geri yükle.")]
        public bool AutoScanOnLoad { get; set; } = true;

        [Category("Davranış"), DefaultValue(true)]
        [Description("Kök klasör, aktif dosyalar ve sabit kazançlar kalıcı olsun (%AppData%\\AcousticMeasurements.Production).")]
        public bool PersistState { get; set; } = true;

        [Category("Davranış"), DefaultValue("default")]
        [Description("Kalıcı durum dosyasının anahtarı (aynı uygulamada birden çok kontrol varsa farklı verin).")]
        public string StateKey { get; set; } = "default";

        [Category("Davranış"), DefaultValue(Logic.ExpiredCalibrationPolicy.Warn)]
        [Description("Süresi geçmiş kalibrasyon dosyası: Warn = aktif yap ve uyar; Block = aktif yapma.")]
        public Logic.ExpiredCalibrationPolicy ExpiredCalibrationPolicy
        {
            get => _expiredPolicy;
            set { _expiredPolicy = value; foreach (var b in _browsers.Values) b.ExpiredPolicy = value; }
        }
        private Logic.ExpiredCalibrationPolicy _expiredPolicy = Logic.ExpiredCalibrationPolicy.Warn;

        [Category("Davranış"), DefaultValue(40.0)]
        [Description("Güç amfisi sabit kazancının ilk değeri (dB).")]
        public double PowerAmplifierDefaultGainDb { get; set; } = 40.0;

        [Category("Davranış"), DefaultValue(0.0)]
        [Description("Filtre / ön amfi sabit kazancının ilk değeri (dB).")]
        public double FilterPreAmplifierDefaultGainDb { get; set; } = 0.0;

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Görünüm – Kalibrasyon Arama (göster / gizle)
        // ═══════════════════════════════════════════════════════════════════

        private bool _showSummaryBanner = true, _showFolderBar = true, _showFolderStatus = true;
        private bool _hideUnloadedSummary = true;

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), Description("1 · Özet şeridi (TX / RX / Amfi / Filtre / RVS Ref + geçerlilik).")]
        public bool ShowSummaryBanner { get => _showSummaryBanner; set { _showSummaryBanner = value; ApplyVisibility(); } }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), Description("Özet şeridinde Filtre ve RVS Ref yalnız yüklüyse görünsün.")]
        public bool HideUnloadedOptionalSummary { get => _hideUnloadedSummary; set { _hideUnloadedSummary = value; if (_initialized) SyncFromContext(); } }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), Description("2 · Klasör çubuğu (yol, Gözat / Yenile / Varsayılan).")]
        public bool ShowFolderBar { get => _showFolderBar; set { _showFolderBar = value; ApplyVisibility(); } }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), Description("2 · Klasör çubuğunun altındaki dosya sayıları satırı.")]
        public bool ShowFolderStatus { get => _showFolderStatus; set { _showFolderStatus = value; ApplyVisibility(); } }

        // ── Rol sekmeleri: her sekmenin KENDİ ayarları (iç içe; tasarımcı ".TxProjektor.ShowChart" gibi yazar) ──

        [Category("Rol Sekmeleri"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("TX Projektör sekmesi: görünürlük, etkinlik ve bölgeler (ShowChart, ShowCatalogGrid, ShowDataGrid, ShowChartOptions …).")]
        public CalibrationRoleTabOptions TxProjektor => _roleOptions[CalibrationRole.Projector];

        [Category("Rol Sekmeleri"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("RX Referans Hidrofon sekmesi: görünürlük, etkinlik ve bölgeler (ShowChart, ShowCatalogGrid, ShowDataGrid, ShowChartOptions …).")]
        public CalibrationRoleTabOptions RxReferansHidrofon => _roleOptions[CalibrationRole.Hydrophone];

        [Category("Rol Sekmeleri"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Güç Amfisi sekmesi: görünürlük, etkinlik ve bölgeler (ShowChart, ShowCatalogGrid, ShowDataGrid, ShowChartOptions …).")]
        public CalibrationRoleTabOptions GucAmfisi => _roleOptions[CalibrationRole.PowerAmplifier];

        [Category("Rol Sekmeleri"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("Filtre / Ön Amfi sekmesi: görünürlük, etkinlik ve bölgeler (ShowChart, ShowCatalogGrid, ShowDataGrid, ShowChartOptions …).")]
        public CalibrationRoleTabOptions FiltreOnAmfi => _roleOptions[CalibrationRole.FilterPreAmplifier];

        [Category("Rol Sekmeleri"), DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        [Description("RVS Karşılaştırma Referansı sekmesi: görünürlük, etkinlik ve bölgeler (ShowChart, ShowCatalogGrid, ShowDataGrid, ShowChartOptions …).")]
        public CalibrationRoleTabOptions RvsKarsilastirmaReferansi => _roleOptions[CalibrationRole.ReferenceHydrophone];

        /// <summary>Rolün sekme ayarları (kodla erişim: <c>GetTabOptions(CalibrationRole.Projector).ShowChart = false</c>).</summary>
        public CalibrationRoleTabOptions GetTabOptions(CalibrationRole role) => _roleOptions[role];

        // ── Eski / toplu özellikler: kodla ve Properties'ten kullanılabilir, ama TASARIMCI YAZMAZ
        //    (değer rol ayarlarına yazılır ve oradan iç içe serileştirilir → aynı değer iki kez yazılmaz). ──

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("TX Projektör sekmesi (= TxProjektor.ShowTab).")]
        public bool ShowProjectorTab { get => TxProjektor.ShowTab; set => TxProjektor.ShowTab = value; }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("RX Referans Hidrofon sekmesi (= RxReferansHidrofon.ShowTab).")]
        public bool ShowHydrophoneTab { get => RxReferansHidrofon.ShowTab; set => RxReferansHidrofon.ShowTab = value; }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("Güç Amfisi sekmesi (= GucAmfisi.ShowTab).")]
        public bool ShowPowerAmplifierTab { get => GucAmfisi.ShowTab; set => GucAmfisi.ShowTab = value; }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("Filtre / Ön Amfi sekmesi (= FiltreOnAmfi.ShowTab).")]
        public bool ShowFilterPreAmplifierTab { get => FiltreOnAmfi.ShowTab; set => FiltreOnAmfi.ShowTab = value; }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("RVS Karşılaştırma Referansı sekmesi (= RvsKarsilastirmaReferansi.ShowTab).")]
        public bool ShowReferenceHydrophoneTab { get => RvsKarsilastirmaReferansi.ShowTab; set => RvsKarsilastirmaReferansi.ShowTab = value; }

        [Category("Etkinlik – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("TX Projektör sekmesi etkin (= TxProjektor.Enabled).")]
        public bool ProjectorTabEnabled { get => TxProjektor.Enabled; set => TxProjektor.Enabled = value; }

        [Category("Etkinlik – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("RX Referans Hidrofon sekmesi etkin (= RxReferansHidrofon.Enabled).")]
        public bool HydrophoneTabEnabled { get => RxReferansHidrofon.Enabled; set => RxReferansHidrofon.Enabled = value; }

        [Category("Etkinlik – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("Güç Amfisi sekmesi etkin (= GucAmfisi.Enabled).")]
        public bool PowerAmplifierTabEnabled { get => GucAmfisi.Enabled; set => GucAmfisi.Enabled = value; }

        [Category("Etkinlik – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("Filtre / Ön Amfi sekmesi etkin (= FiltreOnAmfi.Enabled).")]
        public bool FilterPreAmplifierTabEnabled { get => FiltreOnAmfi.Enabled; set => FiltreOnAmfi.Enabled = value; }

        [Category("Etkinlik – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Description("RVS Karşılaştırma Referansı sekmesi etkin (= RvsKarsilastirmaReferansi.Enabled).")]
        public bool ReferenceHydrophoneTabEnabled { get => RvsKarsilastirmaReferansi.Enabled; set => RvsKarsilastirmaReferansi.Enabled = value; }

        /// <summary>Rol sekmesi etkin mi (çalışma anında da değiştirilebilir).</summary>
        public bool IsRoleEnabled(CalibrationRole role) => _roleOptions[role].Enabled;

        /// <summary>Rol sekmesini etkinleştirir / devre dışı bırakır. Devre dışıyken grafik ve tablo görünür, seçim yapılamaz.</summary>
        public void SetRoleEnabled(CalibrationRole role, bool enabled) => _roleOptions[role].Enabled = enabled;

        private bool AllRolesHave(Func<CalibrationRoleTabOptions, bool> get) => _roleOptions.Values.All(get);

        private void ForAllRoles(Action<CalibrationRoleTabOptions> set)
        {
            _bulkUpdate = true;
            try { foreach (var o in _roleOptions.Values) set(o); }
            finally { _bulkUpdate = false; }
            ApplyVisibility();
        }

        private bool _bulkUpdate;

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 3 · Arama satırı (Ara, sayaç, Seçiliyi aktif yap).")]
        public bool ShowSearchBar { get => AllRolesHave(o => o.ShowSearchBar); set => ForAllRoles(o => o.ShowSearchBar = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 3 · \"Seçiliyi aktif yap\" düğmesi.")]
        public bool ShowSetActiveButton { get => AllRolesHave(o => o.ShowSetActiveButton); set => ForAllRoles(o => o.ShowSetActiveButton = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 3 · Kazanç kaynağı satırı (Amfi / Filtre: dosyadan / sabit kazanç).")]
        public bool ShowGainModeBar { get => AllRolesHave(o => o.ShowGainModeBar); set => ForAllRoles(o => o.ShowGainModeBar = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 3 · Kalibrasyon dosyaları tablosu.")]
        public bool ShowCatalogGrid { get => AllRolesHave(o => o.ShowCatalogGrid); set => ForAllRoles(o => o.ShowCatalogGrid = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(40), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: Dosya tablosunun dikey pay yüzdesi (10–90).")]
        public int CatalogGridPercent { get => TxProjektor.CatalogGridPercent; set => ForAllRoles(o => o.CatalogGridPercent = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 4 · Kalibrasyon eğrisi grafiği.")]
        public bool ShowChart { get => AllRolesHave(o => o.ShowChart); set => ForAllRoles(o => o.ShowChart = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 4 · Grafik seçenekleri (Y serisi, birimler, log eksen, nokta işaretleri).")]
        public bool ShowChartOptions { get => AllRolesHave(o => o.ShowChartOptions); set => ForAllRoles(o => o.ShowChartOptions = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 5 · Eğri veri tablosu.")]
        public bool ShowDataGrid { get => AllRolesHave(o => o.ShowDataGrid); set => ForAllRoles(o => o.ShowDataGrid = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: Durum / tanı satırı (\"Aktif (uyarılı): …\").")]
        public bool ShowStatusLine { get => AllRolesHave(o => o.ShowStatusLine); set => ForAllRoles(o => o.ShowStatusLine = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(true), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: 6 · Dosya ayrıntıları (üst veri ve tüm tanılar).")]
        public bool ShowDetails { get => AllRolesHave(o => o.ShowDetails); set => ForAllRoles(o => o.ShowDetails = value); }

        [Category("Görünüm – Kalibrasyon Arama"), DefaultValue(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Description("TÜM rol sekmeleri: Dosya ayrıntıları açık başlasın.")]
        public bool DetailsExpanded { get => AllRolesHave(o => o.DetailsExpanded); set => ForAllRoles(o => o.DetailsExpanded = value); }

        private bool _applyingVisibility;
        private readonly TabDecorator _decorator;

        /// <summary>Rol sekmesinin simgesi (Segoe MDL2 Assets).</summary>
        public static string RoleGlyph(CalibrationRole role) => role switch
        {
            CalibrationRole.Projector => "\uE7F5",            // hoparlör
            CalibrationRole.Hydrophone => "\uE720",           // mikrofon
            CalibrationRole.ReferenceHydrophone => "\uE8AB",  // karşılaştırma
            CalibrationRole.PowerAmplifier => "\uE945",       // şimşek
            CalibrationRole.FilterPreAmplifier => "\uE71C",   // filtre
            _ => "\uE8B7"
        };

        [Category("Görünüm"), DefaultValue(true), Description("Sekme adlarının önünde simge.")]
        public bool ShowTabIcons { get => _decorator.ShowIcons; set => _decorator.ShowIcons = value; }

        [Category("Görünüm"), DefaultValue(true), Description("Sekme simgesinde durum noktası (yeşil hazır / sarı uyarı / kırmızı eksik). Durumu host verir (SetRoleTabStatus).")]
        public bool ShowTabStatus { get => _decorator.ShowStatus; set => _decorator.ShowStatus = value; }

        /// <summary>Rol sekmesinin durum noktası ve ipucu (birleşik kontrol hazır olma raporundan verir).</summary>
        public void SetRoleTabStatus(CalibrationRole role, TabStatus status, string? tip = null)
        {
            if (_pages.TryGetValue(role, out var p)) _decorator.SetStatus(p, status, tip);
        }

        /// <summary><see cref="AddCustomTab"/> ile eklenen sekmenin simgesi.</summary>
        public void SetCustomTabIcon(TabPage page, string? glyph) { if (page != null) _decorator.SetIcon(page, glyph); }

        /// <summary><see cref="AddCustomTab"/> ile eklenen sekmenin durum noktası.</summary>
        public void SetCustomTabStatus(TabPage page, TabStatus status, string? tip = null) { if (page != null) _decorator.SetStatus(page, status, tip); }

        /// <summary>
        /// Rol sekmelerinden sonra host'un kendi sekmesini ekler (ör. birleşik kontrolün "Referans Setleri" sekmesi).
        /// Sekme kalıcı durumda saklanmaz; seçili rol sekmesi kaydı etkilenmez.
        /// </summary>
        public void AddCustomTab(TabPage page)
        {
            if (page == null) throw new ArgumentNullException(nameof(page));
            if (_customPages.Contains(page)) return;
            _customPages.Add(page);
            ApplyVisibility();
        }

        /// <summary><see cref="AddCustomTab"/> ile eklenen sekmeyi gösterir / gizler.</summary>
        public void SetCustomTabVisible(TabPage page, bool visible)
        {
            if (page == null || !_customPages.Contains(page)) return;
            bool changed = visible ? _hiddenCustomPages.Remove(page) : _hiddenCustomPages.Add(page);
            if (changed) ApplyVisibility();
        }

        /// <summary>Ekli sekmeyi seçer (görünürse).</summary>
        public void SelectCustomTab(TabPage page)
        {
            if (page != null && _tabs.TabPages.Contains(page)) _tabs.SelectedTab = page;
        }

        private void ApplyVisibility()
        {
            _summaryBar.Visible = _showSummaryBanner;
            _folderBar.Visible = _showFolderBar;
            _folderStatus.Visible = _showFolderStatus;

            if (_bulkUpdate || _roleOptions.Count == 0) return;
            foreach (var r in AllRoles)
            {
                // Frekans ekseni: kullanıcı kutuyla seçmediyse seçeneğin değeri.
                if (_browsers.TryGetValue(r, out var rb) && !rb.LogXUserSet)
                    rb.LogX = _roleOptions[r].FrequencyAxis == FrequencyAxisScale.Logarithmic;
                string t = string.IsNullOrWhiteSpace(_roleOptions[r].Title) ? CalibrationRoleInfo.Header(r) : _roleOptions[r].Title;
                if (_pages[r].Text != t) _pages[r].Text = t;
            }
            var wanted = AllRoles.Where(r => _roleOptions[r].ShowTab).Select(r => _pages[r]).ToList();
            wanted.AddRange(_customPages.Where(p => !_hiddenCustomPages.Contains(p)));

            if (!_tabs.TabPages.Cast<TabPage>().SequenceEqual(wanted))
            {
                _applyingVisibility = true;
                try
                {
                    var selected = _tabs.SelectedTab;
                    _tabs.TabPages.Clear();
                    _tabs.TabPages.AddRange(wanted.ToArray());
                    if (selected != null && wanted.Contains(selected)) _tabs.SelectedTab = selected;
                }
                finally { _applyingVisibility = false; }
            }
            _tabs.Visible = wanted.Count > 0;

            foreach (var kv in _panels)
            {
                var o = _roleOptions[kv.Key];
                kv.Value.ApplyLayout(o.ToLayout());
                kv.Value.SetEditingEnabled(o.Enabled);
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Yaşam döngüsü
        // ═══════════════════════════════════════════════════════════════════

        private bool IsDesignTime =>
            DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime || (Site?.DesignMode ?? false);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (IsDesignTime || _initialized) return;
            Initialize();
        }

        /// <summary>
        /// Taramayı ve kalıcı seçimlerin geri yüklenmesini başlatır. <see cref="AutoScanOnLoad"/> açıksa
        /// Load'da kendiliğinden çağrılır; kapalıysa host istediği anda çağırır.
        /// </summary>
        public void Initialize()
        {
            if (_initialized || IsDesignTime) return;

            _state = PersistState ? CalibrationBrowserState.Load(StateKey) : new CalibrationBrowserState();
            // Öncelik: kalıcı durum (kullanıcının çalışma anında seçtiği) > tasarımcıda verilen RootFolder > DefaultRootFolder.
            // (Gözlem: tasarımcı/varsayılan değer her açılışta kullanıcının seçtiği klasörün üzerine yazıyordu.)
            if (PersistState && !string.IsNullOrWhiteSpace(_state.RootFolder))
                _rootFolder = _state.RootFolder!;
            else if (string.IsNullOrWhiteSpace(_rootFolder))
                _rootFolder = DefaultRootFolder;
            _folderBox.Text = _rootFolder;

            _browsers[CalibrationRole.PowerAmplifier].SetConstantModeSilently(false, PowerAmplifierDefaultGainDb);
            _browsers[CalibrationRole.FilterPreAmplifier].SetConstantModeSilently(false, FilterPreAmplifierDefaultGainDb);
            foreach (var b in _browsers.Values) b.ExpiredPolicy = _expiredPolicy;

            if (!AutoScanOnLoad && !_explicitInit) return;

            _initialized = true;
            RescanAll();
            _restoring = true;
            try { RestoreFromState(); }
            finally { _restoring = false; }
            SyncFromContext();
        }

        private bool _explicitInit;

        /// <summary><see cref="AutoScanOnLoad"/> kapalıyken taramayı başlatır.</summary>
        public void Start()
        {
            _explicitInit = true;
            Initialize();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Klasör / tarama
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Kök klasörü yeniden tarar. Aktif kalibrasyon değişmez.</summary>
        public void Rescan()
        {
            if (!_initialized) return;
            RescanAll();
            RetryUnrestored();
            SyncFromContext();
            SaveState();
        }

        private void RescanAll()
        {
            foreach (var b in _browsers.Values)
                b.Rescan(_rootFolder);

            bool exists = !string.IsNullOrWhiteSpace(_rootFolder) && Directory.Exists(_rootFolder);
            int tx = _browsers[CalibrationRole.Projector].Entries.Count;
            int rx = _browsers[CalibrationRole.Hydrophone].Entries.Count;
            int pa = _browsers[CalibrationRole.PowerAmplifier].Entries.Count;
            int fl = _browsers[CalibrationRole.FilterPreAmplifier].Entries.Count;
            int rf = _browsers[CalibrationRole.ReferenceHydrophone].Entries.Count;

            _folderStatus.Text = exists
                ? $"TX {tx} · RX {rx} · Amfi {pa} · Filtre {fl} dosya"
                : "Klasör bulunamadı: " + _rootFolder;
            _folderStatus.ForeColor = exists ? BrowserColors.Subtle : BrowserColors.StatusError;

            if (exists) Log(LogLevel.Info, $"Klasör tarandı: {_rootFolder} — {_folderStatus.Text}");
            else Log(LogLevel.Missing, "Kalibrasyon klasörü bulunamadı: " + _rootFolder);

            CalibrationFolderScanned?.Invoke(this, new CalibrationFolderScannedEventArgs(_rootFolder, exists, tx, rx, pa, fl, rf));
        }

        private void BrowseFolder()
        {
            using (var dlg = new FolderBrowserDialog { Description = "Kalibrasyon kök klasörünü seçin", UseDescriptionForTitle = true })
            {
                if (Directory.Exists(_rootFolder)) dlg.SelectedPath = _rootFolder;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK) RootFolder = dlg.SelectedPath;
            }
        }

        private string GetOverride(CalibrationRole role) =>
            _browsers.TryGetValue(role, out var b) ? b.FolderOverride ?? string.Empty : string.Empty;

        private void SetOverride(CalibrationRole role, string value)
        {
            if (!_browsers.TryGetValue(role, out var b)) return;
            b.FolderOverride = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (_initialized) Rescan();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Uygulama / senkron / kalıcılık  (C:\Repos CalibrationBrowserViewModel ile aynı kurallar)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Rol tarayıcılarının sink'i: her zaman GÜNCEL bağlamın sink'ine iletir (Context değişebilir).</summary>
        private sealed class ForwardingSink : ICalibrationSelectionSink
        {
            private readonly CalibrationBrowserControl _owner;
            public ForwardingSink(CalibrationBrowserControl owner) => _owner = owner;
            public void ApplyFile(CalibrationRole role, string filePath) => _owner._sink.ApplyFile(role, filePath);
            public void ApplyConstantGain(CalibrationRole role, double gainDb) => _owner._sink.ApplyConstantGain(role, gainDb);
        }

        private void OnBrowserApplied(object? sender, CatalogEntry? entry)
        {
            if (!(sender is CalibrationRoleBrowser b)) return;
            _unrestored.Remove(b.Role);

            Log(LogLevel.Info, _sink.LastLoadSummary, b.Role);
            if (entry != null)
            {
                if (entry.Validity.State == ValidityState.Expired)
                    Log(LogLevel.Warning, $"Süresi geçmiş kalibrasyon kullanılıyor: {entry.DosyaIsmi} ({entry.Validity.DisplayText})", b.Role);
                else if (entry.Validity.State == ValidityState.DueSoon)
                    Log(LogLevel.Warning, $"Kalibrasyon tarihi yaklaşıyor: {entry.DosyaIsmi} ({entry.Validity.DisplayText})", b.Role);
            }

            CalibrationApplied?.Invoke(this, new CalibrationAppliedEventArgs(
                b.Role, entry, entry?.FilePath, entry == null, entry == null ? b.ConstantGainDb : (double?)null, _restoring));

            if (!_restoring) SaveState();
        }

        private void OnBrowserStatusChanged(object? sender, EventArgs e)
        {
            if (!(sender is CalibrationRoleBrowser b)) return;
            if (b.StatusLevel == StatusLevel.Error)
                Log(LogLevel.Error, b.StatusText, b.Role);
        }

        /// <summary>
        /// Önceki açılışta bulunamayan seçimleri (ör. klasör yoktu) yeni klasörde yeniden dener.
        /// Gözlem: kök klasör çalışma anında değiştirilince kayıtlı seçimler seçili hâle gelmiyordu.
        /// </summary>
        private void RetryUnrestored()
        {
            if (_unrestored.Count == 0) return;
            _restoring = true;
            try
            {
                foreach (var role in _unrestored.ToList())
                {
                    var b = _browsers[role];
                    if (_state.SelectedFiles.TryGetValue(role.ToString(), out string? file) && !string.IsNullOrWhiteSpace(file))
                    {
                        if (b.RestoreSelection(file))
                        {
                            _unrestored.Remove(role);
                            Log(LogLevel.Info, $"Önceki seçim geri yüklendi: {file}", role);
                        }
                    }
                    else _unrestored.Remove(role);
                }
            }
            finally { _restoring = false; }
        }

        private void RestoreFromState()
        {
            // Grafik tercihleri ve sekme durumu belgeler yüklenmeden ÖNCE.
            foreach (var b in _browsers.Values)
            {
                string key = b.Role.ToString();
                if (_state.Plot.TryGetValue(key, out var plot) && plot != null)
                {
                    bool user = plot.LogXUser == true;
                    b.SetPlotPreferencesSilently(plot.SeriesKey, plot.XUnit, plot.YUnit, user ? plot.LogX : null, plot.ShowMarkers);
                    b.LogXUserSet = user;
                }
                if (_state.DetailsExpanded.TryGetValue(key, out bool open))
                    _panels[b.Role].SetDetailsExpanded(open);
            }
            if (!string.IsNullOrWhiteSpace(_state.SelectedRole) &&
                Enum.TryParse(_state.SelectedRole, out CalibrationRole selRole) &&
                _pages.TryGetValue(selRole, out var selPage) && _tabs.TabPages.Contains(selPage))
                _tabs.SelectedTab = selPage;

            foreach (var b in _browsers.Values)
            {
                string key = b.Role.ToString();

                if (b.IsGainRole)
                {
                    if (_state.ConstantGainDb.TryGetValue(key, out double db))
                        b.SetConstantModeSilently(false, db);

                    if (_state.UseConstantGain.TryGetValue(key, out bool useConst) && useConst)
                    {
                        b.ApplyConstant();
                        continue;
                    }
                }

                if (_state.SelectedFiles.TryGetValue(key, out string? file) && !string.IsNullOrWhiteSpace(file))
                {
                    if (!b.RestoreSelection(file))
                    {
                        _unrestored.Add(b.Role);
                        Log(LogLevel.Warning, $"Önceki seçim geri yüklenemedi: {file}", b.Role);
                    }
                }
            }
        }

        private void OnContextChanged(object? sender, EventArgs e)
        {
            if (!_initialized) return;
            if (InvokeRequired) { BeginInvoke(new Action(SyncFromContext)); return; }
            SyncFromContext();
        }

        private bool _syncing;

        /// <summary>
        /// Aktif işaretlerini ve özet şeridini bağlamdan yeniden türetir — tek gerçek: MeasurementCalibrationContext.
        /// </summary>
        private void SyncFromContext()
        {
            if (_syncing) return;
            _syncing = true;
            try
            {
                Sync(CalibrationRole.Projector, _context.ProjectorResponse != null, _context.ProjectorSource);
                Sync(CalibrationRole.Hydrophone, _context.HydrophoneSensitivity != null, _context.HydrophoneSource);
                Sync(CalibrationRole.PowerAmplifier, _context.PowerAmplifierGain != null, _context.PowerAmplifierSource);
                Sync(CalibrationRole.FilterPreAmplifier, _context.FilterPreAmplifierGain != null, _context.FilterPreAmplifierSource);
                Sync(CalibrationRole.ReferenceHydrophone, _context.ReferenceHydrophoneSensitivity != null, _context.ReferenceHydrophoneSource);

                _summary[CalibrationRole.FilterPreAmplifier].Visible = !_hideUnloadedSummary || _context.FilterPreAmplifierGain != null;
                _summary[CalibrationRole.ReferenceHydrophone].Visible = !_hideUnloadedSummary || _context.ReferenceHydrophoneSensitivity != null;

                // Aktif PA dosyasının MaxOutputVp'si bağlama (DAQ plan denetimi). Değişmediyse olay tetiklenmez.
                _context.SetPowerAmplifierMaxOutputVp(PowerAmplifierMaxOutputVpFromContext());
            }
            finally
            {
                _syncing = false;
            }

            if (!_restoring) SaveState();
            CalibrationContextChanged?.Invoke(this, EventArgs.Empty);
        }

        private double? PowerAmplifierMaxOutputVpFromContext()
        {
            string? source = _context.PowerAmplifierSource;
            if (_context.PowerAmplifierGain == null || string.IsNullOrWhiteSpace(source) ||
                source.StartsWith("Constant", StringComparison.OrdinalIgnoreCase))
                return null;
            return _browsers[CalibrationRole.PowerAmplifier].FindEntry(source)?.Summary.MaxOutputVp;
        }

        private void Sync(CalibrationRole role, bool loaded, string? source)
        {
            var b = _browsers[role];
            var seg = _summary[role];

            bool isConstant = loaded && source != null && source.StartsWith("Constant", StringComparison.OrdinalIgnoreCase);
            b.ActiveFileName = loaded && !isConstant ? source : null;

            if (b.IsGainRole && b.UseConstantGain != isConstant)
                b.SetConstantModeSilently(isConstant);

            if (!loaded)
            {
                seg.Set("yüklü değil", string.Empty, BrowserColors.Unknown, false);
                return;
            }

            if (isConstant)
            {
                seg.Set("Sabit kazanç · " + source!.Substring("Constant".Length).Trim(), string.Empty, BrowserColors.Unknown, false);
                return;
            }

            var entry = b.FindEntry(source);
            if (entry != null)
            {
                string type = string.IsNullOrWhiteSpace(entry.SensorTipi) ? entry.DosyaIsmi : entry.SensorTipi;
                seg.Set($"{type}  |  S/N: {entry.SeriNo}  |", entry.Validity.DisplayText,
                        BrowserColors.ForValidity(entry.Validity.State), BrowserColors.BoldForValidity(entry.Validity.State));
                return;
            }

            // Klasör dışından yüklenmiş dosya: S/N + geçerlilik dosya adından.
            var name = CalibrationFileName.Parse(source ?? string.Empty);
            if (name.ParseError == null && name.SerialNumber != null)
            {
                var v = CalibrationValidity.Compute(name.DueDate);
                seg.Set($"{name.ShortName} (manuel)  |  S/N: {name.SerialNumber}  |", v.DisplayText,
                        BrowserColors.ForValidity(v.State), BrowserColors.BoldForValidity(v.State));
            }
            else
            {
                seg.Set((source ?? "?") + " (manuel)", string.Empty, BrowserColors.Unknown, false);
            }
        }

        private void SaveState()
        {
            if (!_initialized || !PersistState) return;

            _state.RootFolder = _rootFolder;
            foreach (var b in _browsers.Values)
            {
                string key = b.Role.ToString();
                var entry = b.FindEntry(b.ActiveFileName);
                if (entry != null) _state.SelectedFiles[key] = entry.DosyaIsmi;
                else if (!string.IsNullOrWhiteSpace(b.ActiveFileName) && !(b.IsGainRole && b.UseConstantGain))
                    _state.SelectedFiles[key] = b.ActiveFileName!;   // yüklü, ama şu anki klasörde yok → unutma
                else if (!_unrestored.Contains(b.Role)) _state.SelectedFiles.Remove(key);

                _state.Plot[key] = new RolePlotState
                {
                    SeriesKey = b.PreferredSeriesKey,
                    XUnit = b.PreferredXUnitSymbol,
                    YUnit = b.PreferredYUnitSymbol,
                    LogX = b.LogX,
                    LogXUser = b.LogXUserSet ? true : (bool?)null,
                    ShowMarkers = b.ShowMarkers
                };
                _state.DetailsExpanded[key] = _panels[b.Role].DetailsExpandedNow;

                if (b.IsGainRole)
                {
                    _state.UseConstantGain[key] = b.UseConstantGain;
                    _state.ConstantGainDb[key] = b.ConstantGainDb;
                }
            }
            var sel = _pages.FirstOrDefault(kv => kv.Value == _tabs.SelectedTab);
            if (_tabs.SelectedTab != null && sel.Value != null) _state.SelectedRole = sel.Key.ToString();   // ek sekme seçiliyse dokunma
            _state.Save(StateKey);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Ölçüm kurulumu (reçete) dışa / içe aktarma — C:\Repos ile aynı biçim
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Şu an AKTİF kalibrasyonları döndürür (reçete / ölçüm kurulumu için).</summary>
        public CalibrationSelectionSnapshot ExportSnapshot()
        {
            var snap = new CalibrationSelectionSnapshot { RootFolder = _rootFolder };
            foreach (var b in _browsers.Values)
            {
                var sel = new CalibrationRoleSelection();
                if (b.IsGainRole && b.UseConstantGain)
                {
                    sel.UseConstantGain = true;
                    sel.ConstantGainDb = b.ConstantGainDb;
                }
                else
                {
                    var entry = b.FindEntry(b.ActiveFileName);
                    if (entry != null)
                    {
                        sel.FileName = entry.DosyaIsmi;
                        sel.FilePath = entry.FilePath;
                        sel.Device = entry.SensorTipi;
                        sel.SerialNo = entry.SeriNo;
                    }
                    else if (!string.IsNullOrWhiteSpace(b.ActiveFileName))
                    {
                        sel.FileName = b.ActiveFileName;
                    }
                    else continue;
                }
                snap.Roles[b.Role.ToString()] = sel;
            }
            return snap;
        }

        /// <summary>
        /// Kurulumdaki kalibrasyonları aktif yapar. Kurulumda olmayan ya da katalogda bulunamayan rol
        /// değiştirilmez; notlar döndürülür ve log'a yazılır.
        /// </summary>
        /// <summary>
        /// Kodla kalibrasyon dosyası seçer: rol sekmesinde dosyayı seçip etkin yapar (kullanıcının listeden seçmesiyle aynı).
        /// <paramref name="fileNameOrPath"/> dosya adı (ör. "D140H_SN57771.json") ya da tam yol olabilir; dosya kalibrasyon kök klasörünün
        /// o rol için taranan klasöründe (katalogda) olmalıdır. Kazanç rolünde sabit kazanç modu kapanır. Bulunamazsa false (günlüğe yazar).
        /// </summary>
        public bool SelectFile(CalibrationRole role, string fileNameOrPath)
        {
            if (string.IsNullOrWhiteSpace(fileNameOrPath)) throw new ArgumentException("Dosya adı gerekli.", nameof(fileNameOrPath));
            if (!_initialized) Start();
            var b = _browsers[role];
            string name = Path.GetFileName(fileNameOrPath.Trim());
            if (b.FindEntry(name) == null) b.Rescan(_rootFolder);
            bool ok;
            _restoring = true;
            try
            {
                if (b.IsGainRole && b.UseConstantGain) b.SetConstantModeSilently(false);
                ok = b.RestoreSelection(name);
                if (ok) _unrestored.Remove(role);
            }
            finally { _restoring = false; }
            SyncFromContext();
            SaveState();
            if (!ok) Log(LogLevel.Warning, $"'{name}' katalogda bulunamadı ya da uygulanamadı ({_rootFolder}).", role);
            return ok;
        }

        /// <summary>Kodla sabit kazanç verir (yalnız Güç Amfisi ve Filtre / Ön Amfi). Dosya seçimi bırakılır.</summary>
        public void SetConstantGain(CalibrationRole role, double gainDb)
        {
            if (!CalibrationRoleInfo.IsGain(role)) throw new ArgumentException("Sabit kazanç yalnız Güç Amfisi ve Filtre / Ön Amfi için.", nameof(role));
            if (double.IsNaN(gainDb) || double.IsInfinity(gainDb)) throw new ArgumentOutOfRangeException(nameof(gainDb));
            if (!_initialized) Start();
            var b = _browsers[role];
            _restoring = true;
            try
            {
                b.SetConstantModeSilently(false, gainDb);
                b.ApplyConstant();
            }
            finally { _restoring = false; }
            SyncFromContext();
            SaveState();
        }

        /// <summary>Rolün o an etkin dosya adı (sabit kazançta ya da seçim yoksa null).</summary>
        public string? GetSelectedFileName(CalibrationRole role) => _browsers[role].ActiveFileName;

        public IReadOnlyList<string> ApplySnapshot(CalibrationSelectionSnapshot snap)
        {
            var notes = new List<string>();
            if (snap == null) return notes;
            if (!_initialized) Start();

            if (!string.IsNullOrWhiteSpace(snap.RootFolder) &&
                !string.Equals(snap.RootFolder, _rootFolder, StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(snap.RootFolder)) { _rootFolder = snap.RootFolder!; _folderBox.Text = _rootFolder; }
                else notes.Add($"Kalibrasyon klasörü bu makinede yok ({snap.RootFolder}) — mevcut klasörde aranıyor.");
            }
            RescanAll();

            _restoring = true;
            try
            {
                foreach (var b in _browsers.Values)
                {
                    string label = CalibrationRoleInfo.Header(b.Role);
                    if (!snap.Roles.TryGetValue(b.Role.ToString(), out var sel) || sel == null)
                    {
                        if (b.Role == CalibrationRole.ReferenceHydrophone) continue;
                        notes.Add($"{label}: kurulumda yok — değiştirilmedi.");
                        continue;
                    }

                    if (b.IsGainRole && sel.UseConstantGain)
                    {
                        b.SetConstantModeSilently(false, sel.ConstantGainDb ?? b.ConstantGainDb);
                        b.ApplyConstant();
                        continue;
                    }

                    if (b.IsGainRole && b.UseConstantGain) b.SetConstantModeSilently(false);

                    if (string.IsNullOrWhiteSpace(sel.FileName) || !b.RestoreSelection(sel.FileName))
                        notes.Add($"{label}: '{sel.FileName}'" +
                                  (string.IsNullOrWhiteSpace(sel.SerialNo) ? "" : $" (S/N {sel.SerialNo})") +
                                  " katalogda bulunamadı/uygulanamadı — değiştirilmedi.");
                    else _unrestored.Remove(b.Role);
                }
            }
            finally { _restoring = false; }

            SyncFromContext();
            SaveState();
            foreach (var n in notes) Log(LogLevel.Warning, n);
            return notes;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Log
        // ═══════════════════════════════════════════════════════════════════

        private void Log(LogLevel level, string message, CalibrationRole? role = null)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            string source = role.HasValue ? $"{LogSource}/{CalibrationRoleInfo.ShortLabel(role.Value).TrimEnd(':')}" : LogSource;
            var entry = new LogEntry(level, source, message);
            try { LogSink?.Write(entry); } catch { /* log alıcısı akışı bozmamalı */ }
            LogMessage?.Invoke(this, new LogMessageEventArgs(entry));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _context.Changed -= OnContextChanged;
            base.Dispose(disposing);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Özet şeridi parçası
        // ═══════════════════════════════════════════════════════════════════

        private sealed class SummarySegment : FlowLayoutPanel
        {
            private readonly Label _label;
            private readonly Label _detail;
            private readonly Label _validity;

            public SummarySegment(string label)
            {
                AutoSize = true;
                WrapContents = false;
                Margin = new Padding(0, 0, 18, 2);
                _label = new Label { Text = label, AutoSize = true, Margin = new Padding(0, 2, 4, 0) };
                _label.Font = new Font(_label.Font, FontStyle.Bold);
                _label.ForeColor = Color.FromArgb(0x1D, 0x4E, 0xD8);
                _detail = new Label { Text = "yüklü değil", AutoSize = true, Margin = new Padding(0, 2, 4, 0) };
                _validity = new Label { AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
                Controls.Add(_label);
                Controls.Add(_detail);
                Controls.Add(_validity);
            }

            public void Set(string detail, string validity, Color validityColor, bool bold)
            {
                _detail.Text = detail;
                _validity.Text = validity;
                _validity.ForeColor = validityColor;
                _validity.Font = new Font(_detail.Font, bold ? FontStyle.Bold : FontStyle.Regular);
            }
        }
    }

    /// <summary><see cref="CalibrationBrowserControl.CalibrationApplied"/> argümanı.</summary>
    public sealed class CalibrationAppliedEventArgs : EventArgs
    {
        public CalibrationAppliedEventArgs(CalibrationRole role, CatalogEntry? entry, string? filePath,
                                           bool isConstantGain, double? constantGainDb, bool isRestore)
        {
            Role = role;
            Entry = entry;
            FilePath = filePath;
            IsConstantGain = isConstantGain;
            ConstantGainDb = constantGainDb;
            IsRestore = isRestore;
        }

        public CalibrationRole Role { get; }

        /// <summary>Aktif yapılan katalog kaydı (sabit kazançta null).</summary>
        public CatalogEntry? Entry { get; }
        public string? FilePath { get; }
        public bool IsConstantGain { get; }
        public double? ConstantGainDb { get; }

        /// <summary>Açılışta kalıcı durumdan / kurulumdan geri yükleme sırasında mı.</summary>
        public bool IsRestore { get; }
    }

    /// <summary><see cref="CalibrationBrowserControl.CalibrationFolderScanned"/> argümanı.</summary>
    public sealed class CalibrationFolderScannedEventArgs : EventArgs
    {
        public CalibrationFolderScannedEventArgs(string rootFolder, bool exists, int projector, int hydrophone,
                                                 int powerAmplifier, int filter, int referenceHydrophone)
        {
            RootFolder = rootFolder;
            Exists = exists;
            ProjectorCount = projector;
            HydrophoneCount = hydrophone;
            PowerAmplifierCount = powerAmplifier;
            FilterPreAmplifierCount = filter;
            ReferenceHydrophoneCount = referenceHydrophone;
        }

        public string RootFolder { get; }
        public bool Exists { get; }
        public int ProjectorCount { get; }
        public int HydrophoneCount { get; }
        public int PowerAmplifierCount { get; }
        public int FilterPreAmplifierCount { get; }
        public int ReferenceHydrophoneCount { get; }
    }
}
