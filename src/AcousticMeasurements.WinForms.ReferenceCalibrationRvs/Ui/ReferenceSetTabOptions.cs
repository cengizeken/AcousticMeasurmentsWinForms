using System;
using System.ComponentModel;
using System.Linq;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Kalibrasyon Arama/Gözlem ▸ "Referans Setleri" sekmesinin ayarları: sekmenin görünürlüğü ve etkinliği, sekmedeki her
    /// bölgenin göster/gizle durumu. Rol sekmelerinin <c>CalibrationRoleTabOptions</c>'ıyla aynı desen; Properties penceresinde
    /// açılır grup olarak görünür ve tasarımcı iç içe yazar:
    /// <code>this.referenceCalibrationMeasurementControl1.ReferansSetleri.ShowChart = false;</code>
    /// </summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class ReferenceSetTabOptions
    {
        private bool _showTab = true, _enabled = true;
        private bool _showStorePath = true, _showSelectionLine = true, _allowFolderChange = true;
        private bool _showRefreshButton = true, _showSelectButtons = true, _showValidityButtons = true, _showOpenFolderButton = true;
        private bool _showSetList = true, _showChart = true, _showChartOptions = true, _showDetails = true;
        private int _setListPercent = 40, _chartPercent = 60;
        private string _title = "";
        private bool _showRefSetsFolder = true, _showHutFolder = true, _showRunsFolder = true;
        private AcousticMeasurements.WinForms.Common.FrequencyAxisScale _frequencyAxis = AcousticMeasurements.WinForms.Common.FrequencyAxisScale.Linear;

        /// <summary>Bir değer değişti (kontrol yerleşimi yeniden uygular).</summary>
        internal event EventHandler? Changed;

        private void Set<T>(ref T field, T value)
        {
            if (Equals(field, value)) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        [Category("Sekme"), DefaultValue(""), Description("Sekmenin görünen adı. Boş = \"Referans Setleri\".")]
        public string Title { get => _title; set => Set(ref _title, value?.Trim() ?? ""); }

        [Category("Sekme"), DefaultValue(true), Description("Sekme görünsün (yalnız RVS + referans hidrofonla karşılaştırma yönteminde).")]
        public bool ShowTab { get => _showTab; set => Set(ref _showTab, value); }

        [Category("Sekme"), DefaultValue(true), Description("Sekme etkin. Kapalıyken setler gezilip önizlenebilir; HUT seçimi ve geçerlilik düğmeleri kilitlidir.")]
        public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Klasörler bölümü: Referans Setleri, HUT serileri ve ölçüm koşularının klasörleri.")]
        public bool ShowStorePath { get => _showStorePath; set => Set(ref _showStorePath, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Klasörler bölümünde \"Referans Setleri\" satırı.")]
        public bool ShowReferenceSetsFolder { get => _showRefSetsFolder; set => Set(ref _showRefSetsFolder, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Klasörler bölümünde \"HUT serileri\" satırı.")]
        public bool ShowHutSeriesFolder { get => _showHutFolder; set => Set(ref _showHutFolder, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Klasörler bölümünde \"Ölçüm koşuları\" satırı.")]
        public bool ShowRunsFolder { get => _showRunsFolder; set => Set(ref _showRunsFolder, value); }

        [Category("Grafik"), DefaultValue(AcousticMeasurements.WinForms.Common.FrequencyAxisScale.Linear),
         Description("Frekans ekseninin varsayılan ölçeği (Linear / Logarithmic). Grafikteki \"Log frekans ekseni\" kutusu bu değerle başlar.")]
        public AcousticMeasurements.WinForms.Common.FrequencyAxisScale FrequencyAxis { get => _frequencyAxis; set => Set(ref _frequencyAxis, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Klasörler bölümünde \"Değiştir…\" / \"Varsayılan\" düğmeleri (kapalıyken klasörler yalnız gösterilir).")]
        public bool AllowFolderChange { get => _allowFolderChange; set => Set(ref _allowFolderChange, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"HUT serisinde kullanılacak: …\" satırı.")]
        public bool ShowSelectionLine { get => _showSelectionLine; set => Set(ref _showSelectionLine, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"Yenile\" düğmesi.")]
        public bool ShowRefreshButton { get => _showRefreshButton; set => Set(ref _showRefreshButton, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"HUT ölçümünde bunu kullan\" ve \"Otomatik (en yeni geçerli)\" düğmeleri. Gizliyken listede çift tıkla seçim de kapalıdır.")]
        public bool ShowSelectButtons { get => _showSelectButtons; set => Set(ref _showSelectButtons, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"Geçersiz işaretle…\" ve \"Geçerli yap\" düğmeleri.")]
        public bool ShowValidityButtons { get => _showValidityButtons; set => Set(ref _showValidityButtons, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("\"Klasörü aç\" düğmesi.")]
        public bool ShowOpenFolderButton { get => _showOpenFolderButton; set => Set(ref _showOpenFolderButton, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Referans Setleri listesi. Gizliyken grafik ve ayrıntı, HUT serisinde kullanılacak seti gösterir.")]
        public bool ShowSetList { get => _showSetList; set => Set(ref _showSetList, value); }

        [Category("Bölgeler"), DefaultValue(40), Description("Listenin dikey pay yüzdesi (10–90).")]
        public int SetListPercent { get => _setListPercent; set => Set(ref _setListPercent, Math.Max(10, Math.Min(90, value))); }

        [Category("Bölgeler"), DefaultValue(true), Description("L_ref / TVR_k / TVR farkı grafiği.")]
        public bool ShowChart { get => _showChart; set => Set(ref _showChart, value); }

        [Category("Bölgeler"), DefaultValue(true), Description("Grafik seçenekleri (L_ref / TVR_k / TVR farkı, Log frekans ekseni).")]
        public bool ShowChartOptions { get => _showChartOptions; set => Set(ref _showChartOptions, value); }

        [Category("Bölgeler"), DefaultValue(60), Description("Grafiğin yatay pay yüzdesi; kalanı ayrıntı (10–90).")]
        public int ChartPercent { get => _chartPercent; set => Set(ref _chartPercent, Math.Max(10, Math.Min(90, value))); }

        [Category("Bölgeler"), DefaultValue(true), Description("Setin ayrıntıları (cihazlar, kalibrasyonlar, plan, konumlar).")]
        public bool ShowDetails { get => _showDetails; set => Set(ref _showDetails, value); }

        /// <summary>Properties penceresinde kapalıyken görünen özet.</summary>
        public override string ToString()
        {
            if (!_showTab) return "Gizli";
            int hidden = new[]
            {
                _showStorePath, _showSelectionLine, _showRefSetsFolder, _showHutFolder, _showRunsFolder, _allowFolderChange, _showRefreshButton, _showSelectButtons, _showValidityButtons,
                _showOpenFolderButton, _showSetList, _showChart, _showChartOptions, _showDetails
            }.Count(b => !b);
            return (_enabled ? "Etkin" : "Devre dışı") + (hidden > 0 ? $", {hidden} bölge gizli" : "");
        }
    }
}
