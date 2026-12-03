using System;

namespace AcousticMeasurements.Production.Logging
{
    /// <summary>Log seviyesi. Eksik/Gereklilik, ölçüm hazırlığında kullanılır (hazır olma denetimi).</summary>
    public enum LogLevel
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        /// <summary>Ölçüm için gerekli bir bilgi eksik (örn. aktif kalibrasyon dosyası yok).</summary>
        Missing = 4
    }

    /// <summary>Tek log kaydı. Değişmez.</summary>
    public sealed class LogEntry
    {
        public LogEntry(LogLevel level, string source, string message, DateTime? timestamp = null, Exception? exception = null)
        {
            Level = level;
            Source = source ?? string.Empty;
            Message = message ?? string.Empty;
            Timestamp = timestamp ?? DateTime.Now;
            Exception = exception;
        }

        public DateTime Timestamp { get; }
        public LogLevel Level { get; }

        /// <summary>Kaynak bileşen (örn. "Kalibrasyon", "RvsTxVp", "Ölçüm").</summary>
        public string Source { get; }

        public string Message { get; }
        public Exception? Exception { get; }

        public override string ToString() =>
            $"{Timestamp:HH:mm:ss.fff} [{Level}] {Source}: {Message}" + (Exception != null ? " — " + Exception.Message : string.Empty);
    }

    /// <summary>Log event argümanı (kontrollerin <c>LogMessage</c> event'i için).</summary>
    public sealed class LogMessageEventArgs : EventArgs
    {
        public LogMessageEventArgs(LogEntry entry) { Entry = entry ?? throw new ArgumentNullException(nameof(entry)); }
        public LogEntry Entry { get; }
    }
}
