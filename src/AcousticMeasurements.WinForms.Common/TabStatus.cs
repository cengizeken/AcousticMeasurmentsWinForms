namespace AcousticMeasurements.WinForms.Common
{
    /// <summary>Sekmedeki durum noktası.</summary>
    public enum TabStatus
    {
        /// <summary>Nokta yok (bu ölçümde ilgisiz ya da bilinmiyor).</summary>
        None,
        /// <summary>Yeşil: hazır.</summary>
        Ok,
        /// <summary>Sarı: uyarı.</summary>
        Warning,
        /// <summary>Kırmızı: eksik ya da hata.</summary>
        Error
    }

}
