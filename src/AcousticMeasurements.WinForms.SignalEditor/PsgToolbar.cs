using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.SignalEditor
{
    /// <summary>
    /// PSG editörlerinin araç çubuğunu (ToolStrip, özel alan) kontrol ağacından bulur. Bulunan araç çubuğunda
    /// öğeler gizlenip gösterilebilir ve yeni öğe eklenebilir. Öğeler GÖRÜNEN METİNLERİYLE eşlenir
    /// ("TX Gönder", "PA Kalibrasyon", "Filter/PreAmplifier"). C:\Repos'ta metin değişirse yalnız ilgili
    /// gizleme etkisiz kalır.
    /// NOT: ToolStripItem.Visible gösterilmemiş kontrolde false okunur; bu yüzden <c>Available</c> kullanılır.
    /// </summary>
    internal static class PsgToolbar
    {
        public static ToolStrip? Find(Control root)
        {
            var queue = new Queue<Control>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c is ToolStrip ts && !(c is StatusStrip)) return ts;
                foreach (Control child in c.Controls) queue.Enqueue(child);
            }
            return null;
        }

        public static void SetAvailable(ToolStrip? ts, string text, bool available)
        {
            if (ts == null) return;
            foreach (ToolStripItem item in ts.Items)
                if (string.Equals(item.Text, text, StringComparison.Ordinal))
                    item.Available = available;
            TidySeparators(ts);
        }

        /// <summary>Başta/sonda kalan ve art arda gelen ayırıcıları gizler.</summary>
        public static void TidySeparators(ToolStrip ts)
        {
            bool previousWasSeparatorOrStart = true;
            ToolStripSeparator? lastShownSeparator = null;
            foreach (ToolStripItem item in ts.Items)
            {
                if (item is ToolStripSeparator sep)
                {
                    bool show = !previousWasSeparatorOrStart;
                    sep.Available = show;
                    if (show) { previousWasSeparatorOrStart = true; lastShownSeparator = sep; }
                    continue;
                }
                if (!item.Available) continue;
                previousWasSeparatorOrStart = false;
                lastShownSeparator = null;
            }
            if (lastShownSeparator != null) lastShownSeparator.Available = false;
        }

        /// <summary>Bizim eklediğimiz öğelerin işareti.</summary>
        public const string AddedTag = "AcousticMeasurements.Added";

        public static void Append(ToolStrip? ts, params ToolStripItem[] items)
        {
            if (ts == null) return;
            var sep = new ToolStripSeparator { Tag = AddedTag };
            ts.Items.Add(sep);
            foreach (var i in items) { i.Tag ??= AddedTag; ts.Items.Add(i); }
        }
    }
}
