using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>Kart başlığındaki hazır ikonlar (Segoe MDL2 Assets karakterleri; yoksa başlığın baş harfi).</summary>
    public enum CardIcon
    {
        None,
        Package,
        Ruler,
        Clipboard,
        Tool,
        Report,
        Chart,
        Calculator,
        Folder,
        Info,
        Warning,
        Settings,
        Checklist,
        Microphone,
        Location,
        Lock,
        Barcode
    }

    /// <summary>
    /// Başlıklı kart: beyaz zemin, yuvarlatılmış köşe, ayarlanabilir çerçeve (renk, çizgi türü, kalınlık), isteğe bağlı gölge,
    /// renkli ikon ve başlık. GroupBox yerine kullanılır. İçerik normal alt kontrol olarak eklenir (Dock = Fill çalışır;
    /// başlığın altına yerleşir). Başlığın sağına düğme / rozet koymak için <see cref="HeaderTools"/>.
    /// Boş bırakılan görünüm özellikleri <see cref="UiTheme.Current"/>'ten gelir.
    /// </summary>
    [ToolboxItem(true)]
    [DefaultProperty(nameof(Title))]
    public class CardPanel : Panel
    {
        private string _title = "", _subtitle = "", _iconGlyph = "";
        private CardIcon _icon = CardIcon.None;
        private Color _accent = Color.Empty, _iconBack = Color.Empty, _borderColor = Color.Empty, _cardBack = Color.Empty;
        private CardBorderStyle _borderStyle = CardBorderStyle.Theme;
        private CardShadowMode _shadow = CardShadowMode.Theme;
        private float _borderWidth;
        private int _radius = -1, _headerHeight = 40;
        private bool _showHeader = true;
        private Font? _titleFont, _subtitleFont, _iconFont;
        private bool _fontsBuilt;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            HeaderTools = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, Padding = Padding.Empty, BackColor = Color.Transparent
            };
            HeaderTools.AutoSize = false;
            HeaderTools.ControlAdded += (s, e) =>
            {
                if (e.Control == null) return;
                e.Control.SizeChanged += (s2, e2) => PositionHeaderTools();
                e.Control.VisibleChanged += (s2, e2) => PositionHeaderTools();
                PositionHeaderTools();
            };
            Controls.Add(HeaderTools);
            UiTheme.Changed += OnThemeChanged;
            ApplyBackColor();
        }

        protected override Padding DefaultPadding => new Padding(UiTheme.S(12), UiTheme.S(2), UiTheme.S(12), UiTheme.S(10));

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UiTheme.Changed -= OnThemeChanged;
                DisposeFonts();
            }
            base.Dispose(disposing);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Özellikler
        // ═══════════════════════════════════════════════════════════════════

        [Category("Kart"), DefaultValue(""), Description("Başlık.")]
        public string Title { get => _title; set { _title = value ?? ""; Invalidate(); } }

        [Category("Kart"), DefaultValue(""), Description("Başlığın sağındaki soluk açıklama (ör. \"4 cihaz\").")]
        public string Subtitle { get => _subtitle; set { _subtitle = value ?? ""; Invalidate(); } }

        [Category("Kart"), DefaultValue(CardIcon.None), Description("Başlık ikonu.")]
        public CardIcon Icon { get => _icon; set { _icon = value; Invalidate(); } }

        [Category("Kart"), DefaultValue(""), Description("Özel ikon karakteri (ör. \"\\uE7B8\"); doluysa Icon yerine kullanılır.")]
        public string IconGlyph { get => _iconGlyph; set { _iconGlyph = value ?? ""; Invalidate(); } }

        [Category("Kart"), DefaultValue(typeof(Color), ""), Description("İkon rengi. Boş = tema vurgu rengi.")]
        public Color AccentColor { get => _accent; set { _accent = value; Invalidate(); } }

        [Category("Kart"), DefaultValue(typeof(Color), ""), Description("İkon zemini. Boş = vurgu renginin açığı.")]
        public Color IconBackColor { get => _iconBack; set { _iconBack = value; Invalidate(); } }

        [Category("Kart çerçevesi"), DefaultValue(typeof(Color), ""), Description("Çerçeve rengi. Boş = tema.")]
        public Color BorderColor { get => _borderColor; set { _borderColor = value; Invalidate(); } }

        [Category("Kart çerçevesi"), DefaultValue(CardBorderStyle.Theme), Description("Çerçeve çizgi türü: Solid, Dash, Dot, DashDot, DashDotDot, None.")]
        public CardBorderStyle BorderDashStyle { get => _borderStyle; set { _borderStyle = value; Invalidate(); } }

        [Category("Kart çerçevesi"), DefaultValue(0f), Description("Çerçeve kalınlığı (px). 0 = tema.")]
        public float BorderWidth { get => _borderWidth; set { _borderWidth = Math.Max(0, value); PerformLayout(); Invalidate(); } }

        [Category("Kart çerçevesi"), DefaultValue(-1), Description("Köşe yarıçapı (px). -1 = tema, 0 = köşeli.")]
        public int CornerRadius { get => _radius; set { _radius = value; Invalidate(); } }

        [Category("Kart çerçevesi"), DefaultValue(CardShadowMode.Theme), Description("Gölge.")]
        public CardShadowMode Shadow { get => _shadow; set { _shadow = value; PerformLayout(); Invalidate(); } }

        [Category("Kart"), DefaultValue(typeof(Color), ""), Description("Kart zemini. Boş = tema.")]
        public Color CardBackColor { get => _cardBack; set { _cardBack = value; ApplyBackColor(); Invalidate(); } }

        [Category("Kart"), DefaultValue(true), Description("Başlık şeridi görünsün.")]
        public bool ShowHeader { get => _showHeader; set { _showHeader = value; HeaderTools.Visible = value; PerformLayout(); Invalidate(); } }

        [Category("Kart"), DefaultValue(40), Description("Başlık yüksekliği (px).")]
        public int HeaderHeight { get => _headerHeight; set { _headerHeight = Math.Max(24, value); PerformLayout(); Invalidate(); } }

        /// <summary>Başlığın sağındaki alan: düğme, rozet vb. buraya eklenir.</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public FlowLayoutPanel HeaderTools { get; }

        /// <summary>Vurgu (ikon) renklerini birlikte verir: <c>card.SetAccent(UiTheme.Teal)</c>.</summary>
        public void SetAccent((Color Back, Color Fore) pair)
        {
            _iconBack = pair.Back;
            _accent = pair.Fore;
            Invalidate();
        }

        /// <summary>Çerçeveyi tek seferde ayarlar.</summary>
        public void SetBorder(Color color, CardBorderStyle style = CardBorderStyle.Solid, float width = 1f)
        {
            _borderColor = color;
            _borderStyle = style;
            _borderWidth = width;
            PerformLayout();
            Invalidate();
        }

        // ── Etkin değerler ──
        private static UiTheme T => UiTheme.Current;
        private Color EffBorderColor => _borderColor.IsEmpty ? T.CardBorderColor : _borderColor;
        private CardBorderStyle EffBorderStyle => _borderStyle == CardBorderStyle.Theme ? T.CardBorderStyle : _borderStyle;
        private float EffBorderWidth => EffBorderStyle == CardBorderStyle.None ? 0 : _borderWidth > 0 ? _borderWidth : T.CardBorderWidth;
        private int EffRadius => _radius >= 0 ? _radius : T.CardCornerRadius;
        private bool EffShadow => _shadow == CardShadowMode.Theme ? T.CardShadow : _shadow == CardShadowMode.On;
        private Color EffCardBack => _cardBack.IsEmpty ? T.CardBackColor : _cardBack;
        private Color EffAccent => _accent.IsEmpty ? T.Accent : _accent;
        private Color EffIconBack => !_iconBack.IsEmpty ? _iconBack : Blend(EffAccent, EffCardBack, 0.14f);
        private int ShadowSize => EffShadow ? UiTheme.S(3) : 0;

        /// <summary>Başlık yüksekliği (DPI'ya ve başlık yazı tipine göre).</summary>
        private int EffHeaderHeight
        {
            get
            {
                BuildFonts();
                int byFont = (_titleFont?.Height ?? 16) + UiTheme.S(18);
                int byTools = HeaderTools.Controls.Count > 0 ? HeaderTools.PreferredSize.Height + UiTheme.S(10) : 0;
                return Math.Max(UiTheme.S(_headerHeight), Math.Max(byFont, byTools));
            }
        }

        /// <summary>Başlık + içeriğin tercih edilen yüksekliği (TableLayoutPanel'de AutoSize satır için).</summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            int b = (int)Math.Ceiling(EffBorderWidth);
            int w = proposedSize.Width > 0 && proposedSize.Width < int.MaxValue / 2 ? proposedSize.Width : Width;
            int inner = Math.Max(10, w - Padding.Horizontal - 2 * b - ShadowSize);
            int content = 0;
            foreach (Control c in Controls)
            {
                if (ReferenceEquals(c, HeaderTools) || !c.Visible) continue;
                var ps = c.GetPreferredSize(new Size(inner, 0));
                content = c.Dock == DockStyle.Fill ? Math.Max(content, Math.Max(ps.Height, c.MinimumSize.Height)) : content + ps.Height;
            }
            int h = 2 * b + (_showHeader ? EffHeaderHeight : 0) + Padding.Vertical + content + ShadowSize + 1;
            return new Size(w, Math.Max(h, MinimumSize.Height));
        }

        private static Color Blend(Color fore, Color back, float amount) => Color.FromArgb(
            (int)(back.R + (fore.R - back.R) * amount), (int)(back.G + (fore.G - back.G) * amount), (int)(back.B + (fore.B - back.B) * amount));

        // ═══════════════════════════════════════════════════════════════════
        //  Yerleşim
        // ═══════════════════════════════════════════════════════════════════

        private RectangleF CardRect
        {
            get
            {
                float half = EffBorderWidth / 2f;
                return new RectangleF(half, half, Math.Max(1, Width - 1 - ShadowSize - EffBorderWidth), Math.Max(1, Height - 1 - ShadowSize - EffBorderWidth));
            }
        }

        /// <summary>İçerik alanı: başlığın altı, çerçeve ve Padding içi.</summary>
        public override Rectangle DisplayRectangle
        {
            get
            {
                int b = (int)Math.Ceiling(EffBorderWidth);
                int top = b + (_showHeader ? EffHeaderHeight : 0) + Padding.Top;
                int left = b + Padding.Left;
                int w = Math.Max(0, Width - left - Padding.Right - b - ShadowSize);
                int h = Math.Max(0, Height - top - Padding.Bottom - b - ShadowSize);
                return new Rectangle(left, top, w, h);
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            PositionHeaderTools();
        }

        private void PositionHeaderTools()
        {
            if (HeaderTools.Dock != DockStyle.None) HeaderTools.Dock = DockStyle.None;
            int needW = 0, needH = 0;
            foreach (Control c in HeaderTools.Controls)
            {
                if (!c.Visible) continue;
                var cs = c.AutoSize ? c.PreferredSize : c.Size;
                needW += cs.Width + c.Margin.Horizontal;
                needH = Math.Max(needH, cs.Height + c.Margin.Vertical);
            }
            if (HeaderTools.Width != needW || HeaderTools.Height != needH) HeaderTools.Size = new Size(needW, needH);
            int b = (int)Math.Ceiling(EffBorderWidth);
            int x = Width - ShadowSize - b - UiTheme.S(10) - HeaderTools.Width;
            int y = b + Math.Max(0, (EffHeaderHeight - HeaderTools.Height) / 2);
            if (HeaderTools.Location != new Point(x, y)) HeaderTools.Location = new Point(x, y);
            HeaderTools.BringToFront();
        }

        protected override void OnPaddingChanged(EventArgs e) { base.OnPaddingChanged(e); PerformLayout(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); PositionHeaderTools(); }

        // ═══════════════════════════════════════════════════════════════════
        //  Çizim
        // ═══════════════════════════════════════════════════════════════════

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => OnThemeChanged(sender, e))); } catch (InvalidOperationException) { } return; }
            DisposeFonts();
            ApplyBackColor();
            PerformLayout();
            Invalidate(true);
        }

        private void ApplyBackColor()
        {
            // Alt kontroller BackColor'ı ebeveynden alır → kartın zemini olsun. Köşelerin dışı OnPaintBackground'da ebeveyn rengiyle boyanır.
            base.BackColor = EffCardBack;
        }

        /// <summary>Kartın zemini <see cref="CardBackColor"/> ile verilir; bu özellik tasarımcıda gizlidir.</summary>
        [Browsable(false), EditorBrowsable(EditorBrowsableState.Never), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public override Color BackColor { get => base.BackColor; set { } }

        private void BuildFonts()
        {
            if (_fontsBuilt) return;
            _titleFont = T.CreateFont(T.TitleFontSize, FontStyle.Bold);
            _subtitleFont = T.CreateFont(T.BaseFontSize - 0.5f);
            _iconFont = T.CreateIconFont(11f);
            _fontsBuilt = true;
        }

        private void DisposeFonts()
        {
            _titleFont?.Dispose(); _subtitleFont?.Dispose(); _iconFont?.Dispose();
            _titleFont = _subtitleFont = _iconFont = null;
            _fontsBuilt = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color outside = UiTheme.OpaqueBackColor(Parent);
            using (var ob = new SolidBrush(outside)) g.FillRectangle(ob, ClientRectangle);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = CardRect;
            float rad = UiTheme.S(EffRadius);
            if (EffShadow)
            {
                for (int i = 1; i <= ShadowSize; i++)
                {
                    var sr = new RectangleF(r.X + i * 0.5f, r.Y + i, r.Width, r.Height);
                    using var sp = UiTheme.RoundRect(sr, rad);
                    using var sb = new SolidBrush(Color.FromArgb(Math.Max(4, T.CardShadowColor.A / i), T.CardShadowColor));
                    g.FillPath(sb, sp);
                }
            }
            using (var path = UiTheme.RoundRect(r, rad))
            {
                using (var fb = new SolidBrush(EffCardBack)) g.FillPath(fb, path);
                float bw = EffBorderWidth;
                if (bw > 0)
                {
                    using var pen = new Pen(EffBorderColor, bw) { DashStyle = UiTheme.ToDashStyle(EffBorderStyle) };
                    if (pen.DashStyle != DashStyle.Solid) pen.DashCap = DashCap.Round;
                    g.DrawPath(pen, path);
                }
            }
            if (_showHeader) PaintHeader(g);
        }

        private string? Glyph()
        {
            if (!string.IsNullOrEmpty(_iconGlyph)) return _iconGlyph;
            return _icon switch
            {
                CardIcon.Package => "\uE7B8",
                CardIcon.Ruler => "\uED5E",
                CardIcon.Clipboard => "\uE77F",
                CardIcon.Tool => "\uE90F",
                CardIcon.Report => "\uE9F9",
                CardIcon.Chart => "\uE9D2",
                CardIcon.Calculator => "\uE8EF",
                CardIcon.Folder => "\uE8B7",
                CardIcon.Info => "\uE946",
                CardIcon.Warning => "\uE7BA",
                CardIcon.Settings => "\uE713",
                CardIcon.Checklist => "\uE9D5",
                CardIcon.Microphone => "\uE720",
                CardIcon.Location => "\uE707",
                CardIcon.Lock => "\uE72E",
                CardIcon.Barcode => "\uED14",
                _ => null
            };
        }

        private void PaintHeader(Graphics g)
        {
            BuildFonts();
            int b = (int)Math.Ceiling(EffBorderWidth);
            int x = b + UiTheme.S(12);
            int hh = EffHeaderHeight;
            int midY = b + hh / 2;
            int ic = UiTheme.S(26);
            string? glyph = Glyph();
            if (glyph != null)
            {
                var ir = new RectangleF(x, midY - ic / 2f, ic, ic);
                using (var ip = UiTheme.RoundRect(ir, UiTheme.S(7)))
                using (var ib = new SolidBrush(EffIconBack)) g.FillPath(ib, ip);
                var irr = Rectangle.Round(ir);
                if (_iconFont != null)
                    TextRenderer.DrawText(g, glyph, _iconFont, irr, EffAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                else if (_title.Length > 0 && _titleFont != null)
                    TextRenderer.DrawText(g, _title.Substring(0, 1), _titleFont, irr, EffAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                x += ic + UiTheme.S(8);
            }
            int toolsLeft = HeaderTools.Visible && HeaderTools.Controls.Count > 0 ? HeaderTools.Left - 8 : Width - ShadowSize - b - 12;
            if (_titleFont != null && _title.Length > 0)
            {
                var size = TextRenderer.MeasureText(g, _title, _titleFont);
                var tr = new Rectangle(x, midY - size.Height / 2, Math.Max(0, Math.Min(size.Width, toolsLeft - x)), size.Height);
                TextRenderer.DrawText(g, _title, _titleFont, tr, T.TextColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                x += tr.Width + 10;
            }
            if (_subtitleFont != null && _subtitle.Length > 0 && toolsLeft - x > 20)
            {
                var sr = new Rectangle(x, b, toolsLeft - x, hh);
                TextRenderer.DrawText(g, _subtitle, _subtitleFont, sr, T.MutedTextColor,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
        }

        protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); ApplyBackColor(); Invalidate(); }
        protected override void OnResize(EventArgs eventargs) { base.OnResize(eventargs); PositionHeaderTools(); }
    }
}
