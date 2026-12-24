using System;
using System.Drawing;
using System.Windows.Forms;
using DaqTxSayisalRx;                                             // SimulatedWater (yalnız benzetim)
using DisTxRxOlay;                                                // IExternalTxRxSystem, SimulatedExternalSystem

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// Ölçüm AYARLARININ olduğu form: kontrol burada, kendi "Ölçümü Başlat" butonu gizli (tasarımcıda ShowStartButton = false).
    /// Ölçümü <see cref="KumandaForm"/> başlatır; ikisi de aynı <see cref="MeasurementService"/>'i kullanır.
    /// </summary>
    public partial class MainForm : Form
    {
        // ── Dış sistem ──────────────────────────────────────────────────────
        // GERÇEK kullanımda: _system = new MyExternalSystem(...);   // SİZİN IExternalTxRxSystem uygulamanız
        private static readonly SimulatedWater Water = new SimulatedWater { AcousticGainDb = -10, DelaySec = 1.0 / 1480.0 };
        private readonly IExternalTxRxSystem _system = new SimulatedExternalSystem(Water);

        private readonly MeasurementService _service;
        private KumandaForm? _kumanda;

        public MainForm()
        {
            InitializeComponent();

            _service = new MeasurementService(referenceCalibrationMeasurementControl1, _system);
            _service.Output += (s, text) => Write(text);

            // Kumanda formu: bu formun sahipliğinde (önünde durur, bununla kapanır), sağ kenarına yerleşir.
            Shown += (s, e) =>
            {
                _kumanda = new KumandaForm(_service, referenceCalibrationMeasurementControl1);
                _kumanda.Location = new Point(Right - _kumanda.Width - 24, Top + 80);
                _kumanda.Show(this);
            };
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
