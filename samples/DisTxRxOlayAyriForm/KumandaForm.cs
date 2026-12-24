using System;
using System.Windows.Forms;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // RvsFlowResult

namespace DisTxRxOlayAyriForm
{
    /// <summary>
    /// "Ölçümü Başlat" BAŞKA BİR FORMDA. Bu form ölçüm ayarlarını bilmez; yalnız <see cref="MeasurementService"/>'i çağırır.
    /// Kontrolün hazır olma durumunu izlemek için kontrolün olaylarına abone olur (butonların açık / kapalı olması için).
    /// </summary>
    public partial class KumandaForm : Form
    {
        private readonly MeasurementService _service;
        private readonly ReferenceCalibrationMeasurementControl _control;

        public KumandaForm(MeasurementService service, ReferenceCalibrationMeasurementControl control)
        {
            InitializeComponent();
            _service = service;
            _control = control;

            buttonStart.Click += async (s, e) =>
            {
                RvsFlowResult? r = await _service.MeasureAsync(this);   // ayarlar kontrolden, mesajlar bu formun önünde
                if (r != null) textResult.Text = r.ToText().Replace("\n", Environment.NewLine);
            };
            buttonCancel.Click += (s, e) => _service.Cancel();
            buttonSubstitutionResult.Click += (s, e) =>
            {
                RvsFlowResult? r = _service.FinishSubstitution(this);
                if (r != null) textResult.Text = r.ToText().Replace("\n", Environment.NewLine);
            };

            // Buton durumları: kontrolün hazır olma durumu, ölçüm türü / yöntemi ve ölçümün sürüp sürmediği.
            _control.ReadinessChanged += OnControlChanged;
            _control.MethodChanged += OnControlChanged;
            _service.StateChanged += OnControlChanged;
            FormClosed += (s, e) =>
            {
                _control.ReadinessChanged -= OnControlChanged;
                _control.MethodChanged -= OnControlChanged;
                _service.StateChanged -= OnControlChanged;
            };
            Load += (s, e) => UpdateUi();
        }

        private void OnControlChanged(object? sender, EventArgs e) => UpdateUi();

        private void UpdateUi()
        {
            if (IsDisposed) return;
            buttonStart.Enabled = _service.CanStart;
            buttonCancel.Enabled = _service.IsRunning;
            buttonSubstitutionResult.Enabled = _service.CanFinishSubstitution;
            labelReadiness.Text = _service.IsRunning
                ? "Ölçüm sürüyor…"
                : "Hazır olma: " + _control.ReadinessState + " — " + _control.Report.Summary;
        }
    }
}
