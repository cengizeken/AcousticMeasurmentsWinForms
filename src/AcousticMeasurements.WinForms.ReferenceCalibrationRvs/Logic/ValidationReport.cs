using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>Doğrulama raporunun tek kalemi.</summary>
    public sealed class ValidationItem
    {
        public ValidationItem(string code, ValidationSeverity severity, string source, string title, string message)
        {
            Code = code ?? string.Empty;
            Severity = severity;
            Source = source ?? string.Empty;
            Title = title ?? string.Empty;
            Message = message ?? string.Empty;
        }

        /// <summary>Kararlı kod (ör. "CAL_PROJECTOR", "SIG_NO_PULSE"). Raporlama ve testler için.</summary>
        public string Code { get; }
        public ValidationSeverity Severity { get; }

        /// <summary>Kaynak sekme/bölüm: "Kalibrasyon", "RVS Tx Vp", "Signal Editor", "Yöntem".</summary>
        public string Source { get; }
        public string Title { get; }
        public string Message { get; }

        /// <summary>✓ bilgi · ! uyarı · ✕ eksik · ⛔ hata.</summary>
        public string Glyph
        {
            get
            {
                switch (Severity)
                {
                    case ValidationSeverity.Error: return "⛔";
                    case ValidationSeverity.Missing: return "✕";
                    case ValidationSeverity.Warning: return "!";
                    default: return "✓";
                }
            }
        }

        public override string ToString() => $"{Glyph} [{Source}] {Title}: {Message}";
    }

    /// <summary>Hazır olma değerlendirmesinin sonucu (değişmez).</summary>
    public sealed class ValidationReport
    {
        public static readonly ValidationReport Empty = new ValidationReport(Array.Empty<ValidationItem>(), DateTime.MinValue);

        public ValidationReport(IEnumerable<ValidationItem> items, DateTime timestamp)
        {
            Items = (items ?? Enumerable.Empty<ValidationItem>()).ToList().AsReadOnly();
            Timestamp = timestamp;
            ErrorCount = Items.Count(i => i.Severity == ValidationSeverity.Error);
            MissingCount = Items.Count(i => i.Severity == ValidationSeverity.Missing);
            WarningCount = Items.Count(i => i.Severity == ValidationSeverity.Warning);
            State = ErrorCount > 0 ? ReadinessState.Invalid
                  : MissingCount > 0 ? ReadinessState.Incomplete
                  : WarningCount > 0 ? ReadinessState.ReadyWithWarnings
                  : ReadinessState.Ready;
        }

        public IReadOnlyList<ValidationItem> Items { get; }
        public DateTime Timestamp { get; }
        public ReadinessState State { get; }
        public int ErrorCount { get; }
        public int MissingCount { get; }
        public int WarningCount { get; }

        /// <summary>Ölçüm başlatılabilir mi (Hazır veya Uyarılarla hazır).</summary>
        public bool CanMeasure => State == ReadinessState.Ready || State == ReadinessState.ReadyWithWarnings;

        public IEnumerable<ValidationItem> Problems => Items.Where(i => i.Severity != ValidationSeverity.Info);

        public static string StateText(ReadinessState state)
        {
            switch (state)
            {
                case ReadinessState.Ready: return "HAZIR";
                case ReadinessState.ReadyWithWarnings: return "UYARILARLA HAZIR";
                case ReadinessState.Incomplete: return "EKSİK";
                default: return "GEÇERSİZ";
            }
        }

        /// <summary>Tek satır özet: "EKSİK — 1 eksik, 2 uyarı".</summary>
        public string Summary
        {
            get
            {
                var parts = new List<string>();
                if (ErrorCount > 0) parts.Add($"{ErrorCount} hata");
                if (MissingCount > 0) parts.Add($"{MissingCount} eksik");
                if (WarningCount > 0) parts.Add($"{WarningCount} uyarı");
                return parts.Count == 0 ? StateText(State) + " — ölçüm yapılabilir"
                                        : StateText(State) + " — " + string.Join(", ", parts);
            }
        }

        /// <summary>Metin rapor (log / pano / rapor eki).</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Summary);
            foreach (var i in Items) sb.AppendLine(i.ToString());
            return sb.ToString();
        }

        /// <summary>Durum veya kalemler farklı mı (gereksiz olay/log üretmemek için).</summary>
        public bool DiffersFrom(ValidationReport? other)
        {
            if (other == null || other.State != State || other.Items.Count != Items.Count) return true;
            for (int k = 0; k < Items.Count; k++)
            {
                var a = Items[k]; var b = other.Items[k];
                if (a.Code != b.Code || a.Severity != b.Severity || a.Message != b.Message) return true;
            }
            return false;
        }
    }
}
