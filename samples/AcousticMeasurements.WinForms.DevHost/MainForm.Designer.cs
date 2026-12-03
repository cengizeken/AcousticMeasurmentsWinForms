#nullable disable

namespace AcousticMeasurements.WinForms.DevHost
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            splitMain = new System.Windows.Forms.SplitContainer();
            tabs = new System.Windows.Forms.TabControl();
            tabCoreLibs = new System.Windows.Forms.TabPage();
            gridCoreLibs = new System.Windows.Forms.DataGridView();
            tabRvsMethods = new System.Windows.Forms.TabPage();
            listRvsMethods = new System.Windows.Forms.ListBox();
            panelTop = new System.Windows.Forms.Panel();
            btnRefresh = new System.Windows.Forms.Button();
            logView = new AcousticMeasurements.WinForms.Common.LogView();
            ((System.ComponentModel.ISupportInitialize)splitMain).BeginInit();
            splitMain.Panel1.SuspendLayout();
            splitMain.Panel2.SuspendLayout();
            splitMain.SuspendLayout();
            tabs.SuspendLayout();
            tabCoreLibs.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)gridCoreLibs).BeginInit();
            tabRvsMethods.SuspendLayout();
            panelTop.SuspendLayout();
            SuspendLayout();
            //
            // splitMain
            //
            splitMain.Dock = System.Windows.Forms.DockStyle.Fill;
            splitMain.Location = new System.Drawing.Point(0, 40);
            splitMain.Name = "splitMain";
            splitMain.Orientation = System.Windows.Forms.Orientation.Horizontal;
            //
            // splitMain.Panel1
            //
            splitMain.Panel1.Controls.Add(tabs);
            //
            // splitMain.Panel2
            //
            splitMain.Panel2.Controls.Add(logView);
            splitMain.Size = new System.Drawing.Size(1000, 620);
            splitMain.SplitterDistance = 430;
            splitMain.TabIndex = 1;
            //
            // tabs
            //
            tabs.Controls.Add(tabCoreLibs);
            tabs.Controls.Add(tabRvsMethods);
            tabs.Dock = System.Windows.Forms.DockStyle.Fill;
            tabs.Location = new System.Drawing.Point(0, 0);
            tabs.Name = "tabs";
            tabs.SelectedIndex = 0;
            tabs.Size = new System.Drawing.Size(1000, 430);
            tabs.TabIndex = 0;
            //
            // tabCoreLibs
            //
            tabCoreLibs.Controls.Add(gridCoreLibs);
            tabCoreLibs.Location = new System.Drawing.Point(4, 24);
            tabCoreLibs.Name = "tabCoreLibs";
            tabCoreLibs.Padding = new System.Windows.Forms.Padding(3);
            tabCoreLibs.Size = new System.Drawing.Size(992, 402);
            tabCoreLibs.TabIndex = 0;
            tabCoreLibs.Text = "Çekirdek Kütüphaneler";
            tabCoreLibs.UseVisualStyleBackColor = true;
            //
            // gridCoreLibs
            //
            gridCoreLibs.AllowUserToAddRows = false;
            gridCoreLibs.AllowUserToDeleteRows = false;
            gridCoreLibs.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            gridCoreLibs.Dock = System.Windows.Forms.DockStyle.Fill;
            gridCoreLibs.Location = new System.Drawing.Point(3, 3);
            gridCoreLibs.Name = "gridCoreLibs";
            gridCoreLibs.ReadOnly = true;
            gridCoreLibs.RowHeadersVisible = false;
            gridCoreLibs.Size = new System.Drawing.Size(986, 396);
            gridCoreLibs.TabIndex = 0;
            //
            // tabRvsMethods
            //
            tabRvsMethods.Controls.Add(listRvsMethods);
            tabRvsMethods.Location = new System.Drawing.Point(4, 24);
            tabRvsMethods.Name = "tabRvsMethods";
            tabRvsMethods.Padding = new System.Windows.Forms.Padding(3);
            tabRvsMethods.Size = new System.Drawing.Size(992, 402);
            tabRvsMethods.TabIndex = 1;
            tabRvsMethods.Text = "RVS Yöntemleri";
            tabRvsMethods.UseVisualStyleBackColor = true;
            //
            // listRvsMethods
            //
            listRvsMethods.Dock = System.Windows.Forms.DockStyle.Fill;
            listRvsMethods.Location = new System.Drawing.Point(3, 3);
            listRvsMethods.Name = "listRvsMethods";
            listRvsMethods.Size = new System.Drawing.Size(986, 396);
            listRvsMethods.TabIndex = 0;
            //
            // panelTop
            //
            panelTop.Controls.Add(btnRefresh);
            panelTop.Dock = System.Windows.Forms.DockStyle.Top;
            panelTop.Location = new System.Drawing.Point(0, 0);
            panelTop.Name = "panelTop";
            panelTop.Padding = new System.Windows.Forms.Padding(6);
            panelTop.Size = new System.Drawing.Size(1000, 40);
            panelTop.TabIndex = 0;
            //
            // btnRefresh
            //
            btnRefresh.AutoSize = true;
            btnRefresh.Dock = System.Windows.Forms.DockStyle.Left;
            btnRefresh.Location = new System.Drawing.Point(6, 6);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new System.Drawing.Size(110, 28);
            btnRefresh.TabIndex = 0;
            btnRefresh.Text = "Yeniden tara";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            //
            // logView
            //
            logView.Dock = System.Windows.Forms.DockStyle.Fill;
            logView.Location = new System.Drawing.Point(0, 0);
            logView.Name = "logView";
            logView.Size = new System.Drawing.Size(1000, 186);
            logView.TabIndex = 0;
            //
            // MainForm
            //
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1000, 660);
            Controls.Add(splitMain);
            Controls.Add(panelTop);
            Name = "MainForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "AcousticMeasurements WinForms DevHost";
            splitMain.Panel1.ResumeLayout(false);
            splitMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitMain).EndInit();
            splitMain.ResumeLayout(false);
            tabs.ResumeLayout(false);
            tabCoreLibs.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)gridCoreLibs).EndInit();
            tabRvsMethods.ResumeLayout(false);
            panelTop.ResumeLayout(false);
            panelTop.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.SplitContainer splitMain;
        private System.Windows.Forms.TabControl tabs;
        private System.Windows.Forms.TabPage tabCoreLibs;
        private System.Windows.Forms.DataGridView gridCoreLibs;
        private System.Windows.Forms.TabPage tabRvsMethods;
        private System.Windows.Forms.ListBox listRvsMethods;
        private System.Windows.Forms.Panel panelTop;
        private System.Windows.Forms.Button btnRefresh;
        private AcousticMeasurements.WinForms.Common.LogView logView;
    }
}
