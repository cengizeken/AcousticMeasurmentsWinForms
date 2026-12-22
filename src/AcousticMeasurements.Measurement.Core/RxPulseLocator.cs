using System;
using System.Collections.Generic;
using System.Linq;
using AcousticMeasurements.DaqSweep;

namespace AcousticMeasurements.Measurement
{
    /// <summary>Pulse bulma ayarları.</summary>
    public sealed class LocatorOptions
    {
        /// <summary>Bulundu sayılması için gürültü tabanının üzerindeki en küçük düzey (dB).</summary>
        public double DetectionThresholdDb { get; set; } = 12.0;

        /// <summary>
        /// İLK pulse için ek koşul: eşiği aşan bölge, o frekanstaki en güçlü tepenin en çok bu kadar dB altında olmalı.
        /// Uzun sessiz ön kayıtta gürültü tepelerinin <see cref="DetectionThresholdDb"/>'yi rastgele aşıp direkt varış
        /// sanılmasını önler (direkt varış kaydın en güçlü sinyalidir; yansımalar ondan sonra ve daha zayıf gelir).
        /// SNR bu değerden düşükse yalnız <see cref="DetectionThresholdDb"/> geçerlidir. 0 ya da NaN = kapalı.
        /// </summary>
        public double FirstPulseBelowPeakDb { get; set; } = 20.0;

        /// <summary>
        /// İlk pulse'tan sonra her pulse'un beklenen yerinin çevresinde arama yarı genişliği (s).
        /// NaN = otomatik: min(0,4·PRI, max(2·PW, 2 ms)). Sensör/DAQ saat sapması bu pencereyle izlenir.
        /// </summary>
        public double SearchHalfWidthSec { get; set; } = double.NaN;
    }

    /// <summary>Planlanan bir pulse'un RX kaydındaki yeri.</summary>
    public sealed class LocatedPulse
    {
        public int SlotIndex { get; set; }
        public int SegmentIndex { get; set; }
        public double FrequencyHz { get; set; }

        /// <summary>Katar içindeki planlanan başlangıç (s, DAQ zamanı).</summary>
        public double PlannedStartSec { get; set; }

        /// <summary>Direkt varışın RX kaydındaki ilk örneği (yaklaşık; kesin konum matched filter ile).</summary>
        public long ArrivalIndex { get; set; } = -1;

        /// <summary>Varış zamanı (s, RX kaydının başına göre).</summary>
        public double ArrivalSec { get; set; } = double.NaN;

        /// <summary>Kaba genlik kestirimi (V, kayıttaki birimde).</summary>
        public double AmplitudeEstimate { get; set; } = double.NaN;

        /// <summary>Gürültü tabanına göre düzey (dB).</summary>
        public double SnrDb { get; set; } = double.NaN;

        public bool Found { get; set; }

        /// <summary>Bulunamadı / şüpheli ise neden.</summary>
        public string? Problem { get; set; }
    }

    /// <summary>
    /// Ortak zaman tabanı OLMAYAN RX kaydında (sayısal sensör) planlanan pulse'ları bulur.
    ///
    /// Yöntem: her pulse'un frekansında karmaşık demodülasyon + PW uzunluğunda kayan toplam (dikdörtgen eşlenik süzgeç).
    ///   1. İlk pulse tüm kayıtta aranır: gürültü tabanının <see cref="LocatorOptions.DetectionThresholdDb"/> üzerine
    ///      VE en güçlü tepenin <see cref="LocatorOptions.FirstPulseBelowPeakDb"/> altından yukarı çıkan İLK bölgenin
    ///      tepesi = direkt varış (yansımalar daha sonra gelir; gürültü tepeleri ikinci koşulu geçemez).
    ///   2. Sonraki pulse'lar plandaki aralıklarla beklenen yerin çevresinde aranır; her bulunan pulse kaymayı
    ///      günceller (sensör ile DAQ saatleri arasındaki ppm düzeyi sapma böylece izlenir).
    /// Gürültü tabanı, kaydın katardan önceki sessiz bölümünden (sensör katardan önce başlatıldığı için) ölçülür.
    /// </summary>
    public static class RxPulseLocator
    {
        public static IReadOnlyList<LocatedPulse> Locate(DaqPulsePlan plan, RxCapture capture, LocatorOptions? options = null)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (capture == null) throw new ArgumentNullException(nameof(capture));
            var problems = capture.Validate();
            if (problems.Length > 0) throw new ArgumentException("RxCapture geçersiz: " + string.Join(" ", problems), nameof(capture));
            options ??= new LocatorOptions();

            double fs = capture.SampleRateHz;
            double[] x = capture.Samples;
            double planFs = plan.SampleRateHz;
            var slots = plan.Slots;
            var result = new List<LocatedPulse>(slots.Count);
            foreach (var s in slots)
            {
                result.Add(new LocatedPulse
                {
                    SlotIndex = s.Index,
                    SegmentIndex = s.SegmentIndex,
                    FrequencyHz = s.FrequencyHz,
                    PlannedStartSec = s.StartSample / planFs
                });
            }
            if (slots.Count == 0) return result;

            double thrLin = Math.Pow(10.0, options.DetectionThresholdDb / 20.0);

            // ── 1) İlk pulse: tüm kayıtta ──
            var first = slots[0];
            int L0 = WindowLength(first.Shape.PulseWidthSec, fs);
            var env0 = ToneEnvelope(x, 0, x.Length, first.FrequencyHz, fs, L0);
            double floor0 = Median(env0, step: Math.Max(1, L0 / 4));
            double level0 = floor0 * thrLin;
            if (options.FirstPulseBelowPeakDb > 0)
            {
                double max0 = 0;
                for (int i = L0 - 1; i < env0.Length; i++) if (env0[i] > max0) max0 = env0[i];
                level0 = Math.Max(level0, max0 * Math.Pow(10.0, -options.FirstPulseBelowPeakDb / 20.0));
            }
            int cross = -1;
            for (int i = L0 - 1; i < env0.Length; i++)
                if (env0[i] > level0) { cross = i; break; }
            if (cross < 0)
            {
                result[0].Problem = $"İlk pulse ({first.FrequencyHz / 1000:0.###} kHz) kayıtta bulunamadı — " +
                                    "alma katardan önce başlatılmış ve katar bitene kadar sürmüş olmalı.";
                foreach (var r in result.Skip(1)) r.Problem = "İlk pulse bulunamadığı için aranmadı.";
                return result;
            }
            // Eşiği aşan ilk bölgenin tepesi (tam örtüşme) → varış = tepe − L + 1
            int peak0 = ArgMax(env0, cross, Math.Min(env0.Length, cross + L0 + L0 / 2));
            SetFound(result[0], peak0 - L0 + 1, fs, env0[peak0], floor0);

            // Gürültü tabanı bölgesi: ilk varıştan öncesi (en çok 400k örnek)
            int quietEnd = Math.Max(0, (int)result[0].ArrivalIndex - L0);
            int quietStart = Math.Max(0, quietEnd - 400_000);
            bool hasQuiet = quietEnd - quietStart >= 8 * L0;

            // ── 2) Sonraki pulse'lar: plan aralığıyla, kaymayı izleyerek ──
            double offsetSec = result[0].ArrivalSec - result[0].PlannedStartSec;
            for (int k = 1; k < slots.Count; k++)
            {
                var s = slots[k];
                var r = result[k];
                int L = WindowLength(s.Shape.PulseWidthSec, fs);
                double priSec = s.Length / planFs;
                double half = double.IsNaN(options.SearchHalfWidthSec)
                    ? Math.Min(0.4 * priSec, Math.Max(2.0 * s.Shape.PulseWidthSec, 2e-3))
                    : options.SearchHalfWidthSec;

                long expected = (long)Math.Round((r.PlannedStartSec + offsetSec) * fs);
                int from = (int)Math.Max(0, expected - (long)(half * fs));
                int to = (int)Math.Min(x.Length, expected + (long)(half * fs) + L);
                if (to - from < L + 1)
                {
                    r.Problem = "Beklenen konum kaydın dışında — alma katar bitmeden durdurulmuş olabilir.";
                    continue;
                }

                var env = ToneEnvelope(x, from, to, s.FrequencyHz, fs, L);
                int pk = ArgMax(env, L - 1, env.Length);
                double floor = hasQuiet
                    ? Median(ToneEnvelope(x, quietStart, quietEnd, s.FrequencyHz, fs, L), Math.Max(1, L / 4))
                    : floor0;
                if (!(env[pk] > floor * thrLin))
                {
                    r.Problem = $"Pulse bulunamadı (düzey {Db(env[pk], floor):F1} dB < eşik {options.DetectionThresholdDb:F0} dB).";
                    r.SnrDb = Db(env[pk], floor);
                    continue;
                }
                SetFound(r, from + pk - L + 1, fs, env[pk], floor);
                offsetSec = r.ArrivalSec - r.PlannedStartSec;   // saat sapmasını izle
            }

            if (!hasQuiet)
                result[0].Problem = (result[0].Problem == null ? "" : result[0].Problem + " ") +
                    "Katardan önce yeterli sessiz bölüm yok; gürültü tabanı tüm kayıttan kestirildi.";
            return result;
        }

        private static void SetFound(LocatedPulse r, long arrivalIndex, double fs, double peak, double floor)
        {
            r.ArrivalIndex = Math.Max(0, arrivalIndex);
            r.ArrivalSec = r.ArrivalIndex / fs;
            r.AmplitudeEstimate = peak;
            r.SnrDb = Db(peak, floor);
            r.Found = true;
        }

        private static double Db(double a, double b) => b > 0 ? 20.0 * Math.Log10(a / b) : double.PositiveInfinity;

        internal static int WindowLength(double pulseWidthSec, double fs) => Math.Max(8, (int)Math.Round(pulseWidthSec * fs));

        /// <summary>
        /// x[from..to) için, frekans f'de, son L örnekteki karmaşık ortalamanın genliği (×2: tepe genliğine eşdeğer).
        /// Dönen dizinin i. elemanı x[from+i−L+1 .. from+i] penceresine aittir (i &lt; L−1 kısmi pencere).
        /// </summary>
        internal static double[] ToneEnvelope(double[] x, int from, int to, double f, double fs, int L)
        {
            int n = Math.Max(0, to - from);
            var env = new double[n];
            if (n == 0) return env;
            // Bellek: yalnız L uzunluğunda halka tampon (uzun kayıtlarda N×3 dizi açılmaz).
            var ringRe = new double[L];
            var ringIm = new double[L];
            double w = 2.0 * Math.PI * f / fs;
            // Faz yinelemesi (döner fazör): her örnekte cos/sin yerine; her 4096 örnekte yeniden kurulur.
            double c = Math.Cos(w * from), s = Math.Sin(w * from);
            double cw = Math.Cos(w), sw = Math.Sin(w);
            double sr = 0, si = 0, scale = 2.0 / L;
            for (int i = 0; i < n; i++)
            {
                double v = x[from + i];
                double re = v * c, im = -v * s;
                int slot = i % L;
                if (i >= L) { sr -= ringRe[slot]; si -= ringIm[slot]; }
                ringRe[slot] = re; ringIm[slot] = im;
                sr += re; si += im;
                env[i] = Math.Sqrt(sr * sr + si * si) * scale;

                double c2 = c * cw - s * sw;
                s = s * cw + c * sw;
                c = c2;
                if ((i & 4095) == 4095)
                {
                    double ph = w * (from + i + 1);
                    c = Math.Cos(ph); s = Math.Sin(ph);
                }
            }
            return env;
        }

        private static int ArgMax(double[] a, int from, int to)
        {
            int best = Math.Max(0, Math.Min(from, a.Length - 1));
            for (int i = Math.Max(0, from); i < Math.Min(to, a.Length); i++)
                if (a[i] > a[best]) best = i;
            return best;
        }

        private static double Median(double[] a, int step)
        {
            if (a.Length == 0) return 0;
            var list = new List<double>(a.Length / step + 1);
            for (int i = 0; i < a.Length; i += step) list.Add(a[i]);
            list.Sort();
            return list[list.Count / 2];
        }
    }
}
