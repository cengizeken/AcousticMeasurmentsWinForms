// ─────────────────────────────────────────────────────────────────────────────
// PSG WinForms FORK (C seçeneği, 2026-12-05). Kaynak: C:\Repos …\PulseSignalGenerator\src\WinForms\Controls\\PulseSweepEditorControl.cs
// Kopyalanan sürüm: 2026-10-20 19:21 UTC · SHA-256 38c450fc9edc69ca…  (tam liste: docs/PSG-Fork.md)
// Bu dosya artık BU REPODA geliştirilir; C:\Repos'taki PSG değişiklikleri kendiliğinden gelmez.
// Fork sonrası değişiklikler "[AM]" ile işaretlidir.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PulseSignalGenerator.App.Services;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Interfaces;
using PulseSignalGenerator.Domain.Models;
using PulseSignalGenerator.Infrastructure.Integration;
using PulseSignalGenerator.Infrastructure.Repositories;
using AcousticMeasurements.WinForms.Psg.Helpers;

namespace AcousticMeasurements.WinForms.Psg.Controls
{
    [ToolboxItem(true)]
    [Description("Pulse Tarama Tanımlama Editörü – frekans tarama parametrelerini ve pulse üretimini yönetir.")]
    public class PulseSweepEditorControl : UserControl
    {
        // ── Sütun indeks sabitleri ─────────────────────────────────────
        private const int C_FSTART = 0;
        private const int C_FSTOP  = 1;
        private const int C_FSTEP  = 2;
        private const int C_AMP    = 3;
        private const int C_SRATE  = 4;
        private const int C_PW     = 5;
        private const int C_PRI    = 6;
        private const int C_PENCERE= 7;
        private const int C_FONK   = 8;
        private const int C_STATE  = 9;
        private const int C_URET   = 10;
        private const int C_EKLE   = 11;
        private const int C_KALDIR = 12;

        // ── UI ────────────────────────────────────────────────────────
        private DataGridView dgvPulseSweepEditoru;
        private ToolStrip    _toolStrip;
        private TableLayoutPanel _layout;
        private FlowLayoutPanel _statusPanel;
        private Label _statusLabel;
        private Label _validationLabel;
        private Label _selectionLabel;

        // ── Servisler ─────────────────────────────────────────────────
        private readonly IPulseGeneratorService _generator;
        private readonly IPulseSweepRepository  _repository;
        private readonly PulseValidationService _validation;

        // ── Veri ──────────────────────────────────────────────────────
        private readonly List<SweepRowEntry> _rows = new List<SweepRowEntry>();
        private ValidationResult _validationResult = ValidationResult.Empty;
        private double _commonSampleRate = 500000.0;
        private Guid? _selectedSweepId;
        private bool _suppressSelectionEvents;

        private class SweepRowEntry
        {
            public PulseSweepSegment Segment    { get; set; }
            public bool              IsGenerated { get; set; }
            public bool              IsDirty     { get; set; }
        }

        // ══════════════════════════════════════════════════════════════
        // [AM] Fork: sweep satırlarına public erişim (oturum kaydet/yükle) + Hepsini Kaldır
        // ══════════════════════════════════════════════════════════════

        private ToolStripButton _btnClearAll;
        private bool _showClearAllButton = true;

        /// <summary>Bir sweep satırının dışa aktarılabilir hâli.</summary>
        public sealed class SweepRowState
        {
            public PulseSweepSegment Segment { get; set; } = new PulseSweepSegment();
            public bool IsGenerated { get; set; }
            public bool IsDirty { get; set; }
        }

        [Category("Pulse Signal Generator"), DefaultValue(true), Description("\"Hepsini Kaldır\" düğmesi.")]
        public bool ShowClearAllButton
        {
            get => _showClearAllButton;
            set { _showClearAllButton = value; if (_btnClearAll != null) _btnClearAll.Available = value; }
        }

        /// <summary>Tablodaki satırlar (kullanıcının yazmakta olduğu değerler dahil).</summary>
        public IReadOnlyList<SweepRowState> GetSweepRows()
        {
            SyncGridToModel();
            return _rows.Select(r => new SweepRowState { Segment = r.Segment, IsGenerated = r.IsGenerated, IsDirty = r.IsDirty }).ToList();
        }

        /// <summary>Satırları yükler; boş listede tek varsayılan satır kalır. <paramref name="sampleRate"/> ≤ 0 ise değişmez.</summary>
        public void SetSweepRows(IEnumerable<SweepRowState> rows, double sampleRate = 0)
        {
            _rows.Clear();
            foreach (var r in rows ?? Enumerable.Empty<SweepRowState>())
            {
                if (r?.Segment == null) continue;
                _rows.Add(new SweepRowEntry { Segment = r.Segment, IsGenerated = r.IsGenerated, IsDirty = r.IsDirty });
            }
            if (_rows.Count == 0) _rows.Add(new SweepRowEntry { Segment = CreateDefaultSegment() });
            // Örnekleme hızı yalnız sweep tarafında geri yüklenir; pulse editörüne dokunulmaz
            // (pulse'lar kendi oturum dosyalarından aynı hızla zaten yüklenmiştir).
            if (sampleRate > 0 && !double.IsNaN(sampleRate) && !double.IsInfinity(sampleRate))
                _commonSampleRate = sampleRate;
            foreach (var row in _rows) row.Segment.SamplingRate = _commonSampleRate;
            RebuildGrid();
        }

        /// <summary>
        /// Tüm sweep satırlarını ve bağlı pulse editöründeki TÜM pulse gruplarını kaldırır (sweep satırı olmayanlar dahil).
        /// Kaldırılan pulse sayısını döner.
        /// </summary>
        public int ClearAll()
        {
            int removed = 0;
            if (_pulseSegmentEditor != null)
            {
                removed = _pulseSegmentEditor.Segments.Count;
                foreach (var id in _pulseSegmentEditor.Segments.Select(p => p.SourceSweepId).Distinct().ToList())
                    _pulseSegmentEditor.RemovePulseGroup(id);
            }
            SetSweepRows(Array.Empty<SweepRowState>());
            RaiseAction($"Hepsi kaldırıldı — {removed} pulse silindi.");
            return removed;
        }

        // ══════════════════════════════════════════════════════════════
        // DIŞ ENTEGRASYON – Events
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// "Üret" başarıyla tamamlandığında tetiklenir.
        /// <para>Kullanım: loglama, diğer form/modül bildirimi veya üretilen planı gözlemleme.</para>
        /// Donanıma gönderim PulseSegmentEditorControl üzerinden yapılır.
        /// </summary>
        [Browsable(false)]
        public event EventHandler<PulseGroupGeneratedEventArgs> PulseGroupGenerated;

        /// <summary>
        /// Üretim veya parametre doğrulama hatası oluştuğunda tetiklenir.
        /// <code>
        /// sweepEditor.ErrorOccurred += (s, e) =>
        ///     logger.Error(e.Message, e.Exception, e.Segment);
        /// </code>
        /// </summary>
        [Browsable(false)]
        public event EventHandler<PulseErrorEventArgs> ErrorOccurred;

        // ══════════════════════════════════════════════════════════════
        // DIŞ ENTEGRASYON – Injection (Strategy pattern)
        // ══════════════════════════════════════════════════════════════

        private IPulseLogger    _logger    = NullPulseLogger.Instance;
        private ISignalOutput   _legacySignalOutput = NullSignalOutput.Instance;
        private IPulseAlarmSink _alarmSink = NullAlarmSink.Instance;

        /// <summary>
        /// Loglama implementasyonu.
        /// <para>Atanmazsa <see cref="NullPulseLogger"/> kullanılır (sessiz).</para>
        /// <code>sweepEditor.Logger = new FilePulseLogger("pulse.log");</code>
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IPulseLogger Logger
        {
            get => _logger;
            set => _logger = value ?? NullPulseLogger.Instance;
        }

        /// <summary>
        /// Geriye dönük uyumluluk içindir. Sweep Editor artık "Üret" sırasında sinyal göndermez.
        /// Donanım çıkışını PulseSegmentEditor.SignalOutput'a atayın ve SendCurrentSignal() çağırın.
        /// </summary>
        [Browsable(false)]
        [Obsolete("Sweep Editor artık TX göndermez. PulseSegmentEditor.SignalOutput / SendCurrentSignal kullanın.")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ISignalOutput SignalOutput
        {
            get => _legacySignalOutput;
            set
            {
                _legacySignalOutput = value ?? NullSignalOutput.Instance;
                if (_pulseSegmentEditor != null)
                    _pulseSegmentEditor.SignalOutput = _legacySignalOutput;
            }
        }

        /// <summary>
        /// Alarm/bildirim sink implementasyonu.
        /// <code>sweepEditor.AlarmSink = new LoggerAlarmSink(myLogger);</code>
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IPulseAlarmSink AlarmSink
        {
            get => _alarmSink;
            set => _alarmSink = value ?? NullAlarmSink.Instance;
        }

        // ══════════════════════════════════════════════════════════════
        // YGÖ7 – Toolbox/Designer ataması için property
        // ══════════════════════════════════════════════════════════════

        private PulseSegmentEditorControl _pulseSegmentEditor;

        [Browsable(true)]
        [Category("Pulse Signal Generator")]
        [Description("Bu kontrolle eşgüdümlü çalışacak PulseSegmentEditorControl.")]
        [DefaultValue(null)]
        public PulseSegmentEditorControl PulseSegmentEditor
        {
            get => _pulseSegmentEditor;
            set
            {
                _pulseSegmentEditor = value;
                if (_pulseSegmentEditor != null)
                {
                    _pulseSegmentEditor.SignalOutput = _legacySignalOutput;
                    _pulseSegmentEditor.SampleRate = _commonSampleRate;
                    int index = SelectedSweepRowIndex;
                    if (index >= 0)
                        _pulseSegmentEditor.SelectSweep(_rows[index].Segment.Id, index + 1);
                }
            }
        }

        [Category("Pulse Signal Generator")]
        [Description("Tüm sweep satırları ve üretilen pulse'lar için ortak örnekleme hızı (Sa/s).") ]
        [DefaultValue(500000.0)]
        public double SampleRate
        {
            get => _commonSampleRate;
            set => ApplyCommonSampleRate(value);
        }

        [Browsable(false)]
        public ValidationResult ValidationResult => _validationResult;

        public ValidationResult ValidateAll()
        {
            SyncGridToModel();
            ValidateAndRender();
            return _validationResult;
        }

        [Browsable(false)]
        public event EventHandler<ValidationChangedEventArgs> ValidationChanged;

        /// <summary>Aktif sweep satırı değiştiğinde tetiklenir.</summary>
        [Browsable(false)]
        public event EventHandler<SweepSelectionChangedEventArgs> SelectedSweepChanged;

        [Browsable(false)]
        public PulseSweepSegment SelectedSweep
        {
            get
            {
                if (!_selectedSweepId.HasValue) return null;
                var entry = _rows.FirstOrDefault(r => r.Segment.Id == _selectedSweepId.Value);
                return entry == null ? null : entry.Segment;
            }
        }

        [Browsable(false)]
        public int SelectedSweepRowIndex
        {
            get
            {
                if (!_selectedSweepId.HasValue) return -1;
                return _rows.FindIndex(r => r.Segment.Id == _selectedSweepId.Value);
            }
        }

        public bool SelectSweep(Guid sweepId)
        {
            int index = _rows.FindIndex(r => r.Segment.Id == sweepId);
            if (index < 0) return false;
            _selectedSweepId = sweepId;
            ApplySweepSelectionToGrid();
            RaiseSweepSelectionChanged();
            return true;
        }

        // ──────────────────────────────────────────────────────────────
        // Kurucu
        // ──────────────────────────────────────────────────────────────

        public PulseSweepEditorControl()
        {
            _generator  = new PulseGeneratorService(new WindowFunctionService());
            _repository = new JsonPulseSweepRepository();
            _validation = new PulseValidationService();

            InitializeLayout();
            InitializeGrid();
            AddDefaultRow(); // Başlangıçta bir boş satır (YGÖ12)
        }

        // ──────────────────────────────────────────────────────────────
        // Layout kurulumu
        // ──────────────────────────────────────────────────────────────

        private void InitializeLayout()
        {
            _layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.FromArgb(246, 248, 251)
            };
            _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _toolStrip = new ToolStrip
            {
                Dock = DockStyle.Fill,
                GripStyle = ToolStripGripStyle.Hidden,
                RenderMode = ToolStripRenderMode.System,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(36, 48, 66),
                Padding = new Padding(8, 5, 8, 5),
                AutoSize = true
            };
            var btnSave = new ToolStripButton("Kaydet");
            var btnLoad = new ToolStripButton("Yükle");
            var btnValidate = new ToolStripButton("Doğrula");
            btnSave.Click += (s, e) => OnSaveClick();
            btnLoad.Click += (s, e) => OnLoadClick();
            btnValidate.Click += (s, e) =>
            {
                var r = ValidateAll();
                RaiseAction(string.Format("Sweep doğrulama tamamlandı: {0} hata, {1} uyarı.",
                    r.ErrorCount, r.WarningCount));
            };
            // [AM] Hepsini Kaldır
            _btnClearAll = new ToolStripButton("Hepsini Kaldır")
            {
                ToolTipText = "Tüm sweep satırlarını ve üretilmiş pulse'ları kaldır"
            };
            _btnClearAll.Click += (s, e) =>
            {
                int pulses = _pulseSegmentEditor?.Segments.Count ?? 0;
                if (MessageBox.Show(FindForm(), $"Tüm sweep satırları ve {pulses} pulse kaldırılacak. Devam edilsin mi?",
                        "Hepsini Kaldır", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    ClearAll();
            };
            _toolStrip.Items.AddRange(new ToolStripItem[] { btnSave, btnLoad, btnValidate, new ToolStripSeparator(), _btnClearAll });

            _statusPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.FromArgb(246, 248, 251),
                Padding = new Padding(8, 5, 8, 5),
                Margin = new Padding(0)
            };

            _statusLabel = CreateStatusChip("SWEEP PLAN  •  1 row  •  FS 500,000 Sa/s");
            _validationLabel = CreateStatusChip("VALID  •  Ready");
            _selectionLabel = CreateStatusChip("SELECTED  •  None");
            _statusPanel.Controls.Add(_statusLabel);
            _statusPanel.Controls.Add(_validationLabel);
            _statusPanel.Controls.Add(_selectionLabel);

            dgvPulseSweepEditoru = new DataGridView
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                
            };

            _layout.Controls.Add(_toolStrip, 0, 0);
            _layout.Controls.Add(_statusPanel, 0, 1);
            _layout.Controls.Add(dgvPulseSweepEditoru, 0, 2);
            Controls.Add(_layout);

            MinimumSize = new Size(520, 150);
            Size = new Size(1000, 210);
        }

        // ──────────────────────────────────────────────────────────────
        // Grid kurulumu (YGÖ8)
        // ──────────────────────────────────────────────────────────────

        private void InitializeGrid()
        {
            DgvHelper.ApplyDefaultStyle(dgvPulseSweepEditoru);

            dgvPulseSweepEditoru.Columns.AddRange(
                DgvHelper.TextColumn("colFStart",  "FStart (Hz)",      92),
                DgvHelper.TextColumn("colFStop",   "FStop (Hz)",       90),
                DgvHelper.TextColumn("colFStep",   "FStep (Hz)",       80),
                DgvHelper.TextColumn("colAmp",     "Amplitude (Vp)",  100),
                DgvHelper.TextColumn("colSRate",   "Sampling Rate",    95),
                DgvHelper.TextColumn("colPW",      "Pulse Width (ms)", 105),
                DgvHelper.TextColumn("colPRI",     "PRI (ms)",          70),
                DgvHelper.TextColumn("colPencere", "Pencere (%)",       80),
                DgvHelper.WindowTypesColumn("colFonk", "Fonksiyon",    100),
                DgvHelper.TextColumn("colState", "Durum",               82, true),
                DgvHelper.ButtonColumn("colUret",   "Üret",             58),
                DgvHelper.ButtonColumn("colEkle",   "Ekle",             58),
                DgvHelper.ButtonColumn("colKaldir", "Kaldır",           66)
            );

            dgvPulseSweepEditoru.Columns[C_STATE].DefaultCellStyle.Alignment =
                DataGridViewContentAlignment.MiddleCenter;
            dgvPulseSweepEditoru.Columns[C_STATE].DefaultCellStyle.Font =
                new Font("Segoe UI", 8.25f, FontStyle.Bold);

            dgvPulseSweepEditoru.CellContentClick += OnCellContentClick;
            dgvPulseSweepEditoru.CellValueChanged += OnCellValueChanged;
            dgvPulseSweepEditoru.CellValidating += OnCellValidating;
            dgvPulseSweepEditoru.SelectionChanged += OnGridSelectionChanged;
            dgvPulseSweepEditoru.DataError += (s, e) => { e.ThrowException = false; };
            dgvPulseSweepEditoru.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgvPulseSweepEditoru.IsCurrentCellDirty)
                    dgvPulseSweepEditoru.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
        }

        // ──────────────────────────────────────────────────────────────
        // Hücre tıklama – Üret / Ekle / Kaldır (YGÖ10-14)
        // ──────────────────────────────────────────────────────────────

        private void OnGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents) return;
            var row = dgvPulseSweepEditoru.CurrentRow;
            var entry = row == null ? null : row.Tag as SweepRowEntry;
            Guid? newId = entry == null ? (Guid?)null : entry.Segment.Id;
            if (_selectedSweepId == newId) return;
            _selectedSweepId = newId;
            UpdateSelectionStatus();
            RaiseSweepSelectionChanged();
        }

        private void RaiseSweepSelectionChanged()
        {
            int index = SelectedSweepRowIndex;
            SweepRowEntry entry = index >= 0 ? _rows[index] : null;

            if (_pulseSegmentEditor != null)
            {
                if (entry != null)
                    _pulseSegmentEditor.SelectSweep(entry.Segment.Id, index + 1);
                else
                    _pulseSegmentEditor.ClearSweepSelection();
            }

            SelectedSweepChanged?.Invoke(this, new SweepSelectionChangedEventArgs(
                index, entry?.Segment, entry != null && entry.IsGenerated));
        }

        private void ApplySweepSelectionToGrid(int preferredCurrentColumnIndex = -1)
        {
            if (dgvPulseSweepEditoru == null) return;
            _suppressSelectionEvents = true;
            try
            {
                // CurrentCell=null edit/validation devam ederken InvalidOperationException üretebilir.
                // Seçim yalnız grid güvenli durumdaysa değiştirilir; görsel vurgu her durumda uygulanır.
                bool canMoveCurrentCell = !dgvPulseSweepEditoru.IsCurrentCellInEditMode && !dgvPulseSweepEditoru.IsCurrentCellDirty;
                if (canMoveCurrentCell)
                    dgvPulseSweepEditoru.ClearSelection();

                DataGridViewRow selectedRow = null;
                foreach (DataGridViewRow row in dgvPulseSweepEditoru.Rows)
                {
                    var entry = row.Tag as SweepRowEntry;
                    bool selected = entry != null && _selectedSweepId.HasValue &&
                        entry.Segment.Id == _selectedSweepId.Value;
                    row.DefaultCellStyle.BackColor = selected
                        ? Color.FromArgb(241, 248, 255)
                        : Color.Empty;
                    if (selected) selectedRow = row;
                }

                if (selectedRow != null && canMoveCurrentCell)
                {
                    selectedRow.Selected = true;
                    int targetColumn = preferredCurrentColumnIndex >= 0 &&
                        preferredCurrentColumnIndex < dgvPulseSweepEditoru.Columns.Count
                        ? preferredCurrentColumnIndex
                        : C_STATE;
                    dgvPulseSweepEditoru.CurrentCell = selectedRow.Cells[targetColumn];
                }
            }
            finally
            {
                _suppressSelectionEvents = false;
            }
            UpdateSelectionStatus();
        }

        private void UpdateSelectionStatus()
        {
            if (_selectionLabel == null) return;
            int index = SelectedSweepRowIndex;
            if (index < 0)
            {
                _selectionLabel.Text = "SELECTED  •  None";
                return;
            }

            var seg = _rows[index].Segment;
            _selectionLabel.Text = string.Format(
                "BAND {0}  •  {1:N0}–{2:N0} Hz  •  step {3:N0} Hz  •  PW {4:G4} ms  •  PRI {5:G4} ms",
                index + 1, seg.FStartHz, seg.FStopHz, seg.FStepHz, seg.PulseWidthMs, seg.PRIms);
        }

        private void OnCellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int rowIndex = e.RowIndex;
            int columnIndex = e.ColumnIndex;

            // DataGridView kendi click/commit döngüsünü tamamladıktan sonra satır yapısını değiştir.
            // Böylece Ekle/Kaldır sırasında CurrentCell commit/quit hatası oluşmaz.
            QueueGridAction(() =>
            {
                switch (columnIndex)
                {
                    case C_URET:   HandleUret(rowIndex);   break;
                    case C_EKLE:   HandleEkle(rowIndex);   break;
                    case C_KALDIR: HandleKaldir(rowIndex); break;
                }
            });
        }

        private void QueueGridAction(Action action)
        {
            if (action == null || IsDisposed || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || dgvPulseSweepEditoru == null) return;

                if (dgvPulseSweepEditoru.IsCurrentCellInEditMode &&
                    !dgvPulseSweepEditoru.EndEdit())
                    return;

                action();
            }));
        }

        // ── Üret (YGÖ10) ─────────────────────────────────────────────
        private void HandleUret(int rowIndex)
        {
            if (_pulseSegmentEditor == null)
            {
                MessageBox.Show(
                    "PulseSegmentEditor özelliği atanmamış.",
                    "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SyncGridToModel();

            var entry = _rows[rowIndex];

            var rowValidation = _validation.ValidateSweep(entry.Segment, _commonSampleRate);
            if (!rowValidation.IsValid)
            {
                ValidateAndRender();
                string details = string.Join(Environment.NewLine,
                    rowValidation.Issues.Where(i => i.Severity == ValidationSeverity.Error)
                        .Take(4).Select(i => "• " + i.Message));
                MessageBox.Show(details, "Sweep doğrulama hatası",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                RaiseAction(string.Format("Satır {0} üretilemedi: doğrulama hatası.", rowIndex + 1));
                return;
            }

            if (entry.IsGenerated)
            {
                _pulseSegmentEditor.RemovePulseGroup(entry.Segment.Id);
                entry.IsGenerated = false;
            }

            IReadOnlyList<PulseSegment> segments;
            IReadOnlyList<double[]>     sampleArrays;
            try
            {
                segments     = _generator.GenerateSegments(entry.Segment, bandNo: rowIndex + 1);
                sampleArrays = BuildSampleArrays(segments);
            }
            catch (ArgumentException ex)
            {
                var msg = $"Parametre hatası (satır {rowIndex + 1}): {ex.Message}";

                // ── Event ──────────────────────────────────────────────
                ErrorOccurred?.Invoke(this,
                    new PulseErrorEventArgs(msg, ex, null, nameof(PulseSweepEditorControl)));

                // ── Injection ──────────────────────────────────────────
                _logger.Error(msg, ex, entry.Segment, nameof(PulseSweepEditorControl));
                _alarmSink.Raise(new PulseAlarm
                {
                    Severity  = PulseAlarmSeverity.Error,
                    Message   = msg,
                    Source    = nameof(PulseSweepEditorControl),
                    Exception = ex
                });

                MessageBox.Show(ex.Message, "Parametre Hatası",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                _pulseSegmentEditor.AddPulseGroup(segments, sweepRowIndex: rowIndex);
                var pulseValidation = _pulseSegmentEditor.ValidateAll();
                if (!pulseValidation.IsValid)
                {
                    _pulseSegmentEditor.RemovePulseGroup(entry.Segment.Id);
                    throw new InvalidOperationException(string.Format(
                        "Üretilen pulse grubunda {0} doğrulama hatası bulundu.", pulseValidation.ErrorCount));
                }
                entry.IsGenerated = true;
                entry.IsDirty = false;
            }
            catch (Exception ex)
            {
                var msg = $"Pulse grubu eklenemedi (satır {rowIndex + 1}): {ex.Message}";
                ErrorOccurred?.Invoke(this,
                    new PulseErrorEventArgs(msg, ex, null, nameof(PulseSweepEditorControl)));
                _logger.Error(msg, ex, entry.Segment, nameof(PulseSweepEditorControl));
                _alarmSink.Raise(new PulseAlarm
                {
                    Severity = PulseAlarmSeverity.Error,
                    Message = msg,
                    Source = nameof(PulseSweepEditorControl),
                    Exception = ex
                });
                MessageBox.Show(ex.Message, "SampleRate / Pulse Doğrulama",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var args = new PulseGroupGeneratedEventArgs(rowIndex, segments, sampleArrays);

            // ── Event ──────────────────────────────────────────────────
            PulseGroupGenerated?.Invoke(this, args);

            var status = $"Üret → Band {rowIndex + 1}: {segments.Count} pulse üretildi " +
                         $"({entry.Segment.FStartHz:N0}–{entry.Segment.FStopHz:N0} Hz)";
            _logger.Info(status, nameof(PulseSweepEditorControl));
            RaiseAction(status);
            _selectedSweepId = entry.Segment.Id;
            UpdateSweepStatus();
            ValidateAndRender();
            ApplySweepSelectionToGrid();
            RaiseSweepSelectionChanged();
        }

        /// <summary>Segment listesi için sinyal dizilerini üretir.</summary>
        private IReadOnlyList<double[]> BuildSampleArrays(IReadOnlyList<PulseSegment> segs)
        {
            var list = new List<double[]>(segs.Count);
            foreach (var seg in segs)
                list.Add(_generator.BuildSignalSamples(seg));
            return list.AsReadOnly();
        }

        // ── Ekle (YGÖ13) ─────────────────────────────────────────────
        private void HandleEkle(int rowIndex)
        {
            SyncGridToModel(); // kullanıcının mevcut düzenlemelerini kaybet

            int insertAt = rowIndex + 1;
            var newEntry = new SweepRowEntry
            {
                Segment     = CreateDefaultSegment(),
                IsGenerated = false
            };

            _rows.Insert(insertAt, newEntry);
            _pulseSegmentEditor?.ShiftBandNumbers(insertAt + 1);

            // Yeni eklenen satır aktif seçim olsun; grid yeniden oluşturulduğunda
            // seçim ilk hücreye/ilk satıra sıçramasın.
            _selectedSweepId = newEntry.Segment.Id;

            RebuildGrid();
            RaiseAction($"Ekle → Satır {insertAt + 1} eklendi (Band {insertAt + 1}).");
        }

        // ── Kaldır (YGÖ11, 12, 14) ───────────────────────────────────
        private void HandleKaldir(int rowIndex)
        {
            SyncGridToModel(); // kaldırmadan önce diğer satırları koru

            var entry = _rows[rowIndex];
            bool removedWasSelected = _selectedSweepId.HasValue &&
                _selectedSweepId.Value == entry.Segment.Id;

            // Silinen satır aktifse, silme sonrası mümkünse aynı index'teki
            // (yani alttan yukarı kayan) satıra; son satır silindiyse bir üst satıra geç.
            Guid? nextSelection = _selectedSweepId;
            if (removedWasSelected && _rows.Count > 1)
            {
                int neighborIndex = rowIndex < _rows.Count - 1 ? rowIndex + 1 : rowIndex - 1;
                nextSelection = _rows[neighborIndex].Segment.Id;
            }

            if (entry.IsGenerated)
                _pulseSegmentEditor?.RemovePulseGroup(entry.Segment.Id);

            _rows.RemoveAt(rowIndex);

            if (_rows.Count == 0)
            {
                var replacement = new SweepRowEntry { Segment = CreateDefaultSegment() };
                _rows.Add(replacement);
                nextSelection = replacement.Segment.Id;
            }

            if (removedWasSelected)
                _selectedSweepId = nextSelection;

            RebuildGrid();
            RaiseAction($"Kaldır → Satır {rowIndex + 1} ve ilişkili pulse grubu silindi.");
        }

        // ──────────────────────────────────────────────────────────────
        // Grid yeniden oluşturma
        // ──────────────────────────────────────────────────────────────

        private void RebuildGrid()
        {
            int previousHorizontalOffset = dgvPulseSweepEditoru.HorizontalScrollingOffset;
            int previousCurrentColumnIndex = dgvPulseSweepEditoru.CurrentCell == null
                ? -1
                : dgvPulseSweepEditoru.CurrentCell.ColumnIndex;

            _suppressSelectionEvents = true;
            dgvPulseSweepEditoru.CellContentClick -= OnCellContentClick;
            dgvPulseSweepEditoru.CellValueChanged -= OnCellValueChanged;

            // Rows.Clear/Add sırasında DataGridView ilk hücreyi CurrentCell yapabilir.
            // Yeniden kurma boyunca edit'i programatik olarak kapatıyoruz.
            var previousEditMode = dgvPulseSweepEditoru.EditMode;
            dgvPulseSweepEditoru.EditMode = DataGridViewEditMode.EditProgrammatically;
            try
            {
                dgvPulseSweepEditoru.Rows.Clear();

                foreach (var entry in _rows)
                {
                    int idx = dgvPulseSweepEditoru.Rows.Add();
                    var row = dgvPulseSweepEditoru.Rows[idx];
                    row.Tag = entry;
                    PopulateRow(row, entry.Segment);
                }
            }
            finally
            {
                dgvPulseSweepEditoru.EditMode = previousEditMode;
            }

            dgvPulseSweepEditoru.CellContentClick += OnCellContentClick;
            dgvPulseSweepEditoru.CellValueChanged += OnCellValueChanged;
            if (_statusLabel != null)
            {
                int generated = _rows.Count(r => r.IsGenerated);
                int dirty = _rows.Count(r => r.IsGenerated && r.IsDirty);
                _statusLabel.Text = string.Format(
                    "SWEEP PLAN  •  {0} rows  •  {1} generated  •  {2} changed  •  FS {3:N0} Sa/s",
                    _rows.Count, generated, dirty, _commonSampleRate);
            }

            if (!_selectedSweepId.HasValue || !_rows.Any(r => r.Segment.Id == _selectedSweepId.Value))
                _selectedSweepId = _rows.Count > 0 ? (Guid?)_rows[0].Segment.Id : null;

            _suppressSelectionEvents = false;
            ValidateAndRender();
            ApplySweepSelectionToGrid(previousCurrentColumnIndex);
            RestoreHorizontalScrollDeferred(previousHorizontalOffset);
            RaiseSweepSelectionChanged();
        }

        private void RestoreHorizontalScrollDeferred(int horizontalOffset)
        {
            if (horizontalOffset <= 0 || dgvPulseSweepEditoru == null) return;
            if (IsDisposed || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || dgvPulseSweepEditoru == null ||
                    !dgvPulseSweepEditoru.IsHandleCreated) return;

                try
                {
                    dgvPulseSweepEditoru.HorizontalScrollingOffset =
                        Math.Max(0, horizontalOffset);
                }
                catch (ArgumentOutOfRangeException)
                {
                    // Kolon yapısı değiştiyse eski offset artık geçerli olmayabilir.
                }
            }));
        }

        private void PopulateRow(DataGridViewRow row, PulseSweepSegment seg)
        {
            row.Cells[C_FSTART].Value  = seg.FStartHz.ToString("G");
            row.Cells[C_FSTOP].Value   = seg.FStopHz.ToString("G");
            row.Cells[C_FSTEP].Value   = seg.FStepHz.ToString("G");
            row.Cells[C_AMP].Value     = seg.PulseAmplitudeVp.ToString("G");
            row.Cells[C_SRATE].Value   = seg.SamplingRate.ToString("G");
            row.Cells[C_PW].Value      = seg.PulseWidthMs.ToString("G");
            row.Cells[C_PRI].Value     = seg.PRIms.ToString("G");
            row.Cells[C_PENCERE].Value = seg.PencereYuzde.ToString("G");
            DgvHelper.SetWindowType(row, C_FONK, seg.Fonksiyon);
            row.Cells[C_STATE].Value = "VALID";
        }

        private void ReadRowIntoSegment(DataGridViewRow row, PulseSweepSegment seg)
        {
            seg.FStartHz        = DgvHelper.GetDouble(row, C_FSTART, seg.FStartHz);
            seg.FStopHz         = DgvHelper.GetDouble(row, C_FSTOP,  seg.FStopHz);
            seg.FStepHz         = DgvHelper.GetDouble(row, C_FSTEP,  seg.FStepHz);
            seg.PulseAmplitudeVp= DgvHelper.GetDouble(row, C_AMP,    seg.PulseAmplitudeVp);
            seg.SamplingRate    = _commonSampleRate;
            seg.PulseWidthMs    = DgvHelper.GetDouble(row, C_PW,     seg.PulseWidthMs);
            seg.PRIms           = DgvHelper.GetDouble(row, C_PRI,    seg.PRIms);
            seg.PencereYuzde    = DgvHelper.GetDouble(row, C_PENCERE,seg.PencereYuzde);
            seg.Fonksiyon       = DgvHelper.GetWindowType(row, C_FONK);
        }

        private void OnCellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int[] numericColumns = { C_FSTART, C_FSTOP, C_FSTEP, C_AMP, C_SRATE, C_PW, C_PRI, C_PENCERE };
            if (!numericColumns.Contains(e.ColumnIndex)) return;

            double value;
            string text = Convert.ToString(e.FormattedValue);
            if (!double.TryParse(text, out value) || double.IsNaN(value) || double.IsInfinity(value))
            {
                e.Cancel = true;
                dgvPulseSweepEditoru.Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText =
                    "Geçerli bir sayısal değer giriniz.";
            }
            else
            {
                dgvPulseSweepEditoru.Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText = string.Empty;
            }
        }

        private void OnCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgvPulseSweepEditoru.Rows.Count) return;
            if (e.ColumnIndex == C_URET || e.ColumnIndex == C_EKLE || e.ColumnIndex == C_KALDIR || e.ColumnIndex == C_STATE) return;

            var row = dgvPulseSweepEditoru.Rows[e.RowIndex];
            var entry = row.Tag as SweepRowEntry;
            if (entry == null) return;

            if (e.ColumnIndex == C_SRATE)
            {
                double requested = DgvHelper.GetDouble(row, C_SRATE, _commonSampleRate);
                if (requested <= 0.0 || double.IsNaN(requested) || double.IsInfinity(requested))
                {
                    row.Cells[C_SRATE].ErrorText = "SampleRate sıfırdan büyük ve sonlu olmalıdır.";
                    row.Cells[C_SRATE].Value = _commonSampleRate.ToString("G");
                    return;
                }
                ApplyCommonSampleRate(requested);
                return;
            }

            ReadRowIntoSegment(row, entry.Segment);
            if (entry.IsGenerated) entry.IsDirty = true;
            ValidateAndRender();
            UpdateSweepStatus();
            if (_selectedSweepId.HasValue && entry.Segment.Id == _selectedSweepId.Value)
            {
                UpdateSelectionStatus();
                RaiseSweepSelectionChanged();
            }
        }

        // ──────────────────────────────────────────────────────────────
        // Dış bildirim eventi (MainForm / status bar için)
        // ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Üret/Ekle/Kaldır gibi kullanıcı aksiyonlarından sonra tetiklenir.
        /// MainForm bunu status bar güncellemesi için dinler.
        /// </summary>
        [Browsable(false)]
        public event Action<string> OnActionPerformed;

        private void RaiseAction(string msg) => OnActionPerformed?.Invoke(msg);

        // ──────────────────────────────────────────────────────────────
        // Kaydet / Yükle – Dahili toolbar butonları (YGÖ15)
        // ──────────────────────────────────────────────────────────────

        private void OnSaveClick() => SaveToJsonExternal();
        private void OnLoadClick() => LoadFromJsonExternal();

        // ──────────────────────────────────────────────────────────────
        // Kaydet / Yükle – Menüden de çağrılabilen public API (YGÖ15)
        // ──────────────────────────────────────────────────────────────

        public void SaveToJsonExternal()
        {
            using (var dlg = new SaveFileDialog
            {
                Title      = "Pulse Sweep Tanımlarını Kaydet",
                Filter     = "JSON Dosyası (*.json)|*.json",
                DefaultExt = "json"
            })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                TryAction(() =>
                {
                    var validation = ValidateAll();
                    if (!validation.IsValid)
                        throw new InvalidOperationException(string.Format(
                            "Geçersiz sweep planı kaydedilemez: {0} hata bulunuyor.", validation.ErrorCount));
                    _repository.Save(dlg.FileName, _rows.Select(r => r.Segment));
                    RaiseAction($"Sweep tanımları kaydedildi → {dlg.FileName}");
                });
            }
        }

        public void LoadFromJsonExternal()
        {
            using (var dlg = new OpenFileDialog
            {
                Title  = "Pulse Sweep Tanımlarını Yükle",
                Filter = "JSON Dosyası (*.json)|*.json"
            })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;

                TryAction(() =>
                {
                    var loaded = _repository.Load(dlg.FileName);
                    ValidateUniformSampleRate(loaded);
                    if (loaded.Count > 0)
                        _commonSampleRate = loaded[0].SamplingRate;
                    _rows.Clear();
                    foreach (var seg in loaded)
                        _rows.Add(new SweepRowEntry { Segment = seg, IsGenerated = false });

                    if (_rows.Count == 0)
                        _rows.Add(new SweepRowEntry { Segment = CreateDefaultSegment() });

                    if (_pulseSegmentEditor != null)
                        _pulseSegmentEditor.SampleRate = _commonSampleRate;
                    RebuildGrid();
                    RaiseAction($"Sweep tanımları yüklendi → {dlg.FileName}  ({_rows.Count} satır)");
                });
            }
        }

        // ──────────────────────────────────────────────────────────────
        // Senkronizasyon – Grid → Model
        // ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Tüm DGV satırlarını modele geri yazar.
        /// RebuildGrid öncesinde çağrılarak kullanıcının düzenlemeleri
        /// korunur (Ekle/Kaldır/Üret aksiyonlarında veri kaybı önlenir).
        /// </summary>
        private void SyncGridToModel()
        {
            // Önce aktif hücredeki düzenlemeyi commitle
            dgvPulseSweepEditoru.CommitEdit(DataGridViewDataErrorContexts.Commit);
            dgvPulseSweepEditoru.EndEdit();

            for (int i = 0; i < dgvPulseSweepEditoru.Rows.Count && i < _rows.Count; i++)
                ReadRowIntoSegment(dgvPulseSweepEditoru.Rows[i], _rows[i].Segment);
        }

        // ──────────────────────────────────────────────────────────────
        // Yardımcılar
        // ──────────────────────────────────────────────────────────────

        private void AddDefaultRow()
        {
            _rows.Add(new SweepRowEntry { Segment = CreateDefaultSegment() });
            RebuildGrid();
        }

        private PulseSweepSegment CreateDefaultSegment()
        {
            return new PulseSweepSegment
            {
                FStartHz        = 1000.0,
                FStopHz         = 1200.0,
                FStepHz         = 50.0,
                PulseAmplitudeVp= 1.0,
                SamplingRate    = _commonSampleRate,
                PulseWidthMs    = 1.0,
                PRIms           = 10.0,
                Fonksiyon       = WindowTypes.SlewRamp,
                PencereYuzde    = 0.1
            };
        }

        private void ApplyCommonSampleRate(double sampleRate)
        {
            if (sampleRate <= 0.0 || double.IsNaN(sampleRate) || double.IsInfinity(sampleRate))
                throw new ArgumentOutOfRangeException(nameof(sampleRate),
                    "SampleRate sıfırdan büyük ve sonlu olmalıdır.");

            _commonSampleRate = sampleRate;
            foreach (var row in _rows)
                row.Segment.SamplingRate = sampleRate;

            if (_pulseSegmentEditor != null)
                _pulseSegmentEditor.SampleRate = sampleRate;

            RebuildGrid();
            RaiseAction(string.Format("Ortak SampleRate {0:N0} Sa/s olarak uygulandı.", sampleRate));
        }

        private static void ValidateUniformSampleRate(IReadOnlyList<PulseSweepSegment> segments)
        {
            if (segments == null || segments.Count == 0) return;
            double expected = segments[0].SamplingRate;
            if (expected <= 0.0 || double.IsNaN(expected) || double.IsInfinity(expected))
                throw new InvalidOperationException("SampleRate sıfırdan büyük ve sonlu olmalıdır.");

            for (int i = 1; i < segments.Count; i++)
            {
                double actual = segments[i].SamplingRate;
                double scale = Math.Max(1.0, Math.Max(Math.Abs(expected), Math.Abs(actual)));
                if (Math.Abs(expected - actual) > scale * 1e-9)
                    throw new InvalidOperationException(
                        "Yüklenen sweep dosyasındaki tüm satırlar aynı SampleRate değerini kullanmalıdır.");
            }
        }

        private static Label CreateStatusChip(string text)
        {
            return new Label
            {
                AutoSize = true,
                Text = text,
                BackColor = Color.White,
                ForeColor = Color.FromArgb(62, 73, 89),
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8, 5, 8, 5),
                Margin = new Padding(0, 0, 6, 0)
            };
        }

        private void UpdateSweepStatus()
        {
            if (_statusLabel == null) return;
            int generated = _rows.Count(r => r.IsGenerated);
            int dirty = _rows.Count(r => r.IsGenerated && r.IsDirty);
            _statusLabel.Text = string.Format(
                "SWEEP PLAN  •  {0} rows  •  {1} generated  •  {2} changed  •  FS {3:N0} Sa/s",
                _rows.Count, generated, dirty, _commonSampleRate);
        }

        private void ValidateAndRender()
        {
            var issues = _validation.ValidateSweeps(_rows.Select(r => r.Segment), _commonSampleRate).Issues.ToList();
            foreach (var entry in _rows.Where(r => r.IsGenerated && r.IsDirty))
            {
                issues.Add(new ValidationIssue(entry.Segment.Id, null, ValidationSeverity.Warning,
                    "GENERATED_OUTDATED", "Sweep parametreleri üretimden sonra değişti; pulse grubu yeniden üretilmelidir."));
            }
            _validationResult = new ValidationResult(issues);

            foreach (DataGridViewRow row in dgvPulseSweepEditoru.Rows)
            {
                var entry = row.Tag as SweepRowEntry;
                if (entry == null) continue;
                ApplyValidationToSweepRow(row, _validationResult.ForItem(entry.Segment.Id));
            }

            UpdateValidationStatus();
            ValidationChanged?.Invoke(this, new ValidationChangedEventArgs(_validationResult));
        }

        private void ApplyValidationToSweepRow(DataGridViewRow row, IReadOnlyList<ValidationIssue> issues)
        {
            for (int i = 0; i < row.Cells.Count; i++)
            {
                row.Cells[i].ErrorText = string.Empty;
                row.Cells[i].ToolTipText = string.Empty;
                row.Cells[i].Style.BackColor = Color.Empty;
                row.Cells[i].Style.ForeColor = Color.Empty;
            }

            var map = new Dictionary<string, int>
            {
                { nameof(PulseSweepSegment.FStartHz), C_FSTART },
                { nameof(PulseSweepSegment.FStopHz), C_FSTOP },
                { nameof(PulseSweepSegment.FStepHz), C_FSTEP },
                { nameof(PulseSweepSegment.PulseAmplitudeVp), C_AMP },
                { nameof(PulseSweepSegment.SamplingRate), C_SRATE },
                { nameof(PulseSweepSegment.PulseWidthMs), C_PW },
                { nameof(PulseSweepSegment.PRIms), C_PRI },
                { nameof(PulseSweepSegment.PencereYuzde), C_PENCERE }
            };

            ValidationSeverity severity = ValidationSeverity.Valid;
            foreach (var issue in issues)
            {
                if ((int)issue.Severity > (int)severity) severity = issue.Severity;
                int col;
                if (!string.IsNullOrEmpty(issue.PropertyName) && map.TryGetValue(issue.PropertyName, out col))
                {
                    var cell = row.Cells[col];
                    cell.ErrorText = issue.Message;
                    cell.ToolTipText = issue.Message;
                    cell.Style.BackColor = issue.Severity == ValidationSeverity.Error
                        ? Color.FromArgb(255, 236, 236)
                        : Color.FromArgb(255, 248, 224);
                    cell.Style.ForeColor = Color.FromArgb(70, 45, 45);
                }
            }

            var stateCell = row.Cells[C_STATE];
            stateCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            if (severity == ValidationSeverity.Error)
            {
                stateCell.Value = "ERROR";
                stateCell.Style.BackColor = Color.FromArgb(255, 230, 230);
                stateCell.Style.ForeColor = Color.FromArgb(155, 32, 32);
            }
            else if (severity == ValidationSeverity.Warning)
            {
                stateCell.Value = "WARNING";
                stateCell.Style.BackColor = Color.FromArgb(255, 246, 214);
                stateCell.Style.ForeColor = Color.FromArgb(134, 87, 0);
                stateCell.ToolTipText = string.Join(Environment.NewLine, issues.Select(i => i.Message));
            }
            else
            {
                stateCell.Value = "VALID";
                stateCell.Style.BackColor = Color.FromArgb(232, 247, 238);
                stateCell.Style.ForeColor = Color.FromArgb(32, 111, 63);
            }
        }

        private void UpdateValidationStatus()
        {
            if (_validationLabel == null) return;
            if (_validationResult.Severity == ValidationSeverity.Error)
            {
                _validationLabel.Text = string.Format("ERROR  •  {0} errors  •  {1} warnings",
                    _validationResult.ErrorCount, _validationResult.WarningCount);
                _validationLabel.BackColor = Color.FromArgb(255, 230, 230);
                _validationLabel.ForeColor = Color.FromArgb(155, 32, 32);
            }
            else if (_validationResult.Severity == ValidationSeverity.Warning)
            {
                _validationLabel.Text = string.Format("WARNING  •  {0} warnings", _validationResult.WarningCount);
                _validationLabel.BackColor = Color.FromArgb(255, 246, 214);
                _validationLabel.ForeColor = Color.FromArgb(134, 87, 0);
            }
            else
            {
                _validationLabel.Text = "VALID  •  Ready";
                _validationLabel.BackColor = Color.FromArgb(232, 247, 238);
                _validationLabel.ForeColor = Color.FromArgb(32, 111, 63);
            }
        }

        private void TryAction(Action action)
        {
            try   { action(); }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
