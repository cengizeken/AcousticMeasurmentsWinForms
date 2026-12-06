using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Substitution;
using AcousticMeasurements.Measurement.Testing;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs
{
    /// <summary>
    /// "Yerine Koyma" sekmesi: oturum (adım, yönerge), referans / test hidrofonu etiketleri ve elektriksel yükleme,
    /// oturumun koşuları ve sonuç (M_test) + kalibrasyon dosyası olarak dışa aktarma. Mantık UI'sız
    /// <see cref="SubstitutionSession"/> / <see cref="SubstitutionCalculator"/> / <see cref="SubstitutionExport"/>'tadır.
    /// </summary>
    [ToolboxItem(false)]
    public sealed class SubstitutionPanel : UserControl
    {
        private const string LogSource = "Yerine koyma";

        private SubstitutionSession? _session;
        private MeasurementCalibrationContext? _cal;
        private bool _sync;
        private string? _lastLoggedMessage;

        private readonly Label _sessionLabel;
        private readonly Label _stepLabel;
        private readonly Label _guidance;
        private readonly Label _message;
        private readonly Button _newButton;
        private readonly Button _useRefButton;
        private readonly Button _addTestButton;
        private readonly LoadingEditor _refEditor;
        private readonly LoadingEditor _testEditor;
        private readonly ListView _runs;
        private readonly Button _computeButton;
        private readonly Button _openButton;
        private readonly Button _removeButton;

        public SubstitutionPanel()
        {
            _sessionLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 9, 3) };
            _stepLabel = new Label { AutoSize = true, Margin = new Padding(3, 8, 12, 3), Font = new Font(Font, FontStyle.Bold) };
            _newButton = new Button { Text = "Yeni oturum", AutoSize = true };
            _useRefButton = new Button { Text = "Referans koşusu seç…", AutoSize = true };
            _addTestButton = new Button { Text = "Test koşusu ekle…", AutoSize = true };
            var head = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = false };
            head.Controls.AddRange(new Control[] { _sessionLabel, _stepLabel, _newButton, _useRefButton, _addTestButton });

            _guidance = new Label { Dock = DockStyle.Fill, AutoSize = false, Padding = new Padding(3), AutoEllipsis = true };
            _message = new Label { Dock = DockStyle.Fill, AutoSize = false, Padding = new Padding(3), ForeColor = Color.FromArgb(46, 125, 50), AutoEllipsis = true };

            _refEditor = new LoadingEditor("Referans hidrofon", "Etiket (boş = kalibrasyon dosyasından):");
            _testEditor = new LoadingEditor("Test hidrofonu (kalibre edilen)", "Etiket (zorunlu, ör. D70 SN777):");

            _runs = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
            _runs.Columns.Add("Rol", 80);
            _runs.Columns.Add("Etiket", 160);
            _runs.Columns.Add("Koşu klasörü", 260);
            _runs.Columns.Add("OK", 50);
            _runs.Columns.Add("Zaman", 140);
            _computeButton = new Button { Text = "Sonucu hesapla / dışa aktar…", AutoSize = true };
            _openButton = new Button { Text = "Klasörü aç", AutoSize = true };
            _removeButton = new Button { Text = "Oturumdan çıkar", AutoSize = true };
            var runButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, WrapContents = false };
            runButtons.Controls.AddRange(new Control[] { _computeButton, _openButton, _removeButton });
            var runsBox = new GroupBox { Text = "Oturumun koşuları", Dock = DockStyle.Fill };
            runsBox.Controls.Add(_runs);
            runsBox.Controls.Add(runButtons);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(3) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, LoadingEditor.PreferredHeight));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(head, 0, 0); root.SetColumnSpan(head, 2);
            root.Controls.Add(_guidance, 0, 1); root.SetColumnSpan(_guidance, 2);
            root.Controls.Add(_message, 0, 2); root.SetColumnSpan(_message, 2);
            root.Controls.Add(_refEditor, 0, 3);
            root.Controls.Add(_testEditor, 1, 3);
            root.Controls.Add(runsBox, 0, 4); root.SetColumnSpan(runsBox, 2);
            Controls.Add(root);

            _newButton.Click += (s, e) => NewSession();
            _useRefButton.Click += (s, e) => PickReferenceRun();
            _addTestButton.Click += (s, e) => PickTestRun();
            _computeButton.Click += (s, e) => ComputeSelected();
            _openButton.Click += (s, e) => OpenSelectedFolder();
            _removeButton.Click += (s, e) => RemoveSelected();
            _runs.DoubleClick += (s, e) => ComputeSelected();
            _runs.SelectedIndexChanged += (s, e) => UpdateButtons();
            _refEditor.Edited += (s, e) => StoreEditors();
            _testEditor.Edited += (s, e) => StoreEditors();

            Size = new Size(900, 520);
            RefreshFromSession();
        }

        /// <summary>Panel log mesajı (kontrol kendi log'una aktarır).</summary>
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        /// <summary>Kalibrasyon dosyası dışa aktarıldı (kontrol Calibration Library'yi yeniden tarar). Argüman: dosya yolu.</summary>
        public event EventHandler<string>? CalibrationExported;

        /// <summary>Bağlı oturum. null = panel boş.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SubstitutionSession? Session
        {
            get => _session;
            set
            {
                if (ReferenceEquals(_session, value)) return;
                if (_session != null) _session.Changed -= OnSessionChanged;
                _session = value;
                if (_session != null) _session.Changed += OnSessionChanged;
                RefreshFromSession();
            }
        }

        /// <summary>Kalibrasyon bağlamı (yönerge ve M_ref için).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementCalibrationContext? Calibration
        {
            get => _cal;
            set { _cal = value; RefreshFromSession(); }
        }

        /// <summary>Kalibrasyon kök klasörü (dışa aktarma varsayılan klasörü bunun altındaki hidrofon klasörü).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CalibrationRootFolder { get; set; } = "";

        /// <summary>
        /// Bileşik kontrolün <c>GetContext</c>'i: Test Ayarları kriterleriyle sonucun geçti/kaldı değerlendirmesi ve
        /// test-result.json için. null = değerlendirme yok.
        /// </summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<RvsCalibrationContext>? ContextProvider { get; set; }

        /// <summary>Koşu kökü (klasör seçicinin başlangıcı). Boş = %AppData%\PulseSweep.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string RunRoot { get; set; } = "";

        // ── Oturum → ekran ─────────────────────────────────────────────────

        private void OnSessionChanged(object? sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(RefreshFromSession)); } catch (InvalidOperationException) { }
                return;
            }
            RefreshFromSession();
        }

        /// <summary>Ekranı oturumdan yeniler (kalibrasyon değişince kontrol çağırır).</summary>
        public void RefreshFromSession()
        {
            var s = _session;
            _sync = true;
            try
            {
                Enabled = s != null;
                if (s == null)
                {
                    _sessionLabel.Text = "Oturum yok";
                    _stepLabel.Text = _guidance.Text = _message.Text = "";
                    _runs.Items.Clear();
                    return;
                }
                _sessionLabel.Text = "Oturum: " + s.SessionId;
                _stepLabel.Text = s.StepTitle;
                _stepLabel.ForeColor = s.Role == SubstitutionRole.Reference ? Color.FromArgb(21, 101, 192) : Color.FromArgb(123, 31, 162);
                _guidance.Text = s.Guidance(_cal ?? new MeasurementCalibrationContext());
                _message.Text = s.LastMessage ?? "";
                if (s.LastMessage != null && s.LastMessage != _lastLoggedMessage)
                {
                    _lastLoggedMessage = s.LastMessage;
                    Log(LogLevel.Info, s.LastMessage);
                }
                _refEditor.Load(s.ReferenceLabel, s.ReferenceLoading);
                _testEditor.Load(s.TestLabel, s.TestLoading);
                _refEditor.SetHighlight(s.Role == SubstitutionRole.Reference);
                _testEditor.SetHighlight(s.Role == SubstitutionRole.Test);

                int sel = _runs.SelectedIndices.Count > 0 ? _runs.SelectedIndices[0] : -1;
                _runs.BeginUpdate();
                try
                {
                    _runs.Items.Clear();
                    if (s.HasReferenceRun)
                    {
                        string folder = s.ReferenceRunFolder!;
                        string label = s.ReferenceLabel, ok = "", time = "";
                        try
                        {
                            var info = RvsRunObservationReader.ReadInfo(folder);
                            if (string.IsNullOrWhiteSpace(label)) label = info.DeviceLabel ?? "";
                            ok = $"{info.OkCount}/{info.PointCount}";
                            time = info.TimeStamp?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
                        }
                        catch (Exception ex) { ok = "okunamadı"; time = ex.Message; }
                        _runs.Items.Add(new ListViewItem(new[] { "Referans", label, Path.GetFileName(folder.TrimEnd('\\', '/')), ok, time })
                        { Tag = -1, ForeColor = Color.FromArgb(21, 101, 192) });
                    }
                    for (int i = 0; i < s.TestRuns.Count; i++)
                    {
                        var t = s.TestRuns[i];
                        _runs.Items.Add(new ListViewItem(new[]
                        {
                            "Test " + (i + 1), t.Label, Path.GetFileName(t.Folder.TrimEnd('\\', '/')),
                            t.OkCount.ToString(CultureInfo.InvariantCulture), t.FinishedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        }) { Tag = i });
                    }
                    if (sel >= 0 && sel < _runs.Items.Count) _runs.Items[sel].Selected = true;
                    else if (_runs.Items.Count > 0 && s.TestRuns.Count > 0) _runs.Items[_runs.Items.Count - 1].Selected = true;
                }
                finally { _runs.EndUpdate(); }
            }
            finally { _sync = false; }
            UpdateButtons();
        }

        /// <summary>Yalnız yönergeyi yeniler (kalibrasyon değişince; liste yeniden kurulmaz).</summary>
        public void RefreshGuidance()
        {
            if (_session == null) return;
            string g = _session.Guidance(_cal ?? new MeasurementCalibrationContext());
            if (_guidance.Text != g) _guidance.Text = g;
        }

        private void UpdateButtons()
        {
            int? tag = SelectedTag();
            _computeButton.Enabled = _session != null && _session.HasReferenceRun && _session.TestRuns.Count > 0;
            _openButton.Enabled = tag.HasValue;
            _removeButton.Enabled = tag.HasValue && tag.Value >= 0;
        }

        private int? SelectedTag() =>
            _runs.SelectedItems.Count > 0 && _runs.SelectedItems[0].Tag is int i ? i : (int?)null;

        // ── Ekran → oturum ─────────────────────────────────────────────────

        private void StoreEditors()
        {
            if (_sync || _session == null) return;
            _refEditor.Store(_session.ReferenceLoading);
            _testEditor.Store(_session.TestLoading);
            _sync = true;               // ReferenceLabel / TestLabel set → Changed → RefreshFromSession: kutular zaten aynı
            try
            {
                _session.ReferenceLabel = _refEditor.LabelText;
                _session.TestLabel = _testEditor.LabelText;
            }
            finally { _sync = false; }
            _session.NotifyChanged();
        }

        private void NewSession()
        {
            if (_session == null) return;
            if (_session.HasReferenceRun || _session.TestRuns.Count > 0)
            {
                if (MessageBox.Show(FindForm(), "Yeni oturum açılsın mı? Rol 'Referans'a döner; bu oturumun koşu listesi temizlenir " +
                                                "(koşu klasörleri silinmez, sonradan 'Referans koşusu seç…' / 'Test koşusu ekle…' ile eşleştirilebilir).",
                        "Yeni oturum", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            _session.NewSession();
            Log(LogLevel.Info, "Yeni yerine koyma oturumu: " + _session.SessionId);
        }

        private string? PickRunFolder(string title)
        {
            using var dlg = new FolderBrowserDialog { Description = title, UseDescriptionForTitle = true, ShowNewFolderButton = false };
            try
            {
                string root = MeasurementRunStore.ResolveRoot(string.IsNullOrWhiteSpace(RunRoot) ? null : RunRoot);
                if (Directory.Exists(root)) dlg.SelectedPath = root;
            }
            catch { }
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return null;
            string f = dlg.SelectedPath;
            if (!File.Exists(Path.Combine(f, MeasurementRunStore.ManifestFile)) || !File.Exists(Path.Combine(f, MeasurementRunStore.ResultsFile)))
            {
                MessageBox.Show(FindForm(), "Seçilen klasör bir koşu klasörü değil (manifest.json ve results.json gerekli).", title,
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            return f;
        }

        private void PickReferenceRun()
        {
            if (_session == null) return;
            string? f = PickRunFolder("Referans koşusu (kalibre referans hidrofonla ölçülmüş)");
            if (f == null) return;
            try
            {
                _session.UseReferenceRun(f);
                Log(LogLevel.Info, "Referans koşusu seçildi: " + Path.GetFileName(f));
            }
            catch (Exception ex) { ShowError("Referans koşusu", ex); }
        }

        private void PickTestRun()
        {
            if (_session == null) return;
            string? f = PickRunFolder("Test koşusu (kalibre edilen hidrofonla, aynı konumda ölçülmüş)");
            if (f == null) return;
            try
            {
                var e = _session.AddTestRun(f, string.IsNullOrWhiteSpace(_session.TestLabel) ? null : _session.TestLabel);
                Log(LogLevel.Info, $"Test koşusu eklendi: {Path.GetFileName(f)} ({e.Label})");
            }
            catch (Exception ex) { ShowError("Test koşusu", ex); }
        }

        private void RemoveSelected()
        {
            if (_session == null || !(SelectedTag() is int i) || i < 0) return;
            _session.RemoveTestRun(i);
        }

        private void OpenSelectedFolder()
        {
            if (_session == null || !(SelectedTag() is int i)) return;
            string? f = i < 0 ? _session.ReferenceRunFolder : (i < _session.TestRuns.Count ? _session.TestRuns[i].Folder : null);
            if (string.IsNullOrWhiteSpace(f) || !Directory.Exists(f)) return;
            try { Process.Start(new ProcessStartInfo { FileName = f, UseShellExecute = true }); } catch (Exception ex) { ShowError("Klasörü aç", ex); }
        }

        private void ComputeSelected()
        {
            var s = _session;
            if (s == null || !s.HasReferenceRun || s.TestRuns.Count == 0) return;
            int i = SelectedTag() is int t && t >= 0 ? t : s.TestRuns.Count - 1;
            var cal = _cal ?? new MeasurementCalibrationContext();
            if (cal.ReferenceHydrophoneSensitivity == null)
            {
                MessageBox.Show(FindForm(), "Referans hidrofon kalibrasyonu yüklü değil — M_ref için Kalibrasyon Arama/Gözlem ▸ " +
                                            "RVS Karşılaştırma Referansı sekmesinden referans hidrofonun dosyasını seçin.",
                                "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            SubstitutionResult first;
            try { first = SubstitutionCalculator.Compute(s, i, cal); }
            catch (Exception ex) { ShowError("Yerine koyma sonucu", ex); return; }
            Log(LogLevel.Info, "Sonuç: " + first.Summary);

            RvsCalibrationContext? ctx = null;
            try { ctx = ContextProvider?.Invoke(); } catch (Exception ex) { Log(LogLevel.Warning, "Test Ayarları alınamadı: " + ex.Message); }
            Func<SubstitutionResult, TestEvaluation?>? evaluate = null;
            Action<SubstitutionResult, TestEvaluation?, string?>? record = null;
            if (ctx?.Test != null)
            {
                var c = ctx;
                evaluate = r => c.EvaluateSubstitution(r);
                record = (r, ev, file) =>
                {
                    try
                    {
                        string? path = c.WriteSubstitutionTestResult(r, file, ev);
                        if (path != null) Log(LogLevel.Info, "Test sonucu yazıldı: " + path);
                    }
                    catch (Exception ex) { Log(LogLevel.Warning, "Test sonucu yazılamadı: " + ex.Message); }
                };
            }

            using var form = new SubstitutionResultForm(first, unc => SubstitutionCalculator.Compute(s, i, cal, null, unc), CalibrationRootFolder, evaluate, record);
            form.LogMessage += (o, e) => LogMessage?.Invoke(this, e);
            form.CalibrationExported += (o, path) => CalibrationExported?.Invoke(this, path);
            form.ShowDialog(FindForm());
        }

        private void ShowError(string title, Exception ex)
        {
            Log(LogLevel.Error, title + ": " + ex.Message);
            MessageBox.Show(FindForm(), ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void Log(LogLevel level, string message) =>
            LogMessage?.Invoke(this, new LogMessageEventArgs(new LogEntry(level, LogSource, message)));

        // ═══════════════════════════════════════════════════════════════════
        //  Etiket + elektriksel yükleme düzenleyicisi (her rol için bir kart)
        // ═══════════════════════════════════════════════════════════════════

        private sealed class LoadingEditor : GroupBox
        {
            public const int PreferredHeight = 222;
            private const int RowH = 28;
            private static readonly string[] TypeItems = { "Belirtilmedi (düzeltme yok)", "Pasif (kablo yükleme düzeltmesi)", "Dahili preamp'lı (düzeltme yok)" };

            private readonly TextBox _label;
            private readonly ComboBox _type;
            private readonly NumericUpDown _ch, _cable, _pfm, _cin;
            private readonly Label _correction;
            private bool _loading;
            private readonly string _title;

            public LoadingEditor(string title, string labelCaption)
            {
                _title = title;
                Text = title;
                Dock = DockStyle.Fill;
                _label = new TextBox { Dock = DockStyle.Fill };
                _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                _type.Items.AddRange(TypeItems);
                _type.SelectedIndex = 0;
                _ch = Num(0, 1_000_000, 3, 0.1m);
                _cable = Num(0, 10_000, 2, 1m);
                _pfm = Num(0, 10_000, 1, 1m);
                _cin = Num(0, 1_000_000, 1, 1m);
                _correction = new Label { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

                var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7 };
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int r = 0; r < 7; r++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, RowH));
                void Row(int r, string caption, Control c)
                {
                    t.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false }, 0, r);
                    t.Controls.Add(c, 1, r);
                }
                Row(0, labelCaption, _label);
                Row(1, "Elektriksel tür:", _type);
                Row(2, "C_h — hidrofon kapasitansı (nF):", _ch);
                Row(3, "Ek kablo uzunluğu (m):", _cable);
                Row(4, "Ek kablo birim kapasitansı (pF/m):", _pfm);
                Row(5, "Giriş kapasitansı — preamp / DAQ (pF):", _cin);
                Row(6, "Düzeltme ΔL_yük:", _correction);
                Controls.Add(t);

                _label.TextChanged += (s, e) => Raise();
                _type.SelectedIndexChanged += (s, e) => { UpdateEnabled(); Raise(); };
                foreach (var n in new[] { _ch, _cable, _pfm, _cin }) n.ValueChanged += (s, e) => Raise();
                UpdateEnabled();
            }

            public event EventHandler? Edited;

            public string LabelText => _label.Text.Trim();

            /// <summary>Sıradaki koşunun rolü bu kartsa başlık vurgulanır. (Yöntem: Control üzerinde yazılabilir özellik WFO1000 ister.)</summary>
            public void SetHighlight(bool value)
            {
                if (_highlight == value) return;
                _highlight = value;
                Text = value ? "▶ " + _title + " — sıradaki koşu" : _title;
                ForeColor = value ? Color.FromArgb(21, 101, 192) : SystemColors.ControlText;
                foreach (Control c in Controls) c.ForeColor = SystemColors.ControlText;
            }
            private bool? _highlight;

            public void Load(string label, ElectricalLoadingSetup lo)
            {
                _loading = true;
                try
                {
                    if (_label.Text != (label ?? "")) _label.Text = label ?? "";
                    int idx = (int)lo.Type;
                    if (idx < 0 || idx >= TypeItems.Length) idx = 0;
                    if (_type.SelectedIndex != idx) _type.SelectedIndex = idx;
                    Set(_ch, lo.HydrophoneCapacitanceNf);
                    Set(_cable, lo.ExtraCableLengthM);
                    Set(_pfm, lo.CablePicoFaradPerMeter);
                    Set(_cin, lo.InputCapacitancePf);
                    UpdateEnabled();
                    _correction.Text = lo.Summary;
                    _correction.ForeColor = lo.Validate() != null ? Color.FromArgb(198, 40, 40) : SystemColors.ControlText;
                }
                finally { _loading = false; }
            }

            public void Store(ElectricalLoadingSetup lo)
            {
                lo.Type = (HydrophoneElectricalType)Math.Max(0, _type.SelectedIndex);
                lo.HydrophoneCapacitanceNf = (double)_ch.Value;
                lo.ExtraCableLengthM = (double)_cable.Value;
                lo.CablePicoFaradPerMeter = (double)_pfm.Value;
                lo.InputCapacitancePf = (double)_cin.Value;
                _correction.Text = lo.Summary;
                _correction.ForeColor = lo.Validate() != null ? Color.FromArgb(198, 40, 40) : SystemColors.ControlText;
            }

            private void Raise()
            {
                if (_loading) return;
                Edited?.Invoke(this, EventArgs.Empty);
            }

            private void UpdateEnabled()
            {
                bool passive = _type.SelectedIndex == (int)HydrophoneElectricalType.Passive;
                _ch.Enabled = _cable.Enabled = _pfm.Enabled = _cin.Enabled = passive;
            }

            private static NumericUpDown Num(decimal min, decimal max, int decimals, decimal step) =>
                new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = step, Dock = DockStyle.Fill, ThousandsSeparator = false };

            private static void Set(NumericUpDown n, double v)
            {
                if (double.IsNaN(v) || double.IsInfinity(v)) v = 0;
                decimal d = (decimal)Math.Max((double)n.Minimum, Math.Min((double)n.Maximum, v));
                if (n.Value != d) n.Value = d;
            }
        }
    }
}
