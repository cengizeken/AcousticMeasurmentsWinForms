using System;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Production.Diagnostics;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Rvs.Methods;

namespace AcousticMeasurements.WinForms.DevHost
{
    public partial class MainForm : Form
    {
        private const string Src = "DevHost";

        public MainForm()
        {
            InitializeComponent();
            Text = $"AcousticMeasurements WinForms DevHost — {typeof(MainForm).Assembly.GetName().Version}";
            Load += (s, e) => RefreshAll();
        }

        private void RefreshAll()
        {
            ScanCoreLibraries();
            ListRvsMethods();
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

        private void btnRefresh_Click(object? sender, EventArgs e) => RefreshAll();
    }
}
