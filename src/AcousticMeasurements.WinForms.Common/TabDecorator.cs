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
        private static readonly Color GlyphColor = Color.FromArgb(0x33, 0x41, 0x55);
        private static readonly Color OkColor = Color.FromArgb(0x16, 0xA3, 0x4A);
        private static readonly Color WarnColor = Color.FromArgb(0xD9, 0x77, 0x06);
        private static readonly Color ErrColor = Color.FromArgb(0xDC, 0x26, 0x26);

        private readonly TabControl _tabs;
        private readonly ImageList _images;
        private readonly Dictionary<TabPage, (string? Glyph, TabStatus Status, string? Tip)> _state = new Dictionary<TabPage, (string?, TabStatus, string?)>();
        private Font? _iconFont;
        private bool _showIcons = true, _showStatus = true;
        private int _px;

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

        /// <summary>Sekmenin simgesi (Segoe MDL2 Assets kodu, ör. "\uE720"; null = simge yok).</summary>
        public void SetIcon(TabPage page, string? glyph)
        {
            var s = Get(page);
            _state[page] = (glyph, s.Status, s.Tip);
            Rebuild(page);
        }

        /// <summary>Sekmenin durumu ve açıklaması (ipucu). Değişmediyse resim yeniden üretilmez.</summary>
        public void SetStatus(TabPage page, TabStatus status, string? tip = null)
        {
            var s = Get(page);
            if (s.Status == status && s.Tip == tip) return;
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
            _images.Images.Clear();
            _images.ImageSize = new Size(px, px);
            foreach (var p in _state.Keys) p.ImageKey = "";
            RebuildAll();
        }

        private void Rebuild(TabPage page)
        {
            var s = Get(page);
            page.ToolTipText = s.Tip ?? "";
            bool icon = _showIcons && !string.IsNullOrEmpty(s.Glyph) && IconFont() != null;
            bool dot = _showStatus && s.Status != TabStatus.None;
            string key = "p" + page.GetHashCode().ToString("X");
            if (_images.Images.ContainsKey(key)) _images.Images.RemoveByKey(key);
            if (!icon && !dot) { page.ImageKey = ""; return; }
            _images.Images.Add(key, Render(icon ? s.Glyph : null, dot ? s.Status : TabStatus.None));
            page.ImageKey = "";          // ImageList değişince yeniden çizilsin
            page.ImageKey = key;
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
                using var br = new SolidBrush(GlyphColor);
                using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(glyph, _iconFont, br, new RectangleF(0, 0, n, n), sf);
            }
            if (status != TabStatus.None)
            {
                Color c = status == TabStatus.Ok ? OkColor : status == TabStatus.Warning ? WarnColor : ErrColor;
                float d = glyph != null ? n * 0.5f : n * 0.55f;
                var r = glyph != null ? new RectangleF(n - d - 0.5f, n - d - 0.5f, d, d)           // simgenin sağ alt köşesi
                                      : new RectangleF((n - d) / 2f, (n - d) / 2f, d, d);
                using (var back = new SolidBrush(Color.White)) g.FillEllipse(back, RectangleF.Inflate(r, n * 0.08f, n * 0.08f));
                using (var fill = new SolidBrush(c)) g.FillEllipse(fill, r);
            }
            return bmp;
        }

        private Font? IconFont()
        {
            if (_iconFont != null) return _iconFont;
            string? family = FindIconFamily();
            if (family == null) return null;
            _iconFont = new Font(family, _px * 0.72f, FontStyle.Regular, GraphicsUnit.Pixel);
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
                _family = new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" }.FirstOrDefault(names.Contains);
            }
            catch { _family = null; }
            return _family;
        }

        private static int PixelSize(Control c)
        {
            int dpi = 96;
            try { if (c.IsHandleCreated) dpi = c.DeviceDpi; } catch { }
            return Math.Max(16, (int)Math.Round(16 * dpi / 96.0));
        }

        public void Dispose()
        {
            if (_tabs.ImageList == _images) _tabs.ImageList = null;
            _images.Dispose();
            _iconFont?.Dispose();
        }
    }
}
