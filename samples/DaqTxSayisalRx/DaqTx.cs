using System;

namespace DaqTxSayisalRx
{
    /// <summary>
    /// TX tarafı: SİZİN DAQ'ınızın analog çıkışı (AO). Ölçüm kodu yalnız bunu görür; kendi sürücünüzü bununla sarın.
    ///
    /// Sözleşme:
    ///  • Örnekler VOLT: DAQ çıkış gerilimi = güç amfisi girişi. Kontrol bu dalgayı Signal Editor + RVS Tx Vp'den üretir
    ///    ve doğrular (ctx.TxPackage); siz yalnız gönderirsiniz.
    ///  • Dalga bir kez (sonlu, finite) gönderilir. <see cref="Generate"/> beklemeden döner, <see cref="WaitGenerationDone"/> bekler.
    ///  • RX sensörüyle ortak saat ya da tetik GEREKMEZ (pulse'lar RX kaydının içinden bulunur).
    /// </summary>
    public interface IDaqTx
    {
        /// <summary>Kayıtta görünür (manifest "Acquisition" bloğu).</summary>
        string Model { get; }
        string SerialNumber { get; }

        /// <summary>AO kanalına dalgayı yazar ve gönderimi BAŞLATIR. Beklemez.</summary>
        void Generate(string aoChannel, double[] samplesVolts, double sampleRateHz);

        /// <summary>Gönderim bitene kadar bekler.</summary>
        void WaitGenerationDone(TimeSpan timeout);
    }

    /// <summary>
    /// ÖRNEK adaptör iskeleti: kendi DAQ sürücünüzü <see cref="IDaqTx"/>'e bağlar. <c>MyDaqDriver</c> yerine kendi sınıfınızı,
    /// yöntem adları yerine kendi sürücünüzün yöntemlerini yazın. (Bu örnek derlenmez durumda bırakılmasın diye yorumdadır.)
    /// </summary>
    /// <example>
    /// <code>
    /// public sealed class MyDaqTx : IDaqTx
    /// {
    ///     private readonly MyDaqDriver _drv;
    ///     public MyDaqTx(MyDaqDriver drv) { _drv = drv; }
    ///     public string Model => _drv.ModelName;
    ///     public string SerialNumber => _drv.Serial;
    ///     public void Generate(string ao, double[] volts, double rate)
    ///     {
    ///         _drv.ConfigureAo(ao, rate, finiteSamples: volts.Length);   // sonlu üretim
    ///         _drv.WriteAo(volts);
    ///         _drv.StartAo();                                              // beklemeden dön
    ///     }
    ///     public void WaitGenerationDone(TimeSpan timeout) => _drv.WaitAoDone(timeout);
    /// }
    /// </code>
    /// </example>
    internal static class DaqTxExample { }

    /// <summary>TX kanal ve zamanlama ayarları.</summary>
    public sealed class TxSettings
    {
        /// <summary>AO kanalı (sürücünüzün adlandırması: "ao0", "Dev1/ao0" …).</summary>
        public string AoChannel { get; set; } = "ao0";

        /// <summary>TX'ten ÖNCE RX'in sessiz kaydettiği süre (s). Gürültü tabanı için gerekir (10–50 ms).</summary>
        public double PreRecordSec { get; set; } = 0.05;

        /// <summary>Son pulse'un varışından (d/c) SONRA ek kayıt payı (s).</summary>
        public double TailMarginSec { get; set; } = 0.02;
    }
}
