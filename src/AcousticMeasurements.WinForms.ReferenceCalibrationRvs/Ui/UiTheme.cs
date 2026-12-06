using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>Kart çerçevesinin çizgi türü. <see cref="Theme"/> = <see cref="UiTheme.CardBorderStyle"/>.</summary>
    public enum CardBorderStyle
    {
        Theme,
        Solid,
        Dash,
        Dot,
        DashDot,
        DashDotDot,
        None
    }

    /// <summary>Kart gölgesi. <see cref="Theme"/> = <see cref="UiTheme.CardShadow"/>.</summary>
    public enum CardShadowMode
    {
        Theme,
        On,
        Off
    }

    /// <summary>Durum rozetinin rengi.</summary>
    public enum BadgeKind
    {
        Neutral,
        Info,
        Success,
        Warning,
        Danger
    }

    /// <summary>
    /// Ortak renkler, yazı tipleri ve kart varsayılanları (açık tema, Uretim-Ekranlari.md S-E1). <see cref="Current"/> tek
    /// örnektir; bir özelliği değiştirip <see cref="NotifyChanged"/> çağrılınca açık bütün kartlar ve şeritler yeniden çizilir.
    /// Kartın kendi özelliği (ör. <see cref="CardPanel.BorderColor"/>) doluysa temayı ezer.
    /// </summary>
    public sealed class UiTheme
    {
        /// <summary>Uygulamanın teması. Değiştirdikten sonra <see cref="NotifyChanged"/>.</summary>
        public static UiTheme Current { get; } = new UiTheme();

        /// <summary>Tema değişti (kartlar ve şeritler dinler).</summary>
        public static event EventHandler? Changed;

        /// <summary>Tema özelliklerini değiştirdikten sonra çağırın.</summary>
        public static void NotifyChanged() => Changed?.Invoke(Current, EventArgs.Empty);

        private static float _dpiScale = -1;

        /// <summary>Ekran ölçeği (96 DPI = 1; %150 = 1,5). Sabit piksel değerleri bununla çarpılır.</summary>
        public static float DpiScale
        {
            get
            {
                if (_dpiScale > 0) return _dpiScale;
                try { using var g = Graphics.FromHwnd(IntPtr.Zero); _dpiScale = Math.Max(1f, g.DpiY / 96f); }
                catch { _dpiScale = 1f; }
                return _dpiScale;
            }
        }

        /// <summary>96 DPI'daki piksel değerini ekrana ölçekler.</summary>
        public static int S(int px) => (int)Math.Round(px * DpiScale);

        /// <summary>
        /// Kontrolün arkasındaki gerçek (opak) renk: ebeveyn zincirinde ilk saydam olmayan BackColor. Ebeveyn
        /// <c>Transparent</c> ise (ör. DevHost) siyah boyanmasın diye.
        /// </summary>
        public static Color OpaqueBackColor(Control? c)
        {
            for (var p = c; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return SystemColors.Control;
        }

        // ── Yüzeyler ──
        public Color PageBackColor { get; set; } = Color.FromArgb(244, 245, 247);
        public Color CardBackColor { get; set; } = Color.White;
        public Color SoftBackColor { get; set; } = Color.FromArgb(240, 241, 244);

        // ── Kart çerçevesi ──
        public Color CardBorderColor { get; set; } = Color.FromArgb(216, 219, 224);
        public CardBorderStyle CardBorderStyle { get; set; } = CardBorderStyle.Solid;
        public float CardBorderWidth { get; set; } = 1f;
        public int CardCornerRadius { get; set; } = 10;
        public bool CardShadow { get; set; } = true;
        public Color CardShadowColor { get; set; } = Color.FromArgb(22, 0, 0, 0);

        // ── Metin ──
        public Color TextColor { get; set; } = Color.FromArgb(33, 37, 41);
        public Color MutedTextColor { get; set; } = Color.FromArgb(108, 114, 122);
        public string FontFamily { get; set; } = "Segoe UI";
        public float BaseFontSize { get; set; } = 9f;
        public float TitleFontSize { get; set; } = 10f;

        /// <summary>Kart ikonları için yazı tipi (Windows 10+: Segoe MDL2 Assets; Windows 11: Segoe Fluent Icons da olur).</summary>
        public string IconFontFamily { get; set; } = "Segoe MDL2 Assets";

        // ── Vurgu ve durum renkleri ──
        public Color Accent { get; set; } = Color.FromArgb(24, 95, 165);
        public Color AccentSoft { get; set; } = Color.FromArgb(230, 241, 251);
        public Color SuccessFore { get; set; } = Color.FromArgb(39, 105, 40);
        public Color SuccessBack { get; set; } = Color.FromArgb(226, 242, 222);
        public Color WarningFore { get; set; } = Color.FromArgb(133, 79, 11);
        public Color WarningBack { get; set; } = Color.FromArgb(250, 238, 218);
        public Color DangerFore { get; set; } = Color.FromArgb(163, 45, 45);
        public Color DangerBack { get; set; } = Color.FromArgb(252, 235, 235);
        public Color InfoFore { get; set; } = Color.FromArgb(12, 68, 124);
        public Color InfoBack { get; set; } = Color.FromArgb(230, 241, 251);
        public Color NeutralFore { get; set; } = Color.FromArgb(68, 68, 65);
        public Color NeutralBack { get; set; } = Color.FromArgb(238, 238, 234);

        // ── Tablo ──
        public Color GridHeaderBack { get; set; } = Color.FromArgb(244, 245, 247);
        public Color GridLineColor { get; set; } = Color.FromArgb(232, 234, 237);
        public Color GridAltRowBack { get; set; } = Color.FromArgb(250, 250, 251);
        public Color GridSelectionBack { get; set; } = Color.FromArgb(220, 234, 250);
        public int GridRowHeight { get; set; } = 26;

        // ── Kart vurgu renkleri (ikon zemini / ikon) ──
        public static readonly (Color Back, Color Fore) Blue = (Color.FromArgb(230, 241, 251), Color.FromArgb(12, 68, 124));
        public static readonly (Color Back, Color Fore) Purple = (Color.FromArgb(238, 237, 254), Color.FromArgb(60, 52, 137));
        public static readonly (Color Back, Color Fore) Teal = (Color.FromArgb(225, 245, 238), Color.FromArgb(8, 80, 65));
        public static readonly (Color Back, Color Fore) Amber = (Color.FromArgb(250, 238, 218), Color.FromArgb(99, 56, 6));
        public static readonly (Color Back, Color Fore) Coral = (Color.FromArgb(250, 236, 231), Color.FromArgb(113, 43, 19));
        public static readonly (Color Back, Color Fore) Gray = (Color.FromArgb(241, 239, 232), Color.FromArgb(68, 68, 65));

        /// <summary>Rozet renkleri (ön, arka).</summary>
        public (Color Fore, Color Back) BadgeColors(BadgeKind kind) => kind switch
        {
            BadgeKind.Success => (SuccessFore, SuccessBack),
            BadgeKind.Warning => (WarningFore, WarningBack),
            BadgeKind.Danger => (DangerFore, DangerBack),
            BadgeKind.Info => (InfoFore, InfoBack),
            _ => (NeutralFore, NeutralBack)
        };

        public Font CreateFont(float size, FontStyle style = FontStyle.Regular)
        {
            try { return new Font(FontFamily, size, style); }
            catch (ArgumentException) { return new Font(SystemFonts.MessageBoxFont?.FontFamily ?? System.Drawing.FontFamily.GenericSansSerif, size, style); }
        }

        /// <summary>İkon yazı tipi; makinede yoksa null (kart baş harfi çizer).</summary>
        public Font? CreateIconFont(float size)
        {
            try
            {
                var f = new Font(IconFontFamily, size, FontStyle.Regular, GraphicsUnit.Point);
                if (string.Equals(f.Name, IconFontFamily, StringComparison.OrdinalIgnoreCase)) return f;
                f.Dispose();
            }
            catch (ArgumentException) { }
            return null;
        }

        public static DashStyle ToDashStyle(CardBorderStyle s) => s switch
        {
            CardBorderStyle.Dash => DashStyle.Dash,
            CardBorderStyle.Dot => DashStyle.Dot,
            CardBorderStyle.DashDot => DashStyle.DashDot,
            CardBorderStyle.DashDotDot => DashStyle.DashDotDot,
            _ => DashStyle.Solid
        };

        // ═══════════════════════════════════════════════════════════════════
        //  Hazır biçimlendiriciler
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Düz düğme. <paramref name="primary"/> = vurgu renkli (kart başına bir tane).</summary>
        public void StyleButton(Button b, bool primary = false)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.Padding = new Padding(6, 1, 6, 1);
            b.FlatAppearance.BorderSize = 1;
            if (primary)
            {
                b.BackColor = Accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = Accent;
                b.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(Accent, 0.05f);
                b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(Accent, 0.15f);
            }
            else
            {
                b.BackColor = CardBackColor;
                b.ForeColor = TextColor;
                b.FlatAppearance.BorderColor = CardBorderColor;
                b.FlatAppearance.MouseOverBackColor = SoftBackColor;
                b.FlatAppearance.MouseDownBackColor = GridLineColor;
            }
        }

        /// <summary>Izgara çizgisiz, açık başlıklı, dönüşümlü satırlı tablo.</summary>
        public void StyleGrid(DataGridView g)
        {
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = CardBackColor;
            g.EnableHeadersVisualStyles = false;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = GridLineColor;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = S(30);
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersDefaultCellStyle.BackColor = GridHeaderBack;
            g.ColumnHeadersDefaultCellStyle.ForeColor = MutedTextColor;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeaderBack;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = MutedTextColor;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.DefaultCellStyle.BackColor = CardBackColor;
            g.DefaultCellStyle.ForeColor = TextColor;
            g.DefaultCellStyle.SelectionBackColor = GridSelectionBack;
            g.DefaultCellStyle.SelectionForeColor = TextColor;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = GridAltRowBack;
            g.RowTemplate.Height = S(GridRowHeight);
            g.RowHeadersVisible = false;
        }

        /// <summary>Kart içindeki giriş kutusu.</summary>
        public void StyleTextBox(TextBox t)
        {
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = CardBackColor;
            t.ForeColor = TextColor;
        }

        /// <summary>Yuvarlatılmış dikdörtgen yolu.</summary>
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Max(0, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Rozet çizer (tablo hücresi ya da başka yüzey). Döndürülen: çizilen dikdörtgen.</summary>
        public RectangleF PaintBadge(Graphics g, string text, BadgeKind kind, Font font, PointF location, bool centerVertically = false, float height = 0)
        {
            var (fore, back) = BadgeColors(kind);
            var size = g.MeasureString(text, font);
            float h = height > 0 ? height : size.Height + 2;
            var r = new RectangleF(location.X, centerVertically ? location.Y - h / 2 : location.Y, size.Width + 12, h);
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundRect(r, h / 2))
            using (var b = new SolidBrush(back)) g.FillPath(b, path);
            g.SmoothingMode = old;
            TextRenderer.DrawText(g, text, font, Rectangle.Round(r), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return r;
        }

        /// <summary>
        /// DataGridView sütununu rozet olarak çizer: hücre değeri metin, <paramref name="kindOf"/> o metnin rengini verir.
        /// Bir kez çağırın (CellPainting olayına bağlanır).
        /// </summary>
        public void UseBadgeColumn(DataGridView grid, string columnName, Func<string, BadgeKind> kindOf)
        {
            grid.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null) return;
                if (!string.Equals(grid.Columns[e.ColumnIndex].Name, columnName, StringComparison.Ordinal)) return;
                string text = Convert.ToString(e.FormattedValue) ?? "";
                e.PaintBackground(e.ClipBounds, true);
                if (text.Length > 0)
                {
                    var font = e.CellStyle?.Font ?? grid.Font;
                    using var bold = new Font(font.FontFamily, Math.Max(7f, font.Size - 0.5f), FontStyle.Bold);
                    var b = e.CellBounds;
                    var gs = e.Graphics.Save();
                    e.Graphics.SetClip(b);
                    PaintBadge(e.Graphics, text, kindOf(text), bold, new PointF(b.X + 6, b.Y + b.Height / 2f), centerVertically: true, height: Math.Min(20, b.Height - 6));
                    e.Graphics.Restore(gs);
                }
                e.Handled = true;
            };
        }

        private static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

        /// <summary>Uygulamanın kullandığı durum metinlerinden rozet rengi (GEÇTİ, KALDI, EKSİK, SÜRESİ GEÇMİŞ, Geçerli …).</summary>
        public static BadgeKind KindOfText(string? text)
        {
            string t = (text ?? "").Trim().ToUpper(Tr);
            bool S(string p) => t.StartsWith(p, StringComparison.Ordinal);
            if (S("GEÇERLİ (") || S("EKSİK") || S("UYARI") || S("≤")) return BadgeKind.Warning;
            if (S("KALDI") || S("SÜRESİ GEÇMİŞ") || S("HATALI") || S("GEÇERSİZ")) return BadgeKind.Danger;
            if (S("GEÇTİ") || S("GEÇERLİ") || S("HAZIR") || t == "OK" || S("UYGULANDI")) return BadgeKind.Success;
            if (S("DEĞERLENDİRİLMEDİ") || S("BİLGİ")) return BadgeKind.Info;
            return BadgeKind.Neutral;
        }
    }
}
