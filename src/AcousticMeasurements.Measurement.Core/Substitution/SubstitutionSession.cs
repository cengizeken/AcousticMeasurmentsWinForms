using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AcousticMeasurements.Measurement.Runs;
using AcousticMeasurements.Rvs.Methods;
using AcousticMeasurements.Ui.Shared;
using AcousticMeasurements.Ui.SweepCommon.Services;

namespace AcousticMeasurements.Measurement.Substitution
{
    /// <summary>Yerine koyma oturumunda sıradaki koşunun rolü.</summary>
    public enum SubstitutionRole
    {
        /// <summary>Adım 1: kalibre REFERANS hidrofonla ölçüm (L_ref).</summary>
        Reference,

        /// <summary>Adım 2: kalibre edilen TEST hidrofonu, referansın tam yerinde (L_test).</summary>
        Test
    }

    /// <summary>Oturum denetimi kalemi (hazır olma listesine çevrilir).</summary>
    public enum SubstitutionIssueLevel { Info, Warning, Missing, Error }

    /// <summary>Oturum denetiminin bir kalemi.</summary>
    public sealed class SubstitutionIssue
    {
        public SubstitutionIssue(string code, SubstitutionIssueLevel level, string title, string message)
        {
            Code = code; Level = level; Title = title; Message = message;
        }

        public string Code { get; }
        public SubstitutionIssueLevel Level { get; }
        public string Title { get; }
        public string Message { get; }
        public override string ToString() => $"[{Level}] {Title}: {Message}";
    }

    /// <summary>
    /// Yerine koyma (referans hidrofon ile karşılaştırma, IEC 60565-1) oturumu — UI'sız.
    ///
    ///  1. REFERANS koşusu: kalibre referans hidrofon takılı, ölçülür, kaydedilir → koşu oturuma bağlanır, rol kendiliğinden TEST olur.
    ///  2. TEST koşusu: referans çıkarılır, test hidrofonu AYNI yere / yöne takılır, aynı sinyal planıyla ölçülür, kaydedilir.
    ///     Birden çok test hidrofonu art arda ölçülebilir (her biri oturuma eklenir, etiket değiştirilir).
    ///  3. Sonuç: <see cref="SubstitutionCalculator.Compute(SubstitutionSession, int, MeasurementCalibrationContext, RvsMethodOptions?, RvsUncertaintyInputs?)"/>
    ///     → M_test = M_ref + (L_test − L_ref), <see cref="SubstitutionExport"/> ile kalibrasyon dosyası.
    ///
    /// Durum C:\Repos'un <see cref="RvsComparisonWorkflow"/>'u ile aynı nesnede tutulur ve
    /// %AppData%\AcousticMeasurements\RvsComparison-WF-&lt;anahtar&gt;.json'a yazılır (uygulama kapanınca oturum kaybolmaz).
    /// Koşu klasörleri C:\Repos biçimindedir: Workbench "Kayıtlar" / Offline Analysis da açar.
    /// </summary>
    public sealed class SubstitutionSession
    {
        /// <summary>Kalıcılık dosyası adının öneki (C:\Repos sayfa anahtarlarıyla karışmasın).</summary>
        public const string KeyPrefix = "WF-";

        private readonly RvsComparisonWorkflow _wf;
        private RvsComparisonPreview? _preview;
        private string? _previewError, _previewKey;
        private RunGainTable? _refGains;
        private string? _refGainsKey;

        private SubstitutionSession(string key, RvsComparisonWorkflow wf)
        {
            Key = key;
            _wf = wf;
            _wf.Method = RvsMeasurementMethod.ReferenceComparison;
        }

        /// <summary>Bellekte yeni oturum (kalıcı değil; <see cref="Persist"/> = false).</summary>
        public SubstitutionSession() : this("", new RvsComparisonWorkflow())
        {
            Persist = false;
            _wf.NewSession(DateTime.Now);
        }

        /// <summary>Kalıcı oturumu yükler (yoksa yeni oturum açar). <paramref name="key"/>: kontrolün StateKey'i gibi.</summary>
        public static SubstitutionSession Load(string key)
        {
            string k = string.IsNullOrWhiteSpace(key) ? "default" : key.Trim();
            var s = new SubstitutionSession(k, RvsComparisonWorkflow.Load(KeyPrefix + k));
            s._wf.EnsureSession(DateTime.Now);
            return s;
        }

        /// <summary>Kalıcılık anahtarı (boş = bellekte).</summary>
        public string Key { get; }

        /// <summary>true: her değişiklikte durum dosyaya yazılır.</summary>
        public bool Persist { get; set; } = true;

        /// <summary>Oturum, rol, etiket, yükleme ya da koşular değişti.</summary>
        public event EventHandler? Changed;

        /// <summary>C:\Repos iş akışı nesnesi (kalıcı durumun kendisi).</summary>
        public RvsComparisonWorkflow Workflow => _wf;

        // ── Durum ──────────────────────────────────────────────────────────

        /// <summary>Oturum kimliği (ör. "KARS-20261206-141500"); referans + test koşularını bağlar.</summary>
        public string SessionId => _wf.SessionId;
        public DateTime? StartedAt => _wf.SessionStartedAt;

        public SubstitutionRole Role
        {
            get => _wf.IsReferenceRole ? SubstitutionRole.Reference : SubstitutionRole.Test;
            set
            {
                string r = value == SubstitutionRole.Reference ? RvsRoles.Reference : RvsRoles.Test;
                if (string.Equals(_wf.Role, r, StringComparison.OrdinalIgnoreCase)) return;
                _wf.Role = r;
                Touch();
            }
        }

        /// <summary>Referans hidrofon etiketi; boşsa referans kalibrasyon dosyasının adından türetilir ("D140H SN50412").</summary>
        public string ReferenceLabel
        {
            get => _wf.ReferenceLabel;
            set { string v = (value ?? "").Trim(); if (v == _wf.ReferenceLabel) return; _wf.ReferenceLabel = v; Touch(); }
        }

        /// <summary>Test hidrofonu etiketi (ör. "D70 SN777") — test koşusu için zorunlu; sonuç dosyası bu adla tutulur.</summary>
        public string TestLabel
        {
            get => _wf.TestLabel;
            set { string v = (value ?? "").Trim(); if (v == _wf.TestLabel) return; _wf.TestLabel = v; Touch(); }
        }

        /// <summary>Referans hidrofonun elektriksel yüklemesi (pasifse C_h, ek kablo, giriş C). Değiştirdikten sonra <see cref="NotifyChanged"/>.</summary>
        public ElectricalLoadingSetup ReferenceLoading => _wf.ReferenceLoading;

        /// <summary>Test hidrofonunun elektriksel yüklemesi. Değiştirdikten sonra <see cref="NotifyChanged"/>.</summary>
        public ElectricalLoadingSetup TestLoading => _wf.TestLoading;

        /// <summary>Oturumun referans koşusu (null = henüz yok).</summary>
        public string? ReferenceRunFolder => _wf.ReferenceRunFolder;
        public bool HasReferenceRun => _wf.HasReferenceRun;

        /// <summary>Oturumun test koşuları (ölçüm sırasıyla).</summary>
        public IReadOnlyList<RvsTestRunEntry> TestRuns => _wf.TestRuns;

        /// <summary>"ADIM 1/2 · REFERANS ÖLÇÜMÜ" / "ADIM 2/2 · TEST ÖLÇÜMÜ (2. hidrofon)".</summary>
        public string StepTitle => _wf.StepTitle;

        /// <summary>Teknisyene ne yapılacağını anlatan kısa yönerge.</summary>
        public string Guidance(MeasurementCalibrationContext cal) => _wf.Guidance(cal ?? new MeasurementCalibrationContext());

        // ── İşlemler ───────────────────────────────────────────────────────

        /// <summary>Yeni oturum: rol Referans, koşular temizlenir; etiketler ve yükleme ayarları korunur.</summary>
        public void NewSession()
        {
            LastMessage = null;
            _wf.NewSession(DateTime.Now);
            Touch();
        }

        /// <summary>
        /// Kayıtlı bir koşuyu oturumun referansı yapar (ör. önceki gün ölçülmüş referans). Eski TVR / bilinen-projektör RVS
        /// koşuları da olur (C:\Repos okuyucusu). Rol Test'e geçer. Geçerli (OK) pulse yoksa <see cref="InvalidOperationException"/>.
        /// </summary>
        public void UseReferenceRun(string runFolder)
        {
            var info = RvsRunObservationReader.ReadInfo(runFolder);
            if (info.OkCount <= 0) throw new InvalidOperationException("Koşuda geçerli (OK) pulse yok: " + Path.GetFileName(runFolder));
            _wf.ReferenceRunFolder = runFolder;
            _wf.Role = RvsRoles.Test;
            Touch();
        }

        /// <summary>Kayıtlı bir koşuyu test koşusu olarak ekler (sonradan eşleştirme). Etiket boşsa koşudaki etiket / klasör adı.</summary>
        public RvsTestRunEntry AddTestRun(string runFolder, string? label = null)
        {
            var info = RvsRunObservationReader.ReadInfo(runFolder);
            var e = new RvsTestRunEntry
            {
                Folder = runFolder,
                Label = !string.IsNullOrWhiteSpace(label) ? label!.Trim() : info.DeviceLabel ?? Path.GetFileName(runFolder.TrimEnd('\\', '/')),
                FinishedAt = info.TimeStamp ?? DateTime.Now,
                OkCount = info.OkCount
            };
            _wf.TestRuns.Add(e);
            Touch();
            return e;
        }

        /// <summary>Test koşusunu oturumdan çıkarır (klasör silinmez).</summary>
        public bool RemoveTestRun(int index)
        {
            if (index < 0 || index >= _wf.TestRuns.Count) return false;
            _wf.TestRuns.RemoveAt(index);
            Touch();
            return true;
        }

        /// <summary>
        /// Koşu başında anlık görüntü: rol, oturum, etiket, yükleme, (testte) referans koşusu. <see cref="MeasurementRunRequest.Comparison"/>'a verilir;
        /// manifest'e C:\Repos "RvsComparison" bloğu olarak yazılır.
        /// </summary>
        public RvsComparisonSetup Snapshot(MeasurementCalibrationContext cal) => _wf.Snapshot(cal ?? new MeasurementCalibrationContext());

        /// <summary>
        /// Koşu kaydedildi: referans koşusu oturuma bağlanır ve rol Test'e geçer; test koşusu listeye eklenir.
        /// Teknisyene gösterilecek "sıradaki adım" metnini döner (null = bu oturumun koşusu değil).
        /// </summary>
        public string? OnRunSaved(RvsComparisonSetup setup, MeasurementRunInfo run, bool completed = true)
        {
            if (setup == null || run == null) return null;
            string? msg = _wf.OnRunFinished(setup, completed, run.Folder, run.OkCount, DateTime.Now);
            if (msg != null) { LastMessage = msg; Touch(); }
            return msg;
        }

        /// <summary>Son koşu kaydında üretilen "sıradaki adım" mesajı (null = henüz yok). <see cref="Changed"/> ile birlikte güncellenir.</summary>
        public string? LastMessage { get; private set; }

        /// <summary>Yükleme / etiket nesneleri dışarıdan değiştirildiyse çağırın (kaydeder, <see cref="Changed"/> yayar).</summary>
        public void NotifyChanged() => Touch();

        /// <summary>Durumu dosyaya yazar (<see cref="Persist"/> true ve anahtar varsa).</summary>
        public void Save()
        {
            if (Persist && !string.IsNullOrEmpty(Key)) _wf.Save(KeyPrefix + Key);
        }

        private void Touch()
        {
            Save();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // ── Denetim (hazır olma) ───────────────────────────────────────────

        /// <summary>
        /// Sıradaki koşu için denetim: C:\Repos kapısı (etiket, referans kalibrasyonu, yükleme) ve uyarıları (bant, KONUM FARKI,
        /// referansta olmayan frekans), referans koşusunun özeti, RX zinciri / PA kazancı farkı.
        /// </summary>
        /// <param name="frequenciesHz">Signal Editor pulse frekansları.</param>
        /// <param name="geometryDistanceM">Havuz / Konum TX–RX mesafesi (NaN = bilinmiyor).</param>
        /// <param name="rxChainGainDb">Bu koşuda kullanılacak RX zinciri kazancı (dB, frekansa göre); null = denetlenmez.</param>
        /// <param name="paGainDb">Bu koşuda kullanılacak PA kazancı (dB); null = denetlenmez.</param>
        public IReadOnlyList<SubstitutionIssue> Check(MeasurementCalibrationContext cal, IEnumerable<double> frequenciesHz,
                                                      double geometryDistanceM, Func<double, double>? rxChainGainDb = null,
                                                      Func<double, double>? paGainDb = null)
        {
            cal ??= new MeasurementCalibrationContext();
            var list = new List<SubstitutionIssue>();
            var snap = Snapshot(cal);
            var freqs = (frequenciesHz ?? Enumerable.Empty<double>()).Where(f => f > 0).Distinct().OrderBy(f => f).ToList();
            const string T = "Yerine koyma";

            list.Add(new SubstitutionIssue("SUB_SESSION", SubstitutionIssueLevel.Info, T + " oturumu",
                $"{SessionId} · {StepTitle}" + (TestRuns.Count > 0 ? $" · {TestRuns.Count} test koşusu" : "")));

            string? gate = RvsComparisonSupport.Gate(snap, cal, recordingEnabled: true);
            if (gate != null)
                list.Add(new SubstitutionIssue("SUB_GATE", SubstitutionIssueLevel.Missing, T, gate));

            if (snap.Loading != null && snap.Loading.Validate() == null && snap.Loading.Type != HydrophoneElectricalType.Unspecified)
                list.Add(new SubstitutionIssue("SUB_LOADING", SubstitutionIssueLevel.Info, "Elektriksel yükleme (" + snap.RoleText.ToLowerInvariant() + ")",
                    snap.Loading.Summary));

            if (Role == SubstitutionRole.Reference)
            {
                if (HasReferenceRun)
                    list.Add(new SubstitutionIssue("SUB_REF_EXISTS", SubstitutionIssueLevel.Info, "Referans koşusu",
                        $"Bu oturumda referans zaten ölçüldü ({FolderName(ReferenceRunFolder)}); yeniden ölçerseniz yenisi kullanılır."));
            }
            else
            {
                var preview = Preview(cal);
                if (preview != null)
                {
                    RvsRunInfo? info = null;
                    try { info = RvsRunObservationReader.ReadInfo(ReferenceRunFolder!); } catch { }
                    list.Add(new SubstitutionIssue("SUB_REF_RUN", SubstitutionIssueLevel.Info, "Referans koşusu",
                        $"{FolderName(ReferenceRunFolder)}" + (info?.DeviceLabel != null ? " · " + info.DeviceLabel : "") +
                        (info != null ? $" · {info.OkCount}/{info.PointCount} OK · {preview.FrequencyCount} frekans" : "")));

                    // Referans koşusunda kullanılan kalibrasyon dosyası ↔ şu an yüklü olan
                    string? used = info?.ReferenceCalibrationFile;
                    if (!string.IsNullOrWhiteSpace(used) && cal.ReferenceHydrophoneSensitivity != null &&
                        !SameFile(used!, cal.ReferenceHydrophoneSource))
                        list.Add(new SubstitutionIssue("SUB_REF_CAL_CHANGED", SubstitutionIssueLevel.Warning, "Referans hidrofon kalibrasyonu",
                            $"Referans koşusu '{FileName(used)}' ile ölçüldü, şu an '{FileName(cal.ReferenceHydrophoneSource)}' yüklü — " +
                            "M_ref yüklü dosyadan alınır. Aynı hidrofonun dosyası değilse referans koşusunun dosyasını yükleyin."));
                }
                foreach (var w in RvsComparisonSupport.Warnings(snap, cal, freqs, geometryDistanceM, preview, _previewError))
                    list.Add(new SubstitutionIssue(w.StartsWith("KONUM", StringComparison.Ordinal) ? "SUB_POSITION" : "SUB_WARN",
                        SubstitutionIssueLevel.Warning, T, w));

                AddGainDifferences(list, freqs, rxChainGainDb, paGainDb);
            }

            if (Role == SubstitutionRole.Reference)
                foreach (var w in RvsComparisonSupport.Warnings(snap, cal, freqs, geometryDistanceM, null, null))
                    list.Add(new SubstitutionIssue("SUB_WARN", SubstitutionIssueLevel.Warning, T, w));

            return list;
        }

        /// <summary>Oturumun referans koşusundan M_test ön izlemesi (önbellekli). null = referans koşusu yok / okunamadı.</summary>
        public RvsComparisonPreview? Preview(MeasurementCalibrationContext cal)
        {
            string? folder = ReferenceRunFolder;
            string key = (folder ?? "") + "|" + Stamp(folder) + "|" + (cal?.ReferenceHydrophoneSensitivity?.GetHashCode() ?? 0);
            if (key == _previewKey) return _preview;
            _previewKey = key;
            _preview = RvsComparisonPreview.TryLoad(folder, cal?.ReferenceHydrophoneSensitivity, out _previewError);
            return _preview;
        }

        /// <summary>Son ön izleme hatası (ör. "referans koşusunda geçerli (OK) pulse yok").</summary>
        public string? PreviewError => _previewError;

        private void AddGainDifferences(List<SubstitutionIssue> list, List<double> freqs, Func<double, double>? rx, Func<double, double>? pa)
        {
            if (!HasReferenceRun || freqs.Count == 0 || (rx == null && pa == null)) return;
            string key = ReferenceRunFolder + "|" + Stamp(ReferenceRunFolder);
            if (key != _refGainsKey) { _refGainsKey = key; _refGains = RunGainTable.TryRead(ReferenceRunFolder!); }
            var g = _refGains;
            if (g == null) return;

            var rxDiff = new List<string>(); var paDiff = new List<string>();
            foreach (double f in freqs)
            {
                var r = g.Find(f);
                if (r == null) continue;
                if (rx != null && Finite(rx(f), out double now) && Math.Abs(now - r.RxChainGainDb) > 0.01)
                    rxDiff.Add($"{Khz(f)} kHz: ref {r.RxChainGainDb:0.##} dB → şimdi {now:0.##} dB");
                if (pa != null && Finite(pa(f), out double pnow) && Math.Abs(pnow - r.PowerAmplifierGainDb) > 0.01)
                    paDiff.Add($"{Khz(f)} kHz: ref {r.PowerAmplifierGainDb:0.##} dB → şimdi {pnow:0.##} dB");
            }
            if (rxDiff.Count > 0)
                list.Add(new SubstitutionIssue("SUB_RX_GAIN_DIFF", SubstitutionIssueLevel.Info, "RX zinciri kazancı (referans ↔ test)",
                    $"{rxDiff.Count} frekansta farklı ({string.Join("; ", rxDiff.Take(3))}{(rxDiff.Count > 3 ? " …" : "")}). " +
                    "Her koşunun kendi kazancı çıkarılır (U_uç = U_ölçülen / G_zincir), sonuç değişmez; ancak iki kazancın kalibrasyon " +
                    "doğruluğu sonuca girer — mümkünse aynı kazancı kullanın."));
            if (paDiff.Count > 0)
                list.Add(new SubstitutionIssue("SUB_PA_GAIN_DIFF", SubstitutionIssueLevel.Info, "PA kazancı (referans ↔ test)",
                    $"{paDiff.Count} frekansta farklı ({string.Join("; ", paDiff.Take(3))}{(paDiff.Count > 3 ? " …" : "")}). " +
                    "Seviye V_sürüş'e oranlandığı için sadeleşir (L = 20·log(U_uç / V_sürüş))."));
        }

        // ── Yardımcılar ────────────────────────────────────────────────────

        private static string Stamp(string? folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return "";
            try
            {
                string p = Path.Combine(folder!, MeasurementRunStore.ResultsFile);
                return File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks.ToString(CultureInfo.InvariantCulture) : "yok";
            }
            catch { return "?"; }
        }

        internal static string FolderName(string? folder) =>
            string.IsNullOrWhiteSpace(folder) ? "" : Path.GetFileName(folder!.TrimEnd('\\', '/'));

        internal static string FileName(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string s = path!.Trim();
            int i = Math.Max(s.LastIndexOf('\\'), s.LastIndexOf('/'));
            return i >= 0 ? s.Substring(i + 1) : s;
        }

        internal static bool SameFile(string a, string b) =>
            string.Equals(FileName(a), FileName(b), StringComparison.OrdinalIgnoreCase);

        private static bool Finite(double x, out double v) { v = x; return !double.IsNaN(x) && !double.IsInfinity(x); }

        private static string Khz(double hz) => (hz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
