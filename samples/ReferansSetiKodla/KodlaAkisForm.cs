using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement;                            // AcousticMeasurementKind
using AcousticMeasurements.Measurement.ReferenceSets;              // ReferenceSet, ReferenceSetException
using AcousticMeasurements.Measurement.Testing;                    // LimitCriteria, TestSnapshot, TestPointInput, TestOverall
using AcousticMeasurements.Ui.CalibrationBrowser.Models;           // CalibrationRole
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs;        // ReferenceCalibrationMeasurementControl
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // seriler, AcousticMeasurementKind, RvsCalibrationMethod
using ReferansSetiY1Benzetim;                                       // Y1Simulator (robot + DAQ + FTDI benzetimi)

namespace ReferansSetiKodla
{
    /// <summary>
    /// Bütün akış yalnız kodla, kullanıcı etkileşimi olmadan:
    ///   1. kontrolü kodla kur (yöntem, havuz, klasörler) ve kalibrasyonları kodla seç (SelectFile / SetConstantGain),
    ///   2. Referans Seti (n konum, RX = DAQ AI),
    ///   3. Geçti / Kaldı kriteri (burada setten üretilir; gerçekte .mcriteria dosyası),
    ///   4. HUT serisi #1 (HUT referanstan 5 dB duyarlı → GEÇTİ), HUT serisi #2 (8 dB → KALDI),
    ///   5. konum başına ve seri için sonuç.
    /// Kontrol formda gizlidir (Visible = false); ekranda yalnız ilerleme metni var. Gerçek Y1'de Y1Simulator'ın yerini
    /// robot, DAQ ve FTDI sürücüleri alır.
    /// </summary>
    public sealed class KodlaAkisForm : Form
    {
        // ── Ayarlar (kendi kurulumunuza göre) ──────────────────────────────────────────
        // Referans hidrofonun kalibrasyon dosyası (Kalibrasyon Arama ▸ RVS Karşılaştırma Referansı katalogunda olmalı).
        // Boş = katalogdaki ilk dosya.
        private const string ReferenceHydrophoneFile = "";
        // Sinyal planı ve RVS Tx Vp ayarları bu StateKey'in kayıtlı durumundan gelir. "y1-benzetim-1" = ReferansSetiY1Benzetim
        // örneğinde yaptığınız ayarlar. Koddan vermek için: _control.SignalEditor.ImportSignalPlanJson(json).
        private const string StateKey = "y1-benzetim-1";
        private const string Positions = "K1 1.0\nK2 1.5\nK3 2.0\nK4 2.5";
        private const double ToleranceDb = 1.0;   // kriter: anma ± 1 dB

        private readonly ReferenceCalibrationMeasurementControl _control;
        private readonly TextBox _out;
        private readonly Y1Simulator _y1 = new Y1Simulator();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        public KodlaAkisForm()
        {
            Text = "Referans Seti → HUT → Geçti / Kaldı (yalnız kod)";
            Size = new Size(980, 680);
            _out = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 9f), BackColor = SystemColors.Window
            };
            // Kontrol formda ama görünmez: bütün ayarlar koddan verilir.
            _control = new ReferenceCalibrationMeasurementControl
            {
                Visible = false,
                StateKey = StateKey,
                DaqMaxOutputVp = 10,
                ShowStartButton = false,
                PoolName = "Havuz-1",
                // Bu örneğin setleri ve serileri ayrı klasörlerde (boş bırakılırsa RunRoot altına yazılır).
                ReferenceSetsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PulseSweep", "KodlaOrnek", "ReferenceSets"),
                HutSeriesFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PulseSweep", "KodlaOrnek", "HutSeries")
            };
            Controls.Add(_out);
            Controls.Add(_control);
            Shown += async (s, e) => await RunAsync();
            FormClosing += (s, e) => _cts.Cancel();
        }

        private async Task RunAsync()
        {
            var ct = _cts.Token;
            try
            {
                // ── 1. Kurulum ─────────────────────────────────────────────────────────
                _control.Start();
                _control.Kind = AcousticMeasurementKind.Rvs;
                _control.Method = RvsCalibrationMethod.ReferenceSubstitution;
                var cal = _control.CalibrationBrowser;

                string refFile = ReferenceHydrophoneFile.Length > 0 ? ReferenceHydrophoneFile
                    : cal.GetRoleBrowser(CalibrationRole.ReferenceHydrophone).Entries.FirstOrDefault()?.DosyaIsmi ?? "";
                if (refFile.Length == 0 || !cal.SelectFile(CalibrationRole.ReferenceHydrophone, refFile))
                {
                    Write($"Referans hidrofon dosyası seçilemedi ('{refFile}'). Kalibrasyon kökü: {cal.RootFolder}. " +
                          "ReferenceHydrophoneFile sabitine katalogdaki bir dosya adı yazın.");
                    return;
                }
                cal.SetConstantGain(CalibrationRole.PowerAmplifier, 40.0);       // PA: sabit 40 dB
                cal.SetConstantGain(CalibrationRole.FilterPreAmplifier, 20.0);   // referans zinciri ön amfisi: 20 dB (benzetimle aynı)
                Write($"Kalibrasyon: referans = {cal.GetSelectedFileName(CalibrationRole.ReferenceHydrophone)}, PA = 40 dB, ön amfi = 20 dB");
                Write($"Havuz: {_control.PoolName} · klasörler: {_control.EffectiveFolders.ReferenceSets} | {_control.EffectiveFolders.HutSeries}");

                var report = _control.EvaluateNow();
                if (!report.CanMeasure)
                {
                    Write("Ölçüme hazır değil:");
                    foreach (var p in report.Problems) Write($"  {p.Severity}: {p.Title} — {p.Message}");
                    Write("Sinyal planı / RVS Tx Vp eksikse ReferansSetiY1Benzetim örneğinde (aynı StateKey) bir kez ayarlayın.");
                    return;
                }

                // ── 2. Referans Seti ───────────────────────────────────────────────────
                var positions = Y1Simulator.ParsePositions(Positions);
                var rs = _control.BeginReferenceSet(new ReferenceSetSeriesStart { ProjectorName = "D11", ProjectorSerial = "50923", Label = "Kodla örnek" });
                ReferenceSet set;
                try
                {
                    foreach (var k in positions)
                    {
                        _y1.MoveTo(k);
                        var data = await Task.Run(() => _y1.SendAndReceiveDaq(rs.TxSamples, rs.TxSampleRateHz), ct);
                        var r = await rs.AddPositionAsync(k.Id, k.DistanceM, data, ct: ct);
                        Write($"Referans {k.Id} ({k.DistanceM:0.000} m): {(r.IsValid ? "geçerli" : "GEÇERSİZ")}");
                    }
                    set = rs.Complete();
                }
                finally { if (rs.IsActive) rs.Cancel(); }
                Write($"Referans Seti: {set.Id} · havuz {set.Pool} · TVR farkı {set.TvrConsistency?.MaxSpreadDb:0.00} dB");

                // ── 3. Kriter ──────────────────────────────────────────────────────────
                // Gerçekte: LimitCriteria.Load(@"…\D70.mcriteria"). Burada setin M_ref'inden: anma = M_ref + 5 dB, ± 1 dB.
                var nominal = set.Positions.SelectMany(p => p.Points).Where(p => p.IsValid)
                    .GroupBy(p => Math.Round(p.FrequencyHz, 1))
                    .Select(g => new TestPointInput(g.Key, g.Average(p => p.ReferenceSensitivityDb) + 5.0, true));
                var criteria = LimitCriteria.CreateTemplate("RVS", "dB re 1 V/µPa", nominal.Select(p => p.FrequencyHz), nominal, ToleranceDb, "D70 kabul (örnek)");
                var test = new TestSnapshot { Criteria = criteria };
                Write($"Kriter: {criteria} · anma = M_ref + 5 dB ± {ToleranceDb:0.0} dB");

                // ── 4. HUT serileri ────────────────────────────────────────────────────
                await HutAsync(test, repeat: 1, hutOffsetDb: 5.0, ct);   // beklenen: GEÇTİ
                await HutAsync(test, repeat: 2, hutOffsetDb: 8.0, ct);   // beklenen: KALDI (3 dB sapma > 1 dB)

                Write("");
                Write("Kayıtlı HUT serileri:");
                foreach (var e in _control.ListHutSeries())
                    Write("  " + (e.Result != null ? $"{e.Result} · {HutSeriesResult.VerdictText(e.Result.Overall)}" : e.Folder + " okunamadı: " + e.Error));
            }
            catch (OperationCanceledException) { Write("İptal edildi."); }
            catch (ReferenceSetException ex)
            {
                Write("Seri başlatılamadı / tamamlanamadı: " + ex.Message);
                foreach (var i in ex.Issues) Write($"  {i.Code}: {i.Message}");
            }
            catch (Exception ex) { Write("Hata: " + ex); }
        }

        private async Task HutAsync(TestSnapshot test, int repeat, double hutOffsetDb, CancellationToken ct)
        {
            _y1.HutOffsetDb = hutOffsetDb;
            Write("");
            Write($"HUT serisi r{repeat}: benzetimde HUT referanstan {hutOffsetDb:0.0} dB duyarlı");
            var hut = _control.BeginHutSeries(new HutSeriesStart
            {
                HutLabel = "D70 SN777",
                Repeat = repeat,
                HutGainDb = 0,
                ProjectorName = "D11",
                ProjectorSerial = "50923",
                SetupUnchangedConfirmed = true,
                Test = test                                   // Geçti / Kaldı kriteri (null = Test Ayarları sekmesi)
            });
            try
            {
                foreach (var k in Y1Simulator.ParsePositions(Positions).AsEnumerable().Reverse())
                {
                    _y1.MoveTo(k);
                    var data = await Task.Run(() => _y1.SendAndReceiveFtdi(hut.TxSamples, hut.TxSampleRateHz), ct);
                    var r = await hut.AddPositionAsync(k.Id, k.DistanceM, data, ct);
                    double mean = r.Points.Where(p => p.IsValid).Select(p => p.ValueDb).DefaultIfEmpty(double.NaN).Average();
                    Write($"  {k.Id} ({k.DistanceM:0.000} m): M_test ort. {mean:0.00} dB → {HutSeriesResult.VerdictText(r.Overall)}" +
                          (r.TestResultFile != null ? "  (" + Path.GetFileName(Path.GetDirectoryName(r.TestResultFile)) + "\\test-result.json)" : ""));
                }
                var res = hut.Complete();
                Write($"  SERİ: {HutSeriesResult.VerdictText(res.Overall)} · ortalama eğri: {HutSeriesResult.VerdictText(res.MeanOverall)} · {res.SummaryFile}");
            }
            finally { if (hut.IsActive) hut.Cancel(); }
        }

        private void Write(string line)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => Write(line))); return; }
            _out.AppendText(line + Environment.NewLine);
        }
    }
}
