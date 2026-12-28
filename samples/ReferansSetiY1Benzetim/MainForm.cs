using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AcousticMeasurements.Measurement.Acquisition;               // TxRxData
using AcousticMeasurements.Measurement.ReferenceSets;             // ReferenceSet, ReferenceSetException
using AcousticMeasurements.WinForms.ReferenceCalibrationRvs.Logic;  // ReferenceSetSeries, HutSeries, …

namespace ReferansSetiY1Benzetim
{
    /// <summary>
    /// Y1 senaryosu, benzetimle (docs/Referans-Seti-Senaryosu.md). Sağdaki panel Y1'in yerini tutar:
    ///
    ///   "1 · Referans Seti ölç"  → control.BeginReferenceSet → her konum: robot → DAQ gönder/al → AddPosition → Complete
    ///   "2 · HUT ölç"            → control.BeginHutSeries    → her konum: robot → DAQ gönder + FTDI al → AddPosition → Complete
    ///
    /// Gerçek Y1'de <see cref="Y1Simulator"/> yerine robot, DAQ ve FTDI sürücüleri gelir; aşağıdaki akış AYNEN kalır.
    ///
    /// Ölçümden önce kontrolde: Ölçüm RVS · Yöntem "Referans hidrofon ile karşılaştırma" · Kalibrasyon Arama/Gözlem ▸
    /// RVS Karşılaştırma Referansı yüklü · Signal Editor / RVS Tx Vp hazır · Filtre / Ön Amfi SEÇİLMEMİŞ (benzetim 20 dB varsayar).
    /// </summary>
    public partial class MainForm : Form
    {
        private readonly Y1Simulator _y1 = new Y1Simulator();
        private RvsMeasurementSeries? _series;
        private CancellationTokenSource? _cts;

        public MainForm()
        {
            InitializeComponent();
            buttonReference.Click += async (s, e) => await RunReferenceSetAsync();
            buttonHut.Click += async (s, e) => await RunHutSeriesAsync();
            buttonCancel.Click += (s, e) => _cts?.Cancel();
            buttonOpenFolder.Click += (s, e) => OpenFolder();
            Shown += (s, e) => Write("Kayıt kökü: " + referenceCalibrationMeasurementControl1.GetReferenceSetStore().RunRoot);

            // ── Sonuçları başka bir forma göndermek ──
            // Olaylar UI iş parçacığında gelir: grafik formuna doğrudan verilebilir (Invoke gerekmez).
            var control = referenceCalibrationMeasurementControl1;
            control.HutPositionMeasured += (s, e) => Results().AddPosition(e.SeriesId, e.Result);
            control.HutSeriesCompleted += (s, e) =>
            {
                Results().ShowSeries(e.Result);
                Write(e.IsComplete ? "Sonuç grafiği güncellendi (seri tamamlandı)." : "Seri iptal edildi; ölçülen konumlar \"Eksik\" olarak kaydedildi.");
            };
            buttonResults.Click += (s, e) => Results();
            buttonLoadHut.Click += (s, e) => LoadHutSeries();
        }

        private SonucGrafikForm? _results;

        /// <summary>Sonuç formu (tek örnek, sahipli, kapanınca yeniden açılır).</summary>
        private SonucGrafikForm Results()
        {
            if (_results == null || _results.IsDisposed)
            {
                _results = new SonucGrafikForm { Owner = this };
                _results.Show(this);
            }
            else if (!_results.Visible) _results.Show(this);
            return _results;
        }

        /// <summary>Günler sonra: kayıtlı bir HUT serisini hut-series.json'dan açıp çizer.</summary>
        private void LoadHutSeries()
        {
            var list = referenceCalibrationMeasurementControl1.ListHutSeries();
            using var dlg = new OpenFileDialog
            {
                Title = "HUT serisi özeti (hut-series.json)",
                Filter = "HUT serisi (hut-series.json)|hut-series.json|JSON (*.json)|*.json",
                InitialDirectory = list.Count > 0 ? list[0].Folder : referenceCalibrationMeasurementControl1.GetReferenceSetStore().RunRoot
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                HutSeriesResult res = HutSeriesResult.Load(dlg.FileName);
                Results().ShowSeries(res);
                Write($"Yüklendi: {res} · {res.SummaryFile}");
            }
            catch (Exception ex) { Write("HUT serisi okunamadı: " + ex.Message); }
        }

        // ── 1 · Referans Seti ───────────────────────────────────────────────

        private async Task RunReferenceSetAsync()
        {
            if (_series != null) return;
            ReferenceSetSeries? rs = null;
            try
            {
                var positions = Y1Simulator.ParsePositions(textPositions.Text);
                rs = referenceCalibrationMeasurementControl1.BeginReferenceSet(new ReferenceSetSeriesStart
                {
                    Label = "Benzetim · " + string.Join("/", positions.Select(p => p.Id)),
                    ProjectorName = textProjectorName.Text,
                    ProjectorSerial = textProjectorSerial.Text
                });                                                     // ayarlar donar, kontrol kilitlenir
                Begin(rs);
                Write($"══ REFERANS SETİ · {positions.Count} konum · RX = DAQ AI");

                foreach (var k in positions)
                {
                    SeriesPositionResult r = await MeasureReferenceAsync(rs, k);
                    if (!r.IsValid)
                    {
                        Write($"Konum {k.Id} geçersiz; bir kez yeniden ölçülüyor…");
                        r = await MeasureReferenceAsync(rs, k);        // aynı konum → yerine geçer
                    }
                }

                ReferenceSet set = rs.Complete();                       // geçersiz konum kaldıysa ReferenceSetException
                Write($"Referans Seti kaydedildi: {set.Id}");
                if (set.TvrConsistency != null)
                    Write(string.Format(CultureInfo.InvariantCulture, "Konumlar arası TVR farkı en çok {0:0.00} dB ({1:0} Hz, {2}).",
                                        set.TvrConsistency.MaxSpreadDb, set.TvrConsistency.WorstFrequencyHz, set.TvrConsistency.WorstPositionId));
            }
            catch (OperationCanceledException) { Write("İptal edildi; set kaydedilmedi."); }
            catch (Exception ex) { Fail("Referans Seti", ex); }
            finally { End(rs); }
        }

        private async Task<SeriesPositionResult> MeasureReferenceAsync(ReferenceSetSeries rs, Y1Position k)
        {
            var token = _cts!.Token;
            _y1.PreampGainDb = 20;                                       // kontrolde Filtre / Ön Amfi seçilmemiş (varsayılan)
            _y1.MoveTo(k);                                               // Y1: robot
            TxRxData data = await Task.Run(() => _y1.SendAndReceiveDaq(rs.TxSamples, rs.TxSampleRateHz), token);   // Y1: DAQ
            SeriesPositionResult r = await rs.AddPositionAsync(k.Id, k.DistanceM, data, ct: token);               // kütüphane
            Write(r.ToText());
            return r;
        }

        // ── 2 · HUT serisi ──────────────────────────────────────────────────

        private async Task RunHutSeriesAsync()
        {
            if (_series != null) return;
            HutSeries? hut = null;
            try
            {
                var positions = Y1Simulator.ParsePositions(textPositions.Text);
                _y1.HutOffsetDb = (double)numericHutOffset.Value;
                hut = referenceCalibrationMeasurementControl1.BeginHutSeries(new HutSeriesStart
                {
                    ReferenceSet = null,                                // Referans Setleri sekmesinde seçili; seçim yoksa en yeni geçerli
                    HutLabel = textHutLabel.Text,
                    HutGainDb = 0,
                    ProjectorName = textProjectorName.Text,
                    ProjectorSerial = textProjectorSerial.Text,
                    SetupUnchangedConfirmed = checkSetupUnchanged.Checked
                });                                                     // set denetimleri; engelde ReferenceSetException
                Begin(hut);
                Write($"══ HUT SERİSİ · {textHutLabel.Text} · set {hut.ReferenceSet.Id} · RX = FTDI (sayısal)");
                foreach (var w in hut.StartCheck.Warnings) Write("Uyarı: " + w.Title + ": " + w.Message);

                foreach (var k in positions)
                {
                    var token = _cts!.Token;
                    _y1.MoveTo(k);                                                                                    // Y1: robot
                    TxRxData data = await Task.Run(() => _y1.SendAndReceiveFtdi(hut.TxSamples, hut.TxSampleRateHz), token); // Y1: DAQ + FTDI
                    try
                    {
                        SeriesPositionResult r = await hut.AddPositionAsync(k.Id, k.DistanceM, data, token);          // M_test,k
                        Write(r.ToText());
                    }
                    catch (ReferenceSetException ex) { Write("Konum atlandı: " + ex.Message); }                       // sette yok / d farkı
                }

                HutSeriesResult res = hut.Complete();
                Write($"HUT serisi tamamlandı: {res.SummaryFile}");
                Write("Konumlar arası özet (M_test):");
                foreach (var f in res.Summary)
                    Write(string.Format(CultureInfo.InvariantCulture, "  {0,8:0} Hz  ortalama {1,8:0.00} dB  fark {2,5:0.00} dB  ({3} konum)",
                                        f.FrequencyHz, f.MeanDb, f.SpreadDb, f.Count));
                Write($"Beklenen (benzetim): M_ref(f) + {_y1.HutOffsetDb:0.0} dB.");
            }
            catch (OperationCanceledException) { Write("İptal edildi; ölçülen konumlar \"Eksik\" özetiyle kaydedildi."); }
            catch (Exception ex) { Fail("HUT serisi", ex); }
            finally { End(hut); }
        }

        // ── Yardımcılar ─────────────────────────────────────────────────────

        private void Begin(RvsMeasurementSeries series)
        {
            _series = series;
            _cts = new CancellationTokenSource();
            buttonReference.Enabled = buttonHut.Enabled = false;
            buttonCancel.Enabled = true;
        }

        private void End(RvsMeasurementSeries? series)
        {
            if (series?.IsActive == true) series.Cancel();               // hata / iptal: kilit açılır
            _series = null;
            _cts?.Dispose();
            _cts = null;
            buttonReference.Enabled = buttonHut.Enabled = true;
            buttonCancel.Enabled = false;
        }

        private void Fail(string what, Exception ex)
        {
            Write($"HATA ({what}): {ex.Message}");
            MessageBox.Show(this, ex.Message, what, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OpenFolder()
        {
            string root = referenceCalibrationMeasurementControl1.GetReferenceSetStore().RunRoot;
            Directory.CreateDirectory(root);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + root + "\"") { UseShellExecute = true });
        }

        private void Write(string text)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Write(text))); return; }
            textOutput.AppendText(text.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", Environment.NewLine) + Environment.NewLine);
        }
    }
}
