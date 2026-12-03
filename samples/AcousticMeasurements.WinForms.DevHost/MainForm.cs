using System;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Production.Diagnostics;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Ui.DaqSweep.Services;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.Services;
using TvrDashboard.App.Calibration;
using AcousticMeasurements.WinForms.Calibration;
using AcousticMeasurements.WinForms.RvsTxVp;
using AcousticMeasurements.WinForms.SignalEditor;
using AcousticMeasurements.Ui.Shared.Signals;

namespace AcousticMeasurements.WinForms.DevHost
{
    public partial class MainForm : Form
    {
        private const string Src = "DevHost";

        public MainForm()
        {
            InitializeComponent();
            AddEngineTab();
            AddCalibrationTab();
            AddRvsTxTab();
            AddSignalEditorTab();

            // Kontroller görünmeyen sekmelerde olduğu için Load'ları gecikir → bağlantılar kurulduktan sonra
            // hemen başlat (kalibrasyon taraması/geri yükleme, RVS Tx kalıcı durumu, Signal Editor oturumu).
            _calibration?.Start();
            _signal?.Start();
            _rvsTx?.Start();
            Text = $"AcousticMeasurements WinForms DevHost — {typeof(MainForm).Assembly.GetName().Version}";
            Load += (s, e) => RefreshAll();
        }

        private void RefreshAll()
        {
            ScanCoreLibraries();
            ListRvsMethods();
            ProbeEngine();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _signal?.SaveSession();   // Signal Editor sekmesi hiç açılmadıysa da oturum yazılsın
            base.OnFormClosing(e);
        }

        private void ScanCoreLibraries()
        {
            var libs = CoreLibraryInfo.Scan();
            gridCoreLibs.DataSource = libs.ToList();
            if (libs.Count == 0)
                logView.Missing(Src, "Uygulama klasöründe çekirdek DLL bulunamadı. tools\\Sync-CoreLibs.ps1 çalıştırıldı mı?");
            else
                logView.Info(Src, $"{libs.Count} çekirdek kütüphane bulundu.");
        }

        private void ListRvsMethods()
        {
            listRvsMethods.Items.Clear();
            try
            {
                foreach (var m in RvsMethodRegistry.All)
                    listRvsMethods.Items.Add($"{m.Key}  —  {m.DisplayName}");
                logView.Info(Src, $"Rvs.Methods yüklendi: {RvsMethodRegistry.All.Count} yöntem.");
            }
            catch (Exception ex)
            {
                logView.Error(Src, "Rvs.Methods yüklenemedi.", ex);
            }
        }

        // ── W0b: Production.Engine (C:\Repos'tan bağlanan UI'sız servisler) ──────────────
        // Sekme kodla eklenir (deneme formu; tasarımcıda görünmesi gerekmiyor).
        private ListBox? _listEngine;

        private void AddEngineTab()
        {
            var tab = new TabPage("Ölçüm Motoru") { Padding = new Padding(3), UseVisualStyleBackColor = true };
            _listEngine = new ListBox { Dock = DockStyle.Fill };
            tab.Controls.Add(_listEngine);
            tabs.TabPages.Add(tab);
        }

        private void ProbeEngine()
        {
            if (_listEngine == null) return;
            _listEngine.Items.Clear();
            var probes = new[]
            {
                typeof(DaqSweepRunner),
                typeof(DaqRunRequest),
                typeof(MeasurementCalibrationContext),
                typeof(MeasurementManifestBuilder),
                typeof(MeasurementRunStore),
                typeof(RecipeRunSupport),
                typeof(RvsComparisonWorkflow),
                typeof(CalibrationFileAdapter)
            };
            foreach (var t in probes)
                _listEngine.Items.Add($"{t.FullName}   [{t.Assembly.GetName().Name}]");

            _listEngine.Items.Add($"DAQ TX referans noktası: {DaqSweepRunner.DaqTxMeasurementPoint} / PA çıkışı: {DaqSweepRunner.DaqTxMeasurementPointPaOutput}");
            logView.Info(Src, $"Production.Engine yüklendi: {probes.Length} tür.");
        }

        // ── W1: Kalibrasyon Arama / Gözlemleme ───────────────────────────────────────
        // Kontrol + sağda PropertyGrid: göster/gizle ve klasör özellikleri canlı denenebilir.
        private CalibrationBrowserControl? _calibration;

        private void AddCalibrationTab()
        {
            var tab = new TabPage("Kalibrasyon Arama") { UseVisualStyleBackColor = true };
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
            _calibration = new CalibrationBrowserControl { Dock = DockStyle.Fill, StateKey = "devhost" };
            _calibration.LogMessage += (s, e) => logView.Write(e.Entry);
            _calibration.CalibrationApplied += (s, e) =>
                logView.Info(Src, $"CalibrationApplied: {e.Role} → " +
                                  (e.IsConstantGain ? $"sabit {e.ConstantGainDb:F2} dB" : e.Entry?.DosyaIsmi) +
                                  (e.IsRestore ? " (geri yükleme)" : ""));
            var grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = _calibration, PropertySort = PropertySort.Categorized };
            split.Panel1.Controls.Add(_calibration);
            split.Panel2.Controls.Add(grid);
            tab.Controls.Add(split);
            tabs.TabPages.Add(tab);
            tab.Layout += (s, e) => { if (split.Width > 700 && split.SplitterDistance > split.Width - 300) split.SplitterDistance = split.Width - 340; };
        }

        // ── W2: RVS için TX Vp Hesaplaması ────────────────────────────────────────────
        // Kalibrasyon Arama ile AYNI MeasurementCalibrationContext: orada seçilen dosyalar burada canlı kullanılır.
        // Signal Editor (W3) henüz yok → frekans kaynağı için "Ortak bant taraması (önizleme)" seçin.
        private RvsTxVpControl? _rvsTx;

        private void AddRvsTxTab()
        {
            var tab = new TabPage("RVS Tx Vp") { UseVisualStyleBackColor = true };
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
            _rvsTx = new RvsTxVpControl { Dock = DockStyle.Fill, StateKey = "devhost" };
            if (_calibration != null) _rvsTx.Context = _calibration.Context;
            _rvsTx.LogMessage += (s, e) => logView.Write(e.Entry);
            _rvsTx.Calculated += (s, e) => logView.Info(Src, $"Calculated: hazır={e.IsReady}, {e.Summary}, {e.ResultCount} satır");
            var grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = _rvsTx, PropertySort = PropertySort.Categorized };
            split.Panel1.Controls.Add(_rvsTx);
            split.Panel2.Controls.Add(grid);
            tab.Controls.Add(split);
            tabs.TabPages.Add(tab);
            tab.Layout += (s, e) => { if (split.Width > 700 && split.SplitterDistance > split.Width - 300) split.SplitterDistance = split.Width - 340; };
        }

        // ── W3: Signal Editor ──────────────────────────────────────────────────────────
        // Üç kontrol birbirine bağlı (C:\Repos Workbench ile aynı akış):
        //   Kalibrasyon Arama ─(Context: PA/Filtre)→ Signal Editor
        //   Signal Editor ─(SignalPlanContext: segmentler)→ RVS Tx Vp ("Sinyal planı segmentleri")
        //   RVS Tx Vp ─(Provider: Calculated Tx)→ Signal Editor (Calculated Tx sütunu)
        private SignalEditorControl? _signal;
        private readonly SignalPlanContext _signalPlan = new SignalPlanContext();

        private void AddSignalEditorTab()
        {
            var tab = new TabPage("Signal Editor") { UseVisualStyleBackColor = true };
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
            _signal = new SignalEditorControl { Dock = DockStyle.Fill, StateKey = "devhost", PersistSession = true };
            _signal.LogMessage += (s, e) => logView.Write(e.Entry);
            if (_calibration != null) _signal.CalibrationContext = _calibration.Context;
            _signal.SignalPlan = _signalPlan;
            if (_rvsTx != null)
            {
                _rvsTx.SignalPlan = _signalPlan;
                _signal.CalculatedTxProvider = _rvsTx.Provider;
                _rvsTx.ProviderChanged += (s, e) => _signal.RefreshCalculatedTx();
            }
            var grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = _signal, PropertySort = PropertySort.Categorized };
            split.Panel1.Controls.Add(_signal);
            split.Panel2.Controls.Add(grid);
            tab.Controls.Add(split);
            tabs.TabPages.Add(tab);
            tab.Layout += (s, e) => { if (split.Width > 700 && split.SplitterDistance > split.Width - 300) split.SplitterDistance = split.Width - 340; };
        }

        private void btnRefresh_Click(object? sender, EventArgs e) => RefreshAll();
    }
}
