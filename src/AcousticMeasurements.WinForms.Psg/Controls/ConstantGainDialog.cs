// ─────────────────────────────────────────────────────────────────────────────
// PSG WinForms FORK (C seçeneği, 2026-12-05). Kaynak: C:\Repos …\PulseSignalGenerator\src\WinForms\Controls\\ConstantGainDialog.cs
// Kopyalanan sürüm: 2026-08-14 13:21 UTC · SHA-256 11e87bcdb5c6374a…  (tam liste: docs/PSG-Fork.md)
// Bu dosya artık BU REPODA geliştirilir; C:\Repos'taki PSG değişiklikleri kendiliğinden gelmez.
// Fork sonrası değişiklikler "[AM]" ile işaretlidir.
// ─────────────────────────────────────────────────────────────────────────────
using System.Drawing;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.Psg.Controls
{
    internal sealed class ConstantGainDialog : Form
    {
        private readonly NumericUpDown _gain;

        public double GainDb => (double)_gain.Value;

        public ConstantGainDialog(string title, double defaultValue)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(330, 128);
            Font = new Font("Segoe UI", 9f);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 2,
                RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            layout.Controls.Add(new Label
            {
                Text = "Sabit kazanç (dB):",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            decimal initial = (decimal)defaultValue;
            if (initial > 200m) initial = 200m;
            if (initial < -200m) initial = -200m;

            _gain = new NumericUpDown
            {
                DecimalPlaces = 3,
                Minimum = -200m,
                Maximum = 200m,
                Increment = 0.1m,
                Value = initial,
                Dock = DockStyle.Fill,
                TextAlign = HorizontalAlignment.Right
            };
            layout.Controls.Add(_gain, 1, 0);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                AutoSize = true
            };

            var ok = new Button
            {
                Text = "Uygula",
                DialogResult = DialogResult.OK,
                Width = 84,
                Height = 28,
                FlatStyle = FlatStyle.System
            };
            var cancel = new Button
            {
                Text = "İptal",
                DialogResult = DialogResult.Cancel,
                Width = 74,
                Height = 28,
                FlatStyle = FlatStyle.System
            };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            layout.SetColumnSpan(buttons, 2);
            layout.Controls.Add(buttons, 0, 1);

            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
