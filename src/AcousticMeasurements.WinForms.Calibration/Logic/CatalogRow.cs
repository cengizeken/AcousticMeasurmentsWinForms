using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.Calibration.Catalog.Catalog;
using AcousticMeasurements.Calibration.Catalog.Diagnostics;
using AcousticMeasurements.Calibration.Catalog.FileNaming;

namespace AcousticMeasurements.WinForms.Calibration.Logic
{
    /// <summary>
    /// Katalog tablosunun tek satırı (CatalogEntry sarmalayıcısı) — C:\Repos
    /// Ui.CalibrationBrowser.ViewModels.CatalogRowViewModel'in UI'sız karşılığı (renkler sunum katmanında).
    /// Kolonlar: Dosya İsmi / Sensör Tipi / MS-PE No / Seri No / Due Date / Geçerlilik Durumu.
    /// </summary>
    public sealed class CatalogRow
    {
        public CatalogRow(CatalogEntry entry)
        {
            Entry = entry;
            Severity = Normalize(entry.Diagnostics.MaxSeverity());
        }

        public CatalogEntry Entry { get; }

        public string FileName => Entry.DosyaIsmi;
        public string SensorType => Entry.SensorTipi;
        public string MsPeNo => Entry.MsPeNo;
        public string SerialNo => Entry.SeriNo;
        public string DueDate => Entry.DueDate;
        public string Validity => Entry.GecerlilikDurumu;
        public ValidityState ValidityState => Entry.Validity.State;

        /// <summary>Sıralama için: kalan gün (bilinmiyorsa en sona).</summary>
        public int RemainingDays =>
            Entry.Validity.State == ValidityState.Unknown ? int.MaxValue : Entry.Validity.RemainingDays;

        /// <summary>Satırın aktif kalibrasyon (bağlamda yüklü) olup olmadığı.</summary>
        public bool IsActive { get; internal set; }

        /// <summary>Satırın en yüksek tanı derecesi (Info → null). Belge tam açılınca güncellenir.</summary>
        public DiagnosticSeverity? Severity { get; private set; }

        /// <summary>Tam okumada bulunan tanı metni (yoksa katalog tanıları).</summary>
        public string DiagnosticsText { get; private set; } = string.Empty;

        public string ActiveMark => IsActive ? "●" : string.Empty;

        public string SeverityGlyph
        {
            get
            {
                switch (Severity)
                {
                    case DiagnosticSeverity.Error: return "✕";
                    case DiagnosticSeverity.Warning: return "⚠";
                    default: return string.Empty;
                }
            }
        }

        public string Tooltip => string.IsNullOrWhiteSpace(DiagnosticsText) ? Entry.DiagnosticsText : DiagnosticsText;

        /// <summary>Tam okunan belgenin tanılarıyla satırı günceller.</summary>
        internal void UpdateFromDocument(IReadOnlyList<CalibrationDiagnostic> diagnostics)
        {
            var combined = Entry.Diagnostics.Concat(diagnostics).ToList();
            Severity = Normalize(combined.MaxSeverity());
            DiagnosticsText = diagnostics.ToDisplayText();
        }

        private static DiagnosticSeverity? Normalize(DiagnosticSeverity? s) =>
            s == DiagnosticSeverity.Info ? null : s;
    }

    /// <summary>Sağdaki veri tablosunun tek satırı (biçimlenmiş hücreler + satır tanısı).</summary>
    public sealed class DataRow
    {
        public DataRow(int index, string[] cells, DiagnosticSeverity? severity, string? tooltip)
        {
            Index = index;
            Cells = cells;
            Severity = severity;
            Tooltip = tooltip;
        }

        /// <summary>Belgedeki satır indeksi (0 tabanlı).</summary>
        public int Index { get; }
        public string[] Cells { get; }
        public DiagnosticSeverity? Severity { get; }
        public string? Tooltip { get; }
    }

    /// <summary>Durum satırı seviyesi.</summary>
    public enum StatusLevel
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    /// <summary>Süresi geçmiş kalibrasyon dosyasının aktif yapılmasına karşı davranış.</summary>
    public enum ExpiredCalibrationPolicy
    {
        /// <summary>Aktif yapılır, uyarı verilir (mühendislik arayüzüyle aynı davranış).</summary>
        Warn = 0,

        /// <summary>Aktif YAPILMAZ; aktif kalibrasyon değişmez.</summary>
        Block = 1
    }
}
