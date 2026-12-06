using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs
{
    /// <summary>
    /// Test Ayarları kontrolünün ölçüm tarafıyla konuştuğu yüz. Bileşik kontrol bunu kendisi uygular; kontrolü tek başına
    /// kullanan uygulama kendi sınıfıyla uygulayabilir ya da boş bırakabilir (o zaman ürün uygulama / kaydetme yalnız
    /// Ölçüm Bilgileri ve kriterleri etkiler).
    /// </summary>
    public interface ITestSettingsHost
    {
        /// <summary>Şimdiki ölçüm büyüklüğü: "TVR" ya da "RVS".</summary>
        string CurrentQuantity { get; }

        /// <summary>Sinyal planının pulse frekansları (Hz).</summary>
        IReadOnlyList<double> CurrentFrequenciesHz { get; }

        /// <summary>Seçili kalibrasyon dosyalarından cihaz satırları.</summary>
        IReadOnlyList<TestDevice> GetCalibrationDevices();

        /// <summary>Şimdiki ayarlar (tür, yöntem, reçete, sinyal planı) ürün şablonu olarak (kimlik boş).</summary>
        ProductDefinition CaptureProduct();

        /// <summary>Ürün şablonunun ölçüm ayarlarını uygular (tür, yöntem, reçete, sinyal planı).</summary>
        void ApplyProduct(ProductDefinition product);
    }

    /// <summary>
    /// Test Ayarları: ürün şablonu, Ölçüm Bilgileri, kullanılan cihazlar (kalibrasyondan + elle), geçti/kaldı kriterleri ve
    /// son değerlendirme. C:\Repos-CIA "Test Ayarları" sekmesinin akustik ölçüme uyarlanmışı. Mantık UI'sızdır
    /// (<see cref="TestSnapshot"/>, <see cref="LimitCriteria"/>, <see cref="ProductDefinition"/>).
    /// </summary>
    [ToolboxItem(true)]
    public sealed class TestSettingsControl : UserControl
    {
        private const string LogSource = "Test Ayarları";

        // ── Ürün ──
        private readonly ComboBox _productCombo;
        private readonly Button _applyProduct, _saveProduct, _reloadProducts, _openProducts;
        private readonly Label _productSummary;
        private readonly StatusBadge _productBadge;

        // ── Ölçüm Bilgileri ──
        private readonly TextBox _operator, _project, _stock, _serial, _revision, _workOrder, _temperature, _description;

        // ── Cihazlar ──
        private readonly DataGridView _devices;
        private readonly Label _expiredStrip;
        private readonly Button _addDevice, _removeDevice, _refreshDevices;

        // ── Kriterler ──
        private readonly Label _criteriaLabel, _criteriaName;
        private readonly Button _loadCriteria, _clearCriteria, _templateCriteria;

        // ── Sonuç ──
        private readonly StatusBadge _overall;
        private readonly TableLayoutPanel _devicesLayout, _top, _root;
        private readonly Label _resultTitle;
        private readonly DataGridView _result;
        private readonly Button _openResultFolder;

        private ITestSettingsHost? _host;
        private ProductDefinition? _product;
        private LimitCriteria? _criteria;
        private readonly List<TestDevice> _calDevices = new List<TestDevice>();
        private readonly List<TestDevice> _manualDevices = new List<TestDevice>();
        private readonly HashSet<string> _unusedCalFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private TestEvaluation? _lastEvaluation;
        private string? _lastResultFolder;
        private bool _loading, _initialized;
        private string _stateKey = "default", _productFolder = "", _criteriaFolder = "";
        private bool _persist = true, _requireSerial = true, _blockExpired;

        public TestSettingsControl()
        {
            var th = UiTheme.Current;
            BackColor = th.PageBackColor;
            AutoScroll = true;
            int S(int px) => UiTheme.S(px);

            // ── Ürün ──
            _productCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(420), Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 0, 0, S(4)) };
            _applyProduct = new Button { Text = "Uygula", AutoSize = true };
            _saveProduct = new Button { Text = "Mevcut ayarlardan kaydet…", AutoSize = true };
            _reloadProducts = new Button { Text = "Yenile", AutoSize = true };
            _openProducts = new Button { Text = "Klasörü aç", AutoSize = true };
            th.StyleButton(_applyProduct, primary: true);
            foreach (var b in new[] { _saveProduct, _reloadProducts, _openProducts }) th.StyleButton(b);
            _productSummary = new Label { AutoSize = true, ForeColor = th.MutedTextColor, Margin = new Padding(0, 0, 0, S(6)) };
            _productBadge = new StatusBadge { Visible = false };
            ProductCard = new CardPanel { Title = "Ürün", Icon = CardIcon.Package, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(5), S(6)) };
            ProductCard.SetAccent(UiTheme.Blue);
            ProductCard.HeaderTools.Controls.Add(_productBadge);
            ProductCard.Controls.Add(Stack(_productCombo, _productSummary, Flow(_applyProduct, _saveProduct, _reloadProducts, _openProducts)));

            // ── Kriterler ──
            _criteriaName = new Label { AutoSize = true, Font = th.CreateFont(th.BaseFontSize + 0.5f, FontStyle.Bold), Margin = new Padding(0, S(2), 0, S(2)) };
            _criteriaLabel = new Label { AutoSize = true, ForeColor = th.MutedTextColor, Margin = new Padding(0, 0, 0, S(6)) };
            _loadCriteria = new Button { Text = "Yükle…", AutoSize = true };
            _clearCriteria = new Button { Text = "Kaldır", AutoSize = true };
            _templateCriteria = new Button { Text = "Şablon oluştur…", AutoSize = true };
            foreach (var b in new[] { _loadCriteria, _clearCriteria, _templateCriteria }) th.StyleButton(b);
            CriteriaCard = new CardPanel { Title = "Geçti/Kaldı Kriterleri", Icon = CardIcon.Ruler, Dock = DockStyle.Fill, Margin = new Padding(S(5), 0, 0, S(6)) };
            CriteriaCard.SetAccent(UiTheme.Amber);
            CriteriaCard.Controls.Add(Stack(_criteriaName, _criteriaLabel, Flow(_loadCriteria, _clearCriteria, _templateCriteria)));
            CriteriaCard.Resize += (s, e) => _criteriaLabel.MaximumSize = new Size(Math.Max(S(100), CriteriaCard.DisplayRectangle.Width), 0);
            ProductCard.Resize += (s, e) => _productSummary.MaximumSize = new Size(Math.Max(S(100), ProductCard.DisplayRectangle.Width), 0);

            // ── Ölçüm Bilgileri (alan genişlikleri sabit, kısa) ──
            _operator = Tb(220); _project = Tb(160); _stock = Tb(160); _serial = Tb(220); _revision = Tb(160); _workOrder = Tb(160);
            _temperature = Tb(90);
            _description = new TextBox { Width = S(420), Margin = Padding.Empty };
            th.StyleTextBox(_description);
            _serial.BackColor = th.AccentSoft;
            var info = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 6, RowCount = 3, Dock = DockStyle.Top };
            for (int c = 0; c < 6; c++) info.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int r = 0; r < 3; r++) info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            void F(int col, int row, string caption, Control box, bool accent = false, int span = 1)
            {
                var cap = new Label
                {
                    Text = caption, AutoSize = true, Anchor = AnchorStyles.Left,
                    Margin = new Padding(col == 0 ? 0 : S(14), S(5), S(4), S(5)),
                    ForeColor = accent ? th.Accent : th.MutedTextColor,
                    Font = accent ? th.CreateFont(th.BaseFontSize, FontStyle.Bold) : th.CreateFont(th.BaseFontSize)
                };
                box.Anchor = AnchorStyles.Left;
                box.Margin = new Padding(0, S(2), 0, S(2));
                info.Controls.Add(cap, col * 2, row);
                info.Controls.Add(box, col * 2 + 1, row);
                if (span > 1) info.SetColumnSpan(box, span * 2 - 1);
            }
            F(0, 0, "Operatör Adı:", _operator); F(1, 0, "Proje No:", _project); F(2, 0, "Stok No:", _stock);
            F(0, 1, "Seri No *:", _serial, accent: true); F(1, 1, "Revizyon No:", _revision); F(2, 1, "İş Emri:", _workOrder);
            F(0, 2, "Test Sıcaklığı (°C):", _temperature); F(1, 2, "Açıklama:", _description, span: 2);
            InfoCard = new CardPanel { Title = "Ölçüm Bilgileri", Icon = CardIcon.Clipboard, Subtitle = "sonraki teste taşınır · test başlama zamanı kendiliğinden yazılır", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(6)) };
            InfoCard.SetAccent(UiTheme.Purple);
            InfoCard.Controls.Add(info);

            // ── Cihazlar ──
            _devices = Grid(readOnly: false);
            _devices.Columns.Add(new DataGridViewCheckBoxColumn { Name = "used", HeaderText = "Kullanıldı", Width = S(78) });
            AddText(_devices, "name", "Cihaz Adı", 160); AddText(_devices, "type", "Tip No", 110); AddText(_devices, "ms", "MS-No", 110);
            AddText(_devices, "sn", "Seri No", 100); AddText(_devices, "cal", "Kalibrasyon Tarihi", 130); AddText(_devices, "due", "Geçerlilik Bitişi", 120);
            AddText(_devices, "state", "Kalibrasyon", 150, readOnly: true); AddText(_devices, "note", "Not", 160); AddText(_devices, "src", "Kaynak", 240, readOnly: true);
            th.UseBadgeColumn(_devices, "state", UiTheme.KindOfText);
            _expiredStrip = new Label
            {
                Dock = DockStyle.Fill, Visible = false, AutoSize = true, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
                BackColor = th.DangerBack, ForeColor = th.DangerFore, Font = th.CreateFont(th.BaseFontSize, FontStyle.Bold), Padding = new Padding(S(8), S(5), S(8), S(5)),
                Margin = new Padding(0, 0, 0, S(4))
            };
            _addDevice = new Button { Text = "+ Cihaz ekle", AutoSize = true };
            _removeDevice = new Button { Text = "Seçiliyi sil", AutoSize = true };
            _refreshDevices = new Button { Text = "Kalibrasyondan yenile", AutoSize = true };
            foreach (var b in new[] { _addDevice, _removeDevice, _refreshDevices }) th.StyleButton(b);
            var devHint = new Label
            {
                Text = "Kalibrasyon satırları salt okunur · tarih gg.aa.yyyy",
                AutoSize = true, ForeColor = th.MutedTextColor, Margin = new Padding(S(9), S(8), S(3), S(3))
            };
            DevicesCard = new CardPanel { Title = "Kullanılan Cihazlar", Icon = CardIcon.Tool, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(6)) };
            DevicesCard.SetAccent(UiTheme.Teal);
            _devicesLayout = Rows(_expiredStrip, _devices, Flow(_addDevice, _removeDevice, _refreshDevices, devHint));
            DevicesCard.Controls.Add(_devicesLayout);

            // ── Sonuç ──
            _overall = new StatusBadge { Large = true, Text = "—", Margin = new Padding(S(3), S(2), S(8), 0) };
            _openResultFolder = new Button { Text = "Sonuç klasörünü aç", AutoSize = true, Enabled = false };
            th.StyleButton(_openResultFolder);
            _resultTitle = new Label { Dock = DockStyle.Fill, AutoSize = true, AutoEllipsis = true, ForeColor = th.MutedTextColor, Margin = new Padding(0, 0, 0, S(4)) };
            _result = Grid(readOnly: true);
            AddText(_result, "f", "f (kHz)", 70); AddText(_result, "v", "Değer (dB)", 90); AddText(_result, "min", "Alt (dB)", 80);
            AddText(_result, "max", "Üst (dB)", 80); AddText(_result, "verdict", "Durum", 110); AddText(_result, "rule", "Kural", 100);
            AddText(_result, "note", "Not", 320);
            th.UseBadgeColumn(_result, "verdict", UiTheme.KindOfText);
            ResultCard = new CardPanel { Title = "Son Değerlendirme", Icon = CardIcon.Report, Dock = DockStyle.Fill, Margin = Padding.Empty };
            ResultCard.SetAccent(UiTheme.Coral);
            ResultCard.HeaderTools.Controls.Add(_overall);
            ResultCard.HeaderTools.Controls.Add(_openResultFolder);
            ResultCard.Controls.Add(Rows(_resultTitle, _result));

            // ── Yerleşim: üstteki iki sıra içeriğe göre, cihazlar ve sonuç kalan alanı paylaşır; yer yetmezse kaydırma ──
            _top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            _top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            _top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            _top.Controls.Add(ProductCard, 0, 0);
            _top.Controls.Add(CriteriaCard, 1, 0);
            _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(S(8)) };
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(150)));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(190)));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            _root.Controls.Add(_top, 0, 0); _root.Controls.Add(InfoCard, 0, 1); _root.Controls.Add(DevicesCard, 0, 2); _root.Controls.Add(ResultCard, 0, 3);
            Controls.Add(_root);
            Size = new Size(S(1000), S(860));

            // ── Olaylar ──
            foreach (var t in new[] { _operator, _project, _stock, _serial, _revision, _workOrder, _temperature, _description })
                t.TextChanged += (s, e) => OnEdited();
            _applyProduct.Click += (s, e) => ApplySelectedProduct();
            _saveProduct.Click += (s, e) => SaveProductFromCurrent();
            _reloadProducts.Click += (s, e) => ReloadProducts();
            _openProducts.Click += (s, e) => OpenFolder(ProductCatalog.Resolve(_productFolder));
            _productCombo.SelectedIndexChanged += (s, e) => UpdateProductSummary();
            _addDevice.Click += (s, e) => { _manualDevices.Add(new TestDevice { Name = "Yeni cihaz" }); RebuildDevices(); OnEdited(); };
            _removeDevice.Click += (s, e) => RemoveSelectedDevice();
            _refreshDevices.Click += (s, e) => RefreshCalibrationDevices();
            _devices.CellEndEdit += (s, e) => StoreDeviceRow(e.RowIndex);
            _devices.CurrentCellDirtyStateChanged += (s, e) => { if (_devices.IsCurrentCellDirty && _devices.CurrentCell is DataGridViewCheckBoxCell) _devices.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _devices.CellValueChanged += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 0) StoreDeviceRow(e.RowIndex); };
            _devices.DataError += (s, e) => e.ThrowException = false;
            _loadCriteria.Click += (s, e) => PickCriteria();
            _clearCriteria.Click += (s, e) => { SetCriteria(null); Log(LogLevel.Info, "Kriterler kaldırıldı."); };
            _templateCriteria.Click += (s, e) => CreateCriteriaTemplate();
            _openResultFolder.Click += (s, e) => { if (_lastResultFolder != null) OpenFolder(_lastResultFolder); };

            UpdateCriteriaLabel();
            UpdateButtons();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Özellikler / olaylar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Ölçüm tarafı (bileşik kontrol kendisi bağlar). null = tek başına kullanım.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ITestSettingsHost? Host
        {
            get => _host;
            set { _host = value; UpdateButtons(); if (_initialized) RefreshCalibrationDevices(); }
        }

        [Category("Davranış"), DefaultValue("default"), Description("Ayarların saklandığı anahtar (%AppData%\\AcousticMeasurements.Production\\TestSettings.<anahtar>.json).")]
        public string StateKey { get => _stateKey; set => _stateKey = string.IsNullOrWhiteSpace(value) ? "default" : value.Trim(); }

        [Category("Davranış"), DefaultValue(true), Description("Ölçüm Bilgileri, elle girilen cihazlar, kriter dosyası ve seçili ürün saklansın.")]
        public bool PersistState { get => _persist; set => _persist = value; }

        [Category("Davranış"), DefaultValue(""), Description("Ürün şablonu klasörü (*.mproduct). Boş = %AppData%\\AcousticMeasurements\\Products.")]
        public string ProductFolder { get => _productFolder; set { _productFolder = value?.Trim() ?? ""; if (_initialized) ReloadProducts(); } }

        [Category("Davranış"), DefaultValue(""), Description("Kriter dosyaları için varsayılan klasör. Boş = %AppData%\\AcousticMeasurements\\Criteria.")]
        public string CriteriaFolder { get => _criteriaFolder; set => _criteriaFolder = value?.Trim() ?? ""; }

        [Category("Davranış"), DefaultValue(true), Description("Seri No boşsa ölçüm başlamasın (hazır olma listesinde Eksik).")]
        public bool RequireSerialNo { get => _requireSerial; set { _requireSerial = value; Changed?.Invoke(this, EventArgs.Empty); } }

        [Category("Davranış"), DefaultValue(false), Description("Kalibrasyon süresi geçmiş cihaz ölçümü engellesin (Hata). false = Uyarı.")]
        public bool BlockExpiredDevices { get => _blockExpired; set { _blockExpired = value; Changed?.Invoke(this, EventArgs.Empty); } }

        /// <summary>Ölçüm Bilgileri, cihazlar, kriter ya da ürün değişti.</summary>
        public event EventHandler? Changed;

        public event EventHandler<LogMessageEventArgs>? LogMessage;

        /// <summary>Son Değerlendirme güncellendi (<see cref="ShowEvaluation"/>).</summary>
        public event EventHandler? EvaluationShown;

        /// <summary>Seçili / uygulanmış ürün şablonu.</summary>
        [Browsable(false)]
        public ProductDefinition? Product => _product;

        /// <summary>Yüklü kriterler.</summary>
        [Browsable(false)]
        public LimitCriteria? Criteria => _criteria;

        /// <summary>Son değerlendirme.</summary>
        [Browsable(false)]
        public TestEvaluation? LastEvaluation => _lastEvaluation;

        // ── Kartlar ──
        /// <summary>Ürün kartı (çerçeve, renk, başlık koddan değiştirilebilir).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CardPanel ProductCard { get; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CardPanel CriteriaCard { get; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CardPanel InfoCard { get; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CardPanel DevicesCard { get; }

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CardPanel ResultCard { get; }

        /// <summary>Bu sekmedeki bütün kartlar.</summary>
        [Browsable(false)]
        public IReadOnlyList<CardPanel> Cards => new[] { ProductCard, CriteriaCard, InfoCard, DevicesCard, ResultCard };

        private Color _cardBorderColor = Color.Empty;
        private CardBorderStyle _cardBorderStyle = CardBorderStyle.Theme;
        private float _cardBorderWidth;

        [Category("Kart çerçevesi"), DefaultValue(typeof(Color), ""), Description("Bu sekmedeki kartların çerçeve rengi. Boş = tema.")]
        public Color CardBorderColor { get => _cardBorderColor; set { _cardBorderColor = value; foreach (var c in Cards) c.BorderColor = value; } }

        [Category("Kart çerçevesi"), DefaultValue(CardBorderStyle.Theme), Description("Bu sekmedeki kartların çizgi türü: Solid, Dash, Dot, DashDot, DashDotDot, None.")]
        public CardBorderStyle CardBorderDashStyle { get => _cardBorderStyle; set { _cardBorderStyle = value; foreach (var c in Cards) c.BorderDashStyle = value; } }

        [Category("Kart çerçevesi"), DefaultValue(0f), Description("Bu sekmedeki kartların çerçeve kalınlığı (px). 0 = tema.")]
        public float CardBorderWidth { get => _cardBorderWidth; set { _cardBorderWidth = value; foreach (var c in Cards) c.BorderWidth = value; } }

        /// <summary>Ekrandaki Ölçüm Bilgileri (kopya).</summary>
        public TestInfo GetInfo() => new TestInfo
        {
            OperatorName = _operator.Text.Trim(), ProjectNo = _project.Text.Trim(), StockNo = _stock.Text.Trim(), SerialNo = _serial.Text.Trim(),
            RevisionNo = _revision.Text.Trim(), WorkOrder = _workOrder.Text.Trim(), TestTemperature = _temperature.Text.Trim(),
            Description = _description.Text.Trim(), Extra = new Dictionary<string, string>(_extraInfo)
        };
        private Dictionary<string, string> _extraInfo = new Dictionary<string, string>();

        /// <summary>Ölçüm Bilgilerini koddan doldurur (ör. kendi iş emri sisteminizden).</summary>
        public void SetInfo(TestInfo info)
        {
            if (info == null) return;
            _loading = true;
            try
            {
                _operator.Text = info.OperatorName; _project.Text = info.ProjectNo; _stock.Text = info.StockNo; _serial.Text = info.SerialNo;
                _revision.Text = info.RevisionNo; _workOrder.Text = info.WorkOrder; _temperature.Text = info.TestTemperature;
                _description.Text = info.Description;
                _extraInfo = info.Extra != null ? new Dictionary<string, string>(info.Extra) : new Dictionary<string, string>();
            }
            finally { _loading = false; }
            OnEdited();
        }

        /// <summary>Seri No'yu koddan verir (barkod okuyucu vb.).</summary>
        public void SetSerialNo(string serialNo) { _serial.Text = serialNo ?? ""; }

        /// <summary>Bütün cihaz satırları (kalibrasyon + elle; kullanılmayanlar dahil).</summary>
        public IReadOnlyList<TestDevice> GetDevices() =>
            _calDevices.Select(d => { var c = d.Clone(); c.Used = !_unusedCalFiles.Contains(d.CalibrationFile ?? ""); return c; })
                       .Concat(_manualDevices.Select(d => d.Clone())).ToList();

        /// <summary>Ölçüm başında dondurulacak anlık görüntü.</summary>
        public TestSnapshot CreateSnapshot() => new TestSnapshot
        {
            Product = _product, Info = GetInfo(), Devices = GetDevices().ToList(), Criteria = _criteria, TakenAt = DateTime.Now
        };

        // ═══════════════════════════════════════════════════════════════════
        //  Yaşam döngüsü
        // ═══════════════════════════════════════════════════════════════════

        private bool IsDesignTime => DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime || (Site?.DesignMode ?? false);

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Start();
            var form = FindForm();
            if (form != null && !_closingHooked) { _closingHooked = true; form.FormClosing += (s, ev) => SaveState(); }
        }
        private bool _closingHooked;

        /// <summary>Kalıcı durumu ve ürün listesini yükler. Load'da kendiliğinden çağrılır; tekrar çağrılması zararsızdır.</summary>
        public void Start()
        {
            if (IsDesignTime || _initialized) return;
            _initialized = true;
            LoadState();
            ReloadProducts();
            RefreshCalibrationDevices();
        }

        private string StatePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AcousticMeasurements.Production",
                         "TestSettings." + Safe(_stateKey) + ".json");

        private sealed class State
        {
            public TestInfo? Info { get; set; }
            public List<TestDevice>? ManualDevices { get; set; }
            public List<string>? UnusedCalibrationFiles { get; set; }
            public string? CriteriaFile { get; set; }
            public string? ProductId { get; set; }
        }

        private void LoadState()
        {
            if (!_persist || !File.Exists(StatePath)) return;
            State? st = null;
            try { st = JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath), TestJson.Options); }
            catch (Exception ex) { Log(LogLevel.Warning, "Test Ayarları okunamadı: " + ex.Message); }
            if (st == null) return;
            if (st.Info != null) SetInfo(st.Info);
            _manualDevices.Clear();
            if (st.ManualDevices != null) _manualDevices.AddRange(st.ManualDevices.Select(d => { d.Source = TestDeviceSource.Manual; return d; }));
            _unusedCalFiles.Clear();
            if (st.UnusedCalibrationFiles != null) foreach (var f in st.UnusedCalibrationFiles) _unusedCalFiles.Add(f);
            if (!string.IsNullOrWhiteSpace(st.ProductId))
            {
                try { _product = ProductCatalog.Find(_productFolder, st.ProductId); } catch { _product = null; }
            }
            if (!string.IsNullOrWhiteSpace(st.CriteriaFile))
            {
                try
                {
                    if (st.CriteriaFile!.EndsWith("#criteria", StringComparison.Ordinal)) _criteria = _product?.Criteria;
                    else if (File.Exists(st.CriteriaFile)) _criteria = LimitCriteria.Load(st.CriteriaFile);
                    else Log(LogLevel.Warning, "Son kriter dosyası bulunamadı: " + st.CriteriaFile);
                }
                catch (Exception ex) { Log(LogLevel.Warning, "Son kriter dosyası yüklenemedi: " + ex.Message); }
            }
            RebuildDevices();
            UpdateCriteriaLabel();
        }

        /// <summary>Durumu yazar (form kapanırken kendiliğinden).</summary>
        public void SaveState()
        {
            if (!_persist || IsDesignTime || !_initialized) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
                var st = new State
                {
                    Info = GetInfo(),
                    ManualDevices = _manualDevices.ToList(),
                    UnusedCalibrationFiles = _unusedCalFiles.ToList(),
                    CriteriaFile = _criteria?.SourceFile,
                    ProductId = _product?.Id
                };
                File.WriteAllText(StatePath, JsonSerializer.Serialize(st, TestJson.Options));
            }
            catch (Exception ex) { Log(LogLevel.Warning, "Test Ayarları kaydedilemedi: " + ex.Message); }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Ürün
        // ═══════════════════════════════════════════════════════════════════

        private sealed class ProductItem
        {
            public ProductItem(ProductDefinition p) { Product = p; }
            public ProductDefinition Product { get; }
            public override string ToString() => Product.DisplayName;
        }

        /// <summary>Ürün klasörünü yeniden okur.</summary>
        public void ReloadProducts()
        {
            var errors = new List<string>();
            IReadOnlyList<ProductDefinition> list;
            try { list = ProductCatalog.List(_productFolder, errors); }
            catch (Exception ex) { list = Array.Empty<ProductDefinition>(); errors.Add(ex.Message); }
            foreach (var e in errors) Log(LogLevel.Warning, "Ürün dosyası okunamadı: " + e);
            _productCombo.BeginUpdate();
            try
            {
                _productCombo.Items.Clear();
                foreach (var p in list) _productCombo.Items.Add(new ProductItem(p));
                if (_product != null)
                {
                    for (int i = 0; i < _productCombo.Items.Count; i++)
                        if (string.Equals(((ProductItem)_productCombo.Items[i]!).Product.Id, _product.Id, StringComparison.OrdinalIgnoreCase)) { _productCombo.SelectedIndex = i; break; }
                }
                else if (_productCombo.Items.Count > 0) _productCombo.SelectedIndex = 0;
            }
            finally { _productCombo.EndUpdate(); }
            UpdateProductSummary();
            UpdateButtons();
        }

        private ProductDefinition? SelectedProduct => (_productCombo.SelectedItem as ProductItem)?.Product;

        private void UpdateProductSummary()
        {
            var p = SelectedProduct;
            if (p == null)
            {
                _productSummary.Text = "Ürün şablonu yok — \"Mevcut ayarlardan kaydet…\" ile oluşturun.";
                _productBadge.Visible = false;
                return;
            }
            string method = p.Measurement == "TVR" ? "" : p.RvsMethod == "ReferenceSubstitution" ? " · yerine koyma" : " · bilinen projektör";
            string crit = p.Criteria != null ? "kriter: " + p.Criteria : !string.IsNullOrWhiteSpace(p.CriteriaFile) ? "kriter dosyası: " + p.CriteriaFile : "kriter yok";
            string signal = p.Signal.HasValue ? "sinyal planı var" : "sinyal planı yok";
            bool isApplied = _product != null && string.Equals(_product.Id, p.Id, StringComparison.OrdinalIgnoreCase);
            _productBadge.Text = isApplied ? "Uygulandı" : "Uygulanmadı";
            _productBadge.Set(_productBadge.Text, isApplied ? BadgeKind.Success : BadgeKind.Neutral);
            _productBadge.Visible = true;
            _productSummary.Text = $"{p.Measurement}{method} · reçete: {(string.IsNullOrWhiteSpace(p.RecipeKey) ? "varsayılan" : p.RecipeKey)} · {signal} · {crit}";
        }

        private void ApplySelectedProduct()
        {
            var p = SelectedProduct;
            if (p == null) return;
            try { ApplyProduct(p); }
            catch (Exception ex) { Error("Ürün uygulanamadı", ex); }
        }

        /// <summary>
        /// Ürün şablonunu uygular: ölçüm ayarları (host varsa: tür, yöntem, reçete, sinyal planı), kriterler, varsayılan Ölçüm
        /// Bilgileri (dolu alanlar; Seri No / Operatör / İş Emri korunur).
        /// </summary>
        public void ApplyProduct(ProductDefinition product)
        {
            if (product == null) throw new ArgumentNullException(nameof(product));
            var criteria = product.ResolveCriteria();       // önce dosya hatasını yakala
            _host?.ApplyProduct(product);
            _product = product;
            SetCriteria(criteria, silent: true);
            var d = product.DefaultInfo;
            if (d != null)
            {
                _loading = true;
                try
                {
                    void Set(TextBox t, string? v) { if (!string.IsNullOrWhiteSpace(v)) t.Text = v; }
                    Set(_project, d.ProjectNo); Set(_stock, string.IsNullOrWhiteSpace(d.StockNo) ? product.Id : d.StockNo);
                    Set(_revision, string.IsNullOrWhiteSpace(d.RevisionNo) ? product.Revision : d.RevisionNo);
                    Set(_temperature, d.TestTemperature); Set(_description, d.Description);
                }
                finally { _loading = false; }
            }
            else if (string.IsNullOrWhiteSpace(_stock.Text)) { _loading = true; try { _stock.Text = product.Id; } finally { _loading = false; } }
            UpdateProductSummary();
            Log(LogLevel.Info, $"Ürün şablonu uygulandı: {product.DisplayName}" + (criteria != null ? " · kriter " + criteria : ""));
            OnEdited();
        }

        private void SaveProductFromCurrent()
        {
            if (_host == null) return;
            ProductDefinition p;
            try { p = _host.CaptureProduct(); }
            catch (Exception ex) { Error("Mevcut ayarlar alınamadı", ex); return; }
            var info = GetInfo();
            string id0 = _product?.Id ?? (string.IsNullOrWhiteSpace(info.StockNo) ? "" : info.StockNo);
            using (var dlg = new ProductDialog(id0, _product?.Name ?? "", _product?.Model ?? "", string.IsNullOrWhiteSpace(info.RevisionNo) ? _product?.Revision ?? "" : info.RevisionNo))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                p.Id = dlg.EnteredId; p.Name = dlg.EnteredName; p.Model = dlg.EnteredModel; p.Revision = dlg.EnteredRevision;
            }
            p.Author = Environment.UserName;
            p.Criteria = _criteria;
            p.CriteriaFile = null;
            p.DefaultInfo = new TestInfo
            {
                ProjectNo = info.ProjectNo, StockNo = info.StockNo, RevisionNo = info.RevisionNo, Description = info.Description
            };
            try
            {
                string path = Path.Combine(ProductCatalog.Resolve(_productFolder), ProductDefinition.SafeFileName(p.Id) + ProductDefinition.FileExtension);
                if (File.Exists(path) && MessageBox.Show(FindForm(), $"\"{p.Id}\" ürünü zaten var. Üzerine yazılsın mı?", "Ürün şablonu",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                ProductCatalog.Save(_productFolder, p);
                _product = p;
                ReloadProducts();
                Log(LogLevel.Info, "Ürün şablonu kaydedildi: " + path);
            }
            catch (Exception ex) { Error("Ürün kaydedilemedi", ex); }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Cihazlar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Kalibrasyon satırlarını host'tan yeniden alır (kalibrasyon seçimi değişince bileşik kontrol çağırır).</summary>
        public void RefreshCalibrationDevices()
        {
            if (InvokeRequired) { try { BeginInvoke(new Action(RefreshCalibrationDevices)); } catch (InvalidOperationException) { } return; }
            _calDevices.Clear();
            if (_host != null)
            {
                try { _calDevices.AddRange(_host.GetCalibrationDevices()); }
                catch (Exception ex) { Log(LogLevel.Warning, "Kalibrasyon cihazları alınamadı: " + ex.Message); }
            }
            RebuildDevices();
        }

        private void RebuildDevices()
        {
            _loading = true;
            try
            {
                _devices.Rows.Clear();
                var now = DateTime.Today;
                foreach (var d in _calDevices)
                {
                    bool used = !_unusedCalFiles.Contains(d.CalibrationFile ?? "");
                    int i = _devices.Rows.Add(used, d.Name, d.TypeNo, d.MsNo, d.SerialNo, Date(d.CalibrationDate), Date(d.CalibrationDueDate),
                                              d.CalibrationStatus(now), d.Note, "Kalibrasyon: " + d.CalibrationFile);
                    var row = _devices.Rows[i];
                    row.Tag = d;
                    for (int c = 1; c < row.Cells.Count; c++) row.Cells[c].ReadOnly = true;
                    row.DefaultCellStyle.BackColor = Color.FromArgb(245, 248, 252);
                    PaintState(row, d, now);
                }
                foreach (var d in _manualDevices)
                {
                    int i = _devices.Rows.Add(d.Used, d.Name, d.TypeNo, d.MsNo, d.SerialNo, Date(d.CalibrationDate), Date(d.CalibrationDueDate),
                                              d.CalibrationStatus(now), d.Note, "Elle");
                    _devices.Rows[i].Tag = d;
                    PaintState(_devices.Rows[i], d, now);
                }
            }
            finally { _loading = false; }
            UpdateExpiredStrip();
            UpdateButtons();
        }

        private void UpdateExpiredStrip()
        {
            var now = DateTime.Today;
            var expired = GetDevices().Where(d => d.Used && d.IsCalibrationValid(now) == false).Select(d => d.ToString()).ToList();
            _expiredStrip.Visible = expired.Count > 0;
            int calCount = _calDevices.Count, used = GetDevices().Count(d => d.Used);
            DevicesCard.Subtitle = $"{used} kullanılıyor · {calCount} kalibrasyondan · {_manualDevices.Count} elle";
            _expiredStrip.Text = expired.Count > 0 ? "Kalibrasyonu geçmiş cihaz kullanılıyor: " + string.Join(", ", expired) : "";
        }

        private static void PaintState(DataGridViewRow row, TestDevice d, DateTime now)
        {
            var cell = row.Cells["state"];
            cell.Style.ForeColor = d.IsCalibrationValid(now) switch
            {
                false => Color.FromArgb(198, 40, 40),
                true when (d.CalibrationDueDate!.Value.Date - now).TotalDays <= 30 => Color.FromArgb(200, 120, 0),
                true => Color.FromArgb(46, 125, 50),
                _ => SystemColors.GrayText
            };
            if (d.IsCalibrationValid(now) == false) cell.Style.Font = new Font(row.DataGridView!.Font, FontStyle.Bold);
        }

        private void StoreDeviceRow(int index)
        {
            if (_loading || index < 0 || index >= _devices.Rows.Count) return;
            var row = _devices.Rows[index];
            if (!(row.Tag is TestDevice d)) return;
            bool used = Convert.ToBoolean(row.Cells["used"].Value ?? false, CultureInfo.InvariantCulture);
            if (d.Source == TestDeviceSource.Calibration)
            {
                if (used) _unusedCalFiles.Remove(d.CalibrationFile ?? ""); else _unusedCalFiles.Add(d.CalibrationFile ?? "");
            }
            else
            {
                d.Used = used;
                d.Name = Cell(row, "name"); d.TypeNo = Cell(row, "type"); d.MsNo = Cell(row, "ms"); d.SerialNo = Cell(row, "sn"); d.Note = Cell(row, "note");
                d.CalibrationDate = ParseDate(Cell(row, "cal"), out bool okCal);
                d.CalibrationDueDate = ParseDate(Cell(row, "due"), out bool okDue);
                if (!okCal || !okDue) Log(LogLevel.Warning, $"{d.Name}: tarih okunamadı (gg.aa.yyyy).");
                _loading = true;
                try
                {
                    row.Cells["cal"].Value = Date(d.CalibrationDate);
                    row.Cells["due"].Value = Date(d.CalibrationDueDate);
                    row.Cells["state"].Value = d.CalibrationStatus(DateTime.Today);
                    PaintState(row, d, DateTime.Today);
                }
                finally { _loading = false; }
            }
            UpdateExpiredStrip();
            OnEdited();
        }

        private void RemoveSelectedDevice()
        {
            if (_devices.CurrentRow?.Tag is TestDevice d && d.Source == TestDeviceSource.Manual)
            {
                _manualDevices.Remove(d);
                RebuildDevices();
                OnEdited();
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kriterler
        // ═══════════════════════════════════════════════════════════════════

        private string CriteriaDir =>
            string.IsNullOrWhiteSpace(_criteriaFolder)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AcousticMeasurements", "Criteria")
                : _criteriaFolder;

        /// <summary>Kriter dosyasını yükler (hatalıysa sorunlar <see cref="InvalidDataException"/> içinde).</summary>
        public void LoadCriteria(string path)
        {
            var c = LimitCriteria.Load(path);
            SetCriteria(c);
        }

        /// <summary>Kriterleri değiştirir (null = kaldır).</summary>
        public void SetCriteria(LimitCriteria? criteria) => SetCriteria(criteria, silent: false);

        private void SetCriteria(LimitCriteria? criteria, bool silent)
        {
            _criteria = criteria;
            UpdateCriteriaLabel();
            if (!silent && criteria != null) Log(LogLevel.Info, "Kriter yüklendi: " + criteria + " (" + Path.GetFileName(criteria.SourceFile ?? "") + ")");
            OnEdited();
        }

        private void UpdateCriteriaLabel()
        {
            var c = _criteria;
            _criteriaName.Text = c == null ? "Kriter yüklü değil" : (string.IsNullOrWhiteSpace(c.Name) ? "(adsız)" : c.Name) + (string.IsNullOrWhiteSpace(c.Version) ? "" : " v" + c.Version);
            _criteriaName.ForeColor = c == null ? UiTheme.Current.MutedTextColor : UiTheme.Current.TextColor;
            _criteriaLabel.Text = c == null
                ? "Ölçümler değerlendirilmez (DEĞERLENDİRİLMEDİ). Bir .mcriteria dosyası yükleyin ya da şablon oluşturun."
                : string.Join(" · ", c.Rules.Select(r => r.Id + " (" + r.Quantity + " " + TestFormat.Khz(r.Range.MinHz) + "–" + TestFormat.Khz(r.Range.MaxHz) + " kHz)")) +
                  (c.RequiredFrequenciesHz.Count > 0 ? $" · {c.RequiredFrequenciesHz.Count} zorunlu frekans" : "") +
                  (string.IsNullOrWhiteSpace(c.SourceFile) ? "" : " · " + Path.GetFileName(c.SourceFile));
            _clearCriteria.Enabled = c != null;
        }

        private void PickCriteria()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Geçti/kaldı kriter dosyası",
                Filter = "Kriter dosyası (*.mcriteria;*.json)|*.mcriteria;*.json|Tüm dosyalar (*.*)|*.*"
            };
            if (Directory.Exists(CriteriaDir)) dlg.InitialDirectory = CriteriaDir;
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            try { LoadCriteria(dlg.FileName); }
            catch (Exception ex) { Error("Kriter dosyası yüklenemedi", ex); }
        }

        private void CreateCriteriaTemplate()
        {
            string q = _host?.CurrentQuantity ?? (_lastEvaluation?.Quantity ?? "RVS");
            var freqs = _host?.CurrentFrequenciesHz ?? (IReadOnlyList<double>)(_lastEvaluation?.Points.Select(p => p.FrequencyHz).ToList() ?? new List<double>());
            var measured = _lastEvaluation != null && string.Equals(_lastEvaluation.Quantity, q, StringComparison.OrdinalIgnoreCase)
                ? _lastEvaluation.Points.Select(p => new TestPointInput(p.FrequencyHz, p.ValueDb, p.IsValid)).ToList()
                : null;
            string unit = q == "TVR" ? "dB re 1 µPa·m/V" : "dB re 1 V/µPa";
            var t = LimitCriteria.CreateTemplate(q, unit, freqs, measured, 3.0, (_product?.DisplayName ?? "Yeni") + " " + q + " kabul");
            using var dlg = new SaveFileDialog
            {
                Title = "Kriter şablonu",
                Filter = "Kriter dosyası (*.mcriteria)|*.mcriteria|JSON (*.json)|*.json",
                FileName = ProductDefinition.SafeFileName((_product?.Id ?? "yeni") + "-" + q) + LimitCriteria.FileExtension
            };
            try { Directory.CreateDirectory(CriteriaDir); dlg.InitialDirectory = CriteriaDir; } catch { }
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            try
            {
                t.Save(dlg.FileName, includeNulls: measured == null);
                string how = measured != null
                    ? "Anma eğrisi son ölçümden, ± 3 dB. Toleransları ve zorunlu frekansları düzenleyip yükleyin."
                    : "Sınırlar boş (minDb / maxDb: null). Doldurup yükleyin; doldurulmadan yüklenmez.";
                Log(LogLevel.Info, "Kriter şablonu yazıldı: " + dlg.FileName);
                MessageBox.Show(FindForm(), "Şablon yazıldı:\n" + dlg.FileName + "\n\n" + how, "Kriter şablonu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Error("Şablon yazılamadı", ex); }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Sonuç
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Değerlendirmeyi gösterir (herhangi bir iş parçacığından çağrılabilir).</summary>
        public void ShowEvaluation(TestEvaluation evaluation, string? title = null, string? resultFolder = null)
        {
            if (evaluation == null) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => ShowEvaluation(evaluation, title, resultFolder))); } catch (InvalidOperationException) { } return; }
            _lastEvaluation = evaluation;
            _lastResultFolder = resultFolder;
            _overall.Text = evaluation.OverallText;
            _resultTitle.Text = (title ?? evaluation.Quantity) + " · " + evaluation.Summary +
                                (resultFolder == null ? "" : " · " + Path.GetFileName(resultFolder.TrimEnd('\\', '/')));
            _openResultFolder.Enabled = resultFolder != null && Directory.Exists(resultFolder);
            _result.Rows.Clear();
            foreach (var p in evaluation.Points)
            {
                int i = _result.Rows.Add(TestFormat.Khz(p.FrequencyHz), p.IsValid ? TestFormat.Db(p.ValueDb) : "HATALI",
                    double.IsNaN(p.MinDb) ? "" : TestFormat.Db(p.MinDb), double.IsNaN(p.MaxDb) ? "" : TestFormat.Db(p.MaxDb),
                    !p.IsValid && p.Verdict != TestVerdict.Pass ? "HATALI" : TestFormat.Verdict(p.Verdict), p.RuleIds ?? "",
                    p.Note ?? (p.IsValid ? "" : (p.FaultSource ?? "") + " " + (p.Reason ?? "")));
                var c = _result.Rows[i].Cells["verdict"];
                c.Style.ForeColor = p.Verdict == TestVerdict.Pass ? Color.FromArgb(46, 125, 50) : p.Verdict == TestVerdict.Fail ? Color.FromArgb(198, 40, 40) : SystemColors.GrayText;
                if (p.Verdict == TestVerdict.Fail) _result.Rows[i].DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 235);
            }
            Log(evaluation.Overall == TestOverall.Fail ? LogLevel.Warning : LogLevel.Info, $"Değerlendirme: {evaluation.Summary}");
            EvaluationShown?.Invoke(this, EventArgs.Empty);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Yardımcılar
        // ═══════════════════════════════════════════════════════════════════

        private void OnEdited()
        {
            if (_loading) return;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateButtons()
        {
            _saveProduct.Enabled = _host != null;
            _applyProduct.Enabled = _productCombo.Items.Count > 0;
            _removeDevice.Enabled = _manualDevices.Count > 0;
            _refreshDevices.Enabled = _host != null;
        }

        private void OpenFolder(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
            }
            catch (Exception ex) { Error("Klasör açılamadı", ex); }
        }

        private void Error(string title, Exception ex)
        {
            Log(LogLevel.Error, title + ": " + ex.Message);
            MessageBox.Show(FindForm(), ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void Log(LogLevel level, string message) =>
            LogMessage?.Invoke(this, new LogMessageEventArgs(new LogEntry(level, LogSource, message)));

        private static string Safe(string key)
        {
            string s = key;
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        private static string Date(DateTime? d) => d.HasValue ? d.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : "";

        private static DateTime? ParseDate(string s, out bool ok)
        {
            ok = true;
            if (string.IsNullOrWhiteSpace(s)) return null;
            string[] formats = { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "dd/MM/yyyy" };
            if (DateTime.TryParseExact(s.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
            ok = false;
            return null;
        }

        private static string Cell(DataGridViewRow row, string col) => Convert.ToString(row.Cells[col].Value, CultureInfo.InvariantCulture)?.Trim() ?? "";

        private static TextBox Tb(int width)
        {
            var t = new TextBox { Width = UiTheme.S(width), Margin = Padding.Empty };
            UiTheme.Current.StyleTextBox(t);
            return t;
        }

        /// <summary>Alt alta, içeriğe göre boyutlanan dizi (kart gövdesi).</summary>
        private static FlowLayoutPanel Stack(params Control[] controls)
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            foreach (var c in controls) f.Controls.Add(c);
            return f;
        }

        // ── Üst iki sıranın yüksekliği içerikten; toplam en az yükseklik aşılırsa kaydırma çubuğu ──
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (_root != null && _top != null)
            {
                int w = Math.Max(UiTheme.S(300), ClientSize.Width - _root.Padding.Horizontal);
                int topH = Math.Max(ProductCard.GetPreferredSize(new Size((int)(w * 0.55), 0)).Height,
                                    CriteriaCard.GetPreferredSize(new Size((int)(w * 0.45), 0)).Height) + UiTheme.S(6);
                int infoH = InfoCard.GetPreferredSize(new Size(w, 0)).Height + UiTheme.S(6);
                if ((int)_root.RowStyles[0].Height != topH) _root.RowStyles[0].Height = topH;
                if ((int)_root.RowStyles[1].Height != infoH) _root.RowStyles[1].Height = infoH;
                // Dock = Fill çocuğun MinimumSize'ı kaydırma alanına sayılmaz; kaydırma alanını açıkça veriyoruz.
                // DisplayRectangle bu yükseklikten küçük olmaz, Fill olan _root da onu doldurur → dikey kaydırma çubuğu.
                int min = _root.Padding.Vertical + topH + infoH + UiTheme.S(230) + UiTheme.S(220);
                if (AutoScrollMinSize.Height != min) AutoScrollMinSize = new Size(0, min);
            }
            base.OnLayout(e);
        }

        private static FlowLayoutPanel Flow(params Control[] controls)
        {
            var f = new FlowLayoutPanel { WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, UiTheme.S(4), 0, UiTheme.S(2)), Margin = Padding.Empty };
            foreach (var c in controls) { c.Margin = new Padding(0, 0, UiTheme.S(6), 0); f.Controls.Add(c); }
            return f;
        }

        /// <summary>Satırlar içeriğe göre (AutoSize); tablo (DataGridView) olan satır kalan alanı alır.</summary>
        private static TableLayoutPanel Rows(params Control[] controls)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = controls.Length };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var c in controls)
            {
                bool fill = c is DataGridView;
                t.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                if (fill) c.Dock = DockStyle.Fill;
                else if (c is Label) c.Dock = DockStyle.Fill;
                else c.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                t.Controls.Add(c);
            }
            return t;
        }

        private static DataGridView Grid(bool readOnly)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                ReadOnly = readOnly, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            UiTheme.Current.StyleGrid(g);
            return g;
        }

        private static void AddText(DataGridView g, string name, string header, int width, bool readOnly = false) =>
            g.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = UiTheme.S(width), ReadOnly = readOnly, SortMode = DataGridViewColumnSortMode.NotSortable });

        // ═══════════════════════════════════════════════════════════════════
        //  Ürün kaydetme iletişim kutusu
        // ═══════════════════════════════════════════════════════════════════

        private sealed class ProductDialog : Form
        {
            private readonly TextBox _id, _name, _model, _rev;

            public ProductDialog(string id, string name, string model, string revision)
            {
                Text = "Ürün şablonu olarak kaydet";
                FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowIcon = false;
                StartPosition = FormStartPosition.CenterParent;
                Size = new Size(520, 250);
                _id = new TextBox { Dock = DockStyle.Fill, Text = id }; _name = new TextBox { Dock = DockStyle.Fill, Text = name };
                _model = new TextBox { Dock = DockStyle.Fill, Text = model }; _rev = new TextBox { Dock = DockStyle.Fill, Text = revision };
                var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(9) };
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int r = 0; r < 6; r++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, r == 4 ? 34 : 28));
                void R(int r, string c, Control box) { t.Controls.Add(new Label { Text = c, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, r); t.Controls.Add(box, 1, r); }
                R(0, "Kimlik (stok / parça no):", _id); R(1, "Ad:", _name); R(2, "Model:", _model); R(3, "Revizyon:", _rev);
                var ok = new Button { Text = "Kaydet", DialogResult = DialogResult.OK, AutoSize = true };
                var cancel = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, AutoSize = true };
                var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
                f.Controls.Add(cancel); f.Controls.Add(ok);
                t.Controls.Add(f, 0, 4); t.SetColumnSpan(f, 2);
                Controls.Add(t);
                AcceptButton = ok; CancelButton = cancel;
                ok.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(_id.Text)) { MessageBox.Show(this, "Kimlik boş olamaz.", Text); DialogResult = DialogResult.None; }
                };
            }

            public string EnteredId => _id.Text.Trim();
            public string EnteredName => _name.Text.Trim();
            public string EnteredModel => _model.Text.Trim();
            public string EnteredRevision => _rev.Text.Trim();
        }
    }
}
