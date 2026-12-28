namespace ReferansSetiY1Benzetim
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

        // Bu bölümü Visual Studio tasarımcısı üretir. Elle düzenlemeyin; ayarları Özellikler penceresinden değiştirin.
        private void InitializeComponent()
        {
            splitMain = new System.Windows.Forms.SplitContainer();
            referenceCalibrationMeasurementControl1 = new AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl();
            panelY1 = new System.Windows.Forms.TableLayoutPanel();
            labelTitle = new System.Windows.Forms.Label();
            labelPositions = new System.Windows.Forms.Label();
            textPositions = new System.Windows.Forms.TextBox();
            labelProjector = new System.Windows.Forms.Label();
            textProjectorName = new System.Windows.Forms.TextBox();
            textProjectorSerial = new System.Windows.Forms.TextBox();
            labelHut = new System.Windows.Forms.Label();
            textHutLabel = new System.Windows.Forms.TextBox();
            labelHutOffset = new System.Windows.Forms.Label();
            numericHutOffset = new System.Windows.Forms.NumericUpDown();
            checkSetupUnchanged = new System.Windows.Forms.CheckBox();
            buttonReference = new System.Windows.Forms.Button();
            buttonHut = new System.Windows.Forms.Button();
            buttonCancel = new System.Windows.Forms.Button();
            buttonOpenFolder = new System.Windows.Forms.Button();
            buttonResults = new System.Windows.Forms.Button();
            buttonLoadHut = new System.Windows.Forms.Button();
            textOutput = new System.Windows.Forms.TextBox();
            ((System.ComponentModel.ISupportInitialize)splitMain).BeginInit();
            splitMain.Panel1.SuspendLayout();
            splitMain.Panel2.SuspendLayout();
            splitMain.SuspendLayout();
            panelY1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numericHutOffset).BeginInit();
            SuspendLayout();
            //
            // splitMain
            //
            splitMain.Dock = System.Windows.Forms.DockStyle.Fill;
            splitMain.FixedPanel = System.Windows.Forms.FixedPanel.Panel2;
            splitMain.Name = "splitMain";
            splitMain.Panel1.Controls.Add(referenceCalibrationMeasurementControl1);
            splitMain.Panel2.Controls.Add(panelY1);
            splitMain.Size = new System.Drawing.Size(1600, 950);
            splitMain.SplitterDistance = 1100;
            //
            // referenceCalibrationMeasurementControl1   ← araç kutusundan bırakılan kontrol
            //
            referenceCalibrationMeasurementControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            referenceCalibrationMeasurementControl1.Name = "referenceCalibrationMeasurementControl1";
            referenceCalibrationMeasurementControl1.StateKey = "y1-benzetim-1";
            referenceCalibrationMeasurementControl1.DaqMaxOutputVp = 10D;
            referenceCalibrationMeasurementControl1.ShowStartButton = false;          // ölçümü "Y1" paneli başlatır
            //
            // panelY1   ← Y1'in yerini tutan panel
            //
            panelY1.ColumnCount = 2;
            panelY1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            panelY1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            panelY1.Dock = System.Windows.Forms.DockStyle.Fill;
            panelY1.Name = "panelY1";
            panelY1.Padding = new System.Windows.Forms.Padding(6);
            panelY1.RowCount = 13;
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            panelY1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            panelY1.Controls.Add(labelTitle, 0, 0);
            panelY1.SetColumnSpan(labelTitle, 2);
            panelY1.Controls.Add(labelPositions, 0, 1);
            panelY1.SetColumnSpan(labelPositions, 2);
            panelY1.Controls.Add(textPositions, 0, 2);
            panelY1.SetColumnSpan(textPositions, 2);
            panelY1.Controls.Add(labelProjector, 0, 3);
            panelY1.SetColumnSpan(labelProjector, 2);
            panelY1.Controls.Add(textProjectorName, 0, 4);
            panelY1.Controls.Add(textProjectorSerial, 1, 4);
            panelY1.Controls.Add(labelHut, 0, 5);
            panelY1.SetColumnSpan(labelHut, 2);
            panelY1.Controls.Add(textHutLabel, 0, 6);
            panelY1.SetColumnSpan(textHutLabel, 2);
            panelY1.Controls.Add(labelHutOffset, 0, 7);
            panelY1.Controls.Add(numericHutOffset, 1, 7);
            panelY1.Controls.Add(checkSetupUnchanged, 0, 8);
            panelY1.SetColumnSpan(checkSetupUnchanged, 2);
            panelY1.Controls.Add(buttonReference, 0, 9);
            panelY1.Controls.Add(buttonHut, 1, 9);
            panelY1.Controls.Add(buttonCancel, 0, 10);
            panelY1.Controls.Add(buttonOpenFolder, 1, 10);
            panelY1.Controls.Add(buttonResults, 0, 11);
            panelY1.Controls.Add(buttonLoadHut, 1, 11);
            panelY1.Controls.Add(textOutput, 0, 12);
            panelY1.SetColumnSpan(textOutput, 2);
            //
            // labelTitle
            //
            labelTitle.AutoSize = true;
            labelTitle.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            labelTitle.Margin = new System.Windows.Forms.Padding(3, 3, 3, 9);
            labelTitle.Name = "labelTitle";
            labelTitle.Text = "Y1 (benzetim) — robot + DAQ + FTDI";
            //
            // labelPositions
            //
            labelPositions.AutoSize = true;
            labelPositions.Name = "labelPositions";
            labelPositions.Text = "Konumlar (her satır: kimlik  d [m])";
            //
            // textPositions
            //
            textPositions.Dock = System.Windows.Forms.DockStyle.Fill;
            textPositions.Font = new System.Drawing.Font("Consolas", 9F);
            textPositions.Multiline = true;
            textPositions.Name = "textPositions";
            textPositions.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            textPositions.Size = new System.Drawing.Size(460, 96);
            textPositions.Text = "K1 1.0\r\nK2 1.5\r\nK3 2.0\r\nK4 2.5";
            //
            // labelProjector
            //
            labelProjector.AutoSize = true;
            labelProjector.Margin = new System.Windows.Forms.Padding(3, 9, 3, 0);
            labelProjector.Name = "labelProjector";
            labelProjector.Text = "Projektör adı · seri no (setin kimliği)";
            //
            // textProjectorName
            //
            textProjectorName.Dock = System.Windows.Forms.DockStyle.Fill;
            textProjectorName.Name = "textProjectorName";
            textProjectorName.Text = "D11";
            //
            // textProjectorSerial
            //
            textProjectorSerial.Dock = System.Windows.Forms.DockStyle.Fill;
            textProjectorSerial.Name = "textProjectorSerial";
            textProjectorSerial.Text = "50923";
            //
            // labelHut
            //
            labelHut.AutoSize = true;
            labelHut.Margin = new System.Windows.Forms.Padding(3, 9, 3, 0);
            labelHut.Name = "labelHut";
            labelHut.Text = "HUT etiketi (kısa ad ve seri no: \"D70 SN777\")";
            //
            // textHutLabel
            //
            textHutLabel.Dock = System.Windows.Forms.DockStyle.Fill;
            textHutLabel.Name = "textHutLabel";
            textHutLabel.Text = "D70 SN777";
            //
            // labelHutOffset
            //
            labelHutOffset.Anchor = System.Windows.Forms.AnchorStyles.Left;
            labelHutOffset.AutoSize = true;
            labelHutOffset.Name = "labelHutOffset";
            labelHutOffset.Text = "Benzetim: HUT, referanstan (dB)";
            //
            // numericHutOffset
            //
            numericHutOffset.DecimalPlaces = 1;
            numericHutOffset.Increment = new decimal(new int[] { 5, 0, 0, 65536 });
            numericHutOffset.Maximum = new decimal(new int[] { 40, 0, 0, 0 });
            numericHutOffset.Minimum = new decimal(new int[] { 40, 0, 0, int.MinValue });
            numericHutOffset.Name = "numericHutOffset";
            numericHutOffset.Value = new decimal(new int[] { 5, 0, 0, 0 });
            //
            // checkSetupUnchanged
            //
            checkSetupUnchanged.AutoSize = true;
            checkSetupUnchanged.Margin = new System.Windows.Forms.Padding(3, 9, 3, 3);
            checkSetupUnchanged.Name = "checkSetupUnchanged";
            checkSetupUnchanged.Text = "Kurulum referans setinden bu yana değişmedi";
            //
            // buttonReference
            //
            buttonReference.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonReference.Height = 34;
            buttonReference.Name = "buttonReference";
            buttonReference.Text = "1 · Referans Seti ölç";
            //
            // buttonHut
            //
            buttonHut.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonHut.Height = 34;
            buttonHut.Name = "buttonHut";
            buttonHut.Text = "2 · HUT ölç";
            //
            // buttonCancel
            //
            buttonCancel.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonCancel.Enabled = false;
            buttonCancel.Name = "buttonCancel";
            buttonCancel.Text = "İptal";
            //
            // buttonOpenFolder
            //
            buttonOpenFolder.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonOpenFolder.Name = "buttonOpenFolder";
            buttonOpenFolder.Text = "Kayıt klasörünü aç";
            //
            // buttonResults
            //
            buttonResults.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonResults.Name = "buttonResults";
            buttonResults.Text = "Sonuç grafiği (M_test)";
            //
            // buttonLoadHut
            //
            buttonLoadHut.Dock = System.Windows.Forms.DockStyle.Fill;
            buttonLoadHut.Name = "buttonLoadHut";
            buttonLoadHut.Text = "Kayıtlı HUT serisini aç…";
            //
            // textOutput
            //
            textOutput.Dock = System.Windows.Forms.DockStyle.Fill;
            textOutput.Font = new System.Drawing.Font("Consolas", 8.5F);
            textOutput.Multiline = true;
            textOutput.Name = "textOutput";
            textOutput.ReadOnly = true;
            textOutput.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            textOutput.WordWrap = false;
            //
            // MainForm
            //
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1600, 950);
            Controls.Add(splitMain);
            Name = "MainForm";
            Text = "Referans Seti · Y1 benzetimi";
            splitMain.Panel1.ResumeLayout(false);
            splitMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitMain).EndInit();
            splitMain.ResumeLayout(false);
            panelY1.ResumeLayout(false);
            panelY1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numericHutOffset).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.SplitContainer splitMain;
        private AcousticMeasurements.WinForms.ReferenceCalibrationRvs.ReferenceCalibrationMeasurementControl referenceCalibrationMeasurementControl1;
        private System.Windows.Forms.TableLayoutPanel panelY1;
        private System.Windows.Forms.Label labelTitle;
        private System.Windows.Forms.Label labelPositions;
        private System.Windows.Forms.TextBox textPositions;
        private System.Windows.Forms.Label labelProjector;
        private System.Windows.Forms.TextBox textProjectorName;
        private System.Windows.Forms.TextBox textProjectorSerial;
        private System.Windows.Forms.Label labelHut;
        private System.Windows.Forms.TextBox textHutLabel;
        private System.Windows.Forms.Label labelHutOffset;
        private System.Windows.Forms.NumericUpDown numericHutOffset;
        private System.Windows.Forms.CheckBox checkSetupUnchanged;
        private System.Windows.Forms.Button buttonReference;
        private System.Windows.Forms.Button buttonHut;
        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Button buttonOpenFolder;
        private System.Windows.Forms.Button buttonResults;
        private System.Windows.Forms.Button buttonLoadHut;
        private System.Windows.Forms.TextBox textOutput;
    }
}
