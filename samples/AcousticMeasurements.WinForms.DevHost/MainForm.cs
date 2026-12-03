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

namespace AcousticMeasurements.WinForms.DevHost
{
    public partial class MainForm : Form
    {
        private const string Src = "DevHost";

        public MainForm()
        {
            InitializeComponent();
            AddEngineTab();
            Text = $"AcousticMeasurements WinForms DevHost — {typeof(MainForm).Assembly.GetName().Version}";
            Load += (s, e) => RefreshAll();
        }

        private void RefreshAll()
        {
            ScanCoreLibraries();
            ListRvsMethods();
            ProbeEngine();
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

        private void btnRefresh_Click(object? sender, EventArgs e) => RefreshAll();
    }
}
