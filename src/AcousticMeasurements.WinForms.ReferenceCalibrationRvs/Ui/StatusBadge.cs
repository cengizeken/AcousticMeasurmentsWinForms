using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Ui
{
    /// <summary>
    /// Yuvarlak köşeli durum rozeti (GEÇTİ, KALDI, EKSİK, Uygulandı …). <see cref="Kind"/> rengi verir;
    /// <see cref="AutoKind"/> açıksa renk metinden seçilir (<see cref="UiTheme.KindOfText"/>).
    /// </summary>
    [ToolboxItem(true)]
    [DefaultProperty(nameof(Text))]
    public class StatusBadge : Control
    {
        private BadgeKind _kind = BadgeKind.Neutral;
        private bool _autoKind = true, _large;
        private Font? _font;

        public StatusBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Margin = new Padding(3, 5, 3, 3);
            UiTheme.Changed += OnThemeChanged;
            Fit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { UiTheme.Changed -= OnThemeChanged; _font?.Dispose(); _font = null; }
            base.Dispose(disposing);
        }

        [Category("Rozet"), DefaultValue(BadgeKind.Neutral), Description("Renk. AutoKind açıksa metinden seçilir.")]
        public BadgeKind Kind { get => _kind; set { _kind = value; _autoKind = false; Invalidate(); } }

        [Category("Rozet"), DefaultValue(true), Description("Rengi metinden seç (GEÇTİ yeşil, KALDI kırmızı, EKSİK turuncu …).")]
        public bool AutoKind { get => _autoKind; set { _autoKind = value; Invalidate(); } }

        [Category("Rozet"), DefaultValue(false), Description("Büyük rozet (genel sonuç için).")]
        public bool Large { get => _large; set { _large = value; _font?.Dispose(); _font = null; Fit(); Invalidate(); } }

        /// <summary>Metni ve rengi birlikte verir.</summary>
        public void Set(string text, BadgeKind kind)
        {
            _kind = kind;
            _autoKind = false;
            Text = text;
        }

        private BadgeKind EffKind => _autoKind ? UiTheme.KindOfText(Text) : _kind;

        private Font BadgeFont => _font ??= UiTheme.Current.CreateFont(_large ? 11f : 8.25f, FontStyle.Bold);

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); Invalidate(); }

        private void Fit()
        {
            var sz = TextRenderer.MeasureText(string.IsNullOrEmpty(Text) ? " " : Text, BadgeFont);
            Size = new Size(sz.Width + (_large ? 24 : 14), sz.Height + (_large ? 8 : 4));
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => OnThemeChanged(sender, e))); } catch (InvalidOperationException) { } return; }
            _font?.Dispose(); _font = null; Fit(); Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (string.IsNullOrEmpty(Text)) return;
            var (fore, back) = UiTheme.Current.BadgeColors(EffKind);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var p = UiTheme.RoundRect(r, r.Height / 2))
            using (var b = new SolidBrush(back)) e.Graphics.FillPath(b, p);
            TextRenderer.DrawText(e.Graphics, Text, BadgeFont, ClientRectangle, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}
