using System;
using System.Collections.Generic;
using System.Drawing;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Başlık satırının yerleşim hesabı (saf aritmetik; WinForms'a bağlı değil, test edilebilir).
    ///
    /// Satır 1:  [grup][grup]…  [rozet][özet (esnek)]          [sağ düğmeler]
    /// Sığmayan gruplar alt satırlara kayar (sola dayalı). Rozet ve sağ düğmeler HER ZAMAN satır 1'de ve görünür kalır;
    /// daralınca önce özet kısalır (… ile), sonra gizlenir, sonra gruplar alt satıra iner. İlk grup bile rozet + düğmelerle
    /// sığmıyorsa satır 1'de yalnız rozet ve düğmeler kalır.
    ///
    /// Tüm boyutlar "dış" boyuttur (kenar boşlukları dahil). Bir grup (etiket + kutu) hiçbir zaman bölünmez.
    /// </summary>
    internal static class HeaderFlowLayout
    {
        internal sealed class Result
        {
            /// <summary>Her grubun öğelerinin dış dikdörtgenleri (yükseklik = satır yüksekliği).</summary>
            public List<Rectangle[]> Groups { get; } = new List<Rectangle[]>();
            public Rectangle Badge { get; set; }
            /// <summary>Özetin dış dikdörtgeni; gösterilmiyorsa Width = 0.</summary>
            public Rectangle Summary { get; set; }
            public bool SummaryShown => Summary.Width > 0;
            public List<Rectangle> Right { get; } = new List<Rectangle>();
            public int Height { get; set; }
            public int LineCount { get; set; }
        }

        /// <param name="width">Kullanılabilir genişlik (iç).</param>
        /// <param name="groups">Görünür gruplar; her grup öğelerinin dış boyutları.</param>
        /// <param name="badge">Rozetin dış boyutu; Size.Empty = yok.</param>
        /// <param name="summary">Özetin tercih edilen dış boyutu; Size.Empty = yok.</param>
        /// <param name="minSummaryWidth">Bundan dar kalırsa özet gizlenir.</param>
        /// <param name="right">Sağa dayalı düğmelerin dış boyutları (soldan sağa).</param>
        public static Result Compute(int width, IList<Size[]> groups, Size badge, Size summary, int minSummaryWidth, IList<Size> right)
        {
            width = Math.Max(0, width);
            var r = new Result();
            int rightW = 0; foreach (var s in right) rightW += s.Width;
            int fixedW = badge.Width + rightW;                       // satır 1'de her zaman yer alacaklar (özet hariç)
            bool hasStatus = fixedW > 0 || summary.Width > 0;

            // ── Grupları satırlara dağıt ─────────────────────────────────
            var lineOf = new int[groups.Count];
            var xOf = new int[groups.Count];
            int line = 0, x = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                int gw = 0; foreach (var s in groups[i]) gw += s.Width;
                int reserve = line == 0 ? fixedW : 0;
                if (x > 0 && x + gw + reserve > width) { line++; x = 0; reserve = 0; }
                if (line == 0 && x == 0 && gw + reserve > width && hasStatus) { line = 1; x = 0; }   // satır 1 = yalnız durum
                lineOf[i] = line; xOf[i] = x;
                x += gw;
            }
            int lines = groups.Count == 0 ? 1 : lineOf[groups.Count - 1] + 1;
            if (hasStatus && lines < 1) lines = 1;

            // ── Satır yükseklikleri ──────────────────────────────────────
            var lineH = new int[lines];
            for (int i = 0; i < groups.Count; i++) foreach (var s in groups[i]) lineH[lineOf[i]] = Math.Max(lineH[lineOf[i]], s.Height);
            lineH[0] = Math.Max(lineH[0], Math.Max(badge.Height, summary.Height));
            foreach (var s in right) lineH[0] = Math.Max(lineH[0], s.Height);
            var lineY = new int[lines];
            for (int l = 1; l < lines; l++) lineY[l] = lineY[l - 1] + lineH[l - 1];

            for (int i = 0; i < groups.Count; i++)
            {
                var rects = new Rectangle[groups[i].Length];
                int gx = xOf[i];
                for (int k = 0; k < rects.Length; k++)
                {
                    rects[k] = new Rectangle(gx, lineY[lineOf[i]], groups[i][k].Width, lineH[lineOf[i]]);
                    gx += groups[i][k].Width;
                }
                r.Groups.Add(rects);
            }

            // ── Satır 1: rozet (grupların ardından) · özet (esnek) · sağ düğmeler (sağa dayalı) ──
            int x0 = 0;
            for (int i = 0; i < groups.Count; i++)
                if (lineOf[i] == 0) { int gw = 0; foreach (var s in groups[i]) gw += s.Width; x0 = Math.Max(x0, xOf[i] + gw); }
            int rightX = Math.Max(x0 + badge.Width, width - rightW);           // taşma yoksa sağa dayalı
            r.Badge = new Rectangle(x0, 0, badge.Width, lineH[0]);
            int free = rightX - (x0 + badge.Width);
            int sw = Math.Min(summary.Width, Math.Max(0, free));
            if (sw < minSummaryWidth) sw = 0;
            r.Summary = new Rectangle(x0 + badge.Width, 0, sw, lineH[0]);
            int bx = rightX;
            foreach (var s in right) { r.Right.Add(new Rectangle(bx, 0, s.Width, lineH[0])); bx += s.Width; }

            int h = 0; foreach (var v in lineH) h += v;
            r.Height = h;
            r.LineCount = lines;
            return r;
        }
    }
}
