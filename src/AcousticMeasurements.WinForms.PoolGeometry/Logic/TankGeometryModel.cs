using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AcousticMeasurements.Physics;

namespace AcousticMeasurements.WinForms.PoolGeometry.Logic
{
    /// <summary>
    /// Kalıcı ayar biçimi — C:\Repos TankGeometrySettings ile AYNI alan adları ve varsayılanlar
    /// (DAQ ayar dosyası / manifest ile uyumlu).
    /// </summary>
    public sealed class TankGeometrySettings
    {
        public double TankLengthM { get; set; } = 9.0;
        public double TankWidthM { get; set; } = 6.0;
        public double TankDepthM { get; set; } = 5.0;
        public double TxX { get; set; } = 4.5;
        public double TxY { get; set; } = 2.0;
        public double TxZ { get; set; } = 3.0;
        public double RxX { get; set; } = 5.5;
        public double RxY { get; set; } = 2.0;
        public double RxZ { get; set; } = 3.0;
        public string OriginCorner { get; set; } = "Sol_Yuzey_On";
        public double SoundSpeedMps { get; set; } = 1480.0;
        public double TemperatureC { get; set; } = 20.0;
        public double SalinityPpt { get; set; } = 0.0;
        public double Ph { get; set; } = 7.5;
    }

    /// <summary>Zaman çizelgesi grubu: aynı PW ve PRI'li segmentler (C:\Repos EfzTimingGroup ile aynı).</summary>
    public sealed class EfzTimingGroup
    {
        public double PulseWidthSec { get; set; }
        public double PriSec { get; set; }
        public double MinFrequencyHz { get; set; }
        public double MaxFrequencyHz { get; set; }
        public int Count { get; set; }
        public EfzStatus Status { get; set; }
        public double MinUsableCycles { get; set; }
        public string Reason { get; set; } = "";

        public string StatusText => Status == EfzStatus.Ok ? "OK" : Status == EfzStatus.Warning ? "Uyarı" : "Hata";

        public string Label
        {
            get
            {
                var c = CultureInfo.CurrentCulture;
                string f = Math.Abs(MaxFrequencyHz - MinFrequencyHz) < 0.5
                    ? (MinFrequencyHz / 1000.0).ToString("0.###", c) + " kHz"
                    : (MinFrequencyHz / 1000.0).ToString("0.###", c) + "–" + (MaxFrequencyHz / 1000.0).ToString("0.###", c) + " kHz";
                return $"PW {(PulseWidthSec * 1e3).ToString("0.###", c)} ms · {f} · {Count} pulse";
            }
        }

        public string Detail
        {
            get
            {
                var c = CultureInfo.CurrentCulture;
                return $"PRI {(PriSec * 1e3).ToString("0.###", c)} ms · yankısız çevrim ≥ {MinUsableCycles.ToString("0.#", c)} · {Reason}";
            }
        }
    }

    /// <summary>
    /// Havuz geometrisi + su — C:\Repos TankGeometryViewModel (+ EfzPanelViewModel özet/zamanlama) mantığının UI'sız,
    /// BİREBİR taşınmış hâli: alanlar, metinler, doğrulama, EFZ, hazırlık kalemi, su ve manifest blokları AYNEN.
    /// Koordinat: tank-mutlak (m), X = boy, Y = derinlik (0 = yüzey), Z = en.
    /// </summary>
    public sealed class TankGeometryModel
    {
        private double _tankLengthM = 9.0, _tankWidthM = 6.0, _tankDepthM = 5.0;
        private double _txX = 4.5, _txY = 2.0, _txZ = 3.0, _rxX = 5.5, _rxY = 2.0, _rxZ = 3.0;
        private TankOriginCorner _originCorner = TankOriginCorner.Sol_Yuzey_On;
        private double _soundSpeedMps = 1480.0, _temperatureC = 20.0, _salinityPpt = 0.0, _ph = 7.5;
        private bool _suspend;

        /// <summary>Değerlendirme eşikleri (pay 50 µs, en az 2 çevrim — recipe varsayılanlarıyla aynı).</summary>
        public EfzTimelineOptions Options { get; } = new EfzTimelineOptions();

        public double TankLengthM { get => _tankLengthM; set => Set(ref _tankLengthM, value); }
        public double TankWidthM { get => _tankWidthM; set => Set(ref _tankWidthM, value); }
        public double TankDepthM { get => _tankDepthM; set => Set(ref _tankDepthM, value); }
        public double TxX { get => _txX; set => Set(ref _txX, value); }
        public double TxY { get => _txY; set => Set(ref _txY, value); }
        public double TxZ { get => _txZ; set => Set(ref _txZ, value); }
        public double RxX { get => _rxX; set => Set(ref _rxX, value); }
        public double RxY { get => _rxY; set => Set(ref _rxY, value); }
        public double RxZ { get => _rxZ; set => Set(ref _rxZ, value); }
        public TankOriginCorner OriginCorner { get => _originCorner; set { if (_originCorner == value) return; _originCorner = value; RaiseEdited(); } }
        public double SoundSpeedMps { get => _soundSpeedMps; set => Set(ref _soundSpeedMps, value); }
        public double TemperatureC { get => _temperatureC; set => Set(ref _temperatureC, value); }
        public double SalinityPpt { get => _salinityPpt; set => Set(ref _salinityPpt, value); }
        public double Ph { get => _ph; set => Set(ref _ph, value); }

        /// <summary>Satır etiketleri (hangi uçta hangi cihaz). Sayfa moda göre ayarlar.</summary>
        public string TxPositionLabel { get; set; } = "TX · projektör (m)";
        public string RxPositionLabel { get; set; } = "RX · hidrofon (m)";

        // ── Hesap sonuçları ──
        public double TxRxDistanceM { get; private set; }
        public bool GeometryValid { get; private set; }
        public EchoFreeZoneResult? EchoFree { get; private set; }
        public string GeometryText { get; private set; } = "";
        public IReadOnlyList<EfzSegmentTiming> Timeline { get; private set; } = Array.Empty<EfzSegmentTiming>();
        public IReadOnlyList<EfzTimingGroup> TimingGroups { get; private set; } = Array.Empty<EfzTimingGroup>();
        public EfzStatus WorstStatus { get; private set; } = EfzStatus.Ok;
        public string SummaryText { get; private set; } = "Geometri girilmedi.";
        public bool HasPlan { get; private set; }

        /// <summary>Hazırlık kalemi (C:\Repos ReadinessItem.Set ile aynı anlam): hazır mı + açıklama.</summary>
        public bool ReadinessReady { get; private set; }
        public string ReadinessDetail { get; private set; } = "";

        public double DirectDelaySec => GeometryValid && SoundSpeedMps > 0 ? TxRxDistanceM / SoundSpeedMps : double.NaN;

        /// <summary>Ortalama derinlik = TX/RX derinliklerinin ortalaması (C:\Repos BuildWater ile aynı).</summary>
        public double MeanDepthM => GeometryValid ? (TxY + RxY) / 2.0 : double.NaN;

        /// <summary>Kullanıcı (ya da kod) bir giriş alanını değiştirdi.</summary>
        public event EventHandler? Edited;

        /// <summary>Recompute tamamlandı.</summary>
        public event EventHandler? Recomputed;

        private void Set(ref double field, double value)
        {
            if (field.Equals(value)) return;
            field = value;
            RaiseEdited();
        }

        private void RaiseEdited() { if (!_suspend) Edited?.Invoke(this, EventArgs.Empty); }

        public TankGeometry BuildTank() => new TankGeometry
        {
            Length = TankLengthM,
            Width = TankWidthM,
            Depth = TankDepthM,
            TxPosition = new Point3D(TxX, TxY, TxZ),
            RxPosition = new Point3D(RxX, RxY, RxZ),
            SoundSpeed = SoundSpeedMps,
            TemperatureCelsius = TemperatureC,
            SalinityPpt = SalinityPpt,
            Ph = Ph,
            OriginCorner = OriginCorner
        };

        /// <summary>Ayardan yükle (Edited olayı TETİKLENMEZ).</summary>
        public void LoadFrom(TankGeometrySettings s)
        {
            if (s == null) return;
            _suspend = true;
            try
            {
                TankLengthM = s.TankLengthM; TankWidthM = s.TankWidthM; TankDepthM = s.TankDepthM;
                TxX = s.TxX; TxY = s.TxY; TxZ = s.TxZ;
                RxX = s.RxX; RxY = s.RxY; RxZ = s.RxZ;
                OriginCorner = Enum.TryParse<TankOriginCorner>(s.OriginCorner, out var oc) ? oc : TankOriginCorner.Sol_Yuzey_On;
                SoundSpeedMps = s.SoundSpeedMps; TemperatureC = s.TemperatureC; SalinityPpt = s.SalinityPpt; Ph = s.Ph;
            }
            finally { _suspend = false; }
        }

        public TankGeometrySettings ToSettings() => new TankGeometrySettings
        {
            TankLengthM = TankLengthM, TankWidthM = TankWidthM, TankDepthM = TankDepthM,
            TxX = TxX, TxY = TxY, TxZ = TxZ,
            RxX = RxX, RxY = RxY, RxZ = RxZ,
            OriginCorner = OriginCorner.ToString(),
            SoundSpeedMps = SoundSpeedMps, TemperatureC = TemperatureC, SalinityPpt = SalinityPpt, Ph = Ph
        };

        /// <summary>
        /// Mesafe, geçerlilik, EFZ, metin, hazırlık kalemi ve zamanlama (C:\Repos Recompute + EfzPanel.Update'ten AYNEN).
        /// <paramref name="segments"/>: Signal Editor planı (PW/PRI saniye); null/boş = plan yok.
        /// </summary>
        public void Recompute(IReadOnlyList<EfzSegmentInput>? segments)
        {
            var tank = BuildTank();
            TxRxDistanceM = tank.TxRxDistanceMeters;
            GeometryValid = tank.Validate(out string err) && TxRxDistanceM > 0 && SoundSpeedMps > 0;
            EchoFreeZoneResult? efz = null;
            if (GeometryValid)
            {
                try { efz = EchoFreeZoneCalculator.Compute(tank); } catch { efz = null; }
            }
            EchoFree = efz;

            double tof = SoundSpeedMps > 0 ? TxRxDistanceM / SoundSpeedMps : double.NaN;
            string efzText = efz != null
                ? $" · yankısız süre {efz.EchoFreeTimeSec * 1e6:F0} µs (ilk yansıma: {efz.FirstReflection.Surface})"
                : "";
            GeometryText = GeometryValid
                ? $"TX–RX mesafesi {TxRxDistanceM:F3} m · doğrudan yol gecikmesi {tof * 1e6:F1} µs{efzText}"
                : !tank.Validate(out err) ? err : "TX–RX mesafesi 0 veya ses hızı geçersiz.";

            // Uzun PW yankısız süreyi aşarsa doğrudan yol yansımayla örtüşür.
            var segs = segments?.Where(s => s != null && s.PulseWidthSec > 0).ToList() ?? new List<EfzSegmentInput>();
            HasPlan = segs.Count > 0;
            string pwNote = "";
            if (efz != null && segs.Count > 0)
            {
                double maxPw = segs.Max(s => s.PulseWidthSec);
                if (maxPw > efz.EchoFreeTimeSec)
                    pwNote = $" · UYARI: en uzun PW {maxPw * 1e3:F2} ms > yankısız süre {efz.EchoFreeTimeSec * 1e3:F2} ms";
            }
            ReadinessReady = GeometryValid && pwNote.Length == 0;
            ReadinessDetail = (GeometryValid ? GeometryText : "Geçersiz: " + GeometryText) + pwNote;

            // Zamanlama (EfzPanelViewModel.Update)
            Timeline = efz != null ? EfzTimeline.Build(efz, segs, Options) : (IReadOnlyList<EfzSegmentTiming>)Array.Empty<EfzSegmentTiming>();
            TimingGroups = Group(Timeline);
            WorstStatus = EfzTimeline.Worst(Timeline);
            SummaryText = BuildSummary(efz);

            Recomputed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Su koşulları (absorpsiyon); derinlik = TX/RX derinliklerinin ortalaması.</summary>
        public WaterConditions BuildWater() => new WaterConditions
        {
            TemperatureC = TemperatureC,
            SalinityPpt = SalinityPpt,
            Ph = Ph,
            DepthM = MeanDepthM,
            SoundSpeedMps = SoundSpeedMps > 0 ? SoundSpeedMps : double.NaN
        };

        public int CountStatus(EfzStatus status) => Timeline.Count(t => t.Status == status);

        private string BuildSummary(EchoFreeZoneResult? efz)
        {
            var c = CultureInfo.CurrentCulture;
            if (efz == null) return GeometryValid ? "Geometri geçersiz — EFZ hesaplanamadı." : "Geometri geçersiz — EFZ hesaplanamadı.";
            string head = $"Direkt {(efz.DirectDelaySeconds * 1e6).ToString("F0", c)} µs · yankısız {(efz.EchoFreeTimeSec * 1e6).ToString("F0", c)} µs " +
                          $"(ilk yansıma: {efz.FirstReflection?.Surface})";
            if (Timeline.Count == 0) return head + " · plan yok (Signal Editor ▸ Üret).";
            int ok = CountStatus(EfzStatus.Ok);
            int warn = CountStatus(EfzStatus.Warning);
            int err = CountStatus(EfzStatus.Error);
            return head + $" · {Timeline.Count} pulse: {ok} OK, {warn} uyarı, {err} hata";
        }

        /// <summary>Aynı PW + PRI'li segmentleri tek satıra toplar (C:\Repos EfzPanelViewModel.Group ile aynı).</summary>
        public static IReadOnlyList<EfzTimingGroup> Group(IEnumerable<EfzSegmentTiming> timeline)
        {
            return timeline
                .GroupBy(t => (Pw: Math.Round(t.PulseWidthSec * 1e9), Pri: Math.Round(t.PriSec * 1e9)))
                .Select(g =>
                {
                    var worst = g.OrderByDescending(t => t.Status).ThenBy(t => t.UsableCycles).First();
                    return new EfzTimingGroup
                    {
                        PulseWidthSec = g.First().PulseWidthSec,
                        PriSec = g.First().PriSec,
                        MinFrequencyHz = g.Min(t => t.FrequencyHz),
                        MaxFrequencyHz = g.Max(t => t.FrequencyHz),
                        Count = g.Count(),
                        Status = worst.Status,
                        MinUsableCycles = g.Min(t => t.UsableCycles),
                        Reason = worst.Reason
                    };
                })
                .OrderBy(g => g.PulseWidthSec).ThenBy(g => g.PriSec)
                .ToList();
        }

        /// <summary>Yansıma noktası: TX'in görüntüsü → RX doğrusunun yansıtıcı düzlemi kestiği yer (çizim için).</summary>
        public static Point3D? ReflectionPoint(TankGeometry tank, ReflectionPath path)
        {
            if (tank == null || path?.ImageSource == null) return null;
            var tx = tank.TxPosition; var rx = tank.RxPosition; var im = path.ImageSource;
            double nx = im.X - tx.X, ny = im.Y - tx.Y, nz = im.Z - tx.Z;
            double nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (nl < 1e-12) return null;
            nx /= nl; ny /= nl; nz /= nl;
            double mx = (tx.X + im.X) / 2, my = (tx.Y + im.Y) / 2, mz = (tx.Z + im.Z) / 2;
            double dx = rx.X - im.X, dy = rx.Y - im.Y, dz = rx.Z - im.Z;
            double den = nx * dx + ny * dy + nz * dz;
            if (Math.Abs(den) < 1e-12) return null;
            double t = (nx * (mx - im.X) + ny * (my - im.Y) + nz * (mz - im.Z)) / den;
            return new Point3D(im.X + t * dx, im.Y + t * dy, im.Z + t * dz);
        }
    }
}
