namespace DisTxRxOlayAyriForm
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
            textOutput = new System.Windows.Forms.TextBox();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            SuspendLayout();
            //
            // splitContainer1
            //
            splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            splitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal;
            splitContainer1.Panel1.Controls.Add(referenceCalibrationMeasurementControl1);
            splitContainer1.Panel2.Controls.Add(textOutput);
            splitContainer1.Size = new System.Drawing.Size(1384, 911);
            splitContainer1.SplitterDistance = 720;
            splitContainer1.Name = "splitContainer1";
            //
            // referenceCalibrationMeasurementControl1   ← araç kutusundan bırakılan kontrol
            //
            referenceCalibrationMeasurementControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            referenceCalibrationMeasurementControl1.Name = "referenceCalibrationMeasurementControl1";
            referenceCalibrationMeasurementControl1.StateKey = "dis-veri-ayri-form-1";       // ayarlar bu anahtarla saklanır
            referenceCalibrationMeasurementControl1.DigitalRxSensor = true;                 // RX dış sistemin sayısal sensöründen
            referenceCalibrationMeasurementControl1.DaqMaxOutputVp = 10D;                   // DAQ AO sınırı (Vp)
            referenceCalibrationMeasurementControl1.ConfirmWarningsBeforeStart = true;      // MeasurementService de buna uyar
            referenceCalibrationMeasurementControl1.ShowStartButton = false;                // ★ "Ölçümü Başlat" KumandaForm'da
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
            Text = "Ölçüm ayarları — ölçüm KumandaForm'dan başlatılır";
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            splitContainer1.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.SplitContainer splitContainer1;
        private AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl referenceCalibrationMeasurementControl1;
        private System.Windows.Forms.TextBox textOutput;
    }
}
