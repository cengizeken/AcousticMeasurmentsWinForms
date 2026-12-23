using System;
using System.Threading;
using System.Threading.Tasks;

namespace AcousticMeasurements.Measurement.Acquisition
{
    /// <summary>
    /// DIŞARIDA alınmış bir ölçümün TX ve RX dizileri: gönderme ve almayı SİZİN sisteminiz yaptı, kütüphaneden yalnız
    /// analiz + kayıt istenir (<c>RvsMeasurementFlow.Run(ctx, TxRxData, …)</c>).
    ///
    /// EventArgs'tan türer: sürücünüz doğrudan <c>event EventHandler&lt;TxRxData&gt; DataReady</c> olarak yayınlayabilir.
    ///
    /// Kurallar (gönder / al akışının size bıraktığı):
    ///  • RX kaydı TX'ten ÖNCE başlamış, son pulse'un varışından SONRA durmuş olmalı; arada KESİNTİSİZ.
    ///  • TX, ölçüm kontrolünün ürettiği dalgadır (ctx.TxPackage): aynı örnekleme hızı, aynı genlik. Kütüphane bunu denetler,
    ///    çünkü sonuç ctx'teki sürüş gerilimiyle hesaplanır.
    ///  • TX ile RX arasında ortak saat / tetik GEREKMEZ; pulse'lar RX kaydında bulunur.
    /// </summary>
    public sealed class TxRxData : EventArgs
    {
        /// <summary>Gönderilen TX dalgası, VOLT, DAQ çıkışı (= güç amfisi girişi). null = denetlenmez (uyarı).</summary>
        public double[]? Tx { get; set; }

        /// <summary>TX örnekleme hızı (Hz). 0 = kontrolün TX hızıyla aynı kabul edilir.</summary>
        public double TxSampleRateHz { get; set; }

        /// <summary>RX kaydı, VOLT, kesintisiz.</summary>
        public double[] Rx { get; set; } = Array.Empty<double>();

        /// <summary>RX örnekleme hızı (Hz) — RX cihazının GERÇEK hızı. Zorunlu.</summary>
        public double RxSampleRateHz { get; set; }

        /// <summary>
        /// Hidrofon çıkışı → <see cref="Rx"/> değerleri arası kazanç (dB). Yalnız sayısal sensörde (kontrolde DigitalRxSensor = true)
        /// kullanılır; DAQ AI'da Filtre / Ön Amfi kalibrasyonu geçerlidir.
        /// </summary>
        public double RxInputGainDb { get; set; }

        /// <summary>RX tam ölçeği (V, tepe). Verilirse kırpılan pulse geçersiz sayılır. null = denetlenmez.</summary>
        public double? RxFullScaleVolts { get; set; }

        /// <summary>Kayıt ve rapor için (isteğe bağlı).</summary>
        public string? SourceName { get; set; }
        public string? SerialNumber { get; set; }

        /// <summary>Almanın başladığı / bittiği an (yalnız bilgi; hesapta kullanılmaz). null = olayın geldiği an.</summary>
        public DateTime? StartedUtc { get; set; }
        public DateTime? StoppedUtc { get; set; }

        public TxRxData() { }

        public TxRxData(double[]? tx, double[] rx, double rxSampleRateHz, double rxInputGainDb = 0, double? rxFullScaleVolts = null)
        {
            Tx = tx;
            Rx = rx ?? Array.Empty<double>();
            RxSampleRateHz = rxSampleRateHz;
            RxInputGainDb = rxInputGainDb;
            RxFullScaleVolts = rxFullScaleVolts;
        }

        /// <summary>RX'i kütüphanenin veri sözleşmesine koyar. Geçersizse (boş, NaN, hız ≤ 0) hata atar.</summary>
        public RxCapture ToCapture()
        {
            var now = DateTime.UtcNow;
            var cap = new RxCapture
            {
                Samples = Rx ?? Array.Empty<double>(),
                SampleRateHz = RxSampleRateHz,
                InputGainDb = RxInputGainDb,
                FullScaleVolts = RxFullScaleVolts,
                SensorName = SourceName ?? "Dış kaynak",
                SerialNumber = SerialNumber ?? "",
                StartedUtc = StartedUtc ?? now,
                StoppedUtc = StoppedUtc ?? now
            };
            var problems = cap.Validate();
            if (problems.Length > 0) throw new InvalidOperationException("RX verisi geçersiz: " + string.Join(" ", problems));
            return cap;
        }

        /// <summary>
        /// Bir olayın İLK kez tetiklenmesini bekler ve verisini döner. Olay sürücünüzün iş parçacığından gelebilir.
        /// </summary>
        /// <param name="subscribe">ör. <c>h => myDevice.DataReady += h</c></param>
        /// <param name="unsubscribe">ör. <c>h => myDevice.DataReady -= h</c></param>
        /// <param name="timeout">Süre dolarsa <see cref="TimeoutException"/>.</param>
        /// <example>
        /// <code>
        /// myDevice.StartMeasurement(ctx.TxPackage.Samples, ctx.TxPackage.SampleRate);   // SİZİN sisteminiz gönderir + alır
        /// TxRxData data = await TxRxData.WaitForAsync(h => myDevice.DataReady += h, h => myDevice.DataReady -= h,
        ///                                             TimeSpan.FromSeconds(30), token);
        /// RvsFlowResult r = await Task.Run(() => RvsMeasurementFlow.Run(ctx, data, options));
        /// </code>
        /// </example>
        public static async Task<TxRxData> WaitForAsync(Action<EventHandler<TxRxData>> subscribe,
                                                        Action<EventHandler<TxRxData>> unsubscribe,
                                                        TimeSpan timeout, CancellationToken ct = default)
        {
            if (subscribe == null) throw new ArgumentNullException(nameof(subscribe));
            if (unsubscribe == null) throw new ArgumentNullException(nameof(unsubscribe));
            var tcs = new TaskCompletionSource<TxRxData>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<TxRxData> handler = (s, e) => tcs.TrySetResult(e);
            subscribe(handler);
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(timeout);
                using (timeoutCts.Token.Register(() =>
                {
                    if (ct.IsCancellationRequested) tcs.TrySetCanceled(ct);
                    else tcs.TrySetException(new TimeoutException($"TX / RX verisi {timeout.TotalSeconds:0.#} s içinde gelmedi."));
                }))
                {
                    return await tcs.Task.ConfigureAwait(false);
                }
            }
            finally { unsubscribe(handler); }
        }
    }
}
