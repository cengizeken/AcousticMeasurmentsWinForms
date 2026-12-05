// ─────────────────────────────────────────────────────────────────────────────
// PSG WinForms FORK (C seçeneği, 2026-12-05). Kaynak: C:\Repos …\PulseSignalGenerator\src\WinForms\Helpers\\DgvHelper.cs
// Kopyalanan sürüm: 2026-08-18 14:41 UTC · SHA-256 45a3409d4969b659…  (tam liste: docs/PSG-Fork.md)
// Bu dosya artık BU REPODA geliştirilir; C:\Repos'taki PSG değişiklikleri kendiliğinden gelmez.
// Fork sonrası değişiklikler "[AM]" ile işaretlidir.
// ─────────────────────────────────────────────────────────────────────────────
using System;
using System.Drawing;
using System.Windows.Forms;
using PulseSignalGenerator.Domain.Enums;

namespace AcousticMeasurements.WinForms.Psg.Helpers
{
    /// <summary>
    /// DataGridView sütun oluşturma, güvenli değer okuma ve ortak görsel stil yardımcıları.
    /// </summary>
    internal static class DgvHelper
    {
        public static DataGridViewTextBoxColumn TextColumn(
            string name, string header, int minimumWidth, bool readOnly = false)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                MinimumWidth = minimumWidth,
                Width = minimumWidth,
                FillWeight = Math.Max(40, minimumWidth),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                ReadOnly = readOnly,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle =
                {
                    Alignment = DataGridViewContentAlignment.MiddleRight,
                    Padding = new Padding(4, 0, 4, 0)
                }
            };
        }

        public static DataGridViewComboBoxColumn WindowTypesColumn(
            string name, string header, int minimumWidth)
        {
            var col = new DataGridViewComboBoxColumn
            {
                Name = name,
                HeaderText = header,
                MinimumWidth = minimumWidth,
                Width = minimumWidth,
                FillWeight = Math.Max(50, minimumWidth),
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                FlatStyle = FlatStyle.Flat,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton
            };

            foreach (WindowTypes wt in Enum.GetValues(typeof(WindowTypes)))
                col.Items.Add(wt.ToString());

            return col;
        }

        public static DataGridViewButtonColumn ButtonColumn(string name, string text, int width)
        {
            return new DataGridViewButtonColumn
            {
                Name = name,
                HeaderText = string.Empty,
                Text = text,
                UseColumnTextForButtonValue = true,
                Width = width,
                MinimumWidth = width,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                FlatStyle = FlatStyle.System
            };
        }

        public static double GetDouble(DataGridViewRow row, int colIndex, double defaultValue = 0.0)
        {
            var cell = row.Cells[colIndex];
            if (cell.Value == null || cell.Value == DBNull.Value)
                return defaultValue;

            return double.TryParse(cell.Value.ToString(), out double v) ? v : defaultValue;
        }

        public static WindowTypes GetWindowType(DataGridViewRow row, int colIndex)
        {
            var cell = row.Cells[colIndex];
            if (cell.Value == null) return WindowTypes.None;

            return Enum.TryParse(cell.Value.ToString(), out WindowTypes wt)
                ? wt
                : WindowTypes.None;
        }

        public static void SetDouble(DataGridViewRow row, int colIndex, double value, string format = "G")
        {
            row.Cells[colIndex].Value = value.ToString(format);
        }

        public static void SetWindowType(DataGridViewRow row, int colIndex, WindowTypes wt)
        {
            row.Cells[colIndex].Value = wt.ToString();
        }

        public static void ApplyDefaultStyle(DataGridView dgv)
        {
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.RowHeadersVisible = false;
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;
            // EditOnEnter programatik CurrentCell değişikliklerinde de hücreyi edit moduna sokar.
            // Bu, satır yeniden oluşturma/seçim senkronizasyonu sırasında grid'i kilitleyebilir.
            // Varsayılan WinForms davranışı: hücre seçilir; klavye/F2 ile düzenleme başlar.
            dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.AutoGenerateColumns = false;
            dgv.ScrollBars = ScrollBars.Both;
            dgv.BackgroundColor = Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = Color.FromArgb(226, 230, 236);
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = 36;
            dgv.RowTemplate.Height = 32;

            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(243, 246, 250);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(45, 55, 72);
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(3);

            dgv.DefaultCellStyle.BackColor = Color.White;
            dgv.DefaultCellStyle.ForeColor = Color.FromArgb(42, 48, 58);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 238, 252);
            dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(25, 38, 55);
            dgv.DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Regular);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 252);
            dgv.DefaultCellStyle.NullValue = string.Empty;
        }
    }
}
