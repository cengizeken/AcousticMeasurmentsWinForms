using System;
using System.Globalization;
using System.Threading;

namespace AcousticMeasurements.Measurement.Acquisition
{
    /// <summary>TX kanalı ve gönder / al zamanlaması.</summary>
    public sealed class TxSettings
    {
        /// <summary>AO kanalı (sürücünüzün adlandırması: "ao0", "Dev1/ao0" …).</summary>
        public string AoChannel { get; set; } = "ao0";

        /// <summary>TX'ten ÖNCE RX'in sessiz kaydettiği süre (s). Gürültü tabanı için gerekir (10–50 ms).</summary>
        public double PreRecordSec { get; set; } = 0.05;

        /// <summary>Son pulse'un varışından (d/c) SONRA ek kayıt payı (s).</summary>
        public double TailMarginSec { get; set; } = 0.02;

        /// <summary>Gönderimin bitmesi için TX süresine eklenen bekleme sınırı (s).</summary>
        public double GenerationTimeoutMarginSec { get; set; } = 5.0;
    }

    /// <summary>
    /// Gönder / al sırası — donanımdan ve ölçüm türünden bağımsız:
    ///
    ///   (a) rx.Start                     RX ÖNCE başlar
    ///   (b) PreRecordSec bekle           sessiz ön kayıt: gürültü tabanı
    ///   (c) tx.Generate → WaitGenerationDone
    ///   (d) d/c + TailMarginSec bekle    son pulse hidrofona varsın
    ///   (e) rx.Stop                      RX SONRA durur → RxCapture
    ///
    /// TX ile RX arasında ortak saat / tetik GEREKMEZ. Hata ya da iptalde RX durdurulur (açık kalmaz).
    /// </summary>
    public static class TxRxAcquisition
    {
        /// <param name="txSamplesVolts">TX dalgası (VOLT, DAQ çıkışı).</param>
        /// <param name="txSampleRateHz">TX örnekleme hızı.</param>
        /// <param name="acousticDelaySec">Projektörden hidrofona yayılma süresi d / c.</param>
        public static RxCapture Acquire(IDaqTx tx, IRxSource rx, double[] txSamplesVolts, double txSampleRateHz,
                                        double acousticDelaySec, TxSettings? settings = null,
                                        Action<string>? log = null, CancellationToken ct = default)
        {
            if (tx == null) throw new ArgumentNullException(nameof(tx));
            if (rx == null) throw new ArgumentNullException(nameof(rx));
            if (txSamplesVolts == null || txSamplesVolts.Length == 0) throw new ArgumentException("TX dalgası boş.", nameof(txSamplesVolts));
            if (!(txSampleRateHz > 0)) throw new ArgumentOutOfRangeException(nameof(txSampleRateHz), "TX örnekleme hızı > 0 olmalı.");
            settings ??= new TxSettings();

            double txSec = txSamplesVolts.Length / txSampleRateHz;
            double pre = Math.Max(0, settings.PreRecordSec);
            double post = Math.Max(0, acousticDelaySec + settings.TailMarginSec);

            rx.Start(new RxStartInfo { ExpectedDurationSec = pre + txSec + post, TxSampleRateHz = txSampleRateHz });   // (a)
            try
            {
                Thread.Sleep(TimeSpan.FromSeconds(pre));                                                            // (b)
                ct.ThrowIfCancellationRequested();
                tx.Generate(settings.AoChannel, txSamplesVolts, txSampleRateHz);                                    // (c)
                tx.WaitGenerationDone(TimeSpan.FromSeconds(txSec + Math.Max(0, settings.GenerationTimeoutMarginSec)));
                Thread.Sleep(TimeSpan.FromSeconds(post));                                                           // (d)
            }
            catch
            {
                try { rx.Stop(); } catch { /* asıl hata gösterilsin */ }
                throw;
            }
            RxCapture capture = rx.Stop();                                                                          // (e)
            ct.ThrowIfCancellationRequested();

            log?.Invoke(string.Format(CultureInfo.InvariantCulture,
                "Alındı: {0} örnek · {1:0} Sa/s · {2:0.000} s (TX {3:0.000} s) · RX kazancı {4:0.0} dB · {5}",
                capture.Samples.Length, capture.SampleRateHz,
                capture.SampleRateHz > 0 ? capture.Samples.Length / capture.SampleRateHz : 0,
                txSec, capture.InputGainDb, capture.SensorName));
            return capture;
        }
    }
}
