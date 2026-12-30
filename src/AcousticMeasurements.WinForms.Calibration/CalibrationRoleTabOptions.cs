using System;
using System.ComponentModel;
using System.Linq;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;

namespace AcousticMeasurements.WinForms.Calibration
{
    /// <summary>
    /// Kalibrasyon Arama/Gözlem'deki TEK rol sekmesinin ayarları: sekmenin görünürlüğü ve etkinliği,
    /// sekmedeki her bölgenin göster/gizle durumu. Properties penceresinde açılır grup olarak görünür ve
    /// tasarımcı iç içe yazar (Button.FlatAppearance deseni):
    /// <code>this.referenceCalibrationRvsUserControl1.CalibrationBrowser.TxProjektor.ShowChart = false;</code>
    /// </summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class CalibrationRoleTabOptions
    {
        private bool _showTab = true, _enabled = true;
        private bool _showSearchBar = true, _showSetActiveButton = true, _showGainModeBar = true, _showCatalogGrid = true;
        private bool _showChart = true, _showChartOptions = true, _showDataGrid = true, _showStatusLine = true;
        private bool _showDetails = true, _detailsExpanded;
        private int _catalogGridPercent = 40;
        private string _title = "";
        private AcousticMeasurements.WinForms.Common.FrequencyAxisScale _frequencyAxis = AcousticMeasurements.WinForms.Common.FrequencyAxisScale.Linear;

        internal CalibrationRoleTabOptions(CalibrationRole role) => Role = role;

        /// <summary>Bu ayarların ait olduğu rol.</summary>
        [Browsable(false)]
        public CalibrationRole Role { get; }

        /// <summary>Bir değer değişti (kontrol yerleşimi yeniden uygular).</summary>
        internal event EventHandler? Changed;

        private void Set<T>(ref T field, T value)
        {
            if (Equals(field, value)) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Sekmenin görünen adı; boş = varsayılan (ör. "RX Referans Hidrofon").</summary>
        [Category("Sekme"), DefaultValue(""), Description("Sekmenin görünen adı. Boş = varsayılan ad (ör. \"RX Referans Hidrofon\" yerine \"RX Referans\").")]
        public string Title { get => _title; set => Set(ref _title, value?.Trim() ?? ""); }

        /// <summary>Grafiğin frekans ekseni başlangıçta doğrusal mı logaritmik mi. Kullanıcı "Log frekans ekseni" kutusunu değiştirirse o seçim (StateKey'e göre) kalıcıdır.</summary>
        [Category("Grafik"), DefaultValue(AcousticMeasurements.WinForms.Common.FrequencyAxisScale.Linear),
         Description("Frekans ekseninin varsayılan ölçeği (Linear / Logarithmic). Kullanıcı grafikteki kutuyla değiştirirse onun seçimi kalıcıdır.")]
        public AcousticMeasurements.WinForms.Common.FrequencyAxisScale FrequencyAxis { get => _frequencyAxis; set => Set(ref _frequencyAxis, value); }

        [Category("Sekme"), DefaultValue(true), Description("Sekme görünsün.")]
        public bool ShowTab { get => _showTab; set => Set(ref _showTab, value); }

        [Category("Sekme"), DefaultValue(true), Description("Sekme etkin. Kapalıyken katalog gezilip önizlenebilir; \"Seçiliyi aktif yap\" ve kazanç kaynağı kilitlidir.")]
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Arama satırı (Ara, sayaç, Seçiliyi aktif yap).")]
        public bool ShowSearchBar { get => _showSearchBar; set => Set(ref _showSearchBar, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"Seçiliyi aktif yap\" düğmesi.")]
        public bool ShowSetActiveButton { get => _showSetActiveButton; set => Set(ref _showSetActiveButton, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Kazanç kaynağı satırı (dosyadan / sabit kazanç). Yalnız Güç Amfisi ve Filtre / Ön Amfi sekmelerinde vardır.")]
        public bool ShowGainModeBar { get => _showGainModeBar; set => Set(ref _showGainModeBar, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Kalibrasyon dosyaları tablosu.")]
        public bool ShowCatalogGrid { get => _showCatalogGrid; set => Set(ref _showCatalogGrid, value); }

        [Category("Bölgeler"), DefaultValue(40), Description("Dosya tablosunun dikey pay yüzdesi (10–90).")]
        public int CatalogGridPercent { get => _catalogGridPercent; set => Set(ref _catalogGridPercent, Math.Max(10, Math.Min(90, value))); }

        [Category("Bölgeler"), DefaultValue(true), Description("Kalibrasyon eğrisi grafiği.")]
        public bool ShowChart { get => _showChart; set => Set(ref _showChart, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Grafik seçenekleri (Y serisi, Y birimi, Log frekans ekseni, Nokta işaretleri, f birimi).")]
        public bool ShowChartOptions { get => _showChartOptions; set => Set(ref _showChartOptions, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Eğri veri tablosu (grafiğin yanındaki).")]
        public bool ShowDataGrid { get => _showDataGrid; set => Set(ref _showDataGrid, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Durum / tanı satırı.")]
        public bool ShowStatusLine { get => _showStatusLine; set => Set(ref _showStatusLine, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Dosya ayrıntıları (üst veri ve tüm tanılar).")]
        public bool ShowDetails { get => _showDetails; set => Set(ref _showDetails, value); }

        [Category("Bölgeler"), DefaultValue(false), Description("Dosya ayrıntıları açık başlasın (kalıcı durum varsa o kullanılır).")]
        public bool DetailsExpanded { get => _detailsExpanded; set => Set(ref _detailsExpanded, value); }

        internal RoleTabLayout ToLayout() => new RoleTabLayout
        {
            ShowSearchBar = _showSearchBar,
            ShowSetActiveButton = _showSetActiveButton,
            ShowGainModeBar = _showGainModeBar,
            ShowCatalogGrid = _showCatalogGrid,
            CatalogPercent = _catalogGridPercent,
            ShowChart = _showChart,
            ShowChartOptions = _showChartOptions,
            ShowDataGrid = _showDataGrid,
            ShowStatusLine = _showStatusLine,
            ShowDetails = _showDetails,
            DetailsExpanded = _detailsExpanded
        };

        /// <summary>Properties penceresinde kapalıyken görünen özet.</summary>
        public override string ToString()
        {
            if (!_showTab) return "Gizli";
            int hidden = new[] { _showSearchBar, _showCatalogGrid, _showChart, _showChartOptions, _showDataGrid, _showStatusLine, _showDetails }.Count(b => !b);
            return (_enabled ? "Etkin" : "Devre dışı") + (hidden > 0 ? $", {hidden} bölge gizli" : "");
        }
    }
}
