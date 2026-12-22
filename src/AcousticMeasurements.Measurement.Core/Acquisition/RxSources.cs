using System;
using System.Collections.Generic;

namespace AcousticMeasurements.Measurement.Acquisition
{
    // ═══════════════════════════════════════════════════════════════════════════
    //  RX KAYNAĞI — ölçüm akışı RX'in nereden geldiğini bilmez; yalnız IRxSource'u görür.
    //
    //    IRxSource ─┬─ ExternalRxSource : sayısal sensör (Ethernet, FTDI, USB …) → dışarıdan double[] VOLT
    //               └─ DaqRxSource      : DAQ analog girişi (AI)
    //
    //  İkisi de sonunda tek veri sözleşmesini üretir: RxCapture.
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary><see cref="IRxSource.Start"/>'a verilen bilgi.</summary>
    public sealed class RxStartInfo
    {
        /// <summary>Beklenen toplam kayıt süresi (s): ön kayıt + TX + akustik gecikme + pay. Arabellek boyutu için ipucu.</summary>
        public double ExpectedDurationSec { get; init; }

        /// <summary>TX dalgasının örnekleme hızı (Hz). RX hızı verilmemiş DAQ AI kaynağı bunu kullanır.</summary>
        public double TxSampleRateHz { get; init; }
    }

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
        /// true: sayısal sensör → ölçüm kontrolünde <c>DigitalRxSensor = true</c> olmalı; RX kazancı <see cref="RxCapture.InputGainDb"/>,
        /// kayıt klasörü …_DIG-…. false: DAQ AI → Filtre / Ön Amfi kalibrasyonu, kayıt klasörü …_DAQ-….
        /// </summary>
        bool IsDigital { get; }

        /// <summary>Almayı başlatır.</summary>
        void Start(RxStartInfo info);

        /// <summary>Almayı durdurur ve başlangıçtan beri alınan TÜM örnekleri döner.</summary>
        RxCapture Stop();
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  Sayısal sensör
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// SİZİN sayısal sensör sürücünüzün açılan yüzü. Byte katarını VOLTA çevirmek sizin işinizdir (ölçek katsayısı, işaret,
    /// bit sayısı); bu arayüz yalnız sonucu (double[] volt) ister.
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

        /// <summary>ADC tam ölçeği (V, tepe). Verilirse kırpılan pulse geçersiz sayılır. null = denetlenmez.</summary>
        double? FullScaleVolts { get; }

        /// <summary>Almayı başlat (sürekli kip).</summary>
        void StartCapture();

        /// <summary>Almayı durdur; başlangıçtan beri alınan TÜM örnekleri VOLT olarak döndür.</summary>
        double[] StopCapture();
    }

    /// <summary>
    /// Sayısal sensörü <see cref="IRxSource"/> yapar: sensörden gelen double[] volt dizisini <see cref="RxCapture"/>'a koyar
    /// ve doğrular. İki kullanım:
    ///  • <c>new ExternalRxSource(sensor)</c> — sürücünüz <see cref="IDigitalSensor"/> uygular.
    ///  • <c>ExternalRxSource.FromDelegates(...)</c> — arayüz yazmadan: başlat / durdur-ve-oku işlevlerinizi verin.
    /// </summary>
    public sealed class ExternalRxSource : IRxSource
    {
        private readonly IDigitalSensor _sensor;
        private DateTime _startedUtc;

        public ExternalRxSource(IDigitalSensor sensor) => _sensor = sensor ?? throw new ArgumentNullException(nameof(sensor));

        public IDigitalSensor Sensor => _sensor;
        public string Name => _sensor.Name;
        public string SerialNumber => _sensor.SerialNumber;
        public bool IsDigital => true;

        public void Start(RxStartInfo info)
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
                                                     double inputGainDb = 0, double? fullScaleVolts = null)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (stopAndRead == null) throw new ArgumentNullException(nameof(stopAndRead));
            return new ExternalRxSource(new DelegateSensor(name, serialNumber, sampleRateHz, inputGainDb, fullScaleVolts, start, stopAndRead));
        }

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

        /// <summary>Bir blok VOLT örnek ekler (Begin ile End arasında; dışındaki bloklar yok sayılır).</summary>
        public void Append(double[] voltsBlock)
        {
            if (voltsBlock == null) return;
            lock (_lock) { if (_active) _samples.AddRange(voltsBlock); }
        }

        /// <summary>Kabulü durdurur ve toplanan tüm örnekleri döner.</summary>
        public double[] End() { lock (_lock) { _active = false; return _samples.ToArray(); } }
    }

    // ───────────────────────────────────────────────────────────────────────────
    //  DAQ analog girişi
    // ───────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// RX = DAQ AI. Analog zincirde RX kazancı Filtre / Ön Amfi kalibrasyonudur (kontrolde <c>DigitalRxSensor = false</c>).
    /// TX ve RX aynı DAQ'taysa: <c>new DaqRxSource(daq, "ai0")</c> (daq: <see cref="IMeasurementDaq"/>).
    /// </summary>
    public sealed class DaqRxSource : IRxSource
    {
        private readonly double _rate;
        private double _effectiveRate;
        private DateTime _startedUtc;

        /// <param name="ai">DAQ'ınızın AI adaptörü.</param>
        /// <param name="aiChannel">AI kanalı (sürücünüzün adlandırması).</param>
        /// <param name="sampleRateHz">AI örnekleme hızı (Hz). 0 = TX ile aynı.</param>
        /// <param name="rangeVolts">AI aralığı (±V); kırpma denetimi için tam ölçek olarak da kullanılır.</param>
        public DaqRxSource(IDaqAi ai, string aiChannel = "ai0", double sampleRateHz = 0, double rangeVolts = 10.0)
        {
            Daq = ai ?? throw new ArgumentNullException(nameof(ai));
            Channel = aiChannel ?? "";
            _rate = sampleRateHz;
            RangeVolts = rangeVolts;
        }

        public IDaqAi Daq { get; }
        public string Channel { get; }
        public double RangeVolts { get; }

        public string Name => Daq.Model + " " + Channel;
        public string SerialNumber => Daq.SerialNumber;
        public bool IsDigital => false;

        public void Start(RxStartInfo info)
        {
            _effectiveRate = _rate > 0 ? _rate : info?.TxSampleRateHz ?? 0;
            if (!(_effectiveRate > 0))
                throw new InvalidOperationException("DaqRxSource: AI örnekleme hızı belirlenemedi (sampleRateHz = 0 ve TX hızı bilinmiyor).");
            _startedUtc = DateTime.UtcNow;
            Daq.StartAcquisition(Channel, _effectiveRate, RangeVolts);
        }

        public RxCapture Stop() => new RxCapture
        {
            Samples = Daq.StopAcquisition() ?? Array.Empty<double>(),
            SampleRateHz = _effectiveRate,     // AI'nın GERÇEK hızı
            FullScaleVolts = RangeVolts,       // kırpma denetimi
            InputGainDb = 0,                   // analog yolda kullanılmaz (Filtre / Ön Amfi kalibrasyonu geçerli)
            SensorName = Name,
            SerialNumber = SerialNumber,
            StartedUtc = _startedUtc,
            StoppedUtc = DateTime.UtcNow
        };
    }
}
