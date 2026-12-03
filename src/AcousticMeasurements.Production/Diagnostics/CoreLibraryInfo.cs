using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

namespace AcousticMeasurements.Production.Diagnostics
{
    /// <summary>Uygulama klasöründeki bir çekirdek kütüphanenin kimliği (izlenebilirlik: kayıt manifesti + rapor).</summary>
    public sealed class CoreLibraryEntry
    {
        public string FileName { get; set; } = string.Empty;
        public string AssemblyVersion { get; set; } = string.Empty;
        public string FileVersion { get; set; } = string.Empty;
        public string InformationalVersion { get; set; } = string.Empty;
        public DateTime LastWriteTime { get; set; }

        /// <summary>SHA-256'nın ilk 16 hex karakteri (lib\MANIFEST.md ile aynı biçim).</summary>
        public string Sha256Short { get; set; } = string.Empty;
    }

    /// <summary>
    /// C:\Repos'tan gelen çekirdek DLL'leri uygulama klasöründe bulur ve kimliklerini çıkarır.
    /// Dosya adı desenleri tools\Sync-CoreLibs.ps1 ile aynıdır.
    /// </summary>
    public static class CoreLibraryInfo
    {
        private static readonly string[] IncludePrefixes = { "AcousticMeasurements.", "InstrumentDrivers.", "PulseSignalGenerator.", "TvrDashboard.Core" };
        private static readonly string[] ExcludePrefixes = { "AcousticMeasurements.Ui.", "AcousticMeasurements.Production", "AcousticMeasurements.WinForms." };

        /// <summary>Varsayılan: <see cref="AppContext.BaseDirectory"/>.</summary>
        public static IReadOnlyList<CoreLibraryEntry> Scan(string? directory = null)
        {
            var dir = string.IsNullOrEmpty(directory) ? AppContext.BaseDirectory : directory!;
            if (!Directory.Exists(dir)) return Array.Empty<CoreLibraryEntry>();

            return Directory.GetFiles(dir, "*.dll")
                .Where(p => IsCoreLibrary(Path.GetFileName(p)))
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .Select(Describe)
                .ToList();
        }

        public static bool IsCoreLibrary(string fileName)
        {
            if (ExcludePrefixes.Any(x => fileName.StartsWith(x, StringComparison.OrdinalIgnoreCase))) return false;
            return IncludePrefixes.Any(x => fileName.StartsWith(x, StringComparison.OrdinalIgnoreCase));
        }

        private static CoreLibraryEntry Describe(string path)
        {
            var e = new CoreLibraryEntry
            {
                FileName = Path.GetFileName(path),
                LastWriteTime = File.GetLastWriteTime(path)
            };

            try { e.AssemblyVersion = AssemblyName.GetAssemblyName(path).Version?.ToString() ?? string.Empty; }
            catch (Exception ex) { e.AssemblyVersion = "? (" + ex.GetType().Name + ")"; }

            try
            {
                var fvi = FileVersionInfo.GetVersionInfo(path);
                e.FileVersion = fvi.FileVersion ?? string.Empty;
                e.InformationalVersion = fvi.ProductVersion ?? string.Empty;
            }
            catch { /* bilgi amaçlı */ }

            try
            {
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(path))
                {
                    var hash = sha.ComputeHash(fs);
                    e.Sha256Short = BitConverter.ToString(hash, 0, 8).Replace("-", string.Empty);
                }
            }
            catch { /* bilgi amaçlı */ }

            return e;
        }
    }
}
