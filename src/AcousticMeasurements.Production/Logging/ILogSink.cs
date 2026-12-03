using System;
using System.Collections.Generic;

namespace AcousticMeasurements.Production.Logging
{
    /// <summary>Log alıcısı. Kontroller ve üretim akışı log'u buraya yazar; host istediği yere yönlendirir.</summary>
    public interface ILogSink
    {
        void Write(LogEntry entry);
    }

    /// <summary>Hiçbir şey yapmayan varsayılan alıcı (null-object).</summary>
    public sealed class NullLogSink : ILogSink
    {
        public static readonly NullLogSink Instance = new NullLogSink();
        private NullLogSink() { }
        public void Write(LogEntry entry) { }
    }

    /// <summary>Kaydı birden çok alıcıya dağıtır. Bir alıcının hatası diğerlerini durdurmaz.</summary>
    public sealed class CompositeLogSink : ILogSink
    {
        private readonly List<ILogSink> _sinks = new List<ILogSink>();
        private readonly object _gate = new object();

        public CompositeLogSink(params ILogSink[] sinks)
        {
            if (sinks != null) _sinks.AddRange(sinks);
        }

        public void Add(ILogSink sink)
        {
            if (sink == null) throw new ArgumentNullException(nameof(sink));
            lock (_gate) _sinks.Add(sink);
        }

        public void Write(LogEntry entry)
        {
            ILogSink[] snapshot;
            lock (_gate) snapshot = _sinks.ToArray();
            foreach (var s in snapshot)
            {
                try { s.Write(entry); }
                catch { /* log alıcısı hatası akışı bozmamalı */ }
            }
        }
    }

    /// <summary>Kısayollar.</summary>
    public static class LogSinkExtensions
    {
        public static void Info(this ILogSink sink, string source, string message) => sink.Write(new LogEntry(LogLevel.Info, source, message));
        public static void Warn(this ILogSink sink, string source, string message) => sink.Write(new LogEntry(LogLevel.Warning, source, message));
        public static void Error(this ILogSink sink, string source, string message, Exception? ex = null) => sink.Write(new LogEntry(LogLevel.Error, source, message, null, ex));
        public static void Missing(this ILogSink sink, string source, string message) => sink.Write(new LogEntry(LogLevel.Missing, source, message));
    }
}
