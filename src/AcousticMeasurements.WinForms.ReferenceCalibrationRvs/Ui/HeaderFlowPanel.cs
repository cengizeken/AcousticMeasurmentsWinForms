using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Kontrolün başlık satırı: seçiciler (etiket + kutu grupları), hazır olma rozeti, özet, sağ düğmeler.
    /// Daralınca düğmeler kaybolmaz: önce özet kısalır / gizlenir, sonra seçici grupları alt satıra iner
    /// (<see cref="HeaderFlowLayout"/>). Yükseklik satır sayısına göre kendiliğinden ayarlanır (AutoSize).
    ///
    /// Görünürlüğü <see cref="SetShown"/> ile verin: Control.Visible, form henüz gösterilmemişken false döndüğü için
    /// yerleşim hesabında kullanılamaz.
    /// </summary>
    internal sealed class HeaderFlowPanel : Panel
    {
        private readonly List<Control[]> _groups = new List<Control[]>();
        private readonly List<Control> _right = new List<Control>();
        private readonly Dictionary<Control, bool> _shown = new Dictionary<Control, bool>();
        private Control? _badge;
        private Label? _summary;
        private bool _arranging;

        public HeaderFlowPanel()
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        /// <summary>Özet bu kadar karakter genişliğinden dar kalırsa gizlenir (yazı tipiyle, dolayısıyla DPI ile ölçeklenir).</summary>
        // İç ayar: tasarımcıda görünmez ve Designer.cs'e yazılmaz (WFO1000).
        [Browsable(false), DefaultValue(8), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int MinSummaryChars { get; set; } = 8;

        /// <summary>Bölünmeyen bir grup ekler (ör. "Ölçüm:" etiketi + kutusu).</summary>
        public void AddGroup(params Control[] items) { _groups.Add(items); foreach (var c in items) Adopt(c); }

        public void SetStatus(Control badge, Label summary)
        {
            _badge = badge; _summary = summary;
            Adopt(badge); Adopt(summary);
            summary.AutoSize = false;                                // genişliği yerleşim verir; metin … ile kısalır
            summary.AutoEllipsis = true;
            summary.TextAlign = ContentAlignment.MiddleLeft;
        }

        /// <summary>Sağa dayalı düğme ekler (soldan sağa sırayla).</summary>
        public void AddRight(Control c) { _right.Add(c); Adopt(c); }

        /// <summary>Öğenin görünürlüğü (yerleşim buna göre yapılır).</summary>
        public void SetShown(Control c, bool shown)
        {
            if (_shown.TryGetValue(c, out bool old) && old == shown) return;
            _shown[c] = shown;
            c.Visible = shown;
            PerformLayout();
            Parent?.PerformLayout(this, "Bounds");                   // satır sayısı değişmiş olabilir
        }

        private bool IsShown(Control c) => !_shown.TryGetValue(c, out bool v) || v;

        private void Adopt(Control c)
        {
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left;          // yerleşimi biz yapıyoruz; varsayılan çapalama taşımasın
            c.Dock = DockStyle.None;
            if (!Controls.Contains(c)) Controls.Add(c);
        }

        // ── Ölçüm ────────────────────────────────────────────────────────────

        private static Size Outer(Control c)
        {
            var s = c.AutoSize ? c.GetPreferredSize(Size.Empty) : c.Size;
            return new Size(s.Width + c.Margin.Horizontal, s.Height + c.Margin.Vertical);
        }

        private HeaderFlowLayout.Result Compute(int innerWidth, out List<Control[]> groups, out List<Control> right)
        {
            groups = _groups.Select(g => g.Where(IsShown).ToArray()).Where(g => g.Length > 0).ToList();
            right = _right.Where(IsShown).ToList();
            var gs = groups.Select(g => g.Select(Outer).ToArray()).ToList();
            Size badge = _badge != null && IsShown(_badge) ? Outer(_badge) : Size.Empty;
            Size summary = Size.Empty;
            if (_summary != null && IsShown(_summary))
            {
                var pref = TextRenderer.MeasureText(_summary.Text ?? "", _summary.Font);
                summary = new Size(pref.Width + 8 + _summary.Margin.Horizontal, pref.Height + _summary.Margin.Vertical);
            }
            int minSummary = TextRenderer.MeasureText(new string('a', Math.Max(1, MinSummaryChars)), Font).Width;
            return HeaderFlowLayout.Compute(innerWidth, gs, badge, summary, minSummary, right.Select(Outer).ToList());
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            // TableLayoutPanel'in AutoSize satırı burada sütun genişliğini verir; yoksa mevcut genişlik.
            int w = proposedSize.Width > 0 && proposedSize.Width < int.MaxValue / 2 ? proposedSize.Width : Width;
            var res = Compute(w - Padding.Horizontal, out _, out _);
            return new Size(w, res.Height + Padding.Vertical);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_arranging) return;
            _arranging = true;
            try
            {
                var res = Compute(ClientSize.Width - Padding.Horizontal, out var groups, out var right);
                int ox = Padding.Left, oy = Padding.Top;
                // Satır başına inen grubun sol boşluğu ilk grubunkine eşitlensin (alt satırlar aynı hizadan başlasın).
                int firstLeft = groups.Count > 0 ? groups[0][0].Margin.Left : 0;
                for (int i = 0; i < groups.Count; i++)
                {
                    int shift = i > 0 && res.Groups[i][0].X == 0 ? Math.Max(0, groups[i][0].Margin.Left - firstLeft) : 0;
                    for (int k = 0; k < groups[i].Length; k++) Place(groups[i][k], res.Groups[i][k], ox - shift, oy);
                }
                if (_badge != null && IsShown(_badge)) Place(_badge, res.Badge, ox, oy);
                if (_summary != null && IsShown(_summary))
                {
                    if (res.SummaryShown) { Place(_summary, res.Summary, ox, oy, stretch: true); _summary.Visible = true; }
                    else _summary.Visible = false;               // dar: gizli (rozetin ipucunda tam metin var)
                }
                for (int i = 0; i < right.Count; i++) Place(right[i], res.Right[i], ox, oy);

                int wantH = res.Height + Padding.Vertical;
                if (!AutoSize && Height != wantH) Height = wantH;
            }
            finally { _arranging = false; }
        }

        // Dış dikdörtgen içinde: kenar boşluğu soldan, dikeyde ortala.
        private static void Place(Control c, Rectangle outer, int ox, int oy, bool stretch = false)
        {
            var size = c.AutoSize ? c.GetPreferredSize(Size.Empty) : c.Size;
            int w = stretch ? Math.Max(0, outer.Width - c.Margin.Horizontal) : size.Width;
            int h = size.Height;
            int y = outer.Y + (outer.Height - h) / 2;
            c.SetBounds(ox + outer.X + c.Margin.Left, oy + y, w, h);
        }

        /// <summary>Özet metni değiştiğinde çağırın (AutoSize kapalı olduğu için kendiliğinden yerleşim istemez).</summary>
        public void SummaryChanged() => PerformLayout();
    }
}
