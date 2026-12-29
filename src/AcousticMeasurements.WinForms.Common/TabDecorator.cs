using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.Common
{
    /// <summary>
    /// Bir <see cref="TabControl"/>'ün sekmelerine simge (Segoe Fluent Icons / Segoe MDL2 Assets karakteri) ve durum noktası
    /// (yeşil / sarı / kırmızı) ekler. Owner-draw kullanmaz: her sekmeye bir resim üretir ve <see cref="TabControl.ImageList"/>'e
    /// koyar; sekmenin kendi çizimi ve tema korunur. Durumun açıklaması sekme ipucunda (<see cref="TabPage.ToolTipText"/>).
    /// Simge yazı tipi yoksa (Windows dışı) yalnız durum noktası çizilir.
    /// </summary>
    public sealed class TabDecorator : IDisposable
    {
        private static readonly Color OkColor = Color.FromArgb(0x16, 0xA3, 0x4A);
        private static readonly Color WarnColor = Color.FromArgb(0xD9, 0x77, 0x06);
        private static readonly Color ErrColor = Color.FromArgb(0xDC, 0x26, 0x26);

        private readonly TabControl _tabs;
        private readonly ImageList _images;
        private readonly Dictionary<TabPage, (string? Glyph, TabStatus Status, string? Tip)> _state = new Dictionary<TabPage, (string?, TabStatus, string?)>();
        // Sekme başına güncel resim (null = resim yok). Liste her değişimde bundan baştan doldurulur.
        private readonly Dictionary<TabPage, Bitmap?> _bitmaps = new Dictionary<TabPage, Bitmap?>();
        private Font? _iconFont;
        private bool _showIcons = true, _showStatus = true;
        private int _px;
        private Color _accent = Color.FromArgb(24, 95, 165), _iconBack = Color.FromArgb(223, 233, 242);

        public TabDecorator(TabControl tabs)
        {
            _tabs = tabs ?? throw new ArgumentNullException(nameof(tabs));
            _px = PixelSize(tabs);
            _images = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(_px, _px), TransparentColor = Color.Transparent };
            _tabs.ImageList = _images;
            _tabs.ShowToolTips = true;
            _tabs.HandleCreated += (s, e) => RescaleIfNeeded();
            _tabs.DpiChangedAfterParent += (s, e) => RescaleIfNeeded();
        }

        /// <summary>Simgeler görünsün.</summary>
        public bool ShowIcons { get => _showIcons; set { if (_showIcons == value) return; _showIcons = value; RebuildAll(); } }

        /// <summary>Durum noktaları görünsün.</summary>
        public bool ShowStatus { get => _showStatus; set { if (_showStatus == value) return; _showStatus = value; RebuildAll(); } }

        /// <summary>Simge rengi (Test Ayarları kartlarındaki vurgu rengi).</summary>
        public Color Accent { get => _accent; set { if (_accent == value) return; _accent = value; RebuildAll(); } }

        /// <summary>Simgenin arkasındaki yuvarlak köşeli zemin (kartlardaki ikon zemini).</summary>
        public Color IconBack { get => _iconBack; set { if (_iconBack == value) return; _iconBack = value; RebuildAll(); } }

        /// <summary>Sekmenin simgesi (Segoe MDL2 Assets kodu, ör. "\uE720"; null = simge yok).</summary>
        public void SetIcon(TabPage page, string? glyph)
        {
            var s = Get(page);
            if (s.Glyph == glyph && _bitmaps.ContainsKey(page)) return;
            _state[page] = (glyph, s.Status, s.Tip);
            Rebuild(page);
        }

        /// <summary>Sekmenin durumu ve açıklaması (ipucu). Değişmediyse resim yeniden üretilmez.</summary>
        public void SetStatus(TabPage page, TabStatus status, string? tip = null)
        {
            var s = Get(page);
            if (s.Status == status && s.Tip == tip && _state.ContainsKey(page)) return;
            _state[page] = (s.Glyph, status, tip);
            Rebuild(page);
        }

        public TabStatus GetStatus(TabPage page) => Get(page).Status;

        private (string? Glyph, TabStatus Status, string? Tip) Get(TabPage page) =>
            _state.TryGetValue(page, out var v) ? v : (null, TabStatus.None, null);

        private void RebuildAll()
        {
            foreach (var p in _state.Keys.ToList()) Rebuild(p);
        }

        private void RescaleIfNeeded()
        {
            int px = PixelSize(_tabs);
            if (px == _px) return;
            _px = px;
            _iconFont?.Dispose();
            _iconFont = null;
            foreach (var p in _bitmaps.Keys) p.ImageIndex = -1;
            _images.Images.Clear();
            _images.ImageSize = new Size(px, px);
            RebuildAll();
        }

        private void Rebuild(TabPage page)
        {
            var s = Get(page);
            page.ToolTipText = s.Tip ?? "";
            bool icon = _showIcons && !string.IsNullOrEmpty(s.Glyph) && IconFont() != null;
            bool dot = _showStatus && s.Status != TabStatus.None;
            _bitmaps.TryGetValue(page, out var old);
            _bitmaps[page] = icon || dot ? Render(icon ? s.Glyph : null, dot ? s.Status : TabStatus.None) : null;
            old?.Dispose();
            RepopulateList();
        }

        /// <summary>
        /// ImageList'i baştan doldurur ve BÜTÜN sekmelerin numarasını yeniden verir. Tek bir resmi silmek ya da yerinde değiştirmek
        /// diğer sekmelerin numarasını kaydırabiliyor (TabControl onları eski numarayla çizer → sekmeler aynı simgeyi gösterir);
        /// sekme sayısı az olduğu için her değişimde baştan doldurmak hem güvenli hem ucuz.
        /// </summary>
        private void RepopulateList()
        {
            foreach (var p in _bitmaps.Keys) if (p.ImageIndex != -1) p.ImageIndex = -1;
            _images.Images.Clear();
            foreach (var kv in _bitmaps)
            {
                if (kv.Value == null) continue;
                _images.Images.Add(kv.Value);
                kv.Key.ImageIndex = _images.Images.Count - 1;
            }
            _tabs.Invalidate();
        }

        private Bitmap Render(string? glyph, TabStatus status)
        {
            int n = _px;
            var bmp = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (glyph != null && _iconFont != null)
            {
                // Kartlardaki gibi: yuvarlak köşeli açık zemin + vurgu renginde simge.
                var back = new RectangleF(0.5f, 0.5f, n - 1f, n - 1f);
                using (var path = RoundRect(back, n * 0.24f))
                using (var bb = new SolidBrush(_iconBack))
                    g.FillPath(bb, path);
                using var br = new SolidBrush(_accent);
                using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(glyph, _iconFont, br, new RectangleF(0, n * 0.02f, n, n), sf);
            }
            if (status != TabStatus.None)
            {
                Color c = status == TabStatus.Ok ? OkColor : status == TabStatus.Warning ? WarnColor : ErrColor;
                float d = glyph != null ? n * 0.42f : n * 0.55f;
                var r = glyph != null ? new RectangleF(n - d, n - d, d, d)                        // sağ alt köşe
                                      : new RectangleF((n - d) / 2f, (n - d) / 2f, d, d);
                using (var ring = new SolidBrush(Color.White)) g.FillEllipse(ring, RectangleF.Inflate(r, n * 0.07f, n * 0.07f));
                using (var fill = new SolidBrush(c)) g.FillEllipse(fill, r);
            }
            return bmp;
        }

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private Font? IconFont()
        {
            if (_iconFont != null) return _iconFont;
            string? family = FindIconFamily();
            if (family == null) return null;
            _iconFont = new Font(family, _px * 0.62f, FontStyle.Regular, GraphicsUnit.Pixel);
            return _iconFont;
        }

        private static string? _family;
        private static bool _familySearched;

        private static string? FindIconFamily()
        {
            if (_familySearched) return _family;
            _familySearched = true;
            try
            {
                using var fonts = new InstalledFontCollection();
                var names = new HashSet<string>(fonts.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
                // Kartlarla aynı yazı tipi önce (aynı karakterler aynı görünsün).
                _family = new[] { "Segoe MDL2 Assets", "Segoe Fluent Icons" }.FirstOrDefault(names.Contains);
            }
            catch { _family = null; }
            return _family;
        }

        /// <summary>Simge boyu: 96 DPI'da 20 px (sekme yüksekliğine sığar, kart simgelerine yakın).</summary>
        private static int PixelSize(Control c)
        {
            int dpi = 96;
            try { if (c.IsHandleCreated) dpi = c.DeviceDpi; } catch { }
            return Math.Max(20, (int)Math.Round(20 * dpi / 96.0));
        }

        public void Dispose()
        {
            if (_tabs.ImageList == _images) _tabs.ImageList = null;
            _images.Dispose();
            foreach (var b in _bitmaps.Values) b?.Dispose();
            _bitmaps.Clear();
            _iconFont?.Dispose();
        }
    }
}
