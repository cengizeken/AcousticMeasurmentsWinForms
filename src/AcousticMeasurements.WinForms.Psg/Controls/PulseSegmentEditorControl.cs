// ─────────────────────────────────────────────────────────────────────────────
// PSG WinForms FORK (C seçeneği, 2026-12-05). Kaynak: C:\Repos …\PulseSignalGenerator\src\WinForms\Controls\\PulseSegmentEditorControl.cs
// Kopyalanan sürüm: 2026-10-20 19:20 UTC · SHA-256 22ac88d7dff844f2…  (tam liste: docs/PSG-Fork.md)
// Bu dosya artık BU REPODA geliştirilir; C:\Repos'taki PSG değişiklikleri kendiliğinden gelmez.
// Fork sonrası değişiklikler "[AM]" ile işaretlidir.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AcousticMeasurements.Contracts;
using PulseSignalGenerator.App.Services;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Interfaces;
using PulseSignalGenerator.Domain.Models;
using PulseSignalGenerator.Infrastructure.Integration;
using PulseSignalGenerator.Infrastructure.Repositories;
using AcousticMeasurements.WinForms.Psg.Helpers;
using AcousticMeasurements.WinForms.Psg.Services;
using ScottPlot.WinForms;

namespace AcousticMeasurements.WinForms.Psg.Controls
{
    /// <summary>
    /// Pulse segment listesini düzenler, kalibrasyon kazançlarını uygular ve
    /// pulse dizisini ScottPlot üzerinde gösterir.
    /// </summary>
    [ToolboxItem(true)]
    [Description("Pulse Segment Editörü – kalibrasyon, düzenleme ve plot özellikleri içerir.")]
    public class PulseSegmentEditorControl : UserControl
    {
        private const int C_BAND = 0;
        private const int C_FREQ = 1;
        private const int C_AMP = 2;
        private const int C_CALCTX = 3;
        private const int C_SRATE = 4;
        private const int C_PW = 5;
        private const int C_PRI = 6;
        private const int C_PAGAIN = 7;
        private const int C_FILTGAIN = 8;
        private const int C_PENCERE = 9;
        private const int C_FONK = 10;
        private const int C_STATE = 11;
        private const int C_EKLE = 12;
        private const int C_KALDIR = 13;

        private DataGridView dgvPulseSegmentEditoru;
        private FormsPlot _formsPlot;
        private TableLayoutPanel _layout;
        private SplitContainer _contentSplitter;
        private FlowLayoutPanel _statusPanel;
        private ToolStrip _toolStrip;
        private Control _plotHost;
        private Label _lblPaStatus;
        private Label _lblFilterStatus;
        private Label _lblSampleRateStatus;
        private Label _lblPulseCountStatus;
        private Label _lblValidationStatus;
        private Label _lblContextStatus;
        private Label _lblSelectedPulseStatus;
        private Label _lblPlotModeStatus;
        private Label _lblTxSourceStatus;
        private Label _lblPreviewSourceStatus;
        private ToolStripButton _btnFilterSelectedSweep;
        private ToolStripDropDownButton _btnViewMode;
        private ToolStripDropDownButton _btnTxSource;
        private ToolStripDropDownButton _btnPreviewSource;
        private ToolStripButton _btnSendTx;
        private ToolStripButton _btnZoomSelectedPulse;
        private ToolStripButton _btnZoomOnSelection;
        private ToolStripButton _btnAutoScale;

        // [AM] Fork: düğme grupları göster/gizle + Kılavuzlar düğmesi
        private ToolStripSplitButton _btnPa;
        private ToolStripSplitButton _btnFilter;
        private ToolStripSeparator _sepAfterGain;
        private ToolStripButton _btnGuides;
        private bool _showSendTxButton = true, _showGainCalibrationButtons = true, _showGuidesButton = true;
        private PulsePlotViewMode _plotViewMode = PulsePlotViewMode.TimeDomain;
        private TxAmplitudeSource _outputAmplitudeSource = TxAmplitudeSource.PulseAmplitude;
        private TxPreviewSource _previewSource = TxPreviewSource.Output;
        private bool _zoomOnPulseSelection = true;
        private bool _showPulseGuides;
        private bool _txSourceSelectionEnabled = true;
        private Orientation? _lastSplitterOrientation;
        private readonly bool _isDesignTime;

        private readonly IPulseGeneratorService _generator;
        private readonly ICalibrationService _calibration;
        private readonly IFilterGainProvider _filterGain;
        private readonly IPulseSegmentRepository _repository;
        private readonly GainProfileRepository _gainProfileRepository;
        private readonly PulseValidationService _validation;
        private IPulsePlotService _plotService;
        private ICalculatedTxProvider _calculatedTxProvider;
        private ISignalOutput _signalOutput = NullSignalOutput.Instance;
        private FrequencyGainProfile _paProfile;
        private FrequencyGainProfile _filterProfile;
        private ValidationResult _validationResult = ValidationResult.Empty;
        private double _commonSampleRate = 500000.0;
        private Guid? _selectedSweepId;
        private Guid? _selectedSegmentId;
        private int? _selectedBandNo;
        private bool _showSelectedSweepOnly;
        private bool _suppressSelectionEvents;

        private readonly List<SegmentEntry> _entries = new List<SegmentEntry>();

        private sealed class SegmentEntry
        {
            public PulseSegment Segment { get; set; }
            public object PlotItem { get; set; }
            // Geriye dönük uyumluluk: Samples her zaman Pulse Amp. waveform'udur.
            public double[] Samples { get; set; }
            public double[] CalculatedTxSamples { get; set; }
            public double StartTimeSec { get; set; }
        }

        public PulseSegmentEditorControl()
        {
            _isDesignTime = DetectDesignTime();

            _generator = new PulseGeneratorService(new WindowFunctionService());
            _calibration = new CalibrationService();
            _filterGain = new FilterGainProvider();
            _repository = new JsonPulseSegmentRepository();
            _gainProfileRepository = new GainProfileRepository();
            _validation = new PulseValidationService();
            _calculatedTxProvider = new DefaultCalculatedTxProvider();
            _paProfile = FrequencyGainProfile.Constant(40.0, "PA Default");
            _filterProfile = FrequencyGainProfile.Constant(20.0, "Filter/PreAmplifier Default");

            InitializeLayout();
            InitializeGrid();

            // ScottPlot tasarım zamanında oluşturulmaz. Visual Studio Designer'ın
            // üçüncü parti native/graphics bağımlılıklarını yüklemeye çalışması böylece engellenir.
            if (!_isDesignTime && _formsPlot != null)
            {
                _plotService = new PulsePlotService(_formsPlot);
                _plotService.PulseSelectionRequested += OnPlotPulseSelectionRequested;
                _plotService.SetAmplitudeSources(_outputAmplitudeSource, _previewSource);
                _plotService.SetPulseGuidesVisible(_showPulseGuides);
                _plotService.SetViewMode(_plotViewMode);
            }
        }


        private static bool DetectDesignTime()
        {
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
                return true;

            try
            {
                string processName = Process.GetCurrentProcess().ProcessName;
                return string.Equals(processName, "devenv", StringComparison.OrdinalIgnoreCase) ||
                       processName.IndexOf("DesignToolsServer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       processName.IndexOf("XDesProc", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }

        // ──────────────────────────────────────────────────────────────
        // Public API
        // ──────────────────────────────────────────────────────────────

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ICalculatedTxProvider CalculatedTxProvider
        {
            get => _calculatedTxProvider;
            set
            {
                _calculatedTxProvider = value ?? new DefaultCalculatedTxProvider();
                RefreshAllGainAndCalculatedValues();
            }
        }

        /// <summary>
        /// İlk sürümde editördeki tüm pulse'lar için ortak örnekleme hızıdır (Sa/s).
        /// Değer değiştirildiğinde mevcut bütün waveform'lar aynı Fs ile yeniden üretilir.
        /// </summary>
        [Category("Pulse Signal Generator")]
        [Description("Tüm pulse segmentleri için ortak örnekleme hızı (Sa/s).") ]
        [DefaultValue(500000.0)]
        public double SampleRate
        {
            get => _commonSampleRate;
            set => SetCommonSampleRate(value);
        }

        /// <summary>
        /// PulseSegmentEditor içinde seçili aktif PA response'unu döndürür.
        /// Response implementasyonları immutable olduğu için ölçüm başladıktan sonra
        /// kontrol başka bir profil seçse bile bu nesne değişmez ve Analyzer snapshot'ı olarak kullanılabilir.
        /// </summary>
        [Browsable(false)]
        public IGainResponse PowerAmplifierGainResponse => _calibration.ActiveResponse;

        /// <summary>Aktif Filter/PreAmplifier ortak gain response'u.</summary>
        [Browsable(false)]
        public IGainResponse FilterPreAmplifierGainResponse => _filterGain.ActiveResponse;
        /// <summary>
        /// TVR/RVS ölçümü başlarken kullanılmak üzere aktif PA response snapshot'ını verir.
        /// UnityGain, ConstantGain ve CalibrationTable modlarının tamamını kapsar.
        /// </summary>
        public IGainResponse CreatePowerAmplifierResponseSnapshot()
        {
            return _calibration.ActiveResponse;
        }

        /// <summary>
        /// TVR/RVS ölçümü başlarken kullanılmak üzere aktif Filter/PreAmplifier response snapshot'ını verir.
        /// </summary>
        public IGainResponse CreateFilterPreAmplifierResponseSnapshot()
        {
            return _filterGain.ActiveResponse;
        }
        [Browsable(false)]
        public ValidationResult ValidationResult => _validationResult;

        /// <summary>ScottPlot preview alanının aktif mühendislik görünümü.</summary>
        [Category("Pulse Signal Generator")]
        [Description("Preview görünümü: Time Domain, Frequency Plan, Pulse Envelope veya Tx Amplitude Profile.")]
        [DefaultValue(PulsePlotViewMode.TimeDomain)]
        public PulsePlotViewMode PlotViewMode
        {
            get => _plotViewMode;
            set => SetPlotViewMode(value);
        }

        /// <summary>
        /// Grid veya plot üzerinden pulse seçildiğinde otomatik olarak pulse'un PRI aralığına zoom yapar.
        /// </summary>
        [Category("Pulse Signal Generator")]
        [Description("Pulse seçimi değiştiğinde plot'u seçili pulse'a otomatik yakınlaştır.")]
        [DefaultValue(true)]
        public bool ZoomOnPulseSelection
        {
            get => _zoomOnPulseSelection;
            set
            {
                _zoomOnPulseSelection = value;
                if (_btnZoomOnSelection != null && _btnZoomOnSelection.Checked != value)
                    _btnZoomOnSelection.Checked = value;
            }
        }

        /// <summary>Plot üzerinde Start / PW End / PRI End kılavuzlarını gösterir.</summary>
        [Category("Pulse Signal Generator")]
        [Description("Seçili pulse için Start / PW End / PRI End dikey kılavuzlarını göster.")]
        [DefaultValue(false)]
        public bool ShowPulseGuides
        {
            get => _showPulseGuides;
            set
            {
                _showPulseGuides = value;
                _plotService?.SetPulseGuidesVisible(value);
                if (_btnGuides != null && _btnGuides.Checked != value) _btnGuides.Checked = value;   // [AM]
            }
        }

        // ══════════════════════════════════════════════════════════════
        // [AM] Fork: araç çubuğu düğmeleri (Available: gösterilmemiş kontrolde de doğru okunur)
        // ══════════════════════════════════════════════════════════════

        [Category("Pulse Signal Generator"), DefaultValue(true), Description("\"TX Gönder\" düğmesi.")]
        public bool ShowSendTxButton
        {
            get => _showSendTxButton;
            set { _showSendTxButton = value; ApplyToolbarAvailability(); }
        }

        [Category("Pulse Signal Generator"), DefaultValue(true), Description("\"PA Kalibrasyon\" ve \"Filter/PreAmplifier\" düğmeleri.")]
        public bool ShowGainCalibrationButtons
        {
            get => _showGainCalibrationButtons;
            set { _showGainCalibrationButtons = value; ApplyToolbarAvailability(); }
        }

        [Category("Pulse Signal Generator"), DefaultValue(true), Description("\"Kılavuzlar\" (Start / PW End / PRI End) aç-kapa düğmesi.")]
        public bool ShowGuidesButton
        {
            get => _showGuidesButton;
            set { _showGuidesButton = value; ApplyToolbarAvailability(); }
        }

        private void ApplyToolbarAvailability()
        {
            if (_btnSendTx == null) return;   // araç çubuğu henüz kurulmadı
            _btnSendTx.Available = _showSendTxButton;
            _btnPa.Available = _showGainCalibrationButtons;
            _btnFilter.Available = _showGainCalibrationButtons;
            _sepAfterGain.Available = _showGainCalibrationButtons;
            _btnGuides.Available = _showGuidesButton;
        }

        /// <summary>TX Source seçim kontrolünün kullanıcı tarafından değiştirilebilir olup olmadığını belirler.</summary>
        [Category("Pulse Signal Generator")]
        [Description("TVR gibi sabit kaynak isteyen uygulamalarda TX Source seçim dropdown'unu kilitler.")]
        [DefaultValue(true)]
        public bool TxSourceSelectionEnabled
        {
            get => _txSourceSelectionEnabled;
            set
            {
                _txSourceSelectionEnabled = value;
                if (_btnTxSource != null)
                    _btnTxSource.Enabled = value;
            }
        }

        /// <summary>Donanıma gönderilecek waveform'un genlik kaynağı.</summary>
        [Category("Pulse Signal Generator")]
        [Description("TX çıkışında Pulse Amp. veya Calculated Tx kullanılır.")]
        [DefaultValue(TxAmplitudeSource.PulseAmplitude)]
        public TxAmplitudeSource OutputAmplitudeSource
        {
            get => _outputAmplitudeSource;
            set => SetOutputAmplitudeSource(value);
        }

        /// <summary>ScottPlot preview alanında gösterilecek genlik kaynağı.</summary>
        [Category("Pulse Signal Generator")]
        [Description("Preview: Output, Pulse Amp., Calculated Tx veya Both.")]
        [DefaultValue(TxPreviewSource.Output)]
        public TxPreviewSource PreviewSource
        {
            get => _previewSource;
            set => SetPreviewSource(value);
        }

        /// <summary>DAQ / signal generator çıkışı. Varsayılan NullSignalOutput'tur.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ISignalOutput SignalOutput
        {
            get => _signalOutput;
            set => _signalOutput = value ?? NullSignalOutput.Instance;
        }

        /// <summary>Güncel pulse listesini doğrular ve UI durumunu yeniler.</summary>
        public ValidationResult ValidateAll()
        {
            ValidateAndRender();
            return _validationResult;
        }

        [Browsable(false)]
        public event EventHandler<ValidationChangedEventArgs> ValidationChanged;

        /// <summary>Grid'deki aktif pulse değiştiğinde tetiklenir.</summary>
        [Browsable(false)]
        public event EventHandler<PulseSelectionChangedEventArgs> SelectedPulseChanged;

        /// <summary>Şu anda seçili pulse; seçim yoksa null.</summary>
        [Browsable(false)]
        public PulseSegment SelectedPulse
        {
            get
            {
                if (!_selectedSegmentId.HasValue) return null;
                var entry = _entries.FirstOrDefault(e => e.Segment.Id == _selectedSegmentId.Value);
                return entry == null ? null : entry.Segment;
            }
        }

        /// <summary>Şu anda bağlam olarak seçili sweep kimliği; seçim yoksa null.</summary>
        [Browsable(false)]
        public Guid? SelectedSweepId => _selectedSweepId;

        /// <summary>Seçili sweep filtresi açıkken yalnız o sweep'e ait pulse'lar gösterilir.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowSelectedSweepOnly
        {
            get => _showSelectedSweepOnly;
            set
            {
                if (_showSelectedSweepOnly == value) return;
                _showSelectedSweepOnly = value;
                if (_btnFilterSelectedSweep != null && _btnFilterSelectedSweep.Checked != value)
                    _btnFilterSelectedSweep.Checked = value;
                ApplySelectionView();
            }
        }

        /// <summary>
        /// Sweep Editor tarafından çağrılır. İlgili sweep'e ait pulse'ları vurgular;
        /// ShowSelectedSweepOnly açıksa diğer sweep'leri gizler.
        /// </summary>
        public void SelectSweep(Guid sourceSweepId, int bandNo)
        {
            _selectedSweepId = sourceSweepId;
            _selectedBandNo = bandNo;

            bool currentBelongsToSweep = _selectedSegmentId.HasValue &&
                _entries.Any(e => e.Segment.Id == _selectedSegmentId.Value &&
                                  e.Segment.SourceSweepId == sourceSweepId);
            if (!currentBelongsToSweep)
            {
                var first = _entries.FirstOrDefault(e => e.Segment.SourceSweepId == sourceSweepId);
                _selectedSegmentId = first == null ? (Guid?)null : first.Segment.Id;
            }

            ApplySelectionView();
            RaiseSelectedPulseChanged();
        }

        public void ClearSweepSelection()
        {
            _selectedSweepId = null;
            _selectedBandNo = null;
            if (_showSelectedSweepOnly)
                ShowSelectedSweepOnly = false;
            ApplySelectionView();
        }

        /// <summary>Belirtilen pulse'u grid ve plot üzerinde aktif seçim yapar.</summary>
        public bool SelectPulse(Guid segmentId)
        {
            if (!_entries.Any(e => e.Segment.Id == segmentId)) return false;
            _selectedSegmentId = segmentId;
            ApplySelectionView();
            RaiseSelectedPulseChanged();
            return true;
        }

        /// <summary>Güncel pulse segmentlerinin salt-okunur görünümü.</summary>
        [Browsable(false)]
        public IReadOnlyList<PulseSegment> Segments =>
            _entries.Select(e => e.Segment).ToList().AsReadOnly();

        /// <summary>
        /// Geriye dönük uyumluluk için Pulse Amp. (Vp) waveform'larını döndürür.
        /// Donanıma gidecek seçili waveform için OutputWaveforms kullanın.
        /// </summary>
        [Browsable(false)]
        public IReadOnlyList<PulseWaveform> Waveforms =>
            BuildWaveformList(TxAmplitudeSource.PulseAmplitude);

        /// <summary>Aktif OutputAmplitudeSource'a göre donanıma gönderilecek waveform'lar.</summary>
        [Browsable(false)]
        public IReadOnlyList<PulseWaveform> OutputWaveforms =>
            BuildWaveformList(_outputAmplitudeSource);

        /// <summary>İstenen genlik kaynağına göre waveform listesini döndürür.</summary>
        public IReadOnlyList<PulseWaveform> GetWaveforms(TxAmplitudeSource source)
        {
            return BuildWaveformList(source);
        }

        /// <summary>
        /// Aktif OutputAmplitudeSource'a göre tüm pulse'ları tek DAQ buffer'ında birleştirir.
        /// </summary>
        public double[] GetConcatenatedSamples()
        {
            return GetConcatenatedSamples(_outputAmplitudeSource);
        }

        /// <summary>Belirtilen TX amplitude kaynağıyla birleşik waveform üretir.</summary>
        public double[] GetConcatenatedSamples(TxAmplitudeSource source)
        {
            if (_entries.Count == 0)
                throw new InvalidOperationException("Gönderilecek pulse segmenti bulunmuyor.");

            ValidateCurrentSampleRates();
            ValidateAndRender();
            if (!_validationResult.IsValid)
                throw new InvalidOperationException(string.Format(
                    "Pulse listesi geçerli değil: {0} hata, {1} uyarı.",
                    _validationResult.ErrorCount, _validationResult.WarningCount));

            ValidateTxSource(source);

            int total = 0;
            foreach (var entry in _entries)
            {
                var samples = SamplesFor(entry, source);
                total = checked(total + (samples?.Length ?? 0));
            }

            var result = new double[total];
            int pos = 0;
            foreach (var entry in _entries)
            {
                var samples = SamplesFor(entry, source);
                if (samples == null || samples.Length == 0) continue;
                Array.Copy(samples, 0, result, pos, samples.Length);
                pos += samples.Length;
            }
            return result;
        }

        /// <summary>
        /// [AM] YAN ETKİSİZ paket: doğrulama / çizim yapmaz, olay (ValidationChanged, WaveformChanged) yaymaz.
        /// Segmentlerin güncel örneklerinden ve SON doğrulama sonucundan üretilir. Liste boş, son doğrulama geçersiz,
        /// Fs tutarsız ya da (Calculated Tx'te) Calculated Tx eksikse null.
        /// Hazır olma değerlendirmesi gibi sık çağrılan yerler içindir: BuildTxSignal() her çağrıda doğrulama
        /// olayları yaydığı için onu dinleyen bir değerlendirmeden çağrılırsa sonsuz döngü kurar.
        /// </summary>
        public TxSignalPackage TryPeekTxSignal(TxAmplitudeSource source)
        {
            if (_entries.Count == 0 || _validationResult == null || !_validationResult.IsValid) return null;
            try
            {
                ValidateCurrentSampleRates();
                ValidateTxSource(source);
            }
            catch (InvalidOperationException) { return null; }

            int total = 0;
            foreach (var entry in _entries)
                total = checked(total + SamplesFor(entry, source).Length);
            if (total == 0) return null;

            var result = new double[total];
            int pos = 0;
            foreach (var entry in _entries)
            {
                var samples = SamplesFor(entry, source);
                if (samples.Length == 0) continue;
                Array.Copy(samples, 0, result, pos, samples.Length);
                pos += samples.Length;
            }
            return new TxSignalPackage(source, _commonSampleRate, result, Segments);
        }

        /// <summary>Seçili TX kaynağı, Fs, segmentler ve örnekleri tek pakette oluşturur.</summary>
        public TxSignalPackage BuildTxSignal()
        {
            return BuildTxSignal(_outputAmplitudeSource);
        }

        public TxSignalPackage BuildTxSignal(TxAmplitudeSource source)
        {
            var samples = GetConcatenatedSamples(source);
            return new TxSignalPackage(source, _commonSampleRate, samples, Segments);
        }

        /// <summary>Güncel, doğrulanmış TX paketini SignalOutput üzerinden gönderir.</summary>
        public TxSignalPackage SendCurrentSignal()
        {
            var package = BuildTxSignal();
            _signalOutput.SendAll(package.Samples, package.SampleRate, package.Segments);
            TxSignalSent?.Invoke(this, new TxSignalPackageEventArgs(package));
            RaiseAction(string.Format(
                "TX gönderildi → {0}, {1} pulse, {2:N0} örnek, Fs {3:N0} Sa/s.",
                SourceLabel(package.AmplitudeSource), package.PulseCount,
                package.SampleCount, package.SampleRate));
            return package;
        }

        public PulseWaveform GetWaveform(Guid segmentId)
        {
            return GetWaveform(segmentId, TxAmplitudeSource.PulseAmplitude);
        }

        public PulseWaveform GetWaveform(Guid segmentId, TxAmplitudeSource source)
        {
            var entry = _entries.FirstOrDefault(e => e.Segment.Id == segmentId);
            return entry == null ? null : ToWaveform(entry, source);
        }

        public void AddPulseGroup(IReadOnlyList<PulseSegment> segments, int sweepRowIndex)
        {
            if (segments == null || segments.Count == 0) return;

            AdoptOrValidateSampleRate(segments);

            foreach (var seg in segments)
                EnrichDerivedValues(seg);

            int insertBefore = FindInsertIndex(sweepRowIndex);
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                var validation = _validation.ValidatePulse(
                    seg, _commonSampleRate, _paProfile, _filterProfile);
                var newEntry = new SegmentEntry
                {
                    Segment = seg,
                    StartTimeSec = 0,
                    PlotItem = null
                };
                RegenerateEntrySamples(newEntry, validation.IsValid);
                _entries.Insert(insertBefore + i, newEntry);
            }

            RecalculateTimeOffsets();
            RebuildGrid();
            var added = segments.ToList().AsReadOnly();
            RaiseSegmentListChanged(SegmentListChangeKind.Added, added);
            RaiseWaveformChanged(WaveformChangeKind.Added,
                _entries.Where(e => added.Any(a => a.Id == e.Segment.Id)).Select(e => ToWaveform(e, TxAmplitudeSource.PulseAmplitude)).ToList().AsReadOnly());
            RaiseAction(string.Format("Band {0}: {1} pulse eklendi. Toplam segment: {2}.",
                sweepRowIndex + 1, segments.Count, _entries.Count));
        }

        public void RemovePulseGroup(Guid sourceSweepId)
        {
            var toRemove = _entries
                .Where(e => e.Segment.SourceSweepId == sourceSweepId)
                .ToList();
            var removedWaveforms = toRemove.Select(e => ToWaveform(e, TxAmplitudeSource.PulseAmplitude)).ToList().AsReadOnly();

            foreach (var entry in toRemove)
            {
                RemovePlotSafe(entry.PlotItem);
                _entries.Remove(entry);
            }

            if (_selectedSegmentId.HasValue && toRemove.Any(e => e.Segment.Id == _selectedSegmentId.Value))
                _selectedSegmentId = null;
            if (_selectedSweepId.HasValue && _selectedSweepId.Value == sourceSweepId)
            {
                // Sweep context is kept so a regenerated group can immediately reappear in context.
                _selectedBandNo = toRemove.Count > 0 ? (int?)toRemove[0].Segment.BandNo : _selectedBandNo;
            }

            RecalculateTimeOffsets();
            RebuildGrid();
            var removed = toRemove.Select(e => e.Segment).ToList().AsReadOnly();
            RaiseSegmentListChanged(SegmentListChangeKind.Removed, removed);
            RaiseWaveformChanged(WaveformChangeKind.Removed, removedWaveforms);
            RaiseAction(string.Format("Sweep grubu kaldırıldı ({0} segment). Toplam: {1}.",
                toRemove.Count, _entries.Count));
        }

        public void ShiftBandNumbers(int fromBandNo)
        {
            foreach (var entry in _entries)
            {
                if (entry.Segment.BandNo >= fromBandNo)
                    entry.Segment.BandNo++;
            }
            RebuildGrid();
        }

        // ──────────────────────────────────────────────────────────────
        // PA / Filter-PreAmplifier gain profiles
        // ──────────────────────────────────────────────────────────────

        public void LoadAmplifierCalibration(string filePath)
        {
            SetPowerAmplifierGainProfile(_gainProfileRepository.Load(filePath));
            RaiseAction("PA kazanç profili yüklendi: " + filePath);
        }

        public void LoadFilterPreAmplifierCalibration(string filePath)
        {
            SetFilterPreAmplifierGainProfile(_gainProfileRepository.Load(filePath));
            RaiseAction("Filter/PreAmplifier kazanç profili yüklendi: " + filePath);
        }

        public void SetPowerAmplifierGainProfile(FrequencyGainProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            _calibration.SetGainProfile(profile);
            _paProfile = profile;
            RefreshAllGainAndCalculatedValues();
            if (_lblPaStatus != null)
                _lblPaStatus.Text = "PA  •  " + FormatGainProfile(profile);
            UpdateStatusBar();
        }

        public void SetFilterPreAmplifierGainProfile(FrequencyGainProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            _filterGain.SetGainProfile(profile);
            _filterProfile = profile;
            RefreshAllGainAndCalculatedValues();
            if (_lblFilterStatus != null)
                _lblFilterStatus.Text = "FILTER/PREAMP  •  " + FormatGainProfile(profile);
            UpdateStatusBar();
        }

        public void SetFilterGainTable(IReadOnlyList<CalibrationPoint> points)
        {
            if (points == null) throw new ArgumentNullException(nameof(points));
            SetFilterPreAmplifierGainProfile(new FrequencyGainProfile
            {
                Name = "Filter/PreAmplifier Table",
                Mode = PulseSignalGenerator.Domain.Enums.GainProfileMode.CalibrationTable,
                Data = new List<CalibrationPoint>(points)
            });
        }

        public void UsePowerAmplifierUnityGain()
        {
            SetPowerAmplifierGainProfile(FrequencyGainProfile.Unity("PA Unity Gain"));
            RaiseAction("PA Unity Gain seçildi (0 dB).");
        }

        public void UsePowerAmplifierConstantGain(double gainDb)
        {
            SetPowerAmplifierGainProfile(
                FrequencyGainProfile.Constant(gainDb, "PA Constant Gain"));
            RaiseAction(string.Format("PA sabit kazanç seçildi: {0:G6} dB.", gainDb));
        }

        public void UseFilterPreAmplifierUnityGain()
        {
            SetFilterPreAmplifierGainProfile(
                FrequencyGainProfile.Unity("Filter/PreAmplifier Unity Gain"));
            RaiseAction("Filter/PreAmplifier Unity Gain seçildi (0 dB).");
        }

        public void UseFilterPreAmplifierConstantGain(double gainDb)
        {
            SetFilterPreAmplifierGainProfile(
                FrequencyGainProfile.Constant(gainDb,
                    "Filter/PreAmplifier Constant Gain"));
            RaiseAction(string.Format("Filter/PreAmplifier sabit kazanç seçildi: {0:G6} dB.", gainDb));
        }

        // ──────────────────────────────────────────────────────────────
        // Events / integration
        // ──────────────────────────────────────────────────────────────

        [Browsable(false)]
        public event Action<string> OnActionPerformed;

        [Browsable(false)]
        public event EventHandler<SegmentListChangedEventArgs> SegmentListChanged;

        /// <summary>
        /// Amplitude[]/time tabanını etkileyen her değişiklikte tetiklenir.
        /// DAQ, başka bir plot veya analiz katmanı bu event'e abone olabilir.
        /// </summary>
        [Browsable(false)]
        public event EventHandler<WaveformChangedEventArgs> WaveformChanged;

        [Browsable(false)]
        public event EventHandler<PulseErrorEventArgs> ErrorOccurred;

        /// <summary>Doğrulanmış TX paketi SignalOutput'a gönderildikten sonra tetiklenir.</summary>
        [Browsable(false)]
        public event EventHandler<TxSignalPackageEventArgs> TxSignalSent;

        private IPulseLogger _logger = NullPulseLogger.Instance;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IPulseLogger Logger
        {
            get => _logger;
            set => _logger = value ?? NullPulseLogger.Instance;
        }

        private void RaiseAction(string message)
        {
            _logger.Info(message, nameof(PulseSegmentEditorControl));
            OnActionPerformed?.Invoke(message);
        }

        private void RaiseSegmentListChanged(SegmentListChangeKind kind,
            IReadOnlyList<PulseSegment> affected)
        {
            var all = _entries.Select(e => e.Segment).ToList().AsReadOnly();
            SegmentListChanged?.Invoke(this,
                new SegmentListChangedEventArgs(kind, all, affected));
        }

        private void RaiseWaveformChanged(WaveformChangeKind kind,
            IReadOnlyList<PulseWaveform> affected)
        {
            WaveformChanged?.Invoke(this,
                new WaveformChangedEventArgs(kind, BuildWaveformList(),
                    affected ?? new List<PulseWaveform>().AsReadOnly(), _commonSampleRate));
        }

        // ──────────────────────────────────────────────────────────────
        // Save / load
        // ──────────────────────────────────────────────────────────────

        public void SaveToJson(string filePath)
        {
            ValidateAndRender();
            if (!_validationResult.IsValid)
                throw new InvalidOperationException(string.Format(
                    "Geçersiz pulse listesi kaydedilemez: {0} hata bulunuyor.", _validationResult.ErrorCount));
            _repository.Save(filePath, _entries.Select(e => e.Segment));
            RaiseAction("Segment listesi kaydedildi → " + filePath);
        }

        public void LoadFromJson(string filePath)
        {
            var segments = _repository.Load(filePath);
            AdoptOrValidateLoadedSampleRate(segments);
            ClearPlotSafe();
            _entries.Clear();

            foreach (var seg in segments)
            {
                EnrichDerivedValues(seg);
                var validation = _validation.ValidatePulse(seg, _commonSampleRate, _paProfile, _filterProfile);
                var entry = new SegmentEntry
                {
                    Segment = seg,
                    StartTimeSec = 0,
                    PlotItem = null
                };
                RegenerateEntrySamples(entry, validation.IsValid);
                _entries.Add(entry);
            }

            RecalculateTimeOffsets();
            RebuildGrid();
            RaiseSegmentListChanged(SegmentListChangeKind.Updated,
                _entries.Select(e => e.Segment).ToList().AsReadOnly());
            RaiseWaveformChanged(WaveformChangeKind.Loaded, BuildWaveformList());
            RaiseAction(string.Format("Segment listesi yüklendi — {0} segment.", _entries.Count));
        }

        public void SaveToJsonExternal()
        {
            using (var dlg = new SaveFileDialog
            {
                Title = "Pulse Segment Listesini Kaydet",
                Filter = "JSON Dosyası (*.json)|*.json",
                DefaultExt = "json"
            })
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    TryAction(() => SaveToJson(dlg.FileName));
            }
        }

        public void LoadFromJsonExternal()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Pulse Segment Listesi Yükle",
                Filter = "JSON Dosyası (*.json)|*.json"
            })
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    TryAction(() => LoadFromJson(dlg.FileName));
            }
        }

        // ──────────────────────────────────────────────────────────────
        // UI
        // ──────────────────────────────────────────────────────────────

        private void InitializeLayout()
        {
            SuspendLayout();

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
            btnSave.ToolTipText = "Pulse segment listesini JSON dosyasına kaydet";
            btnLoad.ToolTipText = "Pulse segment listesini JSON dosyasından yükle";
            btnValidate.ToolTipText = "Tüm pulse segmentlerini doğrula";
            btnSave.Click += (s, e) => SaveToJsonExternal();
            btnLoad.Click += (s, e) => LoadFromJsonExternal();
            btnValidate.Click += (s, e) =>
            {
                var r = ValidateAll();
                RaiseAction(string.Format("Doğrulama tamamlandı: {0} hata, {1} uyarı.",
                    r.ErrorCount, r.WarningCount));
            };

            var btnPa = _btnPa = new ToolStripSplitButton("PA Kalibrasyon");
            btnPa.ToolTipText = "PA kalibrasyon tablosu yükle veya sabit/unity gain seç";
            btnPa.ButtonClick += (s, e) => OnPaCalibrationLoadClick();
            btnPa.DropDownItems.Add("JSON Kalibrasyon Yükle…", null, (s, e) => OnPaCalibrationLoadClick());
            btnPa.DropDownItems.Add(new ToolStripSeparator());
            btnPa.DropDownItems.Add("Unity Gain (0 dB)", null,
                (s, e) => UsePowerAmplifierUnityGain());
            btnPa.DropDownItems.Add("Sabit Kazanç…", null,
                (s, e) => PromptConstantGain("PA Sabit Kazanç", 40.0,
                    UsePowerAmplifierConstantGain));

            var btnFilter = _btnFilter = new ToolStripSplitButton("Filter/PreAmplifier");
            btnFilter.ToolTipText = "Filter/PreAmplifier kalibrasyonu yükle veya sabit/unity gain seç";
            btnFilter.ButtonClick += (s, e) => OnFilterCalibrationLoadClick();
            btnFilter.DropDownItems.Add("JSON Kalibrasyon Yükle…", null, (s, e) => OnFilterCalibrationLoadClick());
            btnFilter.DropDownItems.Add(new ToolStripSeparator());
            btnFilter.DropDownItems.Add("Unity Gain (0 dB)", null,
                (s, e) => UseFilterPreAmplifierUnityGain());
            btnFilter.DropDownItems.Add("Sabit Kazanç…", null,
                (s, e) => PromptConstantGain("Filter/PreAmplifier Sabit Kazanç", 20.0,
                    UseFilterPreAmplifierConstantGain));

            _btnTxSource = new ToolStripDropDownButton("TX Source: Pulse Amp")
            {
                ToolTipText = "DAQ / signal generator'a gönderilecek TX genlik kaynağını seç"
            };
            _btnTxSource.DropDownItems.Add("Pulse Amp. (Vp)", null,
                (s, e) => SetOutputAmplitudeSource(TxAmplitudeSource.PulseAmplitude));
            _btnTxSource.DropDownItems.Add("Calculated Tx (Vp)", null,
                (s, e) => SetOutputAmplitudeSource(TxAmplitudeSource.CalculatedTx));

            _btnPreviewSource = new ToolStripDropDownButton("Preview: Output")
            {
                ToolTipText = "ScottPlot'ta gösterilecek genlik kaynağını seç"
            };
            _btnPreviewSource.DropDownItems.Add("Output (aktif TX)", null,
                (s, e) => SetPreviewSource(TxPreviewSource.Output));
            _btnPreviewSource.DropDownItems.Add("Pulse Amp. (Vp)", null,
                (s, e) => SetPreviewSource(TxPreviewSource.PulseAmplitude));
            _btnPreviewSource.DropDownItems.Add("Calculated Tx (Vp)", null,
                (s, e) => SetPreviewSource(TxPreviewSource.CalculatedTx));
            _btnPreviewSource.DropDownItems.Add("Both", null,
                (s, e) => SetPreviewSource(TxPreviewSource.Both));

            _btnSendTx = new ToolStripButton("TX Gönder")
            {
                ToolTipText = "Güncel ve doğrulanmış TX waveform'unu SignalOutput'a gönder"
            };
            _btnSendTx.Click += (s, e) => TryAction(() => SendCurrentSignal());

            _btnFilterSelectedSweep = new ToolStripButton("Seçili Bant")
            {
                CheckOnClick = true,
                Enabled = false,
                ToolTipText = "Yalnız Sweep Editor'de seçili banda ait pulse'ları göster"
            };
            _btnFilterSelectedSweep.CheckedChanged += (s, e) =>
            {
                _showSelectedSweepOnly = _btnFilterSelectedSweep.Checked;
                ApplySelectionView();
            };

            _btnViewMode = new ToolStripDropDownButton("Görünüm: Time Domain")
            {
                ToolTipText = "ScottPlot preview görünümünü değiştir"
            };
            _btnViewMode.DropDownItems.Add("Time Domain", null,
                (s, e) => SetPlotViewMode(PulsePlotViewMode.TimeDomain));
            _btnViewMode.DropDownItems.Add("Frequency Plan", null,
                (s, e) => SetPlotViewMode(PulsePlotViewMode.FrequencyPlan));
            _btnViewMode.DropDownItems.Add("Pulse Envelope", null,
                (s, e) => SetPlotViewMode(PulsePlotViewMode.PulseEnvelope));
            _btnViewMode.DropDownItems.Add("Tx Amplitude Profile", null,
                (s, e) => SetPlotViewMode(PulsePlotViewMode.TxAmplitudeProfile));

            _btnZoomSelectedPulse = new ToolStripButton("Pulse'a Zoom")
            {
                ToolTipText = "Seçili pulse'un PRI aralığına yakınlaştır"
            };
            _btnZoomSelectedPulse.Click += (s, e) => _plotService?.ZoomToSelectedPulse();

            _btnZoomOnSelection = new ToolStripButton("Seçimde Zoom")
            {
                CheckOnClick = true,
                Checked = true,
                ToolTipText = "Grid veya plot üzerinden pulse seçildiğinde otomatik yakınlaştır"
            };
            _btnZoomOnSelection.CheckedChanged += (s, e) =>
                _zoomOnPulseSelection = _btnZoomOnSelection.Checked;

            _btnAutoScale = new ToolStripButton("Tümünü Göster")
            {
                ToolTipText = "Görünür plot verisinin tamamını eksenlere sığdır"
            };
            _btnAutoScale.Click += (s, e) => _plotService?.AutoScale();

            // [AM] Kılavuzlar düğmesi
            _btnGuides = new ToolStripButton("Kılavuzlar")
            {
                CheckOnClick = true,
                Checked = _showPulseGuides,
                ToolTipText = "Seçili pulse için Start / PW End / PRI End kılavuzlarını göster / gizle"
            };
            _btnGuides.CheckedChanged += (s, e) => { if (ShowPulseGuides != _btnGuides.Checked) ShowPulseGuides = _btnGuides.Checked; };
            _sepAfterGain = new ToolStripSeparator();

            _toolStrip.Items.AddRange(new ToolStripItem[]
            {
                btnSave, btnLoad, btnValidate,
                new ToolStripSeparator(),
                btnPa,
                btnFilter,
                _sepAfterGain,
                _btnTxSource,
                _btnPreviewSource,
                _btnSendTx,
                new ToolStripSeparator(),
                _btnFilterSelectedSweep,
                new ToolStripSeparator(),
                _btnViewMode,
                _btnZoomSelectedPulse,
                _btnZoomOnSelection,
                _btnAutoScale,
                _btnGuides
            });
            ApplyToolbarAvailability();   // [AM]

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

            _lblPaStatus = CreateStatusChip("PA  •  Constant 40 dB");
            _lblFilterStatus = CreateStatusChip("FILTER/PREAMP  •  Constant 20 dB");
            _lblSampleRateStatus = CreateStatusChip("FS  •  500,000 Sa/s");
            _lblPulseCountStatus = CreateStatusChip("PULSES  •  0");
            _lblValidationStatus = CreateStatusChip("VALID  •  Ready");
            _lblContextStatus = CreateStatusChip("CONTEXT  •  All bands");
            _lblSelectedPulseStatus = CreateStatusChip("SELECTED  •  None");
            _lblTxSourceStatus = CreateStatusChip("TX OUT  •  PULSE AMP");
            _lblPreviewSourceStatus = CreateStatusChip("PREVIEW  •  OUTPUT");
            _lblPlotModeStatus = CreateStatusChip("VIEW  •  Time Domain");
            _statusPanel.Controls.AddRange(new Control[]
            {
                _lblPaStatus, _lblFilterStatus, _lblSampleRateStatus, _lblPulseCountStatus,
                _lblTxSourceStatus, _lblPreviewSourceStatus, _lblValidationStatus, _lblContextStatus,
                _lblSelectedPulseStatus, _lblPlotModeStatus
            });

            dgvPulseSegmentEditoru = new DataGridView
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                
            };

            if (_isDesignTime)
            {
                var placeholder = new Panel
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0),
                    BackColor = Color.White
                };
                placeholder.Controls.Add(new Label
                {
                    Dock = DockStyle.Fill,
                    Text = "PULSE PREVIEW\r\nScottPlot çalışma zamanında oluşturulur",
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.FromArgb(110, 120, 135),
                    Font = new Font("Segoe UI", 9f, FontStyle.Italic)
                });
                _plotHost = placeholder;
            }
            else
            {
                _formsPlot = new FormsPlot
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(0)
                };
                _plotHost = _formsPlot;
            }

            _contentSplitter = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(8, 0, 8, 8),
                BackColor = Color.FromArgb(219, 225, 233),
                BorderStyle = BorderStyle.None,
                SplitterWidth = 7,
                Panel1MinSize = 80,
                Panel2MinSize = 80,
                IsSplitterFixed = false
            };
            var plotContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 0, 24),
                Margin = new Padding(0),
                BackColor = Color.White
            };
            _plotHost.Dock = DockStyle.Fill;
            plotContainer.Controls.Add(_plotHost);

            _contentSplitter.Panel1.BackColor = Color.White;
            _contentSplitter.Panel2.BackColor = Color.White;
            _contentSplitter.Panel1.Controls.Add(dgvPulseSegmentEditoru);
            _contentSplitter.Panel2.Controls.Add(plotContainer);

            _layout.Controls.Add(_toolStrip, 0, 0);
            _layout.Controls.Add(_statusPanel, 0, 1);
            _layout.Controls.Add(_contentSplitter, 0, 2);
            Controls.Add(_layout);

            MinimumSize = new Size(520, 320);
            Size = new Size(1100, 600);
            Resize += (s, e) => ApplyResponsiveContentLayout();
            ApplyResponsiveContentLayout();
            UpdateStatusBar();
            ResumeLayout(false);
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

        private void ApplyResponsiveContentLayout()
        {
            if (_contentSplitter == null || dgvPulseSegmentEditoru == null || _plotHost == null)
                return;

            // Geniş ekranda grid/plot yan yana: plot genişliği splitter sola sürüklenerek artırılabilir.
            // Dar ekranda alt alta: plot yüksekliği splitter yukarı sürüklenerek artırılabilir.
            Orientation desired = ClientSize.Width >= 1080
                ? Orientation.Vertical
                : Orientation.Horizontal;

            if (_lastSplitterOrientation.HasValue &&
                _lastSplitterOrientation.Value == desired)
                return;

            _contentSplitter.SuspendLayout();

            // Önce düşük minimumlar kullanılır; Orientation değişimi küçük tasarım
            // boyutlarında ArgumentOutOfRangeException üretmesin.
            _contentSplitter.Panel1MinSize = 80;
            _contentSplitter.Panel2MinSize = 80;
            _contentSplitter.Orientation = desired;

            int available = desired == Orientation.Vertical
                ? Math.Max(1, _contentSplitter.ClientSize.Width - _contentSplitter.SplitterWidth)
                : Math.Max(1, _contentSplitter.ClientSize.Height - _contentSplitter.SplitterWidth);

            // Constructor/layout ilk geçişinde panel henüz gerçek boyutunu almamış olabilir.
            // Bu durumda oranı kilitleme; sonraki Resize gerçek boyutta tekrar çağıracaktır.
            if (available < 240)
            {
                _lastSplitterOrientation = null;
                _contentSplitter.ResumeLayout(true);
                return;
            }

            int desiredMin1 = desired == Orientation.Vertical ? 300 : 150;
            int desiredMin2 = desired == Orientation.Vertical ? 260 : 160;
            int safeMin1 = Math.Min(desiredMin1, Math.Max(80, available / 3));
            int safeMin2 = Math.Min(desiredMin2, Math.Max(80, available / 3));

            // Toplam minimum kullanılabilir alanı geçerse ikisini eşit azalt.
            if (safeMin1 + safeMin2 > available)
            {
                safeMin1 = Math.Max(40, available / 2 - 1);
                safeMin2 = Math.Max(40, available - safeMin1);
            }

            _contentSplitter.Panel1MinSize = safeMin1;
            _contentSplitter.Panel2MinSize = safeMin2;

            double ratio = desired == Orientation.Vertical ? 0.58 : 0.55;
            int minDistance = _contentSplitter.Panel1MinSize;
            int maxDistance = Math.Max(minDistance,
                available - _contentSplitter.Panel2MinSize);
            int target = (int)(available * ratio);
            _contentSplitter.SplitterDistance = Math.Max(
                minDistance, Math.Min(target, maxDistance));

            _lastSplitterOrientation = desired;
            _contentSplitter.ResumeLayout(true);
        }

        private void SetPlotViewMode(PulsePlotViewMode mode)
        {
            _plotViewMode = mode;

            string text;
            switch (mode)
            {
                case PulsePlotViewMode.FrequencyPlan:
                    text = "Frequency Plan";
                    break;
                case PulsePlotViewMode.PulseEnvelope:
                    text = "Pulse Envelope";
                    break;
                case PulsePlotViewMode.TxAmplitudeProfile:
                    text = "Tx Amplitude Profile";
                    break;
                default:
                    text = "Time Domain";
                    break;
            }

            if (_btnViewMode != null)
                _btnViewMode.Text = "Görünüm: " + text;
            if (_lblPlotModeStatus != null)
                _lblPlotModeStatus.Text = "VIEW  •  " + text;

            _plotService?.SetViewMode(mode);
            RaiseAction("Preview görünümü → " + text);
        }

        private void SetOutputAmplitudeSource(TxAmplitudeSource source)
        {
            if (_outputAmplitudeSource == source)
            {
                UpdateTxSourceUi();
                return;
            }

            _outputAmplitudeSource = source;
            UpdateTxSourceUi();
            _plotService?.SetAmplitudeSources(_outputAmplitudeSource, _previewSource);
            ValidateAndRender();
            RaiseAction("TX amplitude source → " + SourceLabel(source));
        }

        private void SetPreviewSource(TxPreviewSource source)
        {
            _previewSource = source;
            if (_btnPreviewSource != null)
            {
                switch (source)
                {
                    case TxPreviewSource.PulseAmplitude:
                        _btnPreviewSource.Text = "Preview: Pulse Amp";
                        break;
                    case TxPreviewSource.CalculatedTx:
                        _btnPreviewSource.Text = "Preview: Calculated Tx";
                        break;
                    case TxPreviewSource.Both:
                        _btnPreviewSource.Text = "Preview: Both";
                        break;
                    default:
                        _btnPreviewSource.Text = "Preview: Output";
                        break;
                }
            }
            if (_lblPreviewSourceStatus != null)
            {
                string previewLabel;
                switch (source)
                {
                    case TxPreviewSource.PulseAmplitude: previewLabel = "PULSE AMP"; break;
                    case TxPreviewSource.CalculatedTx: previewLabel = "CALCULATED TX"; break;
                    case TxPreviewSource.Both: previewLabel = "BOTH"; break;
                    default: previewLabel = "OUTPUT"; break;
                }
                _lblPreviewSourceStatus.Text = "PREVIEW  •  " + previewLabel;
            }
            _plotService?.SetAmplitudeSources(_outputAmplitudeSource, _previewSource);
            RaiseAction("Preview amplitude source → " + source);
        }

        private void UpdateTxSourceUi()
        {
            string label = SourceLabel(_outputAmplitudeSource);
            if (_btnTxSource != null)
                _btnTxSource.Text = "TX Source: " + label;
            if (_lblTxSourceStatus != null)
                _lblTxSourceStatus.Text = "TX OUT  •  " +
                    (_outputAmplitudeSource == TxAmplitudeSource.CalculatedTx
                        ? "CALCULATED TX" : "PULSE AMP");
        }

        private void UpdateStatusBar()
        {
            if (_lblSampleRateStatus != null)
                _lblSampleRateStatus.Text = string.Format("FS  •  {0:N0} Sa/s", _commonSampleRate);
            if (_lblPulseCountStatus != null)
                _lblPulseCountStatus.Text = string.Format("PULSES  •  {0:N0}", _entries.Count);
        }

        private static string FormatGainProfile(FrequencyGainProfile profile)
        {
            if (profile == null) return "Not configured";

            switch (profile.Mode)
            {
                case PulseSignalGenerator.Domain.Enums.GainProfileMode.UnityGain:
                    return "Unity 0 dB";
                case PulseSignalGenerator.Domain.Enums.GainProfileMode.ConstantGain:
                    return string.Format("Constant {0:G6} dB", profile.ConstantGainDb);
                case PulseSignalGenerator.Domain.Enums.GainProfileMode.CalibrationTable:
                default:
                    int count = profile.Data == null ? 0 : profile.Data.Count;
                    string name = string.IsNullOrWhiteSpace(profile.Name) ? "Calibration table" : profile.Name;
                    return string.Format("{0}  •  {1} points", name, count);
            }
        }

        private void InitializeGrid()
        {
            DgvHelper.ApplyDefaultStyle(dgvPulseSegmentEditoru);

            dgvPulseSegmentEditoru.Columns.AddRange(
                DgvHelper.TextColumn("colBand", "Bant", 54, true),
                DgvHelper.TextColumn("colFreq", "Frekans (Hz)", 95),
                DgvHelper.TextColumn("colAmp", "Pulse Amp. (Vp)", 105),
                DgvHelper.TextColumn("colCalcTx", "Calculated Tx (Vp)", 115, true),
                DgvHelper.TextColumn("colSRate", "Sample Rate (Sa/s)", 108),
                DgvHelper.TextColumn("colPW", "Pulse Width (ms)", 100),
                DgvHelper.TextColumn("colPRI", "PRI (ms)", 70),
                DgvHelper.TextColumn("colPaGain", "PA Gain (dB)", 86, true),
                DgvHelper.TextColumn("colFiltGain", "Filter/PreAmp Gain (dB)", 125, true),
                DgvHelper.TextColumn("colPencere", "Pencere (%)", 86),
                DgvHelper.WindowTypesColumn("colFonk", "Fonksiyon", 100),
                DgvHelper.TextColumn("colState", "Durum", 82, true),
                DgvHelper.ButtonColumn("colEkle", "Ekle", 58),
                DgvHelper.ButtonColumn("colKaldir", "Kaldır", 66)
            );

            // Hesaplanan/kalibrasyon sütunlarını görsel olarak ayır.
            foreach (int index in new[] { C_CALCTX, C_PAGAIN, C_FILTGAIN })
            {
                dgvPulseSegmentEditoru.Columns[index].DefaultCellStyle.BackColor =
                    Color.FromArgb(246, 249, 253);
                dgvPulseSegmentEditoru.Columns[index].DefaultCellStyle.ForeColor =
                    Color.FromArgb(56, 72, 92);
            }

            dgvPulseSegmentEditoru.Columns[C_STATE].DefaultCellStyle.Alignment =
                DataGridViewContentAlignment.MiddleCenter;
            dgvPulseSegmentEditoru.Columns[C_STATE].DefaultCellStyle.Font =
                new Font("Segoe UI", 8.25f, FontStyle.Bold);

            dgvPulseSegmentEditoru.CellContentClick += OnCellContentClick;
            dgvPulseSegmentEditoru.CellValueChanged += OnCellValueChanged;
            dgvPulseSegmentEditoru.CellValidating += OnCellValidating;
            dgvPulseSegmentEditoru.SelectionChanged += OnGridSelectionChanged;
            dgvPulseSegmentEditoru.DataError += (s, e) => { e.ThrowException = false; };
            dgvPulseSegmentEditoru.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgvPulseSegmentEditoru.IsCurrentCellDirty)
                    dgvPulseSegmentEditoru.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
        }

        // ──────────────────────────────────────────────────────────────
        // Grid / model synchronization
        // ──────────────────────────────────────────────────────────────

        private void RebuildGrid()
        {
            // Rows.Clear/Add DataGridView'in yatay viewport'unu sıfırlayabilir.
            // Özellikle Ekle/Kaldır butonları sağdayken kullanıcıyı tekrar sola taşımamak için
            // hem mevcut kolonu hem de yatay scroll offsetini rebuild boyunca koruyoruz.
            int previousHorizontalOffset = dgvPulseSegmentEditoru.HorizontalScrollingOffset;
            int previousCurrentColumnIndex = dgvPulseSegmentEditoru.CurrentCell == null
                ? -1
                : dgvPulseSegmentEditoru.CurrentCell.ColumnIndex;

            _suppressSelectionEvents = true;
            dgvPulseSegmentEditoru.CellValueChanged -= OnCellValueChanged;

            // Sweep gridindeki kilitlenmeye yol açan aynı otomatik edit davranışına
            // karşı Pulse gridini de yeniden kurma boyunca edit dışı tut.
            var previousEditMode = dgvPulseSegmentEditoru.EditMode;
            dgvPulseSegmentEditoru.EditMode = DataGridViewEditMode.EditProgrammatically;
            try
            {
                dgvPulseSegmentEditoru.Rows.Clear();

                foreach (var entry in _entries)
                {
                    int idx = dgvPulseSegmentEditoru.Rows.Add();
                    var row = dgvPulseSegmentEditoru.Rows[idx];
                    row.Tag = entry;
                    PopulateRow(row, entry.Segment);
                }
            }
            finally
            {
                dgvPulseSegmentEditoru.EditMode = previousEditMode;
            }

            dgvPulseSegmentEditoru.CellValueChanged += OnCellValueChanged;
            UpdateStatusBar();
            ValidateAndRender();
            _suppressSelectionEvents = false;

            // Seçili satır geri kurulsun ancak CurrentCell soldaki Band kolonuna zorlanmasın.
            ApplySelectionView(updateGridSelection: true,
                preferredCurrentColumnIndex: previousCurrentColumnIndex);
            RestoreHorizontalScrollDeferred(previousHorizontalOffset);
        }

        private void RestoreHorizontalScrollDeferred(int horizontalOffset)
        {
            if (horizontalOffset <= 0 || dgvPulseSegmentEditoru == null) return;
            if (IsDisposed || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || dgvPulseSegmentEditoru == null ||
                    !dgvPulseSegmentEditoru.IsHandleCreated) return;

                try
                {
                    dgvPulseSegmentEditoru.HorizontalScrollingOffset =
                        Math.Max(0, horizontalOffset);
                }
                catch (ArgumentOutOfRangeException)
                {
                    // Kolon yapısı değişmişse eski offset artık geçerli olmayabilir.
                    // Bu durumda DataGridView'in hesapladığı güvenli konumu kullan.
                }
            }));
        }

        private static void PopulateRow(DataGridViewRow row, PulseSegment seg)
        {
            row.Cells[C_BAND].Value = seg.BandNo;
            row.Cells[C_FREQ].Value = seg.Frequency.ToString("G");
            row.Cells[C_AMP].Value = seg.Amplitude.ToString("G");
            row.Cells[C_CALCTX].Value = seg.CalculatedTxVp.ToString("G6");
            row.Cells[C_SRATE].Value = seg.SampleRate.ToString("G");
            row.Cells[C_PW].Value = seg.PulseWidth.ToString("G");
            row.Cells[C_PRI].Value = seg.PulseRepetitionInterval.ToString("G");
            row.Cells[C_PAGAIN].Value = seg.PowerAmplifierGain.ToString("G4");
            row.Cells[C_FILTGAIN].Value = seg.FilterPreAmplifierGain.ToString("G4");
            row.Cells[C_PENCERE].Value = seg.TaperPercent.ToString("G");
            DgvHelper.SetWindowType(row, C_FONK, seg.WindowType);
            row.Cells[C_STATE].Value = "VALID";
        }

        private void UpdateRowValues(DataGridViewRow row)
        {
            if (row == null) return;
            var entry = row.Tag as SegmentEntry;
            if (entry == null) return;

            dgvPulseSegmentEditoru.CellValueChanged -= OnCellValueChanged;
            PopulateRow(row, entry.Segment);
            dgvPulseSegmentEditoru.CellValueChanged += OnCellValueChanged;
        }

        private void OnGridSelectionChanged(object sender, EventArgs e)
        {
            if (_suppressSelectionEvents) return;

            var row = dgvPulseSegmentEditoru.CurrentRow;
            var entry = row == null ? null : row.Tag as SegmentEntry;
            Guid? newId = entry == null ? (Guid?)null : entry.Segment.Id;

            if (_selectedSegmentId == newId) return;
            _selectedSegmentId = newId;
            if (entry != null)
            {
                _selectedSweepId = entry.Segment.SourceSweepId == Guid.Empty
                    ? _selectedSweepId
                    : (Guid?)entry.Segment.SourceSweepId;
                _selectedBandNo = entry.Segment.BandNo;
            }

            ApplySelectionView(updateGridSelection: false);
            if (_zoomOnPulseSelection && entry != null)
                _plotService?.ZoomToSelectedPulse();
            RaiseSelectedPulseChanged();
        }

        private void OnPlotPulseSelectionRequested(object sender, PulsePlotSelectionRequestedEventArgs e)
        {
            if (e == null) return;
            if (!SelectPulse(e.SegmentId)) return;

            if (e.ZoomRequested || _zoomOnPulseSelection)
                _plotService?.ZoomToSelectedPulse();
        }

        private void RaiseSelectedPulseChanged()
        {
            var entry = _selectedSegmentId.HasValue
                ? _entries.FirstOrDefault(e => e.Segment.Id == _selectedSegmentId.Value)
                : null;
            int rowIndex = entry == null ? -1 : _entries.IndexOf(entry);
            SelectedPulseChanged?.Invoke(this, new PulseSelectionChangedEventArgs(
                rowIndex, entry?.Segment, entry == null ? null : ToWaveform(entry, TxAmplitudeSource.PulseAmplitude)));
        }

        private void ApplySelectionView(bool updateGridSelection = true, int preferredCurrentColumnIndex = -1)
        {
            if (dgvPulseSegmentEditoru == null) return;

            bool hasSweep = _selectedSweepId.HasValue;
            if (_btnFilterSelectedSweep != null)
            {
                _btnFilterSelectedSweep.Enabled = hasSweep;
                if (!hasSweep && _btnFilterSelectedSweep.Checked)
                    _btnFilterSelectedSweep.Checked = false;
            }

            _suppressSelectionEvents = true;
            try
            {
                bool canMoveCurrentCell = updateGridSelection &&
                    !dgvPulseSegmentEditoru.IsCurrentCellInEditMode && !dgvPulseSegmentEditoru.IsCurrentCellDirty;
                if (canMoveCurrentCell)
                    dgvPulseSegmentEditoru.ClearSelection();

                DataGridViewRow selectedRow = null;
                int bandPulseCount = 0;
                double minFreq = double.MaxValue;
                double maxFreq = double.MinValue;

                foreach (DataGridViewRow row in dgvPulseSegmentEditoru.Rows)
                {
                    var entry = row.Tag as SegmentEntry;
                    if (entry == null) continue;

                    bool inSweep = !hasSweep || entry.Segment.SourceSweepId == _selectedSweepId.Value;
                    row.Visible = !_showSelectedSweepOnly || !hasSweep || inSweep;

                    row.DefaultCellStyle.BackColor = hasSweep && inSweep
                        ? Color.FromArgb(244, 249, 255)
                        : Color.Empty;

                    if (hasSweep && inSweep)
                    {
                        bandPulseCount++;
                        minFreq = Math.Min(minFreq, entry.Segment.Frequency);
                        maxFreq = Math.Max(maxFreq, entry.Segment.Frequency);
                    }

                    if (_selectedSegmentId.HasValue &&
                        entry.Segment.Id == _selectedSegmentId.Value && row.Visible)
                        selectedRow = row;
                }

                if (canMoveCurrentCell && selectedRow != null)
                {
                    selectedRow.Selected = true;
                    int targetColumn = preferredCurrentColumnIndex >= 0 &&
                        preferredCurrentColumnIndex < dgvPulseSegmentEditoru.Columns.Count
                        ? preferredCurrentColumnIndex
                        : C_BAND;
                    dgvPulseSegmentEditoru.CurrentCell = selectedRow.Cells[targetColumn];
                    try { dgvPulseSegmentEditoru.FirstDisplayedScrollingRowIndex = selectedRow.Index; }
                    catch { }
                }

                if (_lblContextStatus != null)
                {
                    if (hasSweep)
                    {
                        string range = bandPulseCount == 0
                            ? "no generated pulses"
                            : string.Format("{0:N0}–{1:N0} Hz  •  {2} pulses", minFreq, maxFreq, bandPulseCount);
                        _lblContextStatus.Text = string.Format("BAND {0}  •  {1}",
                            _selectedBandNo ?? 0, range);
                    }
                    else
                        _lblContextStatus.Text = "CONTEXT  •  All bands";
                }

                var selected = SelectedPulse;
                if (_lblSelectedPulseStatus != null)
                {
                    _lblSelectedPulseStatus.Text = selected == null
                        ? "SELECTED  •  None"
                        : string.Format("SELECTED  •  {0:N0} Hz  •  PW {1:G4} ms  •  PRI {2:G4} ms",
                            selected.Frequency, selected.PulseWidth, selected.PulseRepetitionInterval);
                }
            }
            finally
            {
                _suppressSelectionEvents = false;
            }

            _plotService?.ApplySelection(_selectedSegmentId, _selectedSweepId, _showSelectedSweepOnly);
        }

        private void OnCellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int rowIndex = e.RowIndex;
            int columnIndex = e.ColumnIndex;

            QueueGridAction(() =>
            {
                if (columnIndex == C_EKLE)
                    InsertRowAt(rowIndex + 1);
                else if (columnIndex == C_KALDIR)
                    DeleteRowAt(rowIndex);
            });
        }

        private void QueueGridAction(Action action)
        {
            if (action == null || IsDisposed || !IsHandleCreated) return;

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || dgvPulseSegmentEditoru == null) return;

                if (dgvPulseSegmentEditoru.IsCurrentCellInEditMode &&
                    !dgvPulseSegmentEditoru.EndEdit())
                    return;

                action();
            }));
        }

        private void OnCellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int[] numericColumns = { C_FREQ, C_AMP, C_SRATE, C_PW, C_PRI, C_PENCERE };
            if (!numericColumns.Contains(e.ColumnIndex)) return;

            double value;
            string text = Convert.ToString(e.FormattedValue);
            if (!double.TryParse(text, out value) || double.IsNaN(value) || double.IsInfinity(value))
            {
                e.Cancel = true;
                dgvPulseSegmentEditoru.Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText =
                    "Geçerli bir sayısal değer giriniz.";
            }
            else
            {
                dgvPulseSegmentEditoru.Rows[e.RowIndex].Cells[e.ColumnIndex].ErrorText = string.Empty;
            }
        }

        private void OnCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= dgvPulseSegmentEditoru.Rows.Count) return;
            if (e.ColumnIndex == C_STATE || e.ColumnIndex == C_CALCTX ||
                e.ColumnIndex == C_PAGAIN || e.ColumnIndex == C_FILTGAIN || e.ColumnIndex == C_BAND) return;

            var row = dgvPulseSegmentEditoru.Rows[e.RowIndex];
            var entry = row.Tag as SegmentEntry;
            if (entry == null) return;

            // İlk sürüm kuralı: SampleRate globaldir. Bir satırda değiştirilirse
            // tüm segmentler aynı Fs ile yeniden üretilir.
            if (e.ColumnIndex == C_SRATE)
            {
                double requestedRate = DgvHelper.GetDouble(row, C_SRATE, _commonSampleRate);
                if (requestedRate <= 0.0 || double.IsNaN(requestedRate) || double.IsInfinity(requestedRate))
                {
                    row.Cells[C_SRATE].ErrorText = "SampleRate sıfırdan büyük ve sonlu olmalıdır.";
                    row.Cells[C_SRATE].Value = _commonSampleRate.ToString("G");
                    return;
                }
                SetCommonSampleRate(requestedRate);
                return;
            }

            ReadRowIntoSegment(row, entry.Segment);
            RemovePlotSafe(entry.PlotItem);
            entry.PlotItem = null;

            var rowValidation = _validation.ValidatePulse(
                entry.Segment, _commonSampleRate, _paProfile, _filterProfile);
            RegenerateEntrySamples(entry, rowValidation.IsValid);

            RecalculateTimeOffsets();
            UpdateRowValues(row);
            ValidateAndRender();
            RaiseSegmentListChanged(SegmentListChangeKind.Updated,
                new List<PulseSegment> { entry.Segment }.AsReadOnly());
            RaiseWaveformChanged(WaveformChangeKind.Regenerated,
                new List<PulseWaveform> { ToWaveform(entry, TxAmplitudeSource.PulseAmplitude) }.AsReadOnly());
        }

        private void ReadRowIntoSegment(DataGridViewRow row, PulseSegment seg)
        {
            seg.Frequency = DgvHelper.GetDouble(row, C_FREQ, seg.Frequency);
            seg.Amplitude = DgvHelper.GetDouble(row, C_AMP, seg.Amplitude);
            seg.SampleRate = _commonSampleRate;
            seg.PulseWidth = DgvHelper.GetDouble(row, C_PW, seg.PulseWidth);
            seg.PulseRepetitionInterval = DgvHelper.GetDouble(row, C_PRI,
                seg.PulseRepetitionInterval);
            seg.TaperPercent = DgvHelper.GetDouble(row, C_PENCERE, seg.TaperPercent);
            seg.WindowType = DgvHelper.GetWindowType(row, C_FONK);

            EnrichDerivedValues(seg);
        }

        private void InsertRowAt(int entryIndex)
        {
            var refEntry = entryIndex > 0 && entryIndex <= _entries.Count
                ? _entries[Math.Min(entryIndex, _entries.Count) - 1]
                : null;

            var newSeg = refEntry != null
                ? CloneDefaults(refEntry.Segment)
                : new PulseSegment
                {
                    BandNo = 1,
                    Frequency = 1000,
                    Amplitude = 1.0,
                    SampleRate = _commonSampleRate,
                    PulseWidth = 1.0,
                    PulseRepetitionInterval = 10.0
                };

            EnrichDerivedValues(newSeg);
            var entry = new SegmentEntry
            {
                Segment = newSeg,
                StartTimeSec = 0,
                PlotItem = null
            };
            RegenerateEntrySamples(entry, true);

            _entries.Insert(Math.Min(entryIndex, _entries.Count), entry);
            _selectedSegmentId = newSeg.Id;
            if (newSeg.SourceSweepId != Guid.Empty)
                _selectedSweepId = newSeg.SourceSweepId;
            _selectedBandNo = newSeg.BandNo;
            RecalculateTimeOffsets();
            RebuildGrid();
            RaiseSegmentListChanged(SegmentListChangeKind.Added,
                new List<PulseSegment> { newSeg }.AsReadOnly());
            RaiseWaveformChanged(WaveformChangeKind.Added,
                new List<PulseWaveform> { ToWaveform(entry, TxAmplitudeSource.PulseAmplitude) }.AsReadOnly());
        }

        private void DeleteRowAt(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _entries.Count) return;

            var entry = _entries[rowIndex];
            var removedWaveform = ToWaveform(entry, TxAmplitudeSource.PulseAmplitude);
            bool removedWasSelected = _selectedSegmentId == entry.Segment.Id;
            Guid? nextSelection = null;

            if (removedWasSelected && _entries.Count > 1)
            {
                int neighborIndex = rowIndex < _entries.Count - 1 ? rowIndex + 1 : rowIndex - 1;
                nextSelection = _entries[neighborIndex].Segment.Id;
            }

            RemovePlotSafe(entry.PlotItem);
            _entries.RemoveAt(rowIndex);
            if (removedWasSelected)
                _selectedSegmentId = nextSelection;

            RecalculateTimeOffsets();
            RebuildGrid();
            RaiseSegmentListChanged(SegmentListChangeKind.Removed,
                new List<PulseSegment> { entry.Segment }.AsReadOnly());
            RaiseWaveformChanged(WaveformChangeKind.Removed,
                new List<PulseWaveform> { removedWaveform }.AsReadOnly());
        }

        // ──────────────────────────────────────────────────────────────
        // Derived values / plotting
        // ──────────────────────────────────────────────────────────────

        private void EnrichDerivedValues(PulseSegment seg)
        {
            seg.PowerAmplifierGain = _calibration.GetPaGain(seg.Frequency);
            seg.FilterPreAmplifierGain = _filterGain.GetFilterGain(seg.Frequency);
            try
            {
                seg.CalculatedTxVp = _calculatedTxProvider.Calculate(seg);
            }
            catch (Exception ex)
            {
                seg.CalculatedTxVp = double.NaN;
                _logger.Error("Calculated Tx hesabı başarısız oldu.", ex, seg, nameof(PulseSegmentEditorControl));
            }
        }

        private void RefreshAllGainAndCalculatedValues()
        {
            foreach (var entry in _entries)
            {
                EnrichDerivedValues(entry.Segment);
                var validation = _validation.ValidatePulse(
                    entry.Segment, _commonSampleRate, _paProfile, _filterProfile);
                RegenerateEntrySamples(entry, validation.IsValid);
                UpdateRowValues(GetRowForEntry(entry));
            }
            RecalculateTimeOffsets();
            ValidateAndRender();
            RaiseWaveformChanged(WaveformChangeKind.Regenerated,
                BuildWaveformList(TxAmplitudeSource.PulseAmplitude));
        }

        private void ValidateAndRender()
        {
            var baseResult = _validation.ValidatePulses(
                _entries.Select(e => e.Segment), _commonSampleRate, _paProfile, _filterProfile);

            var issues = baseResult.Issues.ToList();
            if (_outputAmplitudeSource == TxAmplitudeSource.CalculatedTx)
            {
                issues.RemoveAll(i => i.Code == "CALCTX_UNAVAILABLE");
                foreach (var entry in _entries)
                {
                    double value = entry.Segment.CalculatedTxVp;
                    if (value <= 0.0 || double.IsNaN(value) || double.IsInfinity(value))
                    {
                        issues.Add(new ValidationIssue(
                            entry.Segment.Id,
                            nameof(PulseSegment.CalculatedTxVp),
                            ValidationSeverity.Error,
                            "CALCTX_TX_INVALID",
                            "TX Source=Calculated Tx seçili. Calculated Tx sıfırdan büyük ve sonlu olmalıdır."));
                    }
                }
            }

            _validationResult = new ValidationResult(issues);

            foreach (DataGridViewRow row in dgvPulseSegmentEditoru.Rows)
            {
                var entry = row.Tag as SegmentEntry;
                if (entry == null) continue;
                ApplyValidationToPulseRow(row, _validationResult.ForItem(entry.Segment.Id));
            }

            UpdateValidationStatus();
            ApplySelectionView(updateGridSelection: false);
            ValidationChanged?.Invoke(this, new ValidationChangedEventArgs(_validationResult));
        }

        private void ApplyValidationToPulseRow(DataGridViewRow row, IReadOnlyList<ValidationIssue> issues)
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
                { nameof(PulseSegment.Frequency), C_FREQ },
                { nameof(PulseSegment.Amplitude), C_AMP },
                { nameof(PulseSegment.CalculatedTxVp), C_CALCTX },
                { nameof(PulseSegment.SampleRate), C_SRATE },
                { nameof(PulseSegment.PulseWidth), C_PW },
                { nameof(PulseSegment.PulseRepetitionInterval), C_PRI },
                { nameof(PulseSegment.PowerAmplifierGain), C_PAGAIN },
                { nameof(PulseSegment.FilterPreAmplifierGain), C_FILTGAIN },
                { nameof(PulseSegment.TaperPercent), C_PENCERE }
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
            stateCell.ToolTipText = string.Join(Environment.NewLine, issues.Select(i => i.Message));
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
            if (_lblValidationStatus == null) return;

            if (_validationResult.Severity == ValidationSeverity.Error)
            {
                _lblValidationStatus.Text = string.Format("ERROR  •  {0} errors  •  {1} warnings",
                    _validationResult.ErrorCount, _validationResult.WarningCount);
                _lblValidationStatus.BackColor = Color.FromArgb(255, 230, 230);
                _lblValidationStatus.ForeColor = Color.FromArgb(155, 32, 32);
            }
            else if (_validationResult.Severity == ValidationSeverity.Warning)
            {
                _lblValidationStatus.Text = string.Format("WARNING  •  {0} warnings", _validationResult.WarningCount);
                _lblValidationStatus.BackColor = Color.FromArgb(255, 246, 214);
                _lblValidationStatus.ForeColor = Color.FromArgb(134, 87, 0);
            }
            else
            {
                _lblValidationStatus.Text = "VALID  •  Ready";
                _lblValidationStatus.BackColor = Color.FromArgb(232, 247, 238);
                _lblValidationStatus.ForeColor = Color.FromArgb(32, 111, 63);
            }
        }

        private IReadOnlyList<PulseWaveform> BuildWaveformList()
        {
            return BuildWaveformList(TxAmplitudeSource.PulseAmplitude);
        }

        private IReadOnlyList<PulseWaveform> BuildWaveformList(TxAmplitudeSource source)
        {
            return _entries.Select(e => ToWaveform(e, source)).ToList().AsReadOnly();
        }

        private static PulseWaveform ToWaveform(SegmentEntry entry, TxAmplitudeSource source)
        {
            return new PulseWaveform(entry.Segment, SamplesFor(entry, source), entry.StartTimeSec);
        }

        private static double[] SamplesFor(SegmentEntry entry, TxAmplitudeSource source)
        {
            if (entry == null) return new double[0];
            return source == TxAmplitudeSource.CalculatedTx
                ? (entry.CalculatedTxSamples ?? new double[0])
                : (entry.Samples ?? new double[0]);
        }

        private void RegenerateEntrySamples(SegmentEntry entry, bool isValid)
        {
            if (entry == null) return;
            if (!isValid)
            {
                entry.Samples = new double[0];
                entry.CalculatedTxSamples = new double[0];
                return;
            }

            entry.Samples = _generator.BuildSignalSamples(
                entry.Segment, entry.Segment.Amplitude);

            double calculatedTx = entry.Segment.CalculatedTxVp;
            entry.CalculatedTxSamples = calculatedTx > 0.0 &&
                !double.IsNaN(calculatedTx) && !double.IsInfinity(calculatedTx)
                ? _generator.BuildSignalSamples(entry.Segment, calculatedTx)
                : new double[0];
        }

        private void ValidateTxSource(TxAmplitudeSource source)
        {
            if (source != TxAmplitudeSource.CalculatedTx) return;

            var invalid = _entries.FirstOrDefault(e =>
                e.Segment.CalculatedTxVp <= 0.0 ||
                double.IsNaN(e.Segment.CalculatedTxVp) ||
                double.IsInfinity(e.Segment.CalculatedTxVp));

            if (invalid != null)
                throw new InvalidOperationException(string.Format(
                    "Calculated Tx TX kaynağı kullanılamıyor. Band {0}, {1:N0} Hz için " +
                    "Calculated Tx sıfırdan büyük ve sonlu değil.",
                    invalid.Segment.BandNo, invalid.Segment.Frequency));
        }

        private static string SourceLabel(TxAmplitudeSource source)
        {
            return source == TxAmplitudeSource.CalculatedTx ? "Calculated Tx" : "Pulse Amp";
        }

        private void SetCommonSampleRate(double sampleRate)
        {
            if (sampleRate <= 0.0 || double.IsNaN(sampleRate) || double.IsInfinity(sampleRate))
                throw new ArgumentOutOfRangeException(nameof(sampleRate),
                    "SampleRate sıfırdan büyük ve sonlu olmalıdır.");

            if (SameSampleRate(_commonSampleRate, sampleRate) &&
                _entries.All(e => SameSampleRate(e.Segment.SampleRate, sampleRate)))
            {
                UpdateStatusBar();
                return;
            }

            _commonSampleRate = sampleRate;
            UpdateStatusBar();

            foreach (var entry in _entries)
            {
                RemovePlotSafe(entry.PlotItem);
                entry.PlotItem = null;
                entry.Segment.SampleRate = sampleRate;
                var validation = _validation.ValidatePulse(
                    entry.Segment, sampleRate, _paProfile, _filterProfile);
                RegenerateEntrySamples(entry, validation.IsValid);
            }

            RecalculateTimeOffsets();
            RebuildGrid();

            var allSegments = _entries.Select(e => e.Segment).ToList().AsReadOnly();
            RaiseSegmentListChanged(SegmentListChangeKind.Updated, allSegments);
            RaiseWaveformChanged(WaveformChangeKind.SampleRateChanged, BuildWaveformList());
            RaiseAction(string.Format("Ortak SampleRate {0:N0} Sa/s olarak uygulandı.", sampleRate));
        }

        private void AdoptOrValidateSampleRate(IReadOnlyList<PulseSegment> segments)
        {
            if (segments == null || segments.Count == 0) return;
            ValidateUniformSampleRate(segments);

            double incoming = segments[0].SampleRate;
            if (_entries.Count == 0)
                _commonSampleRate = incoming;
            else if (!SameSampleRate(_commonSampleRate, incoming))
                throw new InvalidOperationException(string.Format(
                    "SampleRate uyuşmazlığı. Editör {0:N0} Sa/s kullanıyor; gelen pulse grubu {1:N0} Sa/s.",
                    _commonSampleRate, incoming));
        }

        private void AdoptOrValidateLoadedSampleRate(IReadOnlyList<PulseSegment> segments)
        {
            if (segments == null || segments.Count == 0) return;
            ValidateUniformSampleRate(segments);
            _commonSampleRate = segments[0].SampleRate;
        }

        private void ValidateCurrentSampleRates()
        {
            if (_entries.Count == 0) return;
            ValidateUniformSampleRate(_entries.Select(e => e.Segment).ToList());

            if (!SameSampleRate(_entries[0].Segment.SampleRate, _commonSampleRate))
                throw new InvalidOperationException("Editörün ortak SampleRate bilgisi segmentlerle uyuşmuyor.");
        }

        private static void ValidateUniformSampleRate(IReadOnlyList<PulseSegment> segments)
        {
            if (segments == null || segments.Count == 0) return;

            double expected = segments[0].SampleRate;
            if (expected <= 0.0 || double.IsNaN(expected) || double.IsInfinity(expected))
                throw new InvalidOperationException("SampleRate sıfırdan büyük ve sonlu olmalıdır.");

            for (int i = 1; i < segments.Count; i++)
            {
                if (!SameSampleRate(expected, segments[i].SampleRate))
                    throw new InvalidOperationException(string.Format(
                        "Tüm pulse segmentleri aynı SampleRate değerini kullanmalıdır. " +
                        "İlk değer: {0:N0} Sa/s, segment {1}: {2:N0} Sa/s.",
                        expected, i + 1, segments[i].SampleRate));
            }
        }

        private static bool SameSampleRate(double a, double b)
        {
            double scale = Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));
            return Math.Abs(a - b) <= scale * 1e-9;
        }

        private int FindInsertIndex(int sweepRowIndex)
        {
            int targetBand = sweepRowIndex + 1;
            int idx = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Segment.BandNo < targetBand)
                    idx = i + 1;
                else
                    break;
            }
            return idx;
        }

        private void RecalculateTimeOffsets()
        {
            double t = 0.0;
            foreach (var entry in _entries)
            {
                entry.StartTimeSec = t;

                if (_plotService != null)
                {
                    RemovePlotSafe(entry.PlotItem);
                    entry.PlotItem = null;

                    if ((entry.Samples != null && entry.Samples.Length > 0) ||
                        (entry.CalculatedTxSamples != null && entry.CalculatedTxSamples.Length > 0))
                        entry.PlotItem = _plotService.AddToPlot(
                            entry.Segment, entry.Samples, entry.CalculatedTxSamples, t);
                }

                if (entry.Samples != null && entry.Samples.Length > 0 && entry.Segment.SampleRate > 0.0)
                    t += entry.Samples.Length / entry.Segment.SampleRate;
                else
                    t += entry.Segment.PulseRepetitionInterval / 1000.0;
            }

            if (_plotService != null)
                _plotService.ApplySelection(_selectedSegmentId, _selectedSweepId, _showSelectedSweepOnly);
        }

        private void RemovePlotSafe(object plotItem)
        {
            if (_plotService != null && plotItem != null)
                _plotService.RemovePlot(plotItem);
        }

        private void ClearPlotSafe()
        {
            if (_plotService != null)
                _plotService.ClearAll();
        }

        private DataGridViewRow GetRowForEntry(SegmentEntry entry)
        {
            foreach (DataGridViewRow row in dgvPulseSegmentEditoru.Rows)
            {
                if (ReferenceEquals(row.Tag, entry)) return row;
            }
            return null;
        }

        private static PulseSegment CloneDefaults(PulseSegment src)
        {
            return new PulseSegment
            {
                BandNo = src.BandNo,
                Frequency = src.Frequency,
                Amplitude = src.Amplitude,
                SampleRate = src.SampleRate,
                PulseWidth = src.PulseWidth,
                PulseRepetitionInterval = src.PulseRepetitionInterval,
                WindowType = src.WindowType,
                TaperPercent = src.TaperPercent,
                SourceSweepId = src.SourceSweepId
            };
        }

        // ──────────────────────────────────────────────────────────────
        // ToolStrip actions
        // ──────────────────────────────────────────────────────────────

        private void OnPaCalibrationLoadClick()
        {
            using (var dlg = CreateCalibrationDialog("PA Kalibrasyon Dosyası Yükle"))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    TryAction(() => LoadAmplifierCalibration(dlg.FileName));
            }
        }

        private void OnFilterCalibrationLoadClick()
        {
            using (var dlg = CreateCalibrationDialog(
                "Filter/PreAmplifier Kalibrasyon Dosyası Yükle"))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    TryAction(() => LoadFilterPreAmplifierCalibration(dlg.FileName));
            }
        }

        private static OpenFileDialog CreateCalibrationDialog(string title)
        {
            return new OpenFileDialog
            {
                Title = title,
                Filter = "JSON Dosyası (*.json)|*.json"
            };
        }

        private void PromptConstantGain(string title, double defaultValue, Action<double> apply)
        {
            using (var dlg = new ConstantGainDialog(title, defaultValue))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    TryAction(() => apply(dlg.GainDb));
            }
        }

        private void TryAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                _logger.Error(ex.Message, ex, null, nameof(PulseSegmentEditorControl));
                ErrorOccurred?.Invoke(this,
                    new PulseErrorEventArgs(ex.Message, ex, null,
                        nameof(PulseSegmentEditorControl)));
                MessageBox.Show(FindForm(), ex.Message, "Hata",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
