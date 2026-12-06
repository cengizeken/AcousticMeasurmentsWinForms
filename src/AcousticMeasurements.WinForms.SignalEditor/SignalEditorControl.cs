using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;
using AcousticMeasurements.Production.Logging;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;
using AcousticMeasurements.WinForms.SignalEditor.Logic;
using PulseSignalGenerator.App.Services;
using PulseSignalGenerator.Domain.Enums;
using PulseSignalGenerator.Domain.Interfaces;
using PulseSignalGenerator.Domain.Models;
using PulseSignalGenerator.Infrastructure.Integration;
using AcousticMeasurements.WinForms.Psg.Controls;

namespace AcousticMeasurements.WinForms.SignalEditor
{
    /// <summary>
    /// Signal Editor — Toolbox'tan sürükle-bırak WinForms kontrolü.
    /// C:\Repos PSG WinForms kontrollerini (PulseSweepEditorControl + PulseSegmentEditorControl) DLL'den BİREBİR kullanır
    /// ve C:\Repos Avalonia Signal Editor'ün bağlantılarını kurar:
    /// <list type="bullet">
    ///   <item>Sweep ↔ Pulse editörleri (pulse grubu üretimi, çift yönlü seçim senkronu)</item>
    ///   <item>PA / Filtre-Ön Amfi kazancı ← <see cref="CalibrationContext"/> (seçim yoksa sabit 40 / 20 dB)</item>
    ///   <item>Calculated Tx ← <see cref="CalculatedTxProvider"/> (RVS Tx Vp kontrolünün Provider'ı)</item>
    ///   <item>Plan → <see cref="SignalPlan"/> (ITxSignalSource; RVS Tx Vp ve ölçüm motoru okur)</item>
    /// </list>
    /// </summary>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(PlanChanged))]
    [Description("Signal Editor: sweep segmentleri + pulse segmentleri (PSG), kalibrasyon ve Calculated Tx bağlantılı.")]
    public class SignalEditorControl : UserControl
    {
        private const string LogSource = "Signal Editor";

        private static readonly Color BadgeOk = Color.FromArgb(0x16, 0xA3, 0x4A);
        private static readonly Color BadgeWarn = Color.FromArgb(0xD9, 0x77, 0x06);
        private static readonly Color BadgeError = Color.FromArgb(0xDC, 0x26, 0x26);
        private static readonly Color Subtle = Color.FromArgb(0x64, 0x74, 0x8B);

        private readonly PulseSweepEditorControl _sweep;
        private readonly PulseSegmentEditorControl _pulse;
        private readonly PsgTxSignalSource _txSource;
        private readonly SplitContainer _split;
        private readonly TableLayoutPanel _statusBar;
        private readonly Label _badge, _status, _fs, _pulses;

        private MeasurementCalibrationContext? _calibration;
        private SignalPlanContext? _plan;
        private ICalculatedTxProvider? _calculatedTx;
        private ValidationResult _sweepValidation = ValidationResult.Empty;
        private ValidationResult _pulseValidation = ValidationResult.Empty;
        private bool _initialized;
        private bool _restoring;

        public SignalEditorControl()
        {
            _sweep = new PulseSweepEditorControl { Dock = DockStyle.Fill };
            _pulse = new PulseSegmentEditorControl { Dock = DockStyle.Fill };

            // Signal Editor yalnız planı üretir; gerçek TX ölçüm modülünden gider (C:\Repos ile aynı).
            _pulse.SignalOutput = NullSignalOutput.Instance;
            _pulse.OutputAmplitudeSource = TxAmplitudeSource.PulseAmplitude;
            _pulse.PreviewSource = TxPreviewSource.Output;

            // İki editörü bağla (Sweep "Üret" → Pulse grubu; seçim senkronu).
            _sweep.PulseSegmentEditor = _pulse;

            _txSource = new PsgTxSignalSource(_pulse);

            _split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
            _split.Panel1.Controls.Add(_sweep);
            _split.Panel2.Controls.Add(_pulse);
            _split.SplitterMoved += (s, e) =>
            {
                if (!_splitInitialized || _applyingSplit || _split.Height <= 0 || _split.Panel1Collapsed) return;
                _sweepPercent = Math.Max(10, Math.Min(80, (int)Math.Round(_split.SplitterDistance * 100.0 / _split.Height)));
            };

            // Durum çubuğu: zaman | durum metni ........ FS | PULSES | VALID
            _status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = Subtle, TextAlign = ContentAlignment.MiddleLeft };
            _fs = new Label { AutoSize = true, ForeColor = Subtle, Anchor = AnchorStyles.Right, Margin = new Padding(8, 6, 8, 0) };
            _pulses = new Label { AutoSize = true, ForeColor = Subtle, Anchor = AnchorStyles.Right, Margin = new Padding(0, 6, 8, 0) };
            _badge = new Label { AutoSize = true, ForeColor = Color.White, BackColor = BadgeOk, Padding = new Padding(8, 3, 8, 3), Anchor = AnchorStyles.Right, Text = "VALID" };
            _badge.Font = new Font(_badge.Font, FontStyle.Bold);
            _statusBar = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 30, ColumnCount = 4, Padding = new Padding(4, 2, 4, 2) };
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.Controls.Add(_status, 0, 0);
            _statusBar.Controls.Add(_fs, 1, 0);
            _statusBar.Controls.Add(_pulses, 2, 0);
            _statusBar.Controls.Add(_badge, 3, 0);

            Controls.Add(_split);
            Controls.Add(_statusBar);
            Size = new Size(1200, 820);

            WireEvents();
            // PSG fork'unda (AcousticMeasurements.WinForms.Psg) bu düğmeler artık public özellik.
            _pulse.ShowSendTxButton = false;
            _pulse.ShowGainCalibrationButtons = false;
            ApplyGainProfiles();
            UpdateCounters();
            UpdateValidationBadge();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Pulse planı (segment listesi / waveform / doğrulama) değişti.</summary>
        [Category("Signal Editor")]
        public event EventHandler? PlanChanged;

        /// <summary>Birleşik (sweep + pulse) doğrulama durumu değişti.</summary>
        [Category("Signal Editor")]
        public event EventHandler<ValidationSummaryEventArgs>? ValidationSummaryChanged;

        /// <summary>İşlem mesajları, hatalar, doğrulama uyarıları (log'a yazılabilir).</summary>
        [Category("Signal Editor")]
        public event EventHandler<LogMessageEventArgs>? LogMessage;

        // ═══════════════════════════════════════════════════════════════════
        //  Çalışma anı bağlantıları
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>PA / Filtre-Ön Amfi kazancı bu bağlamdan okunur (Kalibrasyon Arama ile paylaşın). null = sabit 40 / 20 dB.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MeasurementCalibrationContext? CalibrationContext
        {
            get => _calibration;
            set
            {
                if (ReferenceEquals(value, _calibration)) return;
                if (_calibration != null) _calibration.Changed -= OnCalibrationChanged;
                _calibration = value;
                if (_calibration != null) _calibration.Changed += OnCalibrationChanged;
                ApplyGainProfiles();
            }
        }

        /// <summary>Plan bu bağlama bağlanır (RVS Tx Vp "Sinyal planı segmentleri" ve ölçüm motoru buradan okur).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SignalPlanContext? SignalPlan
        {
            get => _plan;
            set
            {
                if (ReferenceEquals(value, _plan)) return;
                _plan?.Detach(_txSource);
                _plan = value;
                _plan?.Attach(_txSource);
            }
        }

        /// <summary>Segmentlerin Calculated Tx(Vp) değerini üreten sağlayıcı (RVS Tx Vp kontrolünün Provider'ı). null = PSG varsayılanı.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ICalculatedTxProvider? CalculatedTxProvider
        {
            get => _calculatedTx;
            set
            {
                _calculatedTx = value;
                _pulse.CalculatedTxProvider = value ?? new DefaultCalculatedTxProvider();
            }
        }

        /// <summary>Sağlayıcının zinciri değişince (RVS Tx Vp ProviderChanged) segment Calculated Tx değerlerini yeniden hesaplatır.</summary>
        public void RefreshCalculatedTx()
        {
            _pulse.CalculatedTxProvider = _calculatedTx ?? new DefaultCalculatedTxProvider();
            _txSource.RaiseChanged();
        }

        /// <summary>Ölçüm modüllerinin okuduğu TX planı.</summary>
        [Browsable(false)]
        public ITxSignalSource TxSource => _txSource;

        /// <summary>
        /// Güncel TX paketi, YAN ETKİSİZ (doğrulama / çizim / olay yok); geçersiz ya da boşsa null.
        /// Sık çağrılan değerlendirmeler bunu kullanmalı — <c>TxSource.BuildTxSignal()</c> doğrulama olayı yayar.
        /// </summary>
        public TxSignalPackage? TryPeekTxSignal() => _pulse.TryPeekTxSignal(_pulse.OutputAmplitudeSource);

        /// <summary>İçteki PSG sweep editörü (gelişmiş kullanım).</summary>
        [Browsable(false)]
        public PulseSweepEditorControl SweepEditor => _sweep;

        /// <summary>İçteki PSG pulse editörü (gelişmiş kullanım: waveform, TX paketi, kaydet/yükle).</summary>
        [Browsable(false)]
        public PulseSegmentEditorControl PulseEditor => _pulse;

        [Browsable(false)]
        public System.Collections.Generic.IReadOnlyList<PulseSegment> Segments => _pulse.Segments;

        /// <summary>Birleşik doğrulama: sweep + pulse hata/uyarı sayısı.</summary>
        [Browsable(false)]
        public bool IsValid => _sweepValidation.ErrorCount + _pulseValidation.ErrorCount == 0;

        /// <summary>Sweep + pulse doğrulama hata sayısı (W4 hazır olma değerlendirmesi için).</summary>
        [Browsable(false)]
        public int ValidationErrorCount => _sweepValidation.ErrorCount + _pulseValidation.ErrorCount;

        /// <summary>Sweep + pulse doğrulama uyarı sayısı.</summary>
        [Browsable(false)]
        public int ValidationWarningCount => _sweepValidation.WarningCount + _pulseValidation.WarningCount;

        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ILogSink LogSink { get; set; } = NullLogSink.Instance;

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: PSG (geçiş)
        // ═══════════════════════════════════════════════════════════════════

        [Category("Signal Editor"), DefaultValue(500000.0), Description("Tüm pulse segmentleri için ortak örnekleme hızı (Sa/s).")]
        public double SampleRate { get => _pulse.SampleRate; set => _pulse.SampleRate = value; }

        [Category("Signal Editor"), DefaultValue(TxAmplitudeSource.PulseAmplitude), Description("TX çıkışında Pulse Amp. veya Calculated Tx kullanılır.")]
        public TxAmplitudeSource OutputAmplitudeSource { get => _pulse.OutputAmplitudeSource; set { _pulse.OutputAmplitudeSource = value; _txSource.RaiseChanged(); } }

        [Category("Signal Editor"), DefaultValue(true), Description("TX Source seçimini kullanıcı değiştirebilsin (TVR gibi sabit kaynakta kapatın).")]
        public bool TxSourceSelectionEnabled { get => _pulse.TxSourceSelectionEnabled; set => _pulse.TxSourceSelectionEnabled = value; }

        [Category("Signal Editor"), DefaultValue(TxPreviewSource.Output), Description("Preview: Output, Pulse Amp., Calculated Tx veya Both.")]
        public TxPreviewSource PreviewSource { get => _pulse.PreviewSource; set => _pulse.PreviewSource = value; }

        [Category("Signal Editor"), DefaultValue(PulsePlotViewMode.TimeDomain), Description("Görünüm: Time Domain, Frequency Plan, Pulse Envelope, Tx Amplitude Profile.")]
        public PulsePlotViewMode PlotViewMode { get => _pulse.PlotViewMode; set => _pulse.PlotViewMode = value; }

        [Category("Signal Editor"), DefaultValue(true), Description("Pulse seçilince plot seçili pulse'a yakınlaşsın.")]
        public bool ZoomOnPulseSelection { get => _pulse.ZoomOnPulseSelection; set => _pulse.ZoomOnPulseSelection = value; }

        [Category("Signal Editor"), DefaultValue(false), Description("Seçili pulse için Start / PW End / PRI End kılavuzları.")]
        public bool ShowPulseGuides
        {
            get => _pulse.ShowPulseGuides;
            set => _pulse.ShowPulseGuides = value;   // fork'taki "Kılavuzlar" düğmesi kendini eşler
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Araç çubuğu (PSG düğmeleri)
        // ═══════════════════════════════════════════════════════════════════

        [Category("Görünüm – Signal Editor"), DefaultValue(false),
         Description("PSG \"TX Gönder\" düğmesi. Signal Editor yalnız plan üretir; TX ölçüm modülünden gider (varsayılan: gizli).")]
        public bool ShowSendTxButton { get => _pulse.ShowSendTxButton; set => _pulse.ShowSendTxButton = value; }

        [Category("Görünüm – Signal Editor"), DefaultValue(false),
         Description("PSG \"PA Kalibrasyon\" ve \"Filter/PreAmplifier\" düğmeleri. Kazançlar Kalibrasyon Arama'dan gelir (varsayılan: gizli).")]
        public bool ShowGainCalibrationButtons { get => _pulse.ShowGainCalibrationButtons; set => _pulse.ShowGainCalibrationButtons = value; }

        [Category("Görünüm – Signal Editor"), DefaultValue(true), Description("\"Kılavuzlar\" (Start / PW End / PRI End) aç-kapa düğmesi.")]
        public bool ShowGuidesButton { get => _pulse.ShowGuidesButton; set => _pulse.ShowGuidesButton = value; }

        [Category("Görünüm – Signal Editor"), DefaultValue(true), Description("\"Hepsini Kaldır\" düğmesi (tüm sweep satırları ve pulse'lar).")]
        public bool ShowClearAllButton { get => _sweep.ShowClearAllButton; set => _sweep.ShowClearAllButton = value; }

        /// <summary>Tüm sweep satırlarını ve pulse'ları kaldırır (onay sormaz). Kaldırılan pulse sayısını döner.</summary>
        public int ClearAll()
        {
            int n = _sweep.ClearAll();
            UpdateCounters();
            Log(LogLevel.Info, $"Hepsi kaldırıldı — {n} pulse silindi, sweep tablosu sıfırlandı.");
            PlanChanged?.Invoke(this, EventArgs.Empty);
            return n;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Görünüm – Signal Editor
        // ═══════════════════════════════════════════════════════════════════

        private bool _showSweep = true, _showStatus = true;
        private int _sweepPercent = 30;

        [Category("Görünüm – Signal Editor"), DefaultValue(true), Description("SWEEP SEGMENTS (bant tarama planı) bölümü.")]
        public bool ShowSweepEditor { get => _showSweep; set { _showSweep = value; ApplyLayout(); } }

        [Category("Görünüm – Signal Editor"), DefaultValue(30), Description("Sweep bölümünün dikey pay yüzdesi (10–80).")]
        public int SweepPanelPercent { get => _sweepPercent; set { _sweepPercent = Math.Max(10, Math.Min(80, value)); ApplyLayout(); } }

        [Category("Görünüm – Signal Editor"), DefaultValue(true), Description("Alt durum çubuğu (son işlem, FS, PULSES, VALID).")]
        public bool ShowStatusBar { get => _showStatus; set { _showStatus = value; ApplyLayout(); } }

        // ═══════════════════════════════════════════════════════════════════
        //  Properties: Davranış
        // ═══════════════════════════════════════════════════════════════════

        [Category("Davranış"), DefaultValue(false),
         Description("Oturum kapanışta kaydedilsin ve açılışta geri yüklensin (%AppData%\\AcousticMeasurements.Production): " +
                     "sweep satırları, pulse segmentleri, görünüm / TX kaynağı / preview / kılavuz / zoom seçimleri ve bölme oranı.")]
        public bool PersistSession { get; set; }

        [Category("Davranış"), DefaultValue("default"), Description("Oturum dosyasının anahtarı.")]
        public string StateKey { get; set; } = "default";

        // ═══════════════════════════════════════════════════════════════════
        //  Düzen
        // ═══════════════════════════════════════════════════════════════════

        private void ApplyLayout()
        {
            _split.Panel1Collapsed = !_showSweep;
            _statusBar.Visible = _showStatus;
            ApplySplitter();
        }

        private void ApplySplitter()
        {
            if (!_showSweep || _split.Height <= 0) return;
            int d = (int)(_split.Height * _sweepPercent / 100.0);
            d = Math.Max(_split.Panel1MinSize, Math.Min(_split.Height - _split.Panel2MinSize - _split.SplitterWidth, d));
            if (d > 0)
            {
                _applyingSplit = true;
                try { _split.SplitterDistance = d; } catch { /* boyut henüz uygun değil */ }
                finally { _applyingSplit = false; }
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (!_splitInitialized && _split.Height > 100)
            {
                _splitInitialized = true;
                ApplySplitter();
            }
        }
        private bool _splitInitialized;
        private bool _applyingSplit;

        // ═══════════════════════════════════════════════════════════════════
        //  Yaşam döngüsü
        // ═══════════════════════════════════════════════════════════════════

        private bool IsDesignTime =>
            DesignMode || LicenseManager.UsageMode == LicenseUsageMode.Designtime || (Site?.DesignMode ?? false);

        private string SessionPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "AcousticMeasurements.Production", $"SignalEditor.{Safe(StateKey)}.pulses.json");

        private string StatePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "AcousticMeasurements.Production", $"SignalEditor.{Safe(StateKey)}.session.json");

        /// <summary>Pulse dışındaki oturum: sweep satırları + kullanıcı seçimleri.</summary>
        internal sealed class SessionState
        {
            public List<PulseSweepEditorControl.SweepRowState>? Sweeps { get; set; }
            public double SweepSampleRate { get; set; }
            public bool? ShowPulseGuides { get; set; }
            public PulsePlotViewMode? PlotViewMode { get; set; }
            public TxPreviewSource? PreviewSource { get; set; }
            public TxAmplitudeSource? OutputAmplitudeSource { get; set; }
            public bool? ZoomOnPulseSelection { get; set; }
            public int? SweepPanelPercent { get; set; }
        }

        private static readonly JsonSerializerOptions StateJson = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private static string Safe(string? key)
        {
            string s = string.IsNullOrWhiteSpace(key) ? "default" : key!.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Start();
            var form = FindForm();
            if (form != null && !_closingHooked)
            {
                _closingHooked = true;
                form.FormClosing += (s, ev) => SaveSession();
            }
        }
        private bool _closingHooked;

        /// <summary>
        /// Oturumu (açıksa) geri yükler. Load'da kendiliğinden çağrılır; kontrol henüz görünmeyen bir sekmedeyse
        /// host erken çağırabilir (ör. RVS Tx Vp segmentleri hemen görsün). Tekrar çağrılması zararsızdır.
        /// </summary>
        public void Start()
        {
            if (IsDesignTime || _initialized) return;
            _initialized = true;
            ApplyLayout();

            if (PersistSession && File.Exists(SessionPath))
            {
                _restoring = true;
                try
                {
                    _pulse.LoadFromJson(SessionPath);
                }
                catch (Exception ex)
                {
                    Log(LogLevel.Warning, "Son oturum (pulse) yüklenemedi: " + ex.Message);
                }
                finally { _restoring = false; }
            }
            if (PersistSession) RestoreState();
        }

        private void RestoreState()
        {
            SessionState? st = null;
            try
            {
                if (File.Exists(StatePath))
                    st = JsonSerializer.Deserialize<SessionState>(File.ReadAllText(StatePath), StateJson);
            }
            catch (Exception ex) { Log(LogLevel.Warning, "Signal Editor seçimleri okunamadı: " + ex.Message); }

            int sweepCount = 0;
            _restoring = true;
            try
            {
                if (st != null)
                {
                    if (st.Sweeps != null && st.Sweeps.Count > 0)
                    {
                        // "Üretildi" işareti yalnız o satırın pulse'ları gerçekten yüklendiyse korunur;
                        // aksi hâlde satır yeniden "Üret"ilebilir (gözlem: sweep yokken pulse'lar sahipsiz kalıyordu).
                        var ids = new HashSet<Guid>(_pulse.Segments.Select(p => p.SourceSweepId));
                        foreach (var row in st.Sweeps)
                        {
                            if (row.IsGenerated && !ids.Contains(row.Segment.Id)) { row.IsGenerated = false; row.IsDirty = false; }
                        }
                        _sweep.SetSweepRows(st.Sweeps, st.SweepSampleRate);
                        sweepCount = st.Sweeps.Count;
                    }
                    if (st.PlotViewMode.HasValue) _pulse.PlotViewMode = st.PlotViewMode.Value;
                    if (st.PreviewSource.HasValue) _pulse.PreviewSource = st.PreviewSource.Value;
                    if (st.OutputAmplitudeSource.HasValue) OutputAmplitudeSource = st.OutputAmplitudeSource.Value;
                    if (st.ZoomOnPulseSelection.HasValue) _pulse.ZoomOnPulseSelection = st.ZoomOnPulseSelection.Value;
                    if (st.ShowPulseGuides.HasValue) ShowPulseGuides = st.ShowPulseGuides.Value;
                    if (st.SweepPanelPercent.HasValue) { _sweepPercent = Math.Max(10, Math.Min(80, st.SweepPanelPercent.Value)); ApplySplitter(); }
                }

                // Sweep tablosunda karşılığı olmayan pulse grupları (eski oturumdan) — kullanıcıyı uyar.
                {
                    var known = new HashSet<Guid>(_sweep.GetSweepRows().Select(r => r.Segment.Id));
                    int orphan = _pulse.Segments.Count(p => !known.Contains(p.SourceSweepId));
                    if (orphan > 0)
                        Log(LogLevel.Warning, $"{orphan} pulse'un sweep satırı yok (eski oturum). \"Hepsini Kaldır\" ile temizleyip yeniden üretebilirsiniz.");
                }
            }
            catch (Exception ex) { Log(LogLevel.Warning, "Signal Editor seçimleri uygulanamadı: " + ex.Message); }
            finally { _restoring = false; }

            if (_pulse.Segments.Count > 0 || sweepCount > 0)
                Log(LogLevel.Info, $"Son oturum geri yüklendi — {sweepCount} sweep satırı, {_pulse.Segments.Count} pulse.");
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Sinyal planı dışa / içe aktarma (ürün şablonu)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Ürün şablonundaki sinyal planı: pulse listesi (PSG dosya biçimi) + sweep satırları.</summary>
        internal sealed class SignalPlanDocument
        {
            public string Schema { get; set; } = "AcousticMeasurements.SignalPlan";
            public double SampleRate { get; set; }
            public JsonElement? Pulses { get; set; }
            public List<PulseSweepEditorControl.SweepRowState>? Sweeps { get; set; }
            public double SweepSampleRate { get; set; }
            public TxAmplitudeSource? OutputAmplitudeSource { get; set; }
        }

        /// <summary>
        /// Geçerli planı JSON olarak verir (ürün şablonu için): PSG pulse listesi + sweep satırları + TX kaynağı.
        /// Pulse listesinde doğrulama hatası varsa <see cref="InvalidOperationException"/>.
        /// </summary>
        public string ExportSignalPlanJson()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "am-signal-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                JsonElement? pulses = null;
                if (_pulse.Segments.Count > 0)
                {
                    _pulse.SaveToJson(tmp);    // geçersiz listeyi kaydetmez (istisna)
                    using var doc = JsonDocument.Parse(File.ReadAllText(tmp));
                    pulses = doc.RootElement.Clone();
                }
                var plan = new SignalPlanDocument
                {
                    SampleRate = _pulse.SampleRate,
                    Pulses = pulses,
                    Sweeps = _sweep.GetSweepRows().ToList(),
                    SweepSampleRate = _sweep.SampleRate,
                    OutputAmplitudeSource = _pulse.OutputAmplitudeSource
                };
                return JsonSerializer.Serialize(plan, StateJson);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        /// <summary>
        /// <see cref="ExportSignalPlanJson"/> çıktısını uygular: pulse listesi ve sweep satırları DEĞİŞTİRİLİR.
        /// Biçim tanınmazsa <see cref="InvalidDataException"/>.
        /// </summary>
        public void ImportSignalPlanJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentNullException(nameof(json));
            SignalPlanDocument? plan;
            try { plan = JsonSerializer.Deserialize<SignalPlanDocument>(json, StateJson); }
            catch (JsonException ex) { throw new InvalidDataException("Sinyal planı okunamadı: " + ex.Message, ex); }
            if (plan == null || plan.Schema != "AcousticMeasurements.SignalPlan") throw new InvalidDataException("Sinyal planı biçimi tanınmadı.");

            string tmp = Path.Combine(Path.GetTempPath(), "am-signal-" + Guid.NewGuid().ToString("N") + ".json");
            _restoring = true;
            try
            {
                if (plan.SampleRate > 0) _pulse.SampleRate = plan.SampleRate;
                if (plan.OutputAmplitudeSource.HasValue) OutputAmplitudeSource = plan.OutputAmplitudeSource.Value;
                _sweep.SetSweepRows(plan.Sweeps ?? new List<PulseSweepEditorControl.SweepRowState>(), plan.SweepSampleRate);
                if (plan.Pulses.HasValue)
                {
                    File.WriteAllText(tmp, plan.Pulses.Value.GetRawText());
                    _pulse.LoadFromJson(tmp);
                }
                else ClearPulsesOnly();
            }
            finally
            {
                _restoring = false;
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            UpdateCounters();
            Log(LogLevel.Info, $"Sinyal planı uygulandı — {_pulse.Segments.Count} pulse, {plan.Sweeps?.Count ?? 0} sweep satırı.");
            PlanChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ClearPulsesOnly()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "am-signal-empty-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(tmp, "[]");
                _pulse.LoadFromJson(tmp);
            }
            catch { /* boş liste yüklenemezse mevcut pulse'lar kalır */ }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        /// <summary>Pulse segmentlerini oturum dosyasına yazar (yalnız <see cref="PersistSession"/> açıksa ve liste geçerliyse).</summary>
        public void SaveSession()
        {
            if (!PersistSession || IsDesignTime) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)!);
                if (_pulse.Segments.Count == 0) { if (File.Exists(SessionPath)) File.Delete(SessionPath); }
                else if (_pulse.ValidationResult.IsValid) _pulse.SaveToJson(SessionPath);

                var st = new SessionState
                {
                    Sweeps = _sweep.GetSweepRows().ToList(),
                    SweepSampleRate = _sweep.SampleRate,
                    ShowPulseGuides = _pulse.ShowPulseGuides,
                    PlotViewMode = _pulse.PlotViewMode,
                    PreviewSource = _pulse.PreviewSource,
                    OutputAmplitudeSource = _pulse.OutputAmplitudeSource,
                    ZoomOnPulseSelection = _pulse.ZoomOnPulseSelection,
                    SweepPanelPercent = _sweepPercent
                };
                File.WriteAllText(StatePath, JsonSerializer.Serialize(st, StateJson));
            }
            catch (Exception ex)
            {
                Log(LogLevel.Warning, "Oturum kaydedilemedi: " + ex.Message);
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kablolama (C:\Repos SignalEditorViewModel / PSG SampleApp ile aynı)
        // ═══════════════════════════════════════════════════════════════════

        private void WireEvents()
        {
            _sweep.PulseGroupGenerated += (s, e) =>
                Log(LogLevel.Info, $"✔ Band {e.SweepRowIndex + 1}: {e.Segments.Count} pulse, toplam {e.ConcatenatedSamples.Length:N0} örnek.");
            _sweep.ErrorOccurred += (s, e) => Log(LogLevel.Error, "Hata: " + e.Message);
            _pulse.ErrorOccurred += (s, e) => Log(LogLevel.Error, "Hata: " + e.Message);

            _sweep.OnActionPerformed += msg => SetStatus(msg);
            _pulse.OnActionPerformed += msg => SetStatus(msg);

            _pulse.SegmentListChanged += (s, e) =>
            {
                UpdateCounters();
                SetStatus($"Segment listesi güncellendi → {e.Kind}, toplam {e.Segments.Count}.");
                PlanChanged?.Invoke(this, EventArgs.Empty);
            };
            _pulse.WaveformChanged += (s, e) =>
            {
                UpdateCounters();
                PlanChanged?.Invoke(this, EventArgs.Empty);
            };

            _sweep.ValidationChanged += (s, e) => { _sweepValidation = e.Result ?? ValidationResult.Empty; UpdateValidationBadge(); };
            _pulse.ValidationChanged += (s, e) => { _pulseValidation = e.Result ?? ValidationResult.Empty; UpdateValidationBadge(); PlanChanged?.Invoke(this, EventArgs.Empty); };

            // Çift yönlü senkron: pulse seçimi kaynak sweep satırını da aktif eder.
            _pulse.SelectedPulseChanged += (s, e) =>
            {
                if (e.Segment == null) return;
                if (e.Segment.SourceSweepId != Guid.Empty &&
                    (_sweep.SelectedSweep == null || _sweep.SelectedSweep.Id != e.Segment.SourceSweepId))
                    _sweep.SelectSweep(e.Segment.SourceSweepId);
                SetStatus($"Pulse seçildi → Band {e.Segment.BandNo}, {e.Segment.Frequency:N0} Hz, PW {e.Segment.PulseWidth:G4} ms, PRI {e.Segment.PulseRepetitionInterval:G4} ms");
            };
            _sweep.SelectedSweepChanged += (s, e) =>
            {
                if (e.Sweep == null) return;
                SetStatus($"Band {e.BandNo} seçildi → {e.Sweep.FStartHz:N0}–{e.Sweep.FStopHz:N0} Hz, step {e.Sweep.FStepHz:N0} Hz" +
                          (e.IsGenerated ? " • generated" : ""));
            };
        }

        private void OnCalibrationChanged(object? sender, EventArgs e)
        {
            if (InvokeRequired) { BeginInvoke(new Action(ApplyGainProfiles)); return; }
            ApplyGainProfiles();
        }

        /// <summary>Bağlamdaki PA / Filtre yanıtlarını PSG editörüne uygular (seçim yoksa sabit 40 / 20 dB).</summary>
        private void ApplyGainProfiles()
        {
            try
            {
                var pa = GainProfileBridge.ToProfile(_calibration?.PowerAmplifierGain, _calibration?.PowerAmplifierSource,
                    GainProfileBridge.DefaultPowerAmplifierGainDb, "Varsayılan sabit 40 dB");
                var filt = GainProfileBridge.ToProfile(_calibration?.FilterPreAmplifierGain, _calibration?.FilterPreAmplifierSource,
                    GainProfileBridge.DefaultFilterPreAmplifierGainDb, "Varsayılan sabit 20 dB");
                _pulse.SetPowerAmplifierGainProfile(pa);
                _pulse.SetFilterPreAmplifierGainProfile(filt);
                _txSource.RaiseChanged();
                if (_initialized && !_restoring)
                    Log(LogLevel.Info, $"Kazançlar güncellendi — PA: {pa.Name} · Filtre/Ön Amfi: {filt.Name}");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, "PA / Filtre kazancı uygulanamadı: " + ex.Message);
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Durum
        // ═══════════════════════════════════════════════════════════════════

        private void UpdateCounters()
        {
            _fs.Text = $"FS  •  {_pulse.SampleRate:N0} Sa/s";
            _pulses.Text = $"PULSES  •  {_pulse.Segments.Count:N0}";
        }

        private ValidationSeverity _lastSeverity = ValidationSeverity.Valid;

        private void UpdateValidationBadge()
        {
            int errors = _sweepValidation.ErrorCount + _pulseValidation.ErrorCount;
            int warnings = _sweepValidation.WarningCount + _pulseValidation.WarningCount;

            ValidationSeverity sev = errors > 0 ? ValidationSeverity.Error : warnings > 0 ? ValidationSeverity.Warning : ValidationSeverity.Valid;
            _badge.Text = sev == ValidationSeverity.Error ? $"ERROR • {errors}" : sev == ValidationSeverity.Warning ? $"WARN • {warnings}" : "VALID";
            _badge.BackColor = sev == ValidationSeverity.Error ? BadgeError : sev == ValidationSeverity.Warning ? BadgeWarn : BadgeOk;

            if (sev != _lastSeverity)
            {
                _lastSeverity = sev;
                if (sev == ValidationSeverity.Error)
                    Log(LogLevel.Error, $"Doğrulama: {errors} hata, {warnings} uyarı. " + FirstIssue());
                else if (sev == ValidationSeverity.Warning)
                    Log(LogLevel.Warning, $"Doğrulama: {warnings} uyarı. " + FirstIssue());
                else
                    Log(LogLevel.Info, "Doğrulama: geçerli.");
            }

            ValidationSummaryChanged?.Invoke(this, new ValidationSummaryEventArgs(errors, warnings));
        }

        private string FirstIssue()
        {
            var issue = _sweepValidation.Issues.Concat(_pulseValidation.Issues)
                .FirstOrDefault(i => i.Severity != ValidationSeverity.Valid);
            return issue == null ? string.Empty : issue.Message;
        }

        private void SetStatus(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            _status.Text = $"{DateTime.Now:HH:mm:ss}  |  {message}";
        }

        private void Log(LogLevel level, string message)
        {
            SetStatus(message);
            var entry = new LogEntry(level, LogSource, message);
            try { LogSink?.Write(entry); } catch { }
            LogMessage?.Invoke(this, new LogMessageEventArgs(entry));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_calibration != null) _calibration.Changed -= OnCalibrationChanged;
                _plan?.Detach(_txSource);
                _txSource.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary><see cref="SignalEditorControl.ValidationSummaryChanged"/> argümanı.</summary>
    public sealed class ValidationSummaryEventArgs : EventArgs
    {
        public ValidationSummaryEventArgs(int errorCount, int warningCount)
        {
            ErrorCount = errorCount;
            WarningCount = warningCount;
        }

        public int ErrorCount { get; }
        public int WarningCount { get; }
        public bool IsValid => ErrorCount == 0;
    }
}
