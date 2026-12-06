namespace AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic
{
    /// <summary>RVS ölçüm yöntemi (S#2 Calibration Library hangi kalibrasyonları zorunlu kılar).</summary>
    public enum RvsCalibrationMethod
    {
        /// <summary>Bilinen projektör: TX referans projektörün S(f) kalibrasyonu zorunlu, hidrofon ÖLÇÜLEN cihazdır.</summary>
        KnownProjector,

        /// <summary>Referans hidrofon ile karşılaştırma (yerine koyma, IEC 60565-1): referans hidrofon M_ref(f) zorunlu.</summary>
        ReferenceSubstitution
    }

    /// <summary>Yerine koyma yönteminde hangi koşu hazırlanıyor.</summary>
    public enum SubstitutionStep
    {
        /// <summary>Referans hidrofon koşusu: referans hidrofon kalibrasyonu ZORUNLU.</summary>
        Reference,

        /// <summary>Test hidrofonu koşusu: sonuç referans koşusundan hesaplanır, referans kalibrasyonu yalnız ön izleme için.</summary>
        Test
    }

    /// <summary>Birleşik hazır olma durumu.</summary>
    public enum ReadinessState
    {
        /// <summary>Tüm zorunlu bilgiler tamam, uyarı yok.</summary>
        Ready,

        /// <summary>Ölçüm yapılabilir ama uyarılar var (varsayılan kazanç, yaklaşan kalibrasyon tarihi…).</summary>
        ReadyWithWarnings,

        /// <summary>Zorunlu bilgi eksik (ör. projektör kalibrasyonu yüklenmemiş, pulse yok).</summary>
        Incomplete,

        /// <summary>Hatalı bilgi var (ör. süresi geçmiş kalibrasyon + Engelle politikası, geçersiz pulse).</summary>
        Invalid
    }

    /// <summary>Doğrulama kaleminin seviyesi.</summary>
    public enum ValidationSeverity
    {
        Info,
        Warning,
        Missing,
        Error
    }

    /// <summary>Birleşik kontrolün sekmeleri.</summary>
    public enum ReferenceCalibrationTab
    {
        RvsTxVp,
        Calibration,
        SignalEditor,

        /// <summary>Havuz / Konum (sonradan eklendi; kayıtlı sayısal değerler değişmesin diye sonda).</summary>
        PoolGeometry,

        /// <summary>Yerine Koyma oturumu (yalnız RVS + yerine koymada görünür).</summary>
        Substitution,

        /// <summary>Test Ayarları (ürün, Ölçüm Bilgileri, cihazlar, kriterler).</summary>
        TestSettings
    }
}
