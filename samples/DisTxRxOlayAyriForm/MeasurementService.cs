using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;               // TxRxData
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsMeasurementFlow
using DisTxRxOlay;                                                // IExternalTxRxSystem (ExternalSystem.cs, bağlantılı)

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// Ölçümü YÜRÜTEN sınıf — formlardan bağımsız. Ölçüm ayarları kontrolde, "Ölçümü Başlat" hangi formda olursa olsun
    /// o form yalnız <see cref="MeasureAsync"/>'i çağırır.
    ///
    /// Bu sınıf SİZİN kodunuzdur (kütüphanede değil). İçinde üç adım var:
    ///   1. ctx = control.GetContext()               ölçüm ayarlarının anlık görüntüsü (UI iş parçacığında)
    ///      + hazır mı / uyarılar onaylandı mı         (kontrolün kendi butonu bunu kendisi yapıyordu)
    ///   2. dış sistem: StartMeasurement → DataReady  gönder / al DIŞARIDA; TX ve RX dizileri olayla gelir
    ///   3. RvsMeasurementFlow.Run(ctx, data)         KÜTÜPHANE: TX denetimi → analiz → kayıt → sonuç
    /// </summary>
    public sealed class MeasurementService
    {
        private readonly ReferenceCalibrationMeasurementControl _control;
        private readonly IExternalTxRxSystem _system;
        private CancellationTokenSource? _cts;

        public MeasurementService(ReferenceCalibrationMeasurementControl control, IExternalTxRxSystem system)
        {
            _control = control ?? throw new ArgumentNullException(nameof(control));
            _system = system ?? throw new ArgumentNullException(nameof(system));
        }

        /// <summary>Gönder / al bu süre içinde bitmezse ölçüm zaman aşımıyla düşer.</summary>
        public TimeSpan DataTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>Ölçüm sürüyor.</summary>
        public bool IsRunning => _cts != null;

        /// <summary>Ölçüm başlatılabilir: ölçüm sürmüyor ve kontrolün hazır olma listesi tamam.</summary>
        public bool CanStart => !IsRunning && _control.CanMeasure;

        /// <summary>Yerine koyma sonucu istenebilir (RVS · referans hidrofonla karşılaştırma seçili).</summary>
        public bool CanFinishSubstitution => !IsRunning && _control.IsSubstitution;

        /// <summary><see cref="IsRunning"/> / <see cref="CanStart"/> değişmiş olabilir (UI iş parçacığında tetiklenir).</summary>
        public event EventHandler? StateChanged;

        /// <summary>İlerleme ve sonuç satırları (herhangi bir iş parçacığından gelebilir).</summary>
        public event EventHandler<string>? Output;

        /// <summary>
        /// Ölçümü başlatır ve bitmesini bekler. UI iş parçacığından çağırın (herhangi bir formun butonundan).
        /// Hazır değilse ya da kullanıcı uyarıları onaylamazsa null döner.
        /// </summary>
        /// <param name="owner">Mesaj kutularının sahibi olacak form (butonun bulunduğu form).</param>
        public async Task<RvsFlowResult?> MeasureAsync(IWin32Window? owner = null)
        {
            if (IsRunning) return null;

            // ── 1. Ayarlar + hazır olma ─────────────────────────────────────
            RvsCalibrationContext ctx = _control.GetContext();          // UI iş parçacığında
            if (!ctx.CanMeasure)
            {
                Write("Ölçüme hazır değil:\n" + ctx.Validation.ToText());
                MessageBox.Show(owner, ctx.Validation.ToText(), "Ölçüme hazır değil", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            // Kontrolün kendi butonu uyarıları ConfirmWarningsBeforeStart'a göre soruyordu; başka formdan başlatınca biz soruyoruz.
            if (ctx.State == ReadinessState.ReadyWithWarnings && _control.ConfirmWarningsBeforeStart)
            {
                string text = string.Join(Environment.NewLine, ctx.Validation.Problems.Select(p => "• " + p.Title + ": " + p.Message));
                if (MessageBox.Show(owner, "Uyarılar var:" + Environment.NewLine + Environment.NewLine + text +
                                    Environment.NewLine + Environment.NewLine + "Ölçüme yine de başlansın mı?",
                                    "Ölçümü Başlat", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return null;
            }

            _cts = new CancellationTokenSource();
            _control.Enabled = false;                                   // ölçüm sürerken ayarlar değişmesin
            StateChanged?.Invoke(this, EventArgs.Empty);
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName}");
            try
            {
                RvsFlowResult r = await RunMeasurementAsync(ctx, _cts.Token);
                Write(r.ToText());
                return r;
            }
            catch (OperationCanceledException) { Write("İptal edildi."); return null; }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(owner, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                _control.Enabled = true;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Sürmekte olan ölçümü iptal eder (veri beklenirken ya da analizde).</summary>
        public void Cancel() => _cts?.Cancel();

        /// <summary>Yerine koyma: oturumun referans koşusu + SON test koşusu → M_test(f).</summary>
        public RvsFlowResult? FinishSubstitution(IWin32Window? owner = null)
        {
            try
            {
                var r = RvsMeasurementFlow.FinishSubstitution(_control.GetContext());
                Write(r.ToText());
                return r;
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(owner, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        // ── 2–3. Dış sistem + kütüphane ─────────────────────────────────────
        // DisTxRxOlay/MainForm.OnMeasurementRequested'in try bloğundaki kodun aynısı; yalnız ctx dışarıdan geliyor.
        private async Task<RvsFlowResult> RunMeasurementAsync(RvsCalibrationContext ctx, CancellationToken token)
        {
            var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası yok: " + ctx.Validation.ToText());
            double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;

            // Olaya ÖNCE abone ol, SONRA başlat: veri çok hızlı gelse bile kaçmaz. Failed da beklemeyi bitirir.
            var failed = new TaskCompletionSource<TxRxData>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<Exception> onFailed = (s, ex) => failed.TrySetException(ex);
            _system.Failed += onFailed;
            TxRxData data;
            try
            {
                Task<TxRxData> wait = TxRxData.WaitForAsync(h => _system.DataReady += h, h => _system.DataReady -= h,
                                                            DataTimeout, token);
                _system.StartMeasurement(pkg.Samples, pkg.SampleRate, ctx.TxRxDistanceM / c);
                Write($"Dış sisteme gönderildi: TX {pkg.Samples.Length} örnek · {pkg.SampleRate:0} Sa/s; veri bekleniyor…");
                data = await await Task.WhenAny(wait, failed.Task);
            }
            finally { _system.Failed -= onFailed; }

            // KÜTÜPHANE: TX denetimi (kontrolün dalgasıyla aynı mı) → analiz → kayıt → sonuç.
            var options = new RvsFlowOptions { Log = Write };            // TxCheck = Strict (varsayılan)
            return await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, options, token));
        }

        private void Write(string text) => Output?.Invoke(this, text);
    }
}
