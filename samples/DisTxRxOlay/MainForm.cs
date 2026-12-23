using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;              // TxRxData
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsMeasurementFlow
using DaqTxSayisalRx;                                             // SimulatedWater (yalnız benzetim)

namespace DisTxRxOlay
{
    /// <summary>
    /// Gönder / al DIŞARIDA: TX ve RX dizileri dış sistemin <c>DataReady</c> olayıyla gelir; kütüphane TX'i denetler,
    /// analiz eder, kaydeder (<see cref="RvsMeasurementFlow.Run(RvsCalibrationContext, TxRxData, RvsFlowOptions?, CancellationToken)"/>).
    ///
    /// "Ölçümü Başlat ▶" olayında:
    ///   1. ctx = e.Context                      ölçüm ayarlarının anlık görüntüsü (TX dalgası dahil)
    ///   2. _system.StartMeasurement(…)         dış sisteme kontrolün TX dalgasını ver ve gönder / al'ı başlat
    ///   3. await TxRxData.WaitForAsync(…)      DataReady olayını bekle (zaman aşımı, iptal)
    ///   4. RvsMeasurementFlow.Run(ctx, data)   TX denetimi → analiz → kayıt → sonuç
    /// TVR · RVS bilinen projektör · RVS yerine koyma — üçü de aynı; türü kontrol seçer.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Dış sistem ──────────────────────────────────────────────────────
        // GERÇEK kullanımda: _system = new MyExternalSystem(...);   // SİZİN IExternalTxRxSystem uygulamanız
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IExternalTxRxSystem _system = new SimulatedExternalSystem(Water);

        /// <summary>Gönder / al bu süre içinde bitmezse ölçüm zaman aşımıyla düşer.</summary>
        private static readonly TimeSpan DataTimeout = TimeSpan.FromSeconds(30);

        private CancellationTokenSource? _cts;

        public MainForm()
        {
            InitializeComponent();

            // RX dış sistemin sayısal sensöründen → kontrol de bunu bilmeli (tasarımcıda DigitalRxSensor = true).
            // RX bir DAQ AI'dan geliyorsa false yapın: o zaman RX kazancı Filtre / Ön Amfi kalibrasyonundan alınır.
            referenceCalibrationMeasurementControl1.DigitalRxSensor = true;
            labelRx.Text = "TX + RX: " + _system.Name + " (olay)";

            referenceCalibrationMeasurementControl1.MeasurementRequested += OnMeasurementRequested;
            referenceCalibrationMeasurementControl1.MethodChanged += (s, e) => UpdateButtons();
            buttonSubstitutionResult.Click += (s, e) => FinishSubstitution();
            buttonCancel.Click += (s, e) => _cts?.Cancel();
            Load += (s, e) => UpdateButtons();
        }

        private void UpdateButtons() =>
            buttonSubstitutionResult.Enabled = referenceCalibrationMeasurementControl1.IsSubstitution && _cts == null;

        private async void OnMeasurementRequested(object? sender, MeasurementRequestedEventArgs e)
        {
            if (_cts != null) return;                                   // ölçüm sürüyor
            var ctx = e.Context;                                        // UI iş parçacığında alınmış anlık görüntü
            _cts = new CancellationTokenSource();
            referenceCalibrationMeasurementControl1.Enabled = false;
            buttonCancel.Enabled = true;
            UpdateButtons();
            Write($"── {DateTime.Now:HH:mm:ss} {ctx.MethodDisplayName}");
            try
            {
                var token = _cts.Token;
                var pkg = ctx.TxPackage ?? throw new InvalidOperationException("TX dalgası yok: " + ctx.Validation.ToText());
                double c = ctx.Water != null && ctx.Water.SoundSpeedMps > 0 ? ctx.Water.SoundSpeedMps : 1480.0;

                // 2–3. Olaya ÖNCE abone ol, SONRA başlat: veri çok hızlı gelse bile kaçmaz.
                //      Failed olayı da beklemeyi hata ile bitirir.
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

                // 4. Kütüphane: TX denetimi (kontrolün dalgasıyla aynı mı) → analiz → kayıt → sonuç.
                var options = new RvsFlowOptions { Log = Write };       // TxCheck = Strict (varsayılan)
                RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, options, token));
                Write(r.ToText());
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Ölçüm", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                referenceCalibrationMeasurementControl1.Enabled = true;
                buttonCancel.Enabled = false;
                UpdateButtons();
            }
        }

        /// <summary>Yerine koyma: oturumun referans koşusu + SON test koşusu → M_test(f).</summary>
        private void FinishSubstitution()
        {
            try
            {
                var r = RvsMeasurementFlow.FinishSubstitution(referenceCalibrationMeasurementControl1.GetContext());
                Write(r.ToText());
            }
            catch (Exception ex)
            {
                Write("HATA: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Yerine koyma sonucu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
