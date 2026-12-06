using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Rvs.Methods.Export;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs
{
    /// <summary>
    /// Yerine koyma sonucu: frekans başına M_ref, L_ref, L_test, ΔL, M_test, genişletilmiş belirsizlik, HATALI gerekçeleri;
    /// belirsizlik girdileri; kalibrasyon dosyası olarak dışa aktarma (C:\Repos HydrophoneCalibrationExporter).
    /// </summary>
    public sealed class SubstitutionResultForm : Form
    {
        private const string LogSource = "Yerine koyma";

        private readonly Func<RvsUncertaintyInputs, SubstitutionResult> _compute;
        private readonly Func<SubstitutionResult, TestEvaluation?>? _evaluate;
        private readonly Action<SubstitutionResult, TestEvaluation?, string?>? _record;
        private TestEvaluation? _evaluation;
        private readonly string _calibrationRoot;
        private SubstitutionResult _result;

        private readonly Label _summary;
        private readonly TextBox _notes;
        private readonly DataGridView _grid;
        private readonly NumericUpDown _uRef, _uPos, _uChain, _uEnv;
        private readonly TextBox _shortName, _partNo, _serial, _manufacturer, _model, _type, _project, _by, _description;
        private readonly DateTimePicker _calDate;
        private readonly NumericUpDown _validity;
        private readonly Label _fileName;

        /// <param name="evaluate">Test Ayarları kriteriyle değerlendirme (null = yok).</param>
        /// <param name="record">Her hesaptan ve dışa aktarmadan sonra test sonucunu yazar (sonuç, değerlendirme, kalibrasyon dosyası).</param>
        public SubstitutionResultForm(SubstitutionResult result, Func<RvsUncertaintyInputs, SubstitutionResult> compute, string calibrationRoot,
                                      Func<SubstitutionResult, TestEvaluation?>? evaluate = null,
                                      Action<SubstitutionResult, TestEvaluation?, string?>? record = null)
        {
            _evaluate = evaluate;
            _record = record;
            _result = result ?? throw new ArgumentNullException(nameof(result));
            _compute = compute ?? throw new ArgumentNullException(nameof(compute));
            _calibrationRoot = calibrationRoot ?? "";

            Text = "Yerine koyma sonucu — " + result.TestLabel;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1150, 780);
            MinimizeBox = false;
            ShowIcon = false;

            _summary = new Label { Dock = DockStyle.Fill, Font = new Font(Font, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
            _notes = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Info };

            // ── Belirsizlik girdileri ──
            _uRef = Unc(); _uPos = Unc(); _uChain = Unc(); _uEnv = Unc();
            var recompute = new Button { Text = "Yeniden hesapla", AutoSize = true };
            var uFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            void U(string caption, NumericUpDown n) { uFlow.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(9, 7, 3, 3) }); uFlow.Controls.Add(n); }
            U("Ref. sertifika U (dB, k=2):", _uRef);
            U("Konumlandırma u (dB):", _uPos);
            U("Zincir kazancı u (dB):", _uChain);
            U("Ortam u (dB):", _uEnv);
            uFlow.Controls.Add(recompute);

            // ── Tablo ──
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells, BackgroundColor = SystemColors.Window
            };
            foreach (var (name, header) in new[]
            {
                ("f", "f (kHz)"), ("mref", "M_ref (dB)"), ("lref", "L_ref (dB)"), ("ltest", "L_test (dB)"), ("dl", "ΔL = L_test − L_ref"),
                ("mtest", "M_test (dB re 1 V/µPa)"), ("u", "U (dB)"), ("n", "n ref / test"), ("std", "s ref / test (dB)"), ("load", "ΔL_yük ref / test"), ("state", "Durum"),
                ("limit", "Sınır (dB)"), ("verdict", "Geçti/Kaldı")
            })
                _grid.Columns.Add(name, header);

            // ── Dışa aktarma ──
            _shortName = Tb(); _partNo = Tb(); _serial = Tb(); _manufacturer = Tb(); _model = Tb(); _type = Tb(); _project = Tb(); _by = Tb(); _description = Tb();
            _calDate = new DateTimePicker { Dock = DockStyle.Fill, Format = DateTimePickerFormat.Short };
            _validity = new NumericUpDown { Minimum = 1, Maximum = 240, Value = 24, Dock = DockStyle.Fill };
            _fileName = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            var ex = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 5 };
            for (int c = 0; c < 3; c++) { ex.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150)); ex.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f)); }
            for (int r = 0; r < 5; r++) ex.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            void F(int col, int row, string caption, Control c)
            {
                ex.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, col * 2, row);
                ex.Controls.Add(c, col * 2 + 1, row);
            }
            F(0, 0, "Kısa ad (ör. D70):", _shortName); F(1, 0, "MS-PE parça no (rakam):", _partNo); F(2, 0, "Seri no (rakam):", _serial);
            F(0, 1, "Kalibrasyon tarihi:", _calDate); F(1, 1, "Geçerlilik (ay):", _validity); F(2, 1, "Üretici:", _manufacturer);
            F(0, 2, "Model:", _model); F(1, 2, "Tür:", _type); F(2, 2, "Proje:", _project);
            F(0, 3, "Kalibre eden:", _by);
            ex.Controls.Add(new Label { Text = "Açıklama:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 3);
            ex.Controls.Add(_description, 3, 3); ex.SetColumnSpan(_description, 3);
            ex.Controls.Add(new Label { Text = "Dosya adı:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
            ex.Controls.Add(_fileName, 1, 4); ex.SetColumnSpan(_fileName, 5);
            var exBox = new GroupBox { Text = "Kalibrasyon dosyası (Calibration Library adlandırma kuralı: Kısa_MS-PE-…_SN…_CalDate…_DueDate….json)", Dock = DockStyle.Fill };
            exBox.Controls.Add(ex);

            var copy = new Button { Text = "Tabloyu kopyala", AutoSize = true };
            var save = new Button { Text = "Kalibrasyon dosyası olarak kaydet…", AutoSize = true };
            var close = new Button { Text = "Kapat", AutoSize = true, DialogResult = DialogResult.Cancel };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            buttons.Controls.AddRange(new Control[] { close, save, copy });
            CancelButton = close;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(6) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 175));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            root.Controls.Add(_summary, 0, 0);
            root.Controls.Add(_notes, 0, 1);
            root.Controls.Add(uFlow, 0, 2);
            root.Controls.Add(_grid, 0, 3);
            root.Controls.Add(exBox, 0, 4);
            root.Controls.Add(buttons, 0, 5);
            Controls.Add(root);

            // Ön doldurma: test koşusundan (tarih, sıcaklık, mesafe) + etiketten (kısa ad, seri no)
            var info = SubstitutionExport.CreateInfo(result);
            _shortName.Text = info.ShortName;
            _serial.Text = info.SerialNumber;
            _calDate.Value = info.CalibrationDate;
            _model.Text = info.ShortName;
            _description.Text = info.Description ?? "";
            _uRef.Value = (decimal)Clamp(result.Uncertainty.ReferenceCalibrationExpandedDb);

            foreach (var t in new[] { _shortName, _partNo, _serial }) t.TextChanged += (s, e) => UpdateFileName();
            _calDate.ValueChanged += (s, e) => UpdateFileName();
            _validity.ValueChanged += (s, e) => UpdateFileName();
            recompute.Click += (s, e) => Recompute();
            copy.Click += (s, e) => CopyTable();
            save.Click += (s, e) => SaveFile();

            Display(_result);
            UpdateFileName();
        }

        /// <summary>Log mesajı.</summary>
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        /// <summary>Dosya yazıldı (argüman: yol).</summary>
        public event EventHandler<string>? CalibrationExported;

        /// <summary>Gösterilen sonuç.</summary>
        public SubstitutionResult Result => _result;

        private void Display(SubstitutionResult r)
        {
            _evaluation = null;
            try { _evaluation = _evaluate?.Invoke(r); } catch (Exception ex) { Log(LogLevel.Warning, "Değerlendirme yapılamadı: " + ex.Message); }
            _grid.Columns["limit"].Visible = _grid.Columns["verdict"].Visible = _evaluation != null;
            _summary.Text = r.Summary + (_evaluation != null ? " · " + _evaluation.OverallText : "");
            _summary.ForeColor = r.ValidCount == r.Points.Count ? Color.FromArgb(46, 125, 50) : r.ValidCount > 0 ? Color.FromArgb(160, 95, 0) : Color.FromArgb(198, 40, 40);
            var sb = new StringBuilder();
            sb.AppendLine($"Referans koşusu: {Path.GetFileName(r.Reference.Folder)} ({r.ReferenceLabel}) · M_ref: {SubstitutionSession_FileName(r.ReferenceCalibrationSource)}");
            sb.AppendLine($"Test koşusu: {Path.GetFileName(r.Test.Folder)} ({r.TestLabel}) · yöntem {r.Calibration.MethodKey} · oran {r.Calibration.RatioMode}");
            foreach (var w in r.Warnings) sb.AppendLine("⚠ " + w);
            foreach (var n in r.Notes) sb.AppendLine("• " + n);
            _notes.Text = sb.ToString();

            _grid.Rows.Clear();
            foreach (var p in r.Points)
            {
                int i = _grid.Rows.Add(
                    F(p.FrequencyHz / 1000.0, "0.###"), F(p.ReferenceSensitivityDb, "0.00"), F(p.ReferenceLevelDb, "0.000"), F(p.TestLevelDb, "0.000"),
                    F(p.LevelDifferenceDb, "0.000"), F(p.SensitivityDb, "0.00"),
                    p.Uncertainty.Components.Count > 0 ? F(p.Uncertainty.ExpandedDb, "0.00") : "",
                    $"{p.ReferencePulseCount} / {p.TestPulseCount}", $"{F(p.ReferenceStdDb, "0.00")} / {F(p.TestStdDb, "0.00")}",
                    $"{F(p.ReferenceLoadingCorrectionDb, "0.00")} / {F(p.TestLoadingCorrectionDb, "0.00")}",
                    p.IsValid ? "OK" : "HATALI — " + string.Join("; ", p.Reasons));
                if (!p.IsValid) _grid.Rows[i].DefaultCellStyle.ForeColor = Color.FromArgb(198, 40, 40);
                var e = _evaluation?.Points.FirstOrDefault(x => Math.Abs(x.FrequencyHz - p.FrequencyHz) < 1e-6);
                if (e != null)
                {
                    _grid.Rows[i].Cells["limit"].Value = e.LimitText;
                    _grid.Rows[i].Cells["verdict"].Value = TestFormat.Verdict(e.Verdict) + (string.IsNullOrEmpty(e.Note) ? "" : " — " + e.Note);
                    if (e.Verdict == TestVerdict.Fail) _grid.Rows[i].Cells["verdict"].Style.ForeColor = Color.FromArgb(198, 40, 40);
                    else if (e.Verdict == TestVerdict.Pass) _grid.Rows[i].Cells["verdict"].Style.ForeColor = Color.FromArgb(46, 125, 50);
                }
            }
            if (_evaluation != null)
                _notes.AppendText("Geçti/kaldı: " + _evaluation.Summary + (_evaluation.CriteriaName == null ? "" : " (kriter: " + _evaluation.CriteriaName + " v" + _evaluation.CriteriaVersion + ")") + Environment.NewLine);
            _record?.Invoke(r, _evaluation, null);
        }

        private void Recompute()
        {
            try
            {
                var u = new RvsUncertaintyInputs
                {
                    ReferenceCalibrationExpandedDb = (double)_uRef.Value,
                    PositioningStdDb = (double)_uPos.Value,
                    ChainGainStdDb = (double)_uChain.Value,
                    EnvironmentStdDb = (double)_uEnv.Value
                };
                _result = _compute(u);
                Display(_result);
                Log(LogLevel.Info, "Yeniden hesaplandı: " + _result.Summary);
            }
            catch (Exception ex) { Error("Yeniden hesapla", ex); }
        }

        private HydrophoneCalibrationExportInfo BuildInfo()
        {
            var info = SubstitutionExport.CreateInfo(_result);
            info.ShortName = _shortName.Text.Trim();
            info.PartNumber = _partNo.Text.Trim();
            info.SerialNumber = _serial.Text.Trim();
            info.CalibrationDate = _calDate.Value.Date;
            info.DefaultValidityMonths = (int)_validity.Value;
            info.Manufacturer = Null(_manufacturer.Text);
            info.Model = Null(_model.Text);
            info.Type = Null(_type.Text);
            info.Project = Null(_project.Text);
            info.CalibratedBy = Null(_by.Text);
            info.Description = Null(_description.Text);
            return info;
        }

        private void UpdateFileName()
        {
            var n = SubstitutionExport.FileNameFor(BuildInfo());
            _fileName.Text = n.FileName + (n.IsWellFormed ? "" : "   ⚠ " + string.Join("; ", n.Problems));
            _fileName.ForeColor = n.IsWellFormed ? SystemColors.ControlText : Color.FromArgb(160, 95, 0);
        }

        private void SaveFile()
        {
            if (_result.ValidCount == 0)
            {
                MessageBox.Show(this, "Geçerli nokta yok — dosyaya yazılacak sonuç yok. HATALI gerekçelerine bakın.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var info = BuildInfo();
            var name = SubstitutionExport.FileNameFor(info);
            using var dlg = new SaveFileDialog
            {
                Title = "Hidrofon kalibrasyon dosyası",
                Filter = "Kalibrasyon dosyası (*.json)|*.json",
                FileName = name.FileName,
                OverwritePrompt = true
            };
            string folder = SubstitutionExport.DefaultFolder(_calibrationRoot);
            if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) dlg.InitialDirectory = folder;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var f = SubstitutionExport.WriteTo(_result, info, dlg.FileName, overwrite: true);
                string msg = $"Kaydedildi: {f.Path}\n{f.PointCount} nokta yazıldı" + (f.InvalidPointCount > 0 ? $", {f.InvalidPointCount} HATALI nokta dosyada yalnız gerekçesiyle (InvalidPoints)." : ".") +
                             (f.IsWellFormed ? "" : "\n⚠ " + string.Join("; ", f.Problems)) +
                             "\n\nDosya Kalibrasyon Arama/Gözlem ▸ RX Referans Hidrofon (ve RVS Karşılaştırma Referansı) listesinde görünür (klasör kalibrasyon kökünün altındaysa).";
                Log(LogLevel.Info, $"Kalibrasyon dosyası yazıldı: {f.FileName} ({f.PointCount} nokta)");
                CalibrationExported?.Invoke(this, f.Path);
                _record?.Invoke(_result, _evaluation, f.Path);
                MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, f.IsWellFormed ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex) { Error("Kaydet", ex); }
        }

        private void CopyTable()
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join("\t", _grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)));
            foreach (DataGridViewRow r in _grid.Rows)
                sb.AppendLine(string.Join("\t", r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value, CultureInfo.InvariantCulture))));
            try { Clipboard.SetText(sb.ToString()); } catch { }
        }

        private void Error(string title, Exception ex)
        {
            Log(LogLevel.Error, title + ": " + ex.Message);
            MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void Log(LogLevel level, string message) =>
            LogMessage?.Invoke(this, new LogMessageEventArgs(new LogEntry(level, LogSource, message)));

        private static NumericUpDown Unc() =>
            new NumericUpDown { Minimum = 0, Maximum = 20, DecimalPlaces = 2, Increment = 0.05m, Width = 70, Margin = new Padding(3, 4, 3, 3) };

        private static TextBox Tb() => new TextBox { Dock = DockStyle.Fill };

        private static string? Null(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static double Clamp(double v) => double.IsNaN(v) || v < 0 ? 0 : Math.Min(20, v);

        private static string F(double v, string fmt) =>
            double.IsNaN(v) || double.IsInfinity(v) ? "—" : v.ToString(fmt, CultureInfo.InvariantCulture);

        private static string SubstitutionSession_FileName(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "—";
            string s = path!.Trim();
            int i = Math.Max(s.LastIndexOf('\\'), s.LastIndexOf('/'));
            return i >= 0 ? s.Substring(i + 1) : s;
        }
    }
}
