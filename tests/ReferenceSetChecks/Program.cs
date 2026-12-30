using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AcousticMeasurements.Measurement.ReferenceSets;

namespace ReferenceSetChecksRunner
{
    /// <summary>Referans Seti: oluşturma, TVR, tutarlılık, kayıt / okuma, denetimler, eşleştirme.</summary>
    internal static class Program
    {
        private static int _fails;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "GEÇTİ   " : "KALDI   ") + what);
            if (!ok) _fails++;
        }

        private static readonly double[] Freqs = { 5000, 10000, 20000, 40000 };

        private static ReferenceSetStart Start() => new ReferenceSetStart
        {
            Label = "D140H · havuz ortası",
            ReferenceHydrophone = new DeviceIdentity { Name = "D140H", SerialNumber = "57771" },
            ReferenceCalibration = new CalibrationFingerprint { Label = "D140H_MS-PE-63879_SN57771.json", Sha256 = "abc123" },
            Projector = new DeviceIdentity { Name = "D11", SerialNumber = "50923" },
            PowerAmplifier = new CalibrationFingerprint { Label = "Sabit 40 dB" },
            FilterPreAmplifier = new CalibrationFingerprint { Label = "Filtre 20 dB" },
            SignalPlan = Plan(0.5),
            WaterTemperatureC = 18.0,
            SoundSpeedMps = 1476
        };

        private static SignalPlanFingerprint Plan(double vp, params double[] freqs) => new SignalPlanFingerprint
        {
            TxVp = vp,
            TxSampleRateHz = 1_000_000,
            Pulses = (freqs.Length > 0 ? freqs : Freqs).Select(f => new PlanPulse { FrequencyHz = f, PulseWidthSec = 0.001, PriSec = 0.04 }).ToList()
        };

        // Benzetim: TVR_proj = 140 dB, M_ref = −190 dB → L_ref = M_ref + TVR − 20·lg d
        private static IEnumerable<ReferencePointInput> RefPoints(double d, double tvrOffsetDb = 0, double? badFreq = null) =>
            Freqs.Select(f => new ReferencePointInput(f, -190 + 140 + tvrOffsetDb - 20 * Math.Log10(d), badFreq == null || f != badFreq, badFreq == f ? "pulse bulunamadı" : null));

        private static int Main()
        {
            string root = Path.Combine(Path.GetTempPath(), "rs-checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try { Run(root); }
            finally { try { Directory.Delete(root, true); } catch { } }
            Console.WriteLine(_fails == 0 ? "TÜMÜ GEÇTİ" : $"{_fails} DENETİM KALDI");
            return _fails == 0 ? 0 : 1;
        }

        private static void Run(string root)
        {
            var t0 = new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc);
            Func<double, double> mRef = f => -190;

            Console.WriteLine("── Oluşturma ──");
            var b = new ReferenceSetBuilder(Start(), mRef, t0);
            var ds = new[] { ("K1", 1.0), ("K2", 1.5), ("K3", 2.0), ("K4", 2.5) };
            foreach (var (id, d) in ds)
                b.AddOrReplace(id, d, Path.Combine(root, "20270110_" + id + "_DAQ-RVS"), RefPoints(d, badFreq: id == "K3" ? 40000 : null), measuredUtc: t0);
            var issues = b.Check();
            Check(issues.Any(i => i.Code == "RS_POSITION_INVALID" && i.Title.Contains("K3")), "K3'te 40 kHz geçersiz → tamamlanamaz (RS_POSITION_INVALID)");
            try { b.Complete(t0); Check(false, "Complete hata vermeliydi"); }
            catch (ReferenceSetException ex) { Check(ex.Message.Contains("K3") && ex.Message.Contains("40 kHz"), "Complete → ReferenceSetException, mesajda konum ve frekans"); }

            b.AddOrReplace("k3", 2.0, Path.Combine(root, "20270110_K3b_DAQ-RVS"), RefPoints(2.0), measuredUtc: t0);   // yeniden ölçüm, küçük harf
            Check(b.Positions.Count == 4, "aynı konum yeniden ölçülünce yerine geçti (büyük / küçük harf yok sayıldı)");
            Check(!b.Check().Any(i => i.Severity == ReferenceSetSeverity.Block), "engel kalmadı");

            var set = b.Complete(t0.AddMinutes(20));
            Check(set.Positions.All(p => p.Points.All(q => Math.Abs(q.TvrDb - 140) < 1e-9)), "TVR_k = L_ref − M_ref + 20·lg d = 140 dB her konumda");
            Check(set.TvrConsistency != null && set.TvrConsistency.MaxSpreadDb < 1e-9, "TVR tutarlılığı: fark 0 dB");
            Check(set.Id.StartsWith("RS_D140H-SN57771_D11-SN50923_"), "kimlik: " + set.Id);
            Check(set.ExpiresUtc == set.CompletedUtc.AddDays(365), "geçerlilik 365 gün");

            var b2 = new ReferenceSetBuilder(Start(), mRef, t0);
            b2.AddOrReplace("K1", 1.0, "", RefPoints(1.0));
            b2.AddOrReplace("K2", 1.5, "", RefPoints(1.5, tvrOffsetDb: 0.4));          // K2'de 0,4 dB yansıma etkisi
            b2.AddOrReplace("K3", 2.0, "", RefPoints(2.0));
            var c = ReferenceSetBuilder.ComputeConsistency(b2.Positions)!;
            Check(Math.Abs(c.MaxSpreadDb - 0.4) < 1e-9 && c.WorstPositionId == "K2", $"tutarlılık: 0,40 dB, en uzak konum K2 ({c.MaxSpreadDb:0.00} dB, {c.WorstPositionId})");
            var b3 = new ReferenceSetBuilder(Start(), mRef, t0);
            b3.AddOrReplace("K1", 1.0, "", RefPoints(1.0).Take(3));
            Check(b3.Check().Any(i => i.Code == "RS_POSITION_MISSING_FREQ"), "planda olup ölçülmemiş frekans → engel");
            var b4 = new ReferenceSetBuilder(Start(), f => f > 30000 ? double.NaN : -190, t0);
            b4.AddOrReplace("K1", 1.0, "", RefPoints(1.0));
            Check(b4.Check().Any(i => i.Code == "RS_POSITION_INVALID" && i.Message.Contains("kalibrasyonunda bu frekans yok")), "M_ref'te frekans yok → geçersiz");
            Check(new ReferenceSetBuilder(Start(), mRef).Check().Any(i => i.Code == "RS_NO_POSITION"), "konumsuz set → engel");

            Console.WriteLine("── Kayıt / okuma ──");
            var store = new ReferenceSetStore(root);
            string folder = store.Save(set);
            string json = File.ReadAllText(Path.Combine(folder, ReferenceSetStore.FileName));
            Check(json.Contains("\"20270110_K1_DAQ-RVS\""), "koşu klasörü RunRoot'a göre göreli yazıldı");
            Check(json.Contains("\"status\": \"valid\""), "durum yazıldı");
            var back = store.Load(set.Id);
            Check(back.Positions.Count == 4 && back.Position("K1")!.RunFolder == Path.Combine(root, "20270110_K1_DAQ-RVS"), "okununca mutlak yola çevrildi");
            Check(Math.Abs(back.Position("K4")!.Points[0].TvrDb - 140) < 1e-9 && back.SignalPlan.Pulses.Count == 4, "değerler ve plan geri geldi");
            Check(set.Position("K1")!.RunFolder.StartsWith(root), "kaydetmek çağıranın nesnesini değiştirmedi");

            var older = new ReferenceSetBuilder(Start(), mRef, t0.AddDays(-400));
            older.AddOrReplace("K1", 1.0, "", RefPoints(1.0));
            var oldSet = older.Complete(t0.AddDays(-400));
            store.Save(oldSet);
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(store.Root, "RS_bozuk")).FullName, ReferenceSetStore.FileName), "{ bozuk");
            var all = store.List();
            Check(all.Count == 3 && all.Count(e => e.Error != null) == 1, "liste: 2 set + 1 okunamayan (hata metniyle)");
            Check(all[0].Set?.Id == set.Id, "liste yeniden eskiye");
            Check(store.Latest(t0.AddDays(1))?.Id == set.Id, "Latest: kullanılabilir en yeni set");
            store.Invalidate(set.Id, "Projektör söküldü", t0.AddDays(2));
            Check(store.Latest(t0.AddDays(3)) == null, "geçersiz işaretlenen ve süresi dolan set Latest'te yok");
            store.Revalidate(set.Id);
            Check(store.Load(set.Id).Status == ReferenceSetStatus.Valid, "Revalidate");

            Console.WriteLine("── HUT serisi denetimleri ──");
            HutSeriesFacts Facts() => new HutSeriesFacts
            {
                Projector = new DeviceIdentity { Name = "d11 ", SerialNumber = "50923" },
                SignalPlan = Plan(0.5, 10000, 20000),          // setin alt kümesi
                PowerAmplifier = new CalibrationFingerprint { Label = "Sabit 40 dB" },
                ReferenceCalibration = new CalibrationFingerprint { Label = "başka ad", Sha256 = "ABC123" },
                WaterTemperatureC = 19.5,
                HutGainDb = 0,
                SetupUnchangedConfirmed = true,
                NowUtc = t0.AddDays(22)
            };
            var r = ReferenceSetChecks.CheckHutSeries(set, Facts());
            Check(!r.IsBlocked && !r.Warnings.Any(), "22 gün sonra, alt küme plan, aynı SHA, 1,5 °C fark → engel / uyarı yok\n" + r.ToText());

            bool Has(HutSeriesFacts f, string code, ReferenceSetSeverity sev, ReferenceSet? s = null) =>
                ReferenceSetChecks.CheckHutSeries(s ?? set, f).Issues.Any(i => i.Code == code && i.Severity == sev);
            var f1 = Facts(); f1.NowUtc = set.ExpiresUtc.AddMinutes(1);
            Check(Has(f1, "RS_EXPIRED", ReferenceSetSeverity.Block), "1 yıl doldu → engel");
            var f1b = Facts(); f1b.NowUtc = set.ExpiresUtc.AddDays(-10);
            Check(Has(f1b, "RS_EXPIRES_SOON", ReferenceSetSeverity.Info), "süre dolmak üzere → bilgi");
            var f2 = Facts(); f2.Projector = new DeviceIdentity { Name = "D12", SerialNumber = "1" };
            Check(Has(f2, "RS_PROJECTOR", ReferenceSetSeverity.Block), "projektör farklı → engel");
            var f2b = Facts(); f2b.Projector = new DeviceIdentity();
            Check(Has(f2b, "RS_PROJECTOR_UNKNOWN", ReferenceSetSeverity.Warning), "projektör bilinmiyor → uyarı");
            var f3 = Facts(); f3.SignalPlan = Plan(0.5, 10000, 30000);
            Check(Has(f3, "RS_PLAN", ReferenceSetSeverity.Block), "sette olmayan frekans → engel");
            var f4 = Facts(); f4.SignalPlan = Plan(0.6);
            Check(Has(f4, "RS_PLAN", ReferenceSetSeverity.Block), "TX genliği farklı → engel");
            var f4b = Facts(); f4b.SignalPlan.Pulses[0].PulseWidthSec = 0.002;
            Check(Has(f4b, "RS_PLAN", ReferenceSetSeverity.Block), "PW farklı → engel");
            var f5 = Facts(); f5.SetupUnchangedConfirmed = false;
            Check(Has(f5, "RS_SETUP_CONFIRM", ReferenceSetSeverity.Block), "kurulum onayı yok → engel");
            var f6 = Facts(); f6.WaterTemperatureC = 21.0;
            Check(Has(f6, "RS_WATER_TEMP", ReferenceSetSeverity.Warning), "su sıcaklığı farkı 3 °C → uyarı");
            var f6b = Facts(); f6b.WaterTemperatureC = null;
            Check(Has(f6b, "RS_WATER_TEMP_UNKNOWN", ReferenceSetSeverity.Info), "su sıcaklığı yok → bilgi");
            var f7 = Facts(); f7.PowerAmplifier = new CalibrationFingerprint { Label = "PA dosyası", FilePath = "pa.json" };
            Check(Has(f7, "RS_PA", ReferenceSetSeverity.Warning), "PA kalibrasyonu farklı → uyarı");
            var f8 = Facts(); f8.ReferenceCalibration = new CalibrationFingerprint { Label = "D140H yeni", Sha256 = "def456" };
            Check(Has(f8, "RS_REF_CAL", ReferenceSetSeverity.Warning), "referans kalibrasyonu değişti → uyarı");
            var f9 = Facts(); f9.HutGainDb = 6;
            Check(Has(f9, "RS_HUT_GAIN", ReferenceSetSeverity.Warning), "HUT kazancı 6 dB → uyarı");
            var inv = store.Invalidate(set.Id, "Projektör söküldü");
            Check(Has(Facts(), "RS_INVALIDATED", ReferenceSetSeverity.Block, inv), "geçersiz işaretli set → engel");

            Console.WriteLine("── Görünüm (Kalibrasyon Arama ▸ Referans Setleri) ──");
            store.Revalidate(set.Id);                         // önceki bölüm geçersiz işaretlemiş olabilir
            var now = t0.AddDays(22);
            var rows = ReferenceSetView.Rows(store.List(), now);
            Check(rows.Count == 3 && rows[0].Id == set.Id && rows[0].Usability == ReferenceSetUsability.Usable && rows[0].StatusText.StartsWith("Geçerli ("),
                  "satır: en yeni set geçerli — " + rows[0].StatusText);
            Check(rows.Any(r => r.Id == oldSet.Id && r.Usability == ReferenceSetUsability.Expired && r.StatusText == "Süresi doldu"), "eski set: Süresi doldu");
            Check(rows.Any(r => r.Id == "RS_bozuk" && r.Usability == ReferenceSetUsability.Unreadable && r.StatusText.StartsWith("Okunamadı")), "bozuk dosya: Okunamadı");
            Check(rows[0].PositionsText == "4 · K1 1.000 m, K2 1.500 m, k3 2.000 m, K4 2.500 m" && rows[0].FrequenciesText == "5 kHz, 10 kHz, 20 kHz, 40 kHz" && rows[0].SpreadText == "0.00 dB",
                  $"satır metinleri: {rows[0].PositionsText} · {rows[0].FrequenciesText} · {rows[0].SpreadText}");
            var tvr = ReferenceSetView.Curves(set, ReferenceSetCurveKind.Tvr);
            Check(tvr.Count == 4 && tvr.All(cv => cv.ValueDb.All(v => Math.Abs(v - 140) < 1e-9) && cv.FrequencyHz.Length == 4) && tvr[1].Label == "K2 · 1.500 m",
                  "TVR_k eğrileri: 4 konum, 140 dB, etiket " + tvr[1].Label);
            var lref = ReferenceSetView.Curves(set, ReferenceSetCurveKind.ReferenceLevel);
            Check(Math.Abs(lref[3].ValueDb[0] - (-50 - 20 * Math.Log10(2.5))) < 1e-9, "L_ref eğrisi: K4 = −50 − 20·lg 2,5");
            Check(ReferenceSetView.Curves(set, ReferenceSetCurveKind.TvrSpread).Single().FrequencyHz.Length == 4, "TVR farkı eğrisi: frekans başına bir nokta");
            var bInv = new ReferenceSetBuilder(Start(), mRef, t0);
            bInv.AddOrReplace("K1", 1.0, "", RefPoints(1.0, badFreq: 20000));
            var invPos = bInv.Positions.Single();
            var tmpSet = new ReferenceSet { Positions = { invPos } };
            Check(ReferenceSetView.Curves(tmpSet, ReferenceSetCurveKind.Tvr).Single().FrequencyHz.Length == 3, "geçersiz nokta eğriye girmez");
            string desc = ReferenceSetView.Describe(set, now);
            Check(desc.Contains("Referans hidrofon: D140H SN57771") && desc.Contains("k3 · 2.000 m") && desc.Contains("Sinyal planı: 4 darbe"), "ayrıntı metni");
            Check(ReferenceSetView.Resolve(store, null, now)?.Id == set.Id, "Resolve(seçim yok) → en yeni geçerli");
            Check(ReferenceSetView.Resolve(store, oldSet.Id, now)?.Id == oldSet.Id, "Resolve(seçili, süresi dolmuş) → yine o set (HUT denetimi engeller)");
            try { ReferenceSetView.Resolve(store, "RS_yok", now); Check(false, "Resolve(bulunamayan) hata vermeliydi"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("RS_yok") && ex.Message.Contains("Referans Setleri"), "Resolve(bulunamayan) → açıklayıcı hata"); }
            store.Invalidate(set.Id, "Kurulum değişti", now);
            var rowsInv = ReferenceSetView.Rows(store.List(), now);
            Check(rowsInv[0].Usability == ReferenceSetUsability.Invalidated && rowsInv[0].StatusText == "Geçersiz: Kurulum değişti", "geçersiz işaretli: " + rowsInv[0].StatusText);
            Check(ReferenceSetView.Resolve(store, null, now) == null, "Resolve(seçim yok, hiç geçerli yok) → null");
            store.Revalidate(set.Id);

            Console.WriteLine("── Kimlikte seri no tekrarı / ayrı set klasörü ──");
            var dupRef = new DeviceIdentity { Name = "D140H-SN50412", SerialNumber = "50412" };
            string dupId = ReferenceSetStore.MakeId(dupRef, new DeviceIdentity { Name = "D11", SerialNumber = "50923" }, t0);
            Check(dupId.StartsWith("RS_D140H-SN50412_D11-SN50923_"), "ad seri noyu içeriyorsa tekrar yok: " + dupId);
            Check(dupRef.ToString() == "D140H-SN50412" && new DeviceIdentity { Name = "D140H", SerialNumber = "50412" }.ToString() == "D140H SN50412", "DeviceIdentity metni: tekrar yok");
            string runsB = Path.Combine(root, "olcumler"), setsB = Path.Combine(root, "baska", "setler");
            Directory.CreateDirectory(Path.Combine(runsB, "R_K1"));
            var storeB = new ReferenceSetStore(runsB, setsB);
            Check(storeB.Root == Path.GetFullPath(setsB) && !storeB.IsDefaultRoot && new ReferenceSetStore(runsB).IsDefaultRoot, "ayrı set klasörü: Root");
            var setB = System.Text.Json.JsonSerializer.Deserialize<ReferenceSet>(System.Text.Json.JsonSerializer.Serialize(set, ReferenceSetJson.Options), ReferenceSetJson.Options)!;
            setB.Id = "RS_B"; foreach (var p in setB.Positions) p.RunFolder = Path.Combine(runsB, "R_" + p.Id);
            string fB = storeB.Save(setB);
            string jsonB = File.ReadAllText(Path.Combine(fB, ReferenceSetStore.FileName));
            Check(fB.StartsWith(Path.GetFullPath(setsB)) && jsonB.Contains("\"runFoldersBase\"") && jsonB.Contains("\"runFolder\": \"R_K1\""), "kayıt: set klasöründe, göreli koşu yolları + runFoldersBase");
            Check(storeB.Load("RS_B").Position("K1")!.RunFolder == Path.Combine(runsB, "R_K1") && storeB.Load("RS_B").RunFoldersBase == null, "okuma: mutlak yol, base gizli");
            Check(storeB.List().Count == 1 && storeB.List()[0].Set!.Id == "RS_B", "liste ayrı klasörden");
            // Koşular + setler birlikte taşındı → göreli yollar yine çözülür (kontrolün koşu kökü başka yerde olsa bile).
            string moved = Path.Combine(root, "tasindi");
            Directory.CreateDirectory(moved);
            Directory.Move(Path.Combine(root, "olcumler"), Path.Combine(moved, "olcumler"));
            Directory.Move(Path.Combine(root, "baska"), Path.Combine(moved, "baska"));
            var storeM = new ReferenceSetStore(Path.Combine(root, "yok"), Path.Combine(moved, "baska", "setler"));
            Check(storeM.Load("RS_B").Position("K1")!.RunFolder == Path.Combine(moved, "olcumler", "R_K1"), "birlikte taşındı: runFoldersBase ile çözüldü");
            // Yalnız setler taşındı → base bulunamaz, deponun koşu kökü kullanılır.
            string setsOnly = Path.Combine(root, "yalniz-setler");
            Directory.Move(Path.Combine(moved, "baska", "setler"), setsOnly);
            var storeS = new ReferenceSetStore(Path.Combine(moved, "olcumler"), setsOnly);
            Check(storeS.Load("RS_B").Position("K1")!.RunFolder == Path.Combine(moved, "olcumler", "R_K1"), "yalnız setler taşındı: deponun koşu kökü");

            Console.WriteLine("── Havuz ──");
            {
                var bp = new ReferenceSetBuilder(Start(), mRef, t0);
                foreach (var (id, d) in new[] { ("K1", 1.0), ("K2", 1.5) }) bp.AddOrReplace(id, d, "", RefPoints(d));
                var withPool = bp.Complete(t0);
                Check(withPool.Pool == null, "havuz verilmezse boş");
                withPool.Pool = "Havuz-1";
                var fp = Facts(); fp.Pool = "Havuz-2";
                Check(ReferenceSetChecks.CheckHutSeries(withPool, fp).Issues.Any(i => i.Code == "RS_POOL" && i.Severity == ReferenceSetSeverity.Block), "farklı havuz → RS_POOL engel");
                fp.Pool = " havuz-1 ";
                Check(!ReferenceSetChecks.CheckHutSeries(withPool, fp).Issues.Any(i => i.Code.StartsWith("RS_POOL")), "aynı havuz (büyük/küçük harf, boşluk) → sorun yok");
                fp.Pool = null;
                Check(ReferenceSetChecks.CheckHutSeries(withPool, fp).Issues.Any(i => i.Code == "RS_POOL_UNKNOWN" && i.Severity == ReferenceSetSeverity.Warning), "şimdiki havuz yok → uyarı");
                var st = Start(); st.Pool = "Havuz-1";
                var bp2 = new ReferenceSetBuilder(st, mRef, t0); bp2.AddOrReplace("K1", 1.0, "", RefPoints(1.0));
                var s2 = bp2.Complete(t0);
                Check(s2.Pool == "Havuz-1" && ReferenceSetView.Rows(new[] { new ReferenceSetEntry { Folder = "x", Set = s2 } }, t0)[0].PoolText == "Havuz-1"
                      && ReferenceSetView.Describe(s2, t0).Contains("Havuz: Havuz-1"), "builder havuzu sete yazar; liste ve ayrıntı gösterir");
                Check(System.Text.Json.JsonSerializer.Serialize(withPool, ReferenceSetJson.Options).Contains("\"pool\": \"Havuz-1\""), "JSON: pool");
            }

            Console.WriteLine("── Konum eşleştirme ──");
            var m = ReferenceSetChecks.MatchPosition(set, "k2", 1.504);
            Check(!m.IsBlocked && m.Position?.Id == "K2" && Math.Abs(m.DistanceDifferenceM - 0.004) < 1e-12, "K2, d farkı 4 mm → eşleşti");
            m = ReferenceSetChecks.MatchPosition(set, "K2", 1.506);
            Check(m.IsBlocked && m.Position == null && m.Issues.Any(i => i.Code == "RS_DISTANCE"), "d farkı 6 mm → engel");
            m = ReferenceSetChecks.MatchPosition(set, "K2", 1.495);
            Check(!m.IsBlocked, "d farkı tam −5 mm → kabul (sınır dahil)");
            m = ReferenceSetChecks.MatchPosition(set, "K9", 1.0);
            Check(m.IsBlocked && m.Issues[0].Code == "RS_POSITION_UNKNOWN" && m.Issues[0].Message.Contains("K1"), "sette olmayan konum → engel, mesajda setteki konumlar");
            m = ReferenceSetChecks.MatchPosition(set, "K1", double.NaN);
            Check(m.IsBlocked && m.Issues[0].Code == "RS_DISTANCE_INVALID", "geçersiz d → engel");
            m = ReferenceSetChecks.MatchPosition(set, "K4", 2.5, new ReferenceSetLimits { DistanceToleranceM = 0 });
            Check(!m.IsBlocked, "tolerans 0, d aynı → eşleşti");
        }
    }
}
