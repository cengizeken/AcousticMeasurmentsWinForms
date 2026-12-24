namespace DisTxRxOlayAyriForm
{
    partial class KumandaForm
    {
        /// <summary>Tasarımcı değişkeni.</summary>
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            tableLayout = new System.Windows.Forms.TableLayoutPanel();
            labelReadiness = new System.Windows.Forms.Label();
            flowButtons = new System.Windows.Forms.FlowLayoutPanel();
            buttonStart = new System.Windows.Forms.Button();
            buttonCancel = new System.Windows.Forms.Button();
            buttonSubstitutionResult = new System.Windows.Forms.Button();
            textResult = new System.Windows.Forms.TextBox();
            tableLayout.SuspendLayout();
            flowButtons.SuspendLayout();
            SuspendLayout();
            //
            // tableLayout
            //
            tableLayout.ColumnCount = 1;
            tableLayout.RowCount = 3;
            tableLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            tableLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            tableLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayout.Controls.Add(labelReadiness, 0, 0);
            tableLayout.Controls.Add(flowButtons, 0, 1);
            tableLayout.Controls.Add(textResult, 0, 2);
            tableLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayout.Name = "tableLayout";
            //
            // labelReadiness
            //
            labelReadiness.AutoSize = true;
            labelReadiness.Margin = new System.Windows.Forms.Padding(6, 8, 6, 4);
            labelReadiness.Name = "labelReadiness";
            labelReadiness.Text = "Hazır olma: —";
            //
            // flowButtons
            //
            flowButtons.AutoSize = true;
            flowButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            flowButtons.Controls.Add(buttonStart);
            flowButtons.Controls.Add(buttonCancel);
            flowButtons.Controls.Add(buttonSubstitutionResult);
            flowButtons.Name = "flowButtons";
            //
            // buttonStart
            //
            buttonStart.AutoSize = true;
            buttonStart.Enabled = false;
            buttonStart.Name = "buttonStart";
            buttonStart.Text = "Ölçümü Başlat ▶";
            //
            // buttonCancel
            //
            buttonCancel.AutoSize = true;
            buttonCancel.Enabled = false;
            buttonCancel.Name = "buttonCancel";
            buttonCancel.Text = "İptal";
            //
            // buttonSubstitutionResult
            //
            buttonSubstitutionResult.AutoSize = true;
            buttonSubstitutionResult.Enabled = false;
            buttonSubstitutionResult.Name = "buttonSubstitutionResult";
            buttonSubstitutionResult.Text = "Yerine koyma sonucu";
            //
            // textResult
            //
            textResult.Dock = System.Windows.Forms.DockStyle.Fill;
            textResult.Font = new System.Drawing.Font("Consolas", 9F);
            textResult.Multiline = true;
            textResult.ReadOnly = true;
            textResult.ScrollBars = System.Windows.Forms.ScrollBars.Both;
            textResult.WordWrap = false;
            textResult.Name = "textResult";
            //
            // KumandaForm
            //
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(560, 420);
            Controls.Add(tableLayout);
            Name = "KumandaForm";
            StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            Text = "Kumanda — Ölçümü Başlat";
            flowButtons.ResumeLayout(false);
            flowButtons.PerformLayout();
            tableLayout.ResumeLayout(false);
            tableLayout.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayout;
        private System.Windows.Forms.Label labelReadiness;
        private System.Windows.Forms.FlowLayoutPanel flowButtons;
        private System.Windows.Forms.Button buttonStart;
        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Button buttonSubstitutionResult;
        private System.Windows.Forms.TextBox textResult;
    }
}
