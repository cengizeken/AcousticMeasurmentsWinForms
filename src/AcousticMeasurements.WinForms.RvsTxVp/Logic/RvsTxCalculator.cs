using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AcousticMeasurements.SignalChain.Calculation;
using AcousticMeasurements.SignalChain.Calculation.Tracing;
using AcousticMeasurements.SignalChain.Propagation;
using AcousticMeasurements.Ui.RvsTxCalc.Calculation;
using AcousticMeasurements.Ui.RvsTxCalc.ViewModels;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.Shared.Signals;

namespace AcousticMeasurements.WinForms.RvsTxVp.Logic
{
    /// <summary>Hesaplanacak frekansların kaynağı.</summary>
    public enum RvsTxFrequencySource
    {
        /// <summary>Signal Editor'deki pulse planının taşıyıcı frekansları.</summary>
        SignalPlanSegments = 0,

        /// <summary>Seçili cihazların ortak geçerli bandında log-aralıklı tarama (önizleme).</summary>
        CommonBandSweep = 1
    }

    /// <summary>
    /// "RVS için TX Vp Hesaplaması" — UI'SIZ. C:\Repos Ui.RvsTxCalc.ViewModels.RvsTxCalcViewModel'in
    /// BİREBİR mantık taşıması ("mantığı taşı, sunumu yeniden yaz"):
    /// zincir girdileri → <see cref="SignalChainConfigAdapter"/> (C:\Repos, bağlı) → <see cref="SignalChainCalculator"/>
    /// (SignalChain DLL) → sonuç satırları, özet, uyarı, metin rapor, seçili satırın tam hesaplama izi.
    /// <see cref="Provider"/> Signal Editor'e enjekte edilecek kararlı Calculated Tx sağlayıcısıdır.
    /// </summary>
    public sealed class RvsTxCalculator : IDisposable
    {
        private MeasurementCalibrationContext _cal;
        private SignalPlanContext? _plan;
        private SignalChainConfig? _lastConfig;
        private readonly List<RvsTxResultRow> _results = new List<RvsTxResultRow>();
        private readonly List<VtxResult> _rawResults = new List<VtxResult>();
        private bool _suspend;

        public RvsTxCalculator(MeasurementCalibrationContext calibration, SignalPlanContext? signalPlan = null)
        {
            _cal = calibration ?? throw new ArgumentNullException(nameof(calibration));
            _plan = signalPlan;
            _cal.Changed += OnCalibrationChanged;
            if (_plan != null) _plan.Changed += OnPlanChanged;
            RefreshCalibrationStatus();
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Bağlam
        // ═══════════════════════════════════════════════════════════════════

        public MeasurementCalibrationContext Calibration
        {
            get => _cal;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                if (ReferenceEquals(value, _cal)) return;
                _cal.Changed -= OnCalibrationChanged;
                _cal = value;
                _cal.Changed += OnCalibrationChanged;
                RefreshCalibrationStatus();
                Recompute(true);
            }
        }

        public SignalPlanContext? SignalPlan
        {
            get => _plan;
            set
            {
                if (ReferenceEquals(value, _plan)) return;
                if (_plan != null) _plan.Changed -= OnPlanChanged;
                _plan = value;
                if (_plan != null) _plan.Changed += OnPlanChanged;
                Recompute(false);
            }
        }

        /// <summary>Signal Editor'e enjekte edilen KARARLI sağlayıcı örneği.</summary>
        public EngineCalculatedTxProvider Provider { get; } = new EngineCalculatedTxProvider();

        /// <summary>Son geçerli zincir yapılandırması (yoksa null).</summary>
        public SignalChainConfig? LastConfig => _lastConfig;

        // ═══════════════════════════════════════════════════════════════════
        //  Olaylar
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Zincir/hedef değişti → Signal Editor yeniden hesaplatmalı.</summary>
        public event EventHandler? ProviderChanged;

        /// <summary>Sonuçlar / özet / uyarı / rapor güncellendi.</summary>
        public event EventHandler? ResultsUpdated;

        /// <summary>Seçili satırın hesaplama izi güncellendi.</summary>
        public event EventHandler? TraceUpdated;

        /// <summary>Kalibrasyon durum satırları güncellendi.</summary>
        public event EventHandler? CalibrationStatusChanged;

        // ═══════════════════════════════════════════════════════════════════
        //  Zincir girdileri (değişince yeniden hesaplanır)
        // ═══════════════════════════════════════════════════════════════════

        private double _targetVrxVp = 1.5, _distanceM = 1.0, _temperatureC = 20.0, _depthM = 1.0;
        private SpreadingType _spreading = SpreadingType.Spherical;
        private double _daqOutVp = 2.0, _daqInVp = 10.0, _paMaxOutVp = 200.0;
        private double _filterMaxInVp = double.PositiveInfinity, _filterMaxOutVp = double.PositiveInfinity;
        private RvsTxFrequencySource _frequencySource = RvsTxFrequencySource.SignalPlanSegments;

        public double TargetVrxVp { get => _targetVrxVp; set => Set(ref _targetVrxVp, value, true); }
        public double DistanceM { get => _distanceM; set => Set(ref _distanceM, value, true); }
        public double TemperatureC { get => _temperatureC; set => Set(ref _temperatureC, value, true); }
        public double DepthM { get => _depthM; set => Set(ref _depthM, value, true); }
        public SpreadingType Spreading { get => _spreading; set { if (_spreading == value) return; _spreading = value; Changed(true); } }
        public double DaqOutVp { get => _daqOutVp; set => Set(ref _daqOutVp, value, true); }
        public double DaqInVp { get => _daqInVp; set => Set(ref _daqInVp, value, true); }
        public double PaMaxOutVp { get => _paMaxOutVp; set => Set(ref _paMaxOutVp, value, true); }

        /// <summary>Filtre giriş klip sınırı (Vp); ∞ = sınırsız.</summary>
        public double FilterMaxInVp { get => _filterMaxInVp; set => Set(ref _filterMaxInVp, Limit(value), true); }

        /// <summary>Filtre çıkış klip sınırı (Vp); ∞ = sınırsız.</summary>
        public double FilterMaxOutVp { get => _filterMaxOutVp; set => Set(ref _filterMaxOutVp, Limit(value), true); }

        public RvsTxFrequencySource FrequencySource
        {
            get => _frequencySource;
            set { if (_frequencySource == value) return; _frequencySource = value; Changed(false); }
        }

        /// <summary>Girdi değişikliği sonrası kalıcılık için (host kaydeder).</summary>
        public event EventHandler? InputsChanged;

        private void Set(ref double field, double value, bool pushProvider)
        {
            if (field.Equals(value)) return;
            field = value;
            Changed(pushProvider);
        }

        private void Changed(bool pushProvider)
        {
            if (_suspend) return;
            Recompute(pushProvider);
            InputsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Birden çok girdiyi tek hesaplamayla değiştirmek için (ör. kalıcı durum yükleme).</summary>
        public void Batch(Action<RvsTxCalculator> apply, bool recompute = true)
        {
            _suspend = true;
            try { apply(this); }
            finally { _suspend = false; }
            if (recompute) Recompute(true);
        }

        private static double Limit(double v) => (double.IsNaN(v) || v <= 0.0) ? double.PositiveInfinity : v;

        /// <summary>"boş = ∞" metin kuralı (C:\Repos ParseLimit ile aynı).</summary>
        public static double ParseLimit(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return double.PositiveInfinity;
            return double.TryParse(s!.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out double v) && v > 0.0
                ? v
                : double.PositiveInfinity;
        }

        public static string FormatLimit(double v) =>
            double.IsPositiveInfinity(v) ? string.Empty : v.ToString("G", CultureInfo.CurrentCulture);

        // ═══════════════════════════════════════════════════════════════════
        //  Durum / çıktı
        // ═══════════════════════════════════════════════════════════════════

        public string HydrophoneStatus { get; private set; } = string.Empty;
        public string ProjectorStatus { get; private set; } = string.Empty;
        public string PowerAmplifierStatus { get; private set; } = string.Empty;
        public string FilterPreAmplifierStatus { get; private set; } = string.Empty;

        public string Summary { get; private set; } = "HAZIR DEĞİL";
        public bool IsReady { get; private set; }
        public string Status { get; private set; } =
            "Hedef Vrx ve zincir parametrelerini girin. Kalibrasyonda Hidrofon + Projektör + PA seçili olmalı.";
        public string? WarningMessage { get; private set; }
        public bool HasWarning => !string.IsNullOrWhiteSpace(WarningMessage);
        public string ReportText { get; private set; } = string.Empty;

        /// <summary>Özet seviyesi (rozet rengi): 0 = uygun, 1 = düşük marjin / uyarı, 2 = ulaşılamıyor / hata / hazır değil.</summary>
        public int SummaryLevel { get; private set; } = 2;

        public IReadOnlyList<RvsTxResultRow> Results => _results;
        public IReadOnlyList<VtxResult> RawResults => _rawResults;

        // ── Hesaplama izi (seçili sonuç satırı) ──────────────────────────────
        private int _selectedIndex = -1;
        public string TraceHeader { get; private set; } = "Tam hesaplama izi";
        public string TraceText { get; private set; } = "Bir sonuç satırı seçin.";

        public int SelectedResultIndex
        {
            get => _selectedIndex;
            set
            {
                int v = value < 0 || value >= _results.Count ? -1 : value;
                if (v == _selectedIndex) return;
                _selectedIndex = v;
                UpdateTrace();
            }
        }

        public RvsTxResultRow? SelectedResult => _selectedIndex >= 0 && _selectedIndex < _results.Count ? _results[_selectedIndex] : null;

        // ═══════════════════════════════════════════════════════════════════
        //  Hesap
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>"Hesapla" düğmesi.</summary>
        public void Calculate() => Recompute(true);

        private void OnCalibrationChanged(object? sender, EventArgs e)
        {
            RefreshCalibrationStatus();
            Recompute(true);
        }

        // Plan değişince YALNIZ görüntü tablosu tazelenir (sağlayıcı kararlı).
        private void OnPlanChanged(object? sender, EventArgs e) => Recompute(false);

        private void RefreshCalibrationStatus()
        {
            HydrophoneStatus = "Hidrofon (RX): " + _cal.HydrophoneSource;
            ProjectorStatus = "Projektör (TX): " + _cal.ProjectorSource;
            PowerAmplifierStatus = "Güç Amfisi (PA): " + _cal.PowerAmplifierSource;
            FilterPreAmplifierStatus = "Filtre/Ön Yükselteç: " + (_cal.FilterPreAmplifierGain != null
                ? _cal.FilterPreAmplifierSource
                : $"Seçilmedi — sabit {SignalChainConfigAdapter.DefaultPreAmpGainDb:F0} dB kullanılır.");
            CalibrationStatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private RvsTxParameters BuildParameters() => new RvsTxParameters
        {
            TargetVrxVp = TargetVrxVp,
            DistanceM = DistanceM,
            TemperatureC = TemperatureC,
            DepthM = DepthM,
            Spreading = Spreading,
            DaqOutVp = DaqOutVp,
            DaqInVp = DaqInVp,
            PaMaxOutVp = PaMaxOutVp,
            FilterMaxInVp = FilterMaxInVp,
            FilterMaxOutVp = FilterMaxOutVp
        };

        public void Recompute(bool pushProvider)
        {
            try
            {
                RecomputeCore(pushProvider);
            }
            finally
            {
                ResultsUpdated?.Invoke(this, EventArgs.Empty);
            }
        }

        private void RecomputeCore(bool pushProvider)
        {
            // 1) Zorunlu kalibrasyonlar seçili mi?
            if (!SignalChainConfigAdapter.CanBuild(_cal))
            {
                IsReady = false;
                Summary = "HAZIR DEĞİL";
                SummaryLevel = 2;
                WarningMessage = "Kalibrasyonda Hidrofon, Projektör ve Güç Amfisi (PA) seçili olmalı.";
                Status = "Zorunlu kalibrasyon seçimi eksik.";
                ClearResults();
                _lastConfig = null;
                Provider.Clear();
                if (pushProvider) ProviderChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            // 2) Girdi doğrulama.
            if (!(TargetVrxVp > 0.0) || !(DistanceM > 0.0) || !(DaqOutVp > 0.0) ||
                !(DaqInVp > 0.0) || !(PaMaxOutVp > 0.0) || !(TemperatureC > -273.0))
            {
                IsReady = false;
                Summary = "GİRDİ HATASI";
                SummaryLevel = 2;
                WarningMessage = "Hedef Vrx, mesafe, DAQ çıkış/giriş ve PA max çıkış pozitif olmalı.";
                return;
            }

            // 3) Zinciri kur + sağlayıcıyı güncelle.
            SignalChainConfig config;
            try
            {
                config = SignalChainConfigAdapter.Build(_cal, BuildParameters());
            }
            catch (Exception ex)
            {
                IsReady = false;
                Summary = "HATA";
                SummaryLevel = 2;
                WarningMessage = "Zincir kurulamadı: " + ex.Message;
                _lastConfig = null;
                ClearResults();
                Provider.Clear();
                if (pushProvider) ProviderChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            Provider.Update(config, TargetVrxVp);
            _lastConfig = config;
            IsReady = true;
            if (pushProvider) ProviderChanged?.Invoke(this, EventArgs.Empty);

            // 4) Görüntü tablosu + rapor.
            IReadOnlyList<double> freqs = ResolveFrequencies(config);
            if (freqs.Count == 0)
            {
                ClearResults();
                Summary = "FREKANS YOK";
                SummaryLevel = 1;
                WarningMessage = FrequencySource == RvsTxFrequencySource.SignalPlanSegments
                    ? "Sinyal planı boş. Signal Editor'de pulse segmentleri oluşturun ya da 'Ortak bant taraması'nı seçin."
                    : "Seçili cihazların ortak geçerli frekans bandı yok.";
                Status = "Calculated Tx sağlayıcısı hazır; görüntülenecek frekans yok.";
                return;
            }

            var calculator = new SignalChainCalculator(config, enableTrace: false);
            var results = calculator.Calculate(freqs, TargetVrxVp);
            BindResults(results);

            try
            {
                ReportText = SignalChainReport.BuildText(config, results, TargetVrxVp).Replace("\n", Environment.NewLine);
            }
            catch { ReportText = string.Empty; }

            UpdateSummary(results);

            _selectedIndex = -1;
            SelectedResultIndex = _results.Count > 0 ? 0 : -1;   // ilk satırın izini göster
        }

        private void ClearResults()
        {
            _results.Clear();
            _rawResults.Clear();
            ReportText = string.Empty;
            _selectedIndex = -1;
            UpdateTrace();
        }

        private IReadOnlyList<double> ResolveFrequencies(SignalChainConfig config)
        {
            if (FrequencySource == RvsTxFrequencySource.SignalPlanSegments)
            {
                var source = _plan?.Source;
                if (source == null) return Array.Empty<double>();
                return source.Segments
                    .Select(s => s.Frequency)
                    .Where(f => f > 0.0 && !double.IsNaN(f) && !double.IsInfinity(f))
                    .Distinct()
                    .OrderBy(f => f)
                    .ToList();
            }

            // Ortak bant taraması (önizleme) — ekstrapolasyonsuz.
            var range = config.GetCommonFrequencyRange();
            if (!(range.Min_Hz > 0.0) || !(range.Max_Hz > range.Min_Hz))
                return Array.Empty<double>();
            return LogSpace(range.Min_Hz, range.Max_Hz, 12);
        }

        private static IReadOnlyList<double> LogSpace(double startHz, double stopHz, int pointsPerDecade)
        {
            double logStart = Math.Log10(startHz);
            double logStop = Math.Log10(stopHz);
            int count = Math.Max(2, (int)Math.Ceiling((logStop - logStart) * pointsPerDecade) + 1);
            double step = (logStop - logStart) / (count - 1);
            var list = new List<double>(count);
            for (int i = 0; i < count; i++)
                list.Add(Math.Pow(10.0, logStart + i * step));
            return list;
        }

        private void BindResults(IReadOnlyList<VtxResult> results)
        {
            _results.Clear();
            _rawResults.Clear();
            _rawResults.AddRange(results);
            foreach (var r in results)
            {
                _results.Add(new RvsTxResultRow
                {
                    FrequencyKHz = r.Frequency_Hz / 1000.0,
                    CalculatedTxVp = r.Vtx_Vp,
                    AmplifierOutputVp = r.AmplifierOutput_Vp,
                    ActualVrxVp = r.ActualVrx_Vp,
                    DeviationDb = r.TargetDeviation_dB,
                    TvrDb = r.Tvr_dB,
                    RvsDb = r.Rvs_dB,
                    TotalLossDb = r.TotalLoss_dB,
                    DaqOutputMargin = FormatMargin(r.DaqOutputMargin_dB),
                    AmplifierMargin = FormatMargin(r.AmplifierOutputMargin_dB),
                    Status = DescribeStatus(r)
                });
            }
        }

        private void UpdateSummary(IReadOnlyList<VtxResult> results)
        {
            int total = results.Count;
            int clamped = results.Count(r => r.IsClamped);
            int warned = results.Count(r => r.HasWarning && !r.IsClamped);
            int extrapolated = results.Count(r => r.HasExtrapolation);

            if (clamped > 0)
            {
                Summary = $"{clamped}/{total} ULAŞILAMIYOR";
                SummaryLevel = 2;
                WarningMessage = $"{total} frekansın {clamped} tanesinde hedef Vrx'e ulaşılamıyor " +
                                 "(DAQ/amfi çıkışına kırpıldı). Mesafeyi azaltın, daha güçlü amfi kullanın " +
                                 "veya hedef Vrx'i düşürün.";
            }
            else if (warned > 0)
            {
                Summary = $"{total} FREKANS · {warned} DÜŞÜK MARJİN";
                SummaryLevel = 1;
                WarningMessage = $"{warned} frekansta marjin 6 dB altında.";
            }
            else
            {
                Summary = $"{total} FREKANS · UYGUN";
                SummaryLevel = 0;
                WarningMessage = extrapolated > 0
                    ? $"{extrapolated} frekans kalibrasyon bandı dışında (ekstrapole edildi)."
                    : null;
            }

            Status = $"{total} frekans hesaplandı. Calculated Tx(Vp) Signal Editor'e canlı aktarıldı.";
        }

        public static string FormatMargin(double marginDb)
        {
            if (double.IsPositiveInfinity(marginDb)) return "∞";
            if (double.IsNaN(marginDb)) return "—";
            return marginDb.ToString("F1", CultureInfo.CurrentCulture) + " dB";
        }

        public static string DescribeStatus(VtxResult r)
        {
            string text;
            switch (r.Status)
            {
                case VtxStatus.Ok: text = "Uygun"; break;
                case VtxStatus.ClampedToDaqOutput: text = "DAQ çıkışına kırpıldı"; break;
                case VtxStatus.ClampedToAmplifierOutput: text = "Amfi çıkışına kırpıldı"; break;
                case VtxStatus.TargetExceedsInputLimit: text = "Hedef giriş sınırını aşıyor"; break;
                case VtxStatus.PreAmplifierInputOverload: text = "Ön yükselteç aşırı yükte"; break;
                case VtxStatus.InvalidLevel: text = "Geçersiz seviye"; break;
                default: text = r.Status.ToString(); break;
            }

            if (r.HasExtrapolation) text += " [ekstrapole]";
            else if (r.Status == VtxStatus.Ok && r.HasWarning) text += " [düşük marjin]";
            return text;
        }

        /// <summary>Seçili satır için TAM hesaplama izini üretir (motor o frekansta enableTrace ile yeniden çalışır).</summary>
        private void UpdateTrace()
        {
            var sel = SelectedResult;
            if (_lastConfig == null || sel == null)
            {
                TraceHeader = "Tam hesaplama izi";
                TraceText = "Bir sonuç satırı seçin.";
                TraceUpdated?.Invoke(this, EventArgs.Empty);
                return;
            }

            double f = sel.FrequencyKHz * 1000.0;
            try
            {
                var trace = new SignalChainCalculator(_lastConfig, enableTrace: true).Calculate(f, TargetVrxVp).Trace;
                if (trace == null)
                {
                    TraceHeader = "Tam hesaplama izi";
                    TraceText = "İz üretilemedi.";
                }
                else
                {
                    TraceHeader =
                        $"f = {f.ToString("F1", CultureInfo.CurrentCulture)} Hz  ·  " +
                        $"Hedef Vrx = {TargetVrxVp.ToString("F4", CultureInfo.CurrentCulture)} Vp  ·  " +
                        $"{trace.Steps.Count} adım";
                    TraceText = TraceTextFormatter.FormatFull(trace).Replace("\n", Environment.NewLine);
                }
            }
            catch (Exception ex)
            {
                TraceHeader = "Tam hesaplama izi";
                TraceText = "İz hatası: " + ex.Message;
            }

            TraceUpdated?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            _cal.Changed -= OnCalibrationChanged;
            if (_plan != null) _plan.Changed -= OnPlanChanged;
        }
    }
}
