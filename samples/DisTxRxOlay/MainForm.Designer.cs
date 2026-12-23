namespace DisTxRxOlay
{
    partial class MainForm
    {
        /// <summary>Tasarımcı değişkeni.</summary>
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        // Bu bölümü Visual Studio tasarımcısı üretir: araç kutusundan (Toolbox) ReferenceCalibrationMeasurementControl
        // forma sürüklenip bırakılınca, Özellikler (Properties) penceresinde yapılan ayarlar buraya yazılır.
        // Elle düzenlemeyin; ayarları Özellikler penceresinden değiştirin.
        private void InitializeComponent()
        {
            splitContainer1 = new System.Windows.Forms.SplitContainer();
            referenceCalibrationMeasurementControl1 = new AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl();
            panelBottom = new System.Windows.Forms.TableLayoutPanel();
            flowButtons = new System.Windows.Forms.FlowLayoutPanel();
            buttonSubstitutionResult = new System.Windows.Forms.Button();
            buttonCancel = new System.Windows.Forms.Button();
            labelRx = new System.Windows.Forms.Label();
            textOutput = new System.Windows.Forms.TextBox();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            panelBottom.SuspendLayout();
            flowButtons.SuspendLayout();
            SuspendLayout();
            //
            // splitContainer1
            //
            splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            splitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal;
            splitContainer1.Panel1.Controls.Add(referenceCalibrationMeasurementControl1);
            splitContainer1.Panel2.Controls.Add(panelBottom);
            splitContainer1.Size = new System.Drawing.Size(1384, 911);
            splitContainer1.SplitterDistance = 680;
            splitContainer1.Name = "splitContainer1";
            //
            // referenceCalibrationMeasurementControl1   ← araç kutusundan bırakılan kontrol
            //
            referenceCalibrationMeasurementControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            referenceCalibrationMeasurementControl1.Name = "referenceCalibrationMeasurementControl1";
            referenceCalibrationMeasurementControl1.StateKey = "dis-veri-istasyon-1";       // ayarlar bu anahtarla saklanır
            referenceCalibrationMeasurementControl1.DigitalRxSensor = true;               // ★ RX dış sistemin sayısal sensöründen
            referenceCalibrationMeasurementControl1.DaqMaxOutputVp = 10D;                 // DAQ AO sınırı (Vp)
            referenceCalibrationMeasurementControl1.ConfirmWarningsBeforeStart = true;
            //
            // panelBottom
            //
            panelBottom.ColumnCount = 1;
            panelBottom.RowCount = 2;
            panelBottom.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            panelBottom.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelBottom.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            panelBottom.Controls.Add(flowButtons, 0, 0);
            panelBottom.Controls.Add(textOutput, 0, 1);
            panelBottom.Dock = System.Windows.Forms.DockStyle.Fill;
            panelBottom.Name = "panelBottom";
            //
            // flowButtons
            //
            flowButtons.AutoSize = true;
            flowButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            flowButtons.Controls.Add(buttonSubstitutionResult);
            flowButtons.Controls.Add(buttonCancel);
            flowButtons.Controls.Add(labelRx);
            flowButtons.Name = "flowButtons";
            //
            // buttonSubstitutionResult
            //
            buttonSubstitutionResult.AutoSize = true;
            buttonSubstitutionResult.Name = "buttonSubstitutionResult";
            buttonSubstitutionResult.Text = "Yerine koyma sonucu";
            //
            // buttonCancel
            //
            buttonCancel.AutoSize = true;
            buttonCancel.Enabled = false;
            buttonCancel.Name = "buttonCancel";
            buttonCancel.Text = "İptal";
            //
            // labelRx
            //
            labelRx.AutoSize = true;
            labelRx.Margin = new System.Windows.Forms.Padding(12, 8, 3, 0);
            labelRx.Name = "labelRx";
            labelRx.Text = "RX: —";
            //
            // textOutput
            //
            textOutput.Dock = System.Windows.Forms.DockStyle.Fill;
            textOutput.Font = new System.Drawing.Font("Consolas", 9F);
            textOutput.Multiline = true;
            textOutput.ReadOnly = true;
            textOutput.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            textOutput.WordWrap = false;
            textOutput.Name = "textOutput";
            //
            // MainForm
            //
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1384, 911);
            Controls.Add(splitContainer1);
            Name = "MainForm";
            Text = "Ölçüm istasyonu — TX ve RX dizileri dış sistemden (olay)";
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            flowButtons.ResumeLayout(false);
            flowButtons.PerformLayout();
            panelBottom.ResumeLayout(false);
            panelBottom.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.SplitContainer splitContainer1;
        private AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl referenceCalibrationMeasurementControl1;
        private System.Windows.Forms.TableLayoutPanel panelBottom;
        private System.Windows.Forms.FlowLayoutPanel flowButtons;
        private System.Windows.Forms.Button buttonSubstitutionResult;
        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Label labelRx;
        private System.Windows.Forms.TextBox textOutput;
    }
}
