using System;

namespace AcousticMeasurements.Measurement.Acquisition
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  DAQ'IN ÖLÇÜME AÇILAN YÜZÜ
    //
    //  Bu kütüphane hiçbir DAQ sürücüsüne (NI-DAQmx vb.) bağımlı DEĞİLDİR. Kendi sürücünüzü aşağıdaki arayüzlerle sarın
    //  (adaptör); ölçüm akışı yalnız bunları görür.
    //
    //    IDaqTx          : analog çıkış (AO) → TX dalgası
    //    IDaqAi          : analog giriş (AI) → RX kaydı (DaqRxSource ile IRxSource olur)
    //    IMeasurementDaq : ikisi aynı cihazda (TX ve RX aynı DAQ)
    //
    //  Tüm değerler VOLT. TX ile RX arasında ortak saat / tetik GEREKMEZ: pulse'lar RX kaydında sinyalin kendisinden bulunur.
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Kayıtta görünen cihaz kimliği (manifest "Acquisition" bloğu).</summary>
    public interface IDaqIdentity
    {
        string Model { get; }
        string SerialNumber { get; }
    }

    /// <summary>
    /// TX: DAQ analog çıkışı. Örnekler VOLT (DAQ çıkış gerilimi = güç amfisi girişi). Dalga bir kez (sonlu) gönderilir.
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class MyDaqTx : IDaqTx
    /// {
    ///     private readonly MyDaqDriver _drv;                     // SİZİN sürücünüz
    ///     public MyDaqTx(MyDaqDriver drv) { _drv = drv; }
    ///     public string Model => _drv.ModelName;
    ///     public string SerialNumber => _drv.Serial;
    ///     public void Generate(string ao, double[] volts, double rate)
    ///     {
    ///         _drv.ConfigureAo(ao, rate, finiteSamples: volts.Length);
    ///         _drv.WriteAo(volts);
    ///         _drv.StartAo();                                    // beklemeden dön
    ///     }
    ///     public void WaitGenerationDone(TimeSpan timeout) => _drv.WaitAoDone(timeout);
    /// }
    /// </code>
    /// </example>
    public interface IDaqTx : IDaqIdentity
    {
        /// <summary>AO kanalına dalgayı yazar ve gönderimi BAŞLATIR. Beklemez.</summary>
        void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz);

        /// <summary>Gönderim bitene kadar bekler.</summary>
        void WaitGenerationDone(TimeSpan timeout);
    }

    /// <summary>
    /// RX: DAQ analog girişi. Kayıt başlangıçtan durdurmaya kadar KESİNTİSİZ olmalı; değerler VOLT (DAQ giriş gerilimi).
    /// Ölçüm akışına <see cref="DaqRxSource"/> ile verilir.
    /// </summary>
    public interface IDaqAi : IDaqIdentity
    {
        /// <summary>AI kaydını başlatır: kesintisiz, <paramref name="sampleRateHz"/> hızında, ±<paramref name="rangeVolts"/> aralığında.</summary>
        void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts);

        /// <summary>AI kaydını durdurur ve başlangıçtan beri alınan TÜM örnekleri (volt) döner.</summary>
        double[] StopAcquisition();
    }

    /// <summary>TX (AO) ve RX (AI) aynı DAQ'ta. RX için <c>new DaqRxSource(daq, "ai0")</c>.</summary>
    public interface IMeasurementDaq : IDaqTx, IDaqAi
    {
    }
}
