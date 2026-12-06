using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>Özet şeridinde gösterilebilecek kalemler.</summary>
    [Flags]
    public enum SummaryItems
    {
        None = 0,
        Measurement = 1,
        Product = 2,
        SerialNo = 4,
        Criteria = 8,
        Readiness = 16,
        LastResult = 32,
        All = Measurement | Product | SerialNo | Criteria | Readiness | LastResult
    }

    /// <summary>Özet şeridinin biçimi.</summary>
    public enum SummaryStripStyle
    {
        /// <summary>Kutucuklar (başlık, değer, ayrıntı).</summary>
        Tiles,

        /// <summary>Tek satır çipler.</summary>
        Compact,

        /// <summary>İnce durum çubuğu (alt kenar için).</summary>
        StatusBar
    }

    /// <summary>Şeritte bir kalem.</summary>
    public sealed class SummaryEntry
    {
        public SummaryEntry(SummaryItems item, string caption, string value, string detail = "", BadgeKind kind = BadgeKind.Neutral)
        {
            Item = item; Caption = caption; Value = value; Detail = detail; Kind = kind;
        }

        public SummaryItems Item { get; }
        public string Caption { get; }
        public string Value { get; }
        public string Detail { get; }

        /// <summary>Neutral = sade kutucuk; diğerleri renkli (ör. KALDI kırmızı).</summary>
        public BadgeKind Kind { get; }
    }

    /// <summary>
    /// Şeride bilgi veren taraf. <see cref="ReferenceCalibrationMeasurementControl"/> bunu uygular; şeridi başka bir forma
    /// koymak için <c>strip.Source = measurementControl</c>.
    /// </summary>
    public interface IMeasurementSummarySource
    {
        /// <summary>Şimdiki özet (sırası şeritteki sıradır).</summary>
        IReadOnlyList<SummaryEntry> GetSummary();

        /// <summary>Özet değişti (UI dışı iş parçacığından da gelebilir).</summary>
        event EventHandler? SummaryChanged;

        /// <summary>Kaleme tıklandı: ilgili sekmeyi / listeyi aç.</summary>
        void NavigateTo(SummaryItems item);
    }

    /// <summary>
    /// Ölçümün özet şeridi: ölçüm, ürün, seri no, kriter, hazır olma, son sonuç. Üç biçim: <see cref="SummaryStripStyle"/>.
    /// Bileşik kontrolün en üstünde durur (<c>ShowSummaryStrip</c>); ayrıca tek başına herhangi bir forma konabilir.
    /// Kaleme tıklanınca <see cref="IMeasurementSummarySource.NavigateTo"/> çağrılır.
    /// </summary>
    [ToolboxItem(true)]
    public class MeasurementSummaryStrip : Control
    {
        private IMeasurementSummarySource? _source;
        private SummaryStripStyle _style = SummaryStripStyle.Tiles;
        private SummaryItems _items = SummaryItems.All;
        private bool _autoHeight = true, _clickable = true;
        private IReadOnlyList<SummaryEntry> _entries = Array.Empty<SummaryEntry>();
        private readonly List<(RectangleF Rect, SummaryEntry Entry)> _hits = new List<(RectangleF, SummaryEntry)>();
        private int _hover = -1;
        private readonly ToolTip _tip = new ToolTip { InitialDelay = 400 };
        private Font? _caption, _value, _small, _icon;

        public MeasurementSummaryStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            UiTheme.Changed += OnThemeChanged;
            ApplyHeight();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UiTheme.Changed -= OnThemeChanged;
                if (_source != null) _source.SummaryChanged -= OnSourceChanged;
                _tip.Dispose();
                DisposeFonts();
            }
            base.Dispose(disposing);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Özellikler
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Bilgi kaynağı (ör. <see cref="ReferenceCalibrationMeasurementControl"/>).</summary>
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IMeasurementSummarySource? Source
        {
            get => _source;
            set
            {
                if (ReferenceEquals(_source, value)) return;
                if (_source != null) _source.SummaryChanged -= OnSourceChanged;
                _source = value;
                if (_source != null) _source.SummaryChanged += OnSourceChanged;
                RefreshSummary();
            }
        }

        [Category("Özet şeridi"), DefaultValue(SummaryStripStyle.Tiles), Description("Biçim: Tiles (kutucuk), Compact (çip), StatusBar (ince çubuk).")]
        public SummaryStripStyle StripStyle { get => _style; set { _style = value; DisposeFonts(); ApplyHeight(); Invalidate(); } }

        [Category("Özet şeridi"), DefaultValue(SummaryItems.All), Description("Gösterilecek kalemler.")]
        public SummaryItems Items { get => _items; set { _items = value; Invalidate(); } }

        [Category("Özet şeridi"), DefaultValue(true), Description("Yükseklik biçime göre kendiliğinden ayarlansın.")]
        public bool AutoHeight { get => _autoHeight; set { _autoHeight = value; ApplyHeight(); } }

        [Category("Özet şeridi"), DefaultValue(true), Description("Kaleme tıklanınca ilgili sekme açılsın.")]
        public bool Clickable { get => _clickable; set { _clickable = value; Invalidate(); } }

        /// <summary>Biçimin önerilen yüksekliği (96 DPI tahmini; gerçek değer için <see cref="PreferredStripHeight"/>).</summary>
        public static int PreferredHeightOf(SummaryStripStyle style) => style switch
        {
            SummaryStripStyle.Compact => UiTheme.S(36),
            SummaryStripStyle.StatusBar => UiTheme.S(26),
            _ => UiTheme.S(70)
        };

        /// <summary>Şimdiki biçim ve yazı tiplerine göre gereken yükseklik (DPI dahil). Kontrolün şimdiki Height'ından bağımsızdır.</summary>
        [Browsable(false)]
        public int PreferredStripHeight
        {
            get
            {
                BuildFonts();
                return _style switch
                {
                    SummaryStripStyle.Compact => _value!.Height + UiTheme.S(18),
                    SummaryStripStyle.StatusBar => Math.Max(_small!.Height, _value!.Height) + UiTheme.S(10),
                    _ => _caption!.Height + _value!.Height + _small!.Height + UiTheme.S(20)
                };
            }
        }

        /// <summary>Şu an gösterilen kalemler.</summary>
        [Browsable(false)]
        public IReadOnlyList<SummaryEntry> Entries => _entries;

        /// <summary>Kaynaktan yeniden okur (kaynak olay göndermiyorsa elle çağırın).</summary>
        public void RefreshSummary()
        {
            if (InvokeRequired) { try { BeginInvoke(new Action(RefreshSummary)); } catch (InvalidOperationException) { } return; }
            try { _entries = _source?.GetSummary() ?? Array.Empty<SummaryEntry>(); }
            catch { _entries = Array.Empty<SummaryEntry>(); }
            Invalidate();
        }

        private void OnSourceChanged(object? sender, EventArgs e) => RefreshSummary();

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => OnThemeChanged(sender, e))); } catch (InvalidOperationException) { } return; }
            DisposeFonts();
            ApplyHeight();
            Invalidate();
        }

        private void ApplyHeight()
        {
            if (_autoHeight) Height = PreferredStripHeight;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Çizim
        // ═══════════════════════════════════════════════════════════════════

        private static UiTheme T => UiTheme.Current;

        private void BuildFonts()
        {
            if (_value != null) return;
            _caption = T.CreateFont(T.BaseFontSize - 1f);
            _value = T.CreateFont(_style == SummaryStripStyle.Tiles ? 10.5f : T.BaseFontSize, FontStyle.Bold);
            _small = T.CreateFont(T.BaseFontSize - 1f);
            _icon = T.CreateIconFont(9f);
        }

        private void DisposeFonts()
        {
            _caption?.Dispose(); _value?.Dispose(); _small?.Dispose(); _icon?.Dispose();
            _caption = _value = _small = _icon = null;
        }

        private IReadOnlyList<SummaryEntry> Visible =>
            _entries.Where(e => (_items & e.Item) != 0).ToList();

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color back = UiTheme.OpaqueBackColor(Parent);
            using var b = new SolidBrush(back);
            e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            BuildFonts();
            _hits.Clear();
            var list = Visible;
            if (list.Count == 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            switch (_style)
            {
                case SummaryStripStyle.Compact: PaintCompact(g, list); break;
                case SummaryStripStyle.StatusBar: PaintStatusBar(g, list); break;
                default: PaintTiles(g, list); break;
            }
        }

        private void PaintTiles(Graphics g, IReadOnlyList<SummaryEntry> list)
        {
            float gap = UiTheme.S(8), pad = UiTheme.S(4);
            float w = (Width - pad * 2 - gap * (list.Count - 1)) / list.Count;
            float h = Height - pad * 2;
            for (int i = 0; i < list.Count; i++)
            {
                var en = list[i];
                var r = new RectangleF(pad + i * (w + gap), pad, w, h);
                Color back, fore, muted;
                if (en.Kind == BadgeKind.Neutral) { back = T.CardBackColor; fore = T.TextColor; muted = T.MutedTextColor; }
                else { var c = T.BadgeColors(en.Kind); back = c.Back; fore = c.Fore; muted = c.Fore; }
                bool hot = i == _hover && _clickable;
                using (var p = UiTheme.RoundRect(r, UiTheme.S(8)))
                {
                    using (var b = new SolidBrush(back)) g.FillPath(b, p);
                    Color edge = hot ? T.Accent : en.Kind == BadgeKind.Neutral ? T.CardBorderColor : Color.FromArgb(70, fore);
                    using var pen = new Pen(edge, 1f);
                    g.DrawPath(pen, p);
                }
                int ch = _caption!.Height, vh = _value!.Height, sh = _small!.Height;
                int total = ch + vh + (en.Detail.Length > 0 ? sh : 0);
                int ix = (int)r.X + UiTheme.S(10), iw = (int)r.Width - UiTheme.S(20);
                int iy = (int)(r.Y + Math.Max(0, (r.Height - total) / 2));
                TextRenderer.DrawText(g, en.Caption, _caption, new Rectangle(ix, iy, iw, ch), muted, Flags);
                TextRenderer.DrawText(g, en.Value, _value, new Rectangle(ix, iy + ch, iw, vh), fore, Flags);
                if (en.Detail.Length > 0)
                    TextRenderer.DrawText(g, en.Detail, _small, new Rectangle(ix, iy + ch + vh, iw, sh), muted, Flags);
                _hits.Add((r, en));
            }
        }

        private const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                                              TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        private static string? IconOf(SummaryItems item) => item switch
        {
            SummaryItems.Measurement => "",
            SummaryItems.Product => "",
            SummaryItems.SerialNo => "",
            SummaryItems.Criteria => "",
            SummaryItems.Readiness => "",
            SummaryItems.LastResult => "",
            _ => null
        };

        private void PaintCompact(Graphics g, IReadOnlyList<SummaryEntry> list)
        {
            float x = UiTheme.S(4), h = _value!.Height + UiTheme.S(10), y = (Height - h) / 2f;
            for (int i = 0; i < list.Count; i++)
            {
                var en = list[i];
                string text = en.Value;
                var (fore, back) = en.Kind == BadgeKind.Neutral ? (T.TextColor, T.CardBackColor) : T.BadgeColors(en.Kind);
                bool hot = i == _hover && _clickable;
                var tsz = TextRenderer.MeasureText(g, text, _value!, Size.Empty, TextFormatFlags.NoPadding);
                string? icon = _icon != null ? IconOf(en.Item) : null;
                float iw = icon != null ? UiTheme.S(18) : 0;
                float w = tsz.Width + iw + UiTheme.S(22);
                if (x + w > Width - 4) w = Math.Max(40, Width - 4 - x);
                if (w <= 40 && i > 0) break;
                var r = new RectangleF(x, y, w, h);
                using (var p = UiTheme.RoundRect(r, h / 2))
                {
                    using (var b = new SolidBrush(back)) g.FillPath(b, p);
                    using var pen = new Pen(hot ? T.Accent : en.Kind == BadgeKind.Neutral ? T.CardBorderColor : Color.FromArgb(70, fore), 1f);
                    g.DrawPath(pen, p);
                }
                float tx = r.X + UiTheme.S(11);
                if (icon != null)
                {
                    TextRenderer.DrawText(g, icon, _icon!, new Rectangle((int)tx, (int)r.Y, UiTheme.S(16), (int)h), en.Kind == BadgeKind.Neutral ? T.MutedTextColor : fore,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    tx += iw;
                }
                TextRenderer.DrawText(g, text, _value!, new Rectangle((int)tx, (int)r.Y, (int)(r.Right - tx - 8), (int)h), fore, Flags);
                _hits.Add((r, en));
                x += w + UiTheme.S(6);
            }
        }

        private void PaintStatusBar(Graphics g, IReadOnlyList<SummaryEntry> list)
        {
            using (var pen = new Pen(T.CardBorderColor)) g.DrawLine(pen, 0, 0, Width, 0);
            float x = UiTheme.S(8);
            for (int i = 0; i < list.Count; i++)
            {
                var en = list[i];
                string text = en.Caption + ": " + en.Value;
                var fore = en.Kind == BadgeKind.Neutral ? T.MutedTextColor : T.BadgeColors(en.Kind).Fore;
                var font = en.Kind == BadgeKind.Neutral ? _small! : _value!;
                var sz = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
                var r = new RectangleF(x, 1, Math.Min(sz.Width + 4, Math.Max(0, Width - x - 4)), Height - 1);
                if (r.Width <= 10) break;
                if (i == _hover && _clickable)
                    using (var hb = new SolidBrush(T.SoftBackColor)) g.FillRectangle(hb, r);
                TextRenderer.DrawText(g, text, font, Rectangle.Round(r), fore, Flags);
                _hits.Add((r, en));
                x += r.Width + UiTheme.S(18);
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Fare
        // ═══════════════════════════════════════════════════════════════════

        private int HitIndex(Point p)
        {
            for (int i = 0; i < _hits.Count; i++) if (_hits[i].Rect.Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitIndex(e.Location);
            if (h == _hover) return;
            _hover = h;
            Cursor = h >= 0 && _clickable ? Cursors.Hand : Cursors.Default;
            if (h >= 0)
            {
                var en = _hits[h].Entry;
                _tip.SetToolTip(this, en.Caption + ": " + en.Value + (en.Detail.Length > 0 ? Environment.NewLine + en.Detail : ""));
            }
            else _tip.SetToolTip(this, null);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!_clickable || e.Button != MouseButtons.Left) return;
            int h = HitIndex(e.Location);
            if (h >= 0) _source?.NavigateTo(_hits[h].Entry.Item);
        }
    }
}
