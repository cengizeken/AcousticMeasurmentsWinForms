using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using AcousticMeasurements.Production.Logging;

namespace AcousticMeasurements.WinForms.Common
{
    /// <summary>
    /// Log kayıtlarını seviye renkleriyle listeleyen kontrol. <see cref="ILogSink"/> olarak doğrudan bağlanabilir;
    /// herhangi bir iş parçacığından yazılabilir (UI'ya güvenle aktarılır).
    /// </summary>
    [ToolboxItem(true)]
    [Description("Seviye renkli log görünümü (ILogSink).")]
    public class LogView : UserControl, ILogSink
    {
        private readonly ListView _list;
        private readonly ContextMenuStrip _menu;
        private int _maxEntries = 2000;

        public LogView()
        {
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                HideSelection = false
            };
            _list.Columns.Add("Zaman", 95);
            _list.Columns.Add("Seviye", 70);
            _list.Columns.Add("Kaynak", 110);
            _list.Columns.Add("Mesaj", 600);

            _menu = new ContextMenuStrip();
            _menu.Items.Add("Seçiliyi kopyala", null, (s, e) => CopySelected());
            _menu.Items.Add("Tümünü kopyala", null, (s, e) => CopyAll());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Temizle", null, (s, e) => Clear());
            _list.ContextMenuStrip = _menu;

            Controls.Add(_list);
            Size = new Size(600, 150);
            Resize += (s, e) => FitMessageColumn();
        }

        [Category("Davranış"), Description("Tutulacak en fazla kayıt sayısı (eskiler silinir)."), DefaultValue(2000)]
        public int MaxEntries
        {
            get => _maxEntries;
            set => _maxEntries = Math.Max(10, value);
        }

        [Category("Davranış"), Description("Bu seviyenin altındaki kayıtlar gösterilmez."), DefaultValue(LogLevel.Info)]
        public LogLevel MinimumLevel { get; set; } = LogLevel.Info;

        [Category("Davranış"), Description("Yeni kayıtta en alta kaydır."), DefaultValue(true)]
        public bool AutoScrollToEnd { get; set; } = true;

        /// <summary>Kayıt düştüğünde (UI iş parçacığında) tetiklenir.</summary>
        public event EventHandler<LogMessageEventArgs>? EntryAdded;

        public void Write(LogEntry entry)
        {
            if (entry == null || entry.Level < MinimumLevel) return;
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<LogEntry>(Append), entry); }
                catch (InvalidOperationException) { /* tutamaç henüz yok / kapanıyor */ }
                return;
            }
            Append(entry);
        }

        public void Clear() => _list.Items.Clear();

        private void Append(LogEntry entry)
        {
            var item = new ListViewItem(new[]
            {
                entry.Timestamp.ToString("HH:mm:ss.fff"),
                LevelText(entry.Level),
                entry.Source,
                entry.Exception == null ? entry.Message : entry.Message + " — " + entry.Exception.Message
            })
            {
                ForeColor = LevelColor(entry.Level),
                Tag = entry
            };

            _list.BeginUpdate();
            try
            {
                _list.Items.Add(item);
                while (_list.Items.Count > _maxEntries) _list.Items.RemoveAt(0);
            }
            finally { _list.EndUpdate(); }

            if (AutoScrollToEnd) item.EnsureVisible();
            EntryAdded?.Invoke(this, new LogMessageEventArgs(entry));
        }

        private void FitMessageColumn()
        {
            if (_list.Columns.Count < 4) return;
            int used = _list.Columns[0].Width + _list.Columns[1].Width + _list.Columns[2].Width;
            _list.Columns[3].Width = Math.Max(200, _list.ClientSize.Width - used - 4);
        }

        private void CopySelected() => CopyItems(_list.SelectedItems.Cast<ListViewItem>());
        private void CopyAll() => CopyItems(_list.Items.Cast<ListViewItem>());

        private static void CopyItems(IEnumerable<ListViewItem> items)
        {
            var sb = new StringBuilder();
            foreach (var it in items)
                if (it.Tag is LogEntry e) sb.AppendLine(e.ToString());
            if (sb.Length > 0) Clipboard.SetText(sb.ToString());
        }

        private static string LevelText(LogLevel l)
        {
            switch (l)
            {
                case LogLevel.Debug: return "Ayrıntı";
                case LogLevel.Info: return "Bilgi";
                case LogLevel.Warning: return "Uyarı";
                case LogLevel.Error: return "Hata";
                case LogLevel.Missing: return "Eksik";
                default: return l.ToString();
            }
        }

        private static Color LevelColor(LogLevel l)
        {
            switch (l)
            {
                case LogLevel.Debug: return Color.Gray;
                case LogLevel.Warning: return Color.DarkOrange;
                case LogLevel.Error: return Color.Firebrick;
                case LogLevel.Missing: return Color.MediumVioletRed;
                default: return SystemColors.WindowText;
            }
        }
    }
}
