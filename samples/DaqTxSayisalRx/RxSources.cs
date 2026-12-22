using System;
using System.Collections.Generic;
using AcousticMeasurements.Measurement;

namespace DaqTxSayisalRx
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  RX KAYNAĞI — ölçüm akışı RX'in nereden geldiğini bilmez; yalnız IRxSource'u görür.
    //
    //    IRxSource ─┬─ ExternalRxSource : sayısal sensör (Ethernet, FTDI, USB …) → dışarıdan double[] VOLT
    //               └─ DaqRxSource      : DAQ analog girişi (AI) — karşılaştırma ve analog zincir için
    //
    //  Her ikisi de sonunda kütüphanenin tek veri sözleşmesini üretir: RxCapture (Measurement.Core).
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Alma tarafı. Sözleşme:
    ///  1. <see cref="Start"/>: almayı BAŞLAT (TX'ten önce çağrılır; tam başlama anı önemli değil).
    ///  2. TX katarı gönderilir.
    ///  3. <see cref="Stop"/>: son pulse'un varışından sonra almayı DURDUR ve tüm kaydı <see cref="RxCapture"/> olarak ver.
    /// Arada örnekler KESİNTİSİZ olmalı (boşluk, tekrar yok). Değerler VOLT.
    /// </summary>
    public interface IRxSource
    {
        /// <summary>Rapor ve kayıt için ad (ör. "XYZ-100 kanal 1").</summary>
        string Name { get; }
        string SerialNumber { get; }

        /// <summary>
        /// true: sayısal sensör → kontrolde <c>DigitalRxSensor = true</c> olmalı; RX kazancı <see cref="RxCapture.InputGainDb"/>,
        /// kayıt klasörü …_DIG-RVS / …_DIG-TVR. false: DAQ AI → Filtre / Ön Amfi kalibrasyonu, …_DAQ-….
        /// </summary>
        bool IsDigital { get; }

        /// <summary>Almayı başlatır. <paramref name="expectedDurationSec"/>: beklenen toplam kayıt süresi (arabellek boyutu için ipucu).</summary>
        void Start(double expectedDurationSec);

        /// <summary>Almayı durdurur ve başlangıçtan beri alınan TÜM örnekleri döner.</summary>
        RxCapture Stop();
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  Sayısal sensör
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// SİZİN sayısal sensör sürücünüzün açılan yüzü. Byte katarını VOLTA çevirmek sizin işinizdir (sensörün ölçek katsayısı,
    /// işaret, bit sayısı); bu arayüz yalnız sonucu (double[] volt) ister.
    /// </summary>
    public interface IDigitalSensor
    {
        string Name { get; }
        string SerialNumber { get; }

        /// <summary>Sensörün GERÇEK örnekleme hızı (Hz). DAQ'ınkinden farklı olabilir; küçük saat sapmaları (ppm) izlenir.</summary>
        double SampleRateHz { get; }

        /// <summary>
        /// Hidrofon çıkışı → <see cref="StopCapture"/> değerleri arası kazanç (dB, V/V). Sensörün içinde ön yükselteç varsa
        /// onun kazancı; volt değerleri zaten hidrofon çıkışı ise 0. Analizde BÖLÜNÜR (RX ön amfisi gibi).
        /// </summary>
        double InputGainDb { get; }

        /// <summary>ADC tam ölçeği (V, tepe; volt cinsinden). Verilirse kırpılan pulse geçersiz sayılır. null = denetlenmez.</summary>
        double? FullScaleVolts { get; }

        /// <summary>Almayı başlat (sürekli kip).</summary>
        void StartCapture();

        /// <summary>Almayı durdur; başlangıçtan beri alınan TÜM örnekleri VOLT olarak döndür.</summary>
        double[] StopCapture();
    }

    /// <summary>
    /// Sayısal sensörü <see cref="IRxSource"/> yapar: sensörden gelen double[] volt dizisini <see cref="RxCapture"/>'a koyar.
    /// İki kullanım:
    ///  • <c>new ExternalRxSource(sensor)</c> — sürücünüz <see cref="IDigitalSensor"/> uygular.
    ///  • <c>ExternalRxSource.FromDelegates(...)</c> — arayüz yazmadan: başlat / durdur-ve-oku işlevlerinizi verin.
    /// </summary>
    public sealed class ExternalRxSource : IRxSource
    {
        private readonly IDigitalSensor _sensor;
        private DateTime _startedUtc;

        public ExternalRxSource(IDigitalSensor sensor) => _sensor = sensor ?? throw new ArgumentNullException(nameof(sensor));

        public string Name => _sensor.Name;
        public string SerialNumber => _sensor.SerialNumber;
        public bool IsDigital => true;

        public void Start(double expectedDurationSec)
        {
            _startedUtc = DateTime.UtcNow;
            _sensor.StartCapture();
        }

        public RxCapture Stop()
        {
            double[] volts = _sensor.StopCapture() ?? Array.Empty<double>();
            var capture = new RxCapture
            {
                Samples = volts,                          // kesintisiz, VOLT
                SampleRateHz = _sensor.SampleRateHz,      // sensörün gerçek hızı
                InputGainDb = _sensor.InputGainDb,        // hidrofon çıkışı → Samples kazancı (dB)
                FullScaleVolts = _sensor.FullScaleVolts,  // kırpma denetimi
                SensorName = _sensor.Name,
                SerialNumber = _sensor.SerialNumber,
                StartedUtc = _startedUtc,                 // yalnız bilgi; hesapta kullanılmaz
                StoppedUtc = DateTime.UtcNow
            };
            var problems = capture.Validate();            // boş dizi, NaN, geçersiz hız …
            if (problems.Length > 0)
                throw new InvalidOperationException("Sensör verisi geçersiz: " + string.Join(" ", problems));
            return capture;
        }

        /// <summary>
        /// Arayüz yazmadan sayısal sensör: <paramref name="start"/> almayı başlatır, <paramref name="stopAndRead"/> durdurup
        /// TÜM örnekleri VOLT olarak döndürür.
        /// </summary>
        public static ExternalRxSource FromDelegates(string name, string serialNumber, double sampleRateHz,
                                                     Action start, Func<double[]> stopAndRead,
                                                     double inputGainDb = 0, double? fullScaleVolts = null) =>
            new ExternalRxSource(new DelegateSensor(name, serialNumber, sampleRateHz, inputGainDb, fullScaleVolts, start, stopAndRead));

        private sealed class DelegateSensor : IDigitalSensor
        {
            private readonly Action _start;
            private readonly Func<double[]> _stop;
            public DelegateSensor(string n, string sn, double fs, double g, double? fsv, Action start, Func<double[]> stop)
            {
                Name = n; SerialNumber = sn; SampleRateHz = fs; InputGainDb = g; FullScaleVolts = fsv; _start = start; _stop = stop;
            }
            public string Name { get; }
            public string SerialNumber { get; }
            public double SampleRateHz { get; }
            public double InputGainDb { get; }
            public double? FullScaleVolts { get; }
            public void StartCapture() => _start();
            public double[] StopCapture() => _stop();
        }
    }

    /// <summary>
    /// Olay (event) ile blok blok veri veren sürücüler için arabellek: sürücünüzün "veri geldi" olayında <see cref="Append"/>
    /// çağırın; <see cref="Begin"/> almayı başlatırken, <see cref="End"/> durdururken. İş parçacığı güvenli.
    /// </summary>
    /// <example>
    /// <code>
    /// var buf = new StreamingVoltageBuffer();
    /// myDriver.DataReceived += bytes => buf.Append(MyConvertToVolts(bytes));   // SİZİN dönüşümünüz
    /// var rx = ExternalRxSource.FromDelegates("XYZ-100", "SN123", 250_000,
    ///     start: () => { buf.Begin(); myDriver.Start(); },
    ///     stopAndRead: () => { myDriver.Stop(); return buf.End(); },
    ///     inputGainDb: 20, fullScaleVolts: 2.5);
    /// </code>
    /// </example>
    public sealed class StreamingVoltageBuffer
    {
        private readonly List<double> _samples = new List<double>();
        private readonly object _lock = new object();
        private bool _active;

        /// <summary>Arabelleği boşaltır ve kabul etmeye başlar.</summary>
        public void Begin() { lock (_lock) { _samples.Clear(); _active = true; } }

        /// <summary>Bir blok VOLT örnek ekler (Begin ile End arasında).</summary>
        public void Append(double[] voltsBlock)
        {
            if (voltsBlock == null) return;
            lock (_lock) { if (_active) _samples.AddRange(voltsBlock); }
        }

        /// <summary>Kabulü durdurur ve toplanan tüm örnekleri döner.</summary>
        public double[] End() { lock (_lock) { _active = false; return _samples.ToArray(); } }
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  DAQ analog girişi (karşılaştırma için: aynı akış, RX DAQ AI'dan)
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>DAQ analog girişi (AI). Kendi sürücünüzü bununla sarın.</summary>
    public interface IDaqAi
    {
        string Model { get; }
        string SerialNumber { get; }
        void StartAcquisition(string aiChannel, double sampleRateHz, double rangeVolts);
        double[] StopAcquisition();
    }

    /// <summary>RX = DAQ AI. Analog zincirde RX kazancı Filtre / Ön Amfi kalibrasyonudur (kontrolde <c>DigitalRxSensor = false</c>).</summary>
    public sealed class DaqRxSource : IRxSource
    {
        private readonly IDaqAi _ai;
        private readonly string _channel;
        private readonly double _rate, _range;
        private DateTime _startedUtc;

        public DaqRxSource(IDaqAi ai, string aiChannel, double sampleRateHz, double rangeVolts)
        {
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            _channel = aiChannel; _rate = sampleRateHz; _range = rangeVolts;
        }

        public string Name => _ai.Model + " " + _channel;
        public string SerialNumber => _ai.SerialNumber;
        public bool IsDigital => false;

        public void Start(double expectedDurationSec)
        {
            _startedUtc = DateTime.UtcNow;
            _ai.StartAcquisition(_channel, _rate, _range);
        }

        public RxCapture Stop() => new RxCapture
        {
            Samples = _ai.StopAcquisition(),
            SampleRateHz = _rate,
            FullScaleVolts = _range,
            InputGainDb = 0,                  // analog yolda kullanılmaz (Filtre / Ön Amfi kalibrasyonu geçerli)
            SensorName = Name,
            SerialNumber = SerialNumber,
            StartedUtc = _startedUtc,
            StoppedUtc = DateTime.UtcNow
        };
    }
}
