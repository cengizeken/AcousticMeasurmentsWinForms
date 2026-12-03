using System.Drawing;
using AcousticMeasurements.Calibration.Catalog.Diagnostics;
using AcousticMeasurements.Calibration.Catalog.FileNaming;
using AcousticMeasurements.WinForms.Calibration.Logic;

namespace AcousticMeasurements.WinForms.Calibration
{
    /// <summary>
    /// Durum renkleri — C:\Repos BrowserBrushes ile aynı anlam (açık tema tonları):
    /// Geçmiş = kırmızı, Yaklaşıyor (≤ 30 gün) = mor, OK = yeşil; hatalı satır kırmızımsı, uyarılı satır sarı.
    /// </summary>
    internal static class BrowserColors
    {
        public static readonly Color Expired = Color.FromArgb(0xDC, 0x26, 0x26);
        public static readonly Color DueSoon = Color.FromArgb(0x93, 0x33, 0xEA);
        public static readonly Color Ok = Color.FromArgb(0x16, 0xA3, 0x4A);
        public static readonly Color Unknown = Color.FromArgb(0x64, 0x74, 0x8B);

        public static readonly Color RowError = Color.FromArgb(0xFE, 0xE2, 0xE2);
        public static readonly Color RowWarning = Color.FromArgb(0xFE, 0xF9, 0xC3);

        public static readonly Color StatusWarning = Color.FromArgb(0xC2, 0x41, 0x0C);
        public static readonly Color StatusError = Color.FromArgb(0xB9, 0x1C, 0x1C);
        public static readonly Color Subtle = Color.FromArgb(0x64, 0x74, 0x8B);

        public static Color ForValidity(ValidityState state)
        {
            switch (state)
            {
                case ValidityState.Expired: return Expired;
                case ValidityState.DueSoon: return DueSoon;
                case ValidityState.Ok: return Ok;
                default: return Unknown;
            }
        }

        public static bool BoldForValidity(ValidityState state) =>
            state == ValidityState.Expired || state == ValidityState.DueSoon;

        /// <summary>Satır arka planı; normalde <see cref="Color.Empty"/> (grid varsayılanı).</summary>
        public static Color ForRow(DiagnosticSeverity? severity)
        {
            switch (severity)
            {
                case DiagnosticSeverity.Error: return RowError;
                case DiagnosticSeverity.Warning: return RowWarning;
                default: return Color.Empty;
            }
        }

        public static Color ForStatus(StatusLevel level)
        {
            switch (level)
            {
                case StatusLevel.Error: return StatusError;
                case StatusLevel.Warning: return StatusWarning;
                default: return SystemColors.ControlText;
            }
        }
    }
}
