using System;
using System.ComponentModel;
using System.Linq;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Birleşik kontrolün ana sekmeleri: görünen adlar, simgeler ve durum noktaları. Properties ▸ Görünüm ▸ <c>Sekmeler</c>;
    /// tasarımcı iç içe yazar: <c>Sekmeler.CalibrationTitle = "Kalibrasyonlar"</c>. Boş ad = varsayılan ad.
    /// Kalibrasyon Arama rol sekmelerinin adları: <c>CalibrationBrowser.RxReferansHidrofon.Title</c> …;
    /// Referans Setleri: <c>ReferansSetleri.Title</c>; Havuz / Konum'un iç sekmeleri: <c>PoolGeometry.SectionTabTitle</c> ….
    /// </summary>
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public sealed class MainTabOptions
    {
        public const string DefaultTxVpTitle = "RVS Tx Vp Hesaplaması";
        public const string DefaultCalibrationTitle = "Kalibrasyon Arama/Gözlem";
        public const string DefaultSignalTitle = "Signal Editor";
        public const string DefaultPoolTitle = "Havuz / Konum";
        public const string DefaultTestTitle = "Test Ayarları";
        public const string DefaultSubstitutionTitle = "Yerine Koyma";

        private string _txVp = "", _cal = "", _signal = "", _pool = "", _test = "", _sub = "";
        private bool _showIcons = true, _showStatus = true;

        internal event EventHandler? Changed;

        private void Set<T>(ref T field, T value)
        {
            if (Equals(field, value)) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static string T(string? v) => v?.Trim() ?? "";

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultTxVpTitle + "\".")]
        public string TxVpTitle { get => _txVp; set => Set(ref _txVp, T(value)); }

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultCalibrationTitle + "\".")]
        public string CalibrationTitle { get => _cal; set => Set(ref _cal, T(value)); }

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultSignalTitle + "\".")]
        public string SignalEditorTitle { get => _signal; set => Set(ref _signal, T(value)); }

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultPoolTitle + "\".")]
        public string PoolGeometryTitle { get => _pool; set => Set(ref _pool, T(value)); }

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultTestTitle + "\".")]
        public string TestSettingsTitle { get => _test; set => Set(ref _test, T(value)); }

        [Category("Adlar"), DefaultValue(""), Description("Boş = \"" + DefaultSubstitutionTitle + "\".")]
        public string SubstitutionTitle { get => _sub; set => Set(ref _sub, T(value)); }

        [Category("Görünüm"), DefaultValue(true), Description("Sekme adlarının önünde simge (ana sekmeler ve Kalibrasyon Arama rol sekmeleri).")]
        public bool ShowIcons { get => _showIcons; set => Set(ref _showIcons, value); }

        [Category("Görünüm"), DefaultValue(true), Description("Simgede durum noktası: yeşil hazır, sarı uyarı, kırmızı eksik / hata; nokta yoksa bu ölçümde kullanılmıyor. Ayrıntı sekme ipucunda.")]
        public bool ShowStatus { get => _showStatus; set => Set(ref _showStatus, value); }

        internal string TitleOf(ReferenceCalibrationTab tab)
        {
            string Or(string v, string d) => v.Length > 0 ? v : d;
            return tab switch
            {
                ReferenceCalibrationTab.RvsTxVp => Or(_txVp, DefaultTxVpTitle),
                ReferenceCalibrationTab.Calibration => Or(_cal, DefaultCalibrationTitle),
                ReferenceCalibrationTab.SignalEditor => Or(_signal, DefaultSignalTitle),
                ReferenceCalibrationTab.PoolGeometry => Or(_pool, DefaultPoolTitle),
                ReferenceCalibrationTab.TestSettings => Or(_test, DefaultTestTitle),
                _ => Or(_sub, DefaultSubstitutionTitle)
            };
        }

        public override string ToString()
        {
            int n = new[] { _txVp, _cal, _signal, _pool, _test, _sub }.Count(s => s.Length > 0);
            return (n > 0 ? n + " ad değişti" : "Varsayılan adlar") + (_showIcons ? " · simge" : "") + (_showStatus ? " · durum" : "");
        }
    }
}
