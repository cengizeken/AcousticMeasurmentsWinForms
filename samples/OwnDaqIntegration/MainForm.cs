using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement;
using AcousticMeasurements.Measurement.Acquisition;   // IMeasurementDaq
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;

namespace OwnDaqIntegration
{
    /// <summary>
    /// Kontrolü kendi yazılımınıza gömme örneği. Üstte kontrol (kalibrasyon, sinyal, havuz, hazır olma, "Ölçümü Başlat ▶"),
    /// altta SİZİN bölümünüz: ürün bilgisi, sonuç metni ve yerine koyma sonucu düğmesi.
    /// </summary>
    public sealed class MainForm : Form
    {
        // ── 1) Kontrol ──────────────────────────────────────────────────────
        private readonly ReferenceCalibrationMeasurementControl _measurement = new ReferenceCalibrationMeasurementControl
        {
            Dock = DockStyle.Fill,
            StateKey = "uretim-istasyonu-1",                       // ayarlar bu anahtarla %AppData%'da saklanır
            CalibrationRootFolder = "",                             // kalibrasyon kök klasörünüz (boş = son seçilen; ör. @"D:\KalibrasyonDosyalari")
            RunRoot = "",                                           // boş = %AppData%\PulseSweep (Workbench "Kayıtlar" ile ortak)
            DaqMaxOutputVp = 10.0,                                  // DAQ'ınızın AO sınırı (Vp)
            ConfirmWarningsBeforeStart = true
        };

        // ── 2) SİZİN DAQ'ınız ───────────────────────────────────────────────
        //    Gerçek sürücünüzün adaptörünü verin: new MyNiDaqAdapter(...) gibi. SimulatedDaq yalnız donanımsız deneme içindir.
        private readonly IMeasurementDaq _daq = new SimulatedDaq { AcousticGainDb = -40, DelaySec = 1.0 / 1480.0 };
        private readonly DaqChannels _channels = new DaqChannels { AoChannel = "ao0", AiChannel = "ai0", AiRangeVolts = 10 };

        // ── 3) SİZİN alanlarınız ────────────────────────────────────────────
        private readonly TextBox _partNo = new TextBox { Width = 110, Text = "70001" };
        private readonly TextBox _serial = new TextBox { Width = 110, Text = "777" };
        private readonly TextBox _model = new TextBox { Width = 110, Text = "D70" };
        private readonly TextBox _operator = new TextBox { Width = 110, Text = Environment.UserName };
        private readonly Button _substitutionResult = new Button { Text = "Yerine koyma sonucu + dosya", AutoSize = true };
        private readonly Button _cancel = new Button { Text = "İptal", AutoSize = true, Enabled = false };
        private readonly TextBox _output = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
            Font = new Font(FontFamily.GenericMonospace, 9f)
        };
        private CancellationTokenSource? _cts;
        private readonly string _csvPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "olcum-sonuclari.csv");

        public MainForm()
        {
            Text = "Akustik ölçüm istasyonu";
            Size = new Size(1400, 950);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            void Field(string caption, Control c)
            {
                bar.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(9, 7, 3, 3) });
                bar.Controls.Add(c);
            }
            Field("Parça no:", _partNo);
            Field("Model:", _model);
            Field("Seri no:", _serial);
            Field("Operatör:", _operator);
            bar.Controls.Add(_substitutionResult);
            bar.Controls.Add(_cancel);

            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            bottom.Controls.Add(bar, 0, 0);
            bottom.Controls.Add(_output, 0, 1);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 650 };
            split.Panel1.Controls.Add(_measurement);
            split.Panel2.Controls.Add(bottom);
            Controls.Add(split);

            // Kontrolün "Ölçümü Başlat ▶" düğmesi: bilgi tamsa (hazır / uyarılarla hazır) bu olay gelir.
            _measurement.MeasurementRequested += OnMeasurementRequested;
            _measurement.LogMessage += (s, e) => { /* kendi log sisteminize: e.Entry.Level, e.Entry.Source, e.Entry.Message */ };
            _substitutionResult.Click += (s, e) => FinishSubstitution();
            _cancel.Click += (s, e) => _cts?.Cancel();
            foreach (var t in new[] { _serial, _model }) t.TextChanged += (s, e) => SyncTestLabel();
            _measurement.MethodChanged += (s, e) => { SyncTestLabel(); UpdateButtons(); };
            Load += (s, e) => { SyncTestLabel(); UpdateButtons(); };   // kontrol OnLoad'da kendini başlatır (Start)
        }

        private ProductInfo ReadProduct() => new ProductInfo
        {
            PartNumber = _partNo.Text.Trim(),
            SerialNumber = _serial.Text.Trim(),
            Description = _model.Text.Trim(),
            Operator = _operator.Text.Trim()
        };

        /// <summary>Yerine koymada test hidrofonunun etiketi SİZİN ürün alanlarınızdan ("D70 SN777"). Yerine Koyma sekmesinden de girilebilir.</summary>
        private void SyncTestLabel()
        {
            var s = _measurement.Substitution;                       // Start'tan önce null
            if (s == null || !_measurement.IsSubstitution) return;
            string label = $"{_model.Text.Trim()} SN{_serial.Text.Trim()}".Trim();
            if (s.TestLabel != label) s.TestLabel = label;
        }

        private void UpdateButtons() => _substitutionResult.Enabled = _measurement.IsSubstitution && _cts == null;

        // ═══════════════════════════════════════════════════════════════════
        //  Ölçüm (TVR · RVS bilinen projektör · RVS yerine koyma — üçü de buradan)
        // ═══════════════════════════════════════════════════════════════════

        private async void OnMeasurementRequested(object? sender, MeasurementRequestedEventArgs e)
        {
            if (_cts != null) return;                                // ölçüm sürüyor
            var ctx = e.Context;                                     // UI iş parçacığında alınmış anlık görüntü
            var product = ReadProduct();
            var limits = LimitsFor(ctx);
            _cts = new CancellationTokenSource();
            _measurement.Enabled = false; _cancel.Enabled = true; UpdateButtons();
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName} · {product.Description} SN{product.SerialNumber}");
            try
            {
                var token = _cts.Token;
                MeasurementOutcome o = await Task.Run(() => MeasurementRunner.Run(ctx, _daq, _channels, product, limits, Write, token));
                Write(o.ToText());
                ResultCsv.Append(_csvPath, product, o);              // SİZİN sonuç kaydınız
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose(); _cts = null;
                _measurement.Enabled = true; _cancel.Enabled = false; UpdateButtons();
            }
        }

        /// <summary>Yerine koyma: oturumun referansı + SON test koşusu → M_test, sınırlar, kalibrasyon dosyası.</summary>
        private void FinishSubstitution()
        {
            try
            {
                var ctx = _measurement.GetContext();
                string folder = SubstitutionExport.DefaultFolder(_measurement.CalibrationRootFolder);
                var o = MeasurementRunner.FinishSubstitution(ctx, testIndex: -1, limits: LimitsFor(ctx, forSubstitutionResult: true),
                                                             exportFolder: Directory.Exists(folder) ? folder : null,
                                                             partNumber: _partNo.Text.Trim());
                Write(o.ToText());
                ResultCsv.Append(_csvPath, ReadProduct(), o);
                if (o.CalibrationFile != null) _measurement.CalibrationBrowser.Rescan();   // yeni dosya listede görünsün
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// SİZİN geçti/kaldı tablonuz. ÖRNEK: Signal Editor frekansları için geniş bantlar — kendi veritabanınızdan doldurun.
        /// Yerine koymada koşu satırları seviye (L) olduğundan sınır yalnız SONUCA (M_test) uygulanır.
        /// </summary>
        private static LimitTable? LimitsFor(RvsCalibrationContext ctx, bool forSubstitutionResult = false)
        {
            if (ctx.IsSubstitution && !forSubstitutionResult) return null;
            var t = new LimitTable { Name = "ÖRNEK sınırlar — kendi tablonuzla değiştirin" };
            foreach (double f in ctx.Segments.Select(s => s.Frequency).Distinct())
                t.Rows.Add(ctx.Kind == AcousticMeasurementKind.Tvr
                    ? new LimitRow(f, 100.0, 200.0)      // TVR dB re 1 µPa·m/V
                    : new LimitRow(f, -230.0, -150.0));  // RVS dB re 1 V/µPa
            return t;
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            _output.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
