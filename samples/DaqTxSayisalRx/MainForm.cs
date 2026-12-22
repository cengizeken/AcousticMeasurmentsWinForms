using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;           // IDaqTx, IRxSource, ExternalRxSource, TxSettings
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;    // RvsMeasurementFlow

namespace DaqTxSayisalRx
{
    /// <summary>
    /// Kontrol (ReferenceCalibrationMeasurementControl) araç kutusundan forma bırakıldı — bkz. MainForm.Designer.cs.
    /// Bu dosya SİZİN kodunuz: donanımı bağlar, "Ölçümü Başlat ▶" olayında ölçümü yürütür, sonucu gösterir.
    /// TVR · RVS bilinen projektör · RVS yerine koyma — üçü de aynı olaydan geçer; türü kontrol seçer.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Donanım ─────────────────────────────────────────────────────────
        // GERÇEK kullanımda yalnız bu satırları değiştirin (arayüzler ve RX kaynakları kütüphanede: Measurement.Acquisition):
        //   _tx = new MyDaqTx(myDaqDriver);                         // SİZİN IDaqTx adaptörünüz
        //   _rx = new ExternalRxSource(new MySensorAdapter(...));   // ya da ExternalRxSource.FromDelegates(...)
        //   RX'i DAQ AI'dan almak için: _rx = new DaqRxSource(myDaqAi, "ai0", 0, 10) ve tasarımcıda DigitalRxSensor = false
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IDaqTx _tx = new SimulatedDaqTx(Water);
        private readonly IRxSource _rx = new ExternalRxSource(new SimulatedSensor(Water) { SampleRateHz = 250_000, SensorGainDb = 20 });
        private readonly TxSettings _txSettings = new TxSettings { AoChannel = "ao0", PreRecordSec = 0.05, TailMarginSec = 0.02 };

        private CancellationTokenSource? _cts;

        public MainForm()
        {
            InitializeComponent();

            // RX sayısal ise kontrol de bunu bilmeli (tasarımcıda DigitalRxSensor = true). Kod ile güvenceye alın:
            referenceCalibrationMeasurementControl1.DigitalRxSensor = _rx.IsDigital;
            labelRx.Text = $"TX: {_tx.Model} · RX: {_rx.Name} ({(_rx.IsDigital ? "sayısal" : "DAQ AI")})";

            // Kontrolün "Ölçümü Başlat ▶" düğmesi: hazır olma listesi izin veriyorsa bu olay gelir.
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
                var options = new RvsFlowOptions { Tx = _txSettings, Log = Write };
                RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, _tx, _rx, options, token));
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
