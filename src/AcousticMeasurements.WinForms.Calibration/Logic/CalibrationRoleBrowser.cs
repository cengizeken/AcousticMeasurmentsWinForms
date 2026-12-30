using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AcousticMeasurements.Calibration.Catalog.Catalog;
using AcousticMeasurements.Calibration.Catalog.Diagnostics;
using AcousticMeasurements.Calibration.Catalog.Documents;
using AcousticMeasurements.Calibration.Catalog.FileNaming;
using AcousticMeasurements.Calibration.Catalog.Units;
using AcousticMeasurements.Ui.CalibrationBrowser.Models;
using AcousticMeasurements.Ui.CalibrationBrowser.Services;
using AcousticMeasurements.Ui.CalibrationBrowser.ViewModels;

namespace AcousticMeasurements.WinForms.Calibration.Logic
{
    /// <summary>
    /// Tek rolün (TX / RX / Amfi / Filtre / RVS Ref) kalibrasyon tarayıcısı — UI'SIZ.
    /// C:\Repos Ui.CalibrationBrowser.ViewModels.CalibrationRoleTabViewModel'in BİREBİR mantık taşıması
    /// ("mantığı taşı, sunumu yeniden yaz"): katalog, arama, belge okuma, seri/birim seçimi, tanılar,
    /// aktif yapma kuralları aynı; MVVM/Avalonia yerine düz özellik + olay.
    /// <para>
    /// Seçim modeli: kullanıcının tablodan seçtiği satır = önizleme + AKTİF (bağlama uygulanır).
    /// Programatik seçimler (açılış, arama süzmesi, yeniden tarama) yalnız önizlemedir.
    /// </para>
    /// Ek (üretim): <see cref="ExpiredPolicy"/> = Block ise süresi geçmiş dosya aktif yapılmaz;
    /// <see cref="FolderOverride"/> ile rol klasörü dışarıdan verilebilir.
    /// </summary>
    public sealed class CalibrationRoleBrowser
    {
        private static readonly CultureInfo Ci = CultureInfo.CurrentCulture;

        /// <summary>Uygulamayı engelleyen (veri bütünlüğü) tanı kodları. Dosya adı hataları engellemez.</summary>
        private static readonly HashSet<string> BlockingCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            DiagnosticCodes.InvalidJson,
            DiagnosticCodes.MissingMetadata,
            DiagnosticCodes.NoData,
            DiagnosticCodes.NonMonotonicFrequency,
            DiagnosticCodes.DuplicateFrequency,
            DiagnosticCodes.InvalidFrequency,
            DiagnosticCodes.IoFailure
        };

        private readonly ICalibrationSelectionSink _sink;
        private readonly FileSystemCalibrationCatalog _catalog = new FileSystemCalibrationCatalog();
        private readonly Dictionary<CatalogEntry, CatalogRow> _rowCache = new Dictionary<CatalogEntry, CatalogRow>();
        private readonly Dictionary<int, UnitDefinition> _displayUnits = new Dictionary<int, UnitDefinition>();
        private readonly List<CatalogRow> _rows = new List<CatalogRow>();
        private List<CatalogEntry> _entries = new List<CatalogEntry>();
        private CatalogEntry? _documentEntry;
        private string _searchText = string.Empty;
        private string? _activeFileName;

        public CalibrationRoleBrowser(CalibrationRole role, ICalibrationSelectionSink sink)
        {
            Role = role;
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            Header = CalibrationRoleInfo.Header(role);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Kimlik / olaylar
        // ═══════════════════════════════════════════════════════════════════

        public CalibrationRole Role { get; }
        public string Header { get; }
        public bool IsGainRole => CalibrationRoleInfo.IsGain(Role);

        /// <summary>Kullanıcı bir dosyayı (entry) veya sabit kazancı (null) aktif yaptı.</summary>
        public event EventHandler<CatalogEntry?>? Applied;

        /// <summary>Katalog satırları (süzme/tarama/aktif işaret) değişti.</summary>
        public event EventHandler? RowsChanged;

        /// <summary>Önizleme belgesi değişti (seri/birim seçenekleri, veri tablosu, ayrıntılar yeniden kurulmalı).</summary>
        public event EventHandler? DocumentChanged;

        /// <summary>Grafik yeniden çizilmeli.</summary>
        public event EventHandler? PlotInvalidated;

        /// <summary>Veri tablosu (başlık/satır) değişti.</summary>
        public event EventHandler? DataTableChanged;

        /// <summary>Durum satırı değişti.</summary>
        public event EventHandler? StatusChanged;

        /// <summary>Sabit kazanç modu/değeri değişti (gain rolleri).</summary>
        public event EventHandler? GainModeChanged;

        // ═══════════════════════════════════════════════════════════════════
        //  Ayarlar (üretim eki)
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Doluysa rol klasörü buradan alınır (mutlak ya da köke göre göreli); boşsa alt klasör kuralı.</summary>
        public string? FolderOverride { get; set; }

        /// <summary>Süresi geçmiş dosya aktif yapılırken davranış.</summary>
        public ExpiredCalibrationPolicy ExpiredPolicy { get; set; } = ExpiredCalibrationPolicy.Warn;

        // ═══════════════════════════════════════════════════════════════════
        //  Katalog / arama
        // ═══════════════════════════════════════════════════════════════════

        /// <summary>Görünen (süzülmüş) satırlar.</summary>
        public IReadOnlyList<CatalogRow> Rows => _rows;

        /// <summary>Taranan tüm kayıtlar (rol türüne göre süzülmüş).</summary>
        public IReadOnlyList<CatalogEntry> Entries => _entries;

        public string FolderPath { get; private set; } = string.Empty;
        public string CountText { get; private set; } = "0 / 0";
        public string CatalogInfo { get; private set; } = string.Empty;
        public CatalogRow? SelectedRow { get; private set; }

        public string SearchText
        {
            get => _searchText;
            set
            {
                string v = value ?? string.Empty;
                if (string.Equals(v, _searchText, StringComparison.Ordinal)) return;
                _searchText = v;
                ApplyFilter(SelectedRow?.FileName);
            }
        }

        /// <summary>Bağlamda aktif dosyanın adı (uzantılı). Satır "●" işaretleri bundan türetilir.</summary>
        public string? ActiveFileName
        {
            get => _activeFileName;
            set
            {
                _activeFileName = value;
                foreach (var row in _rowCache.Values)
                    row.IsActive = !string.IsNullOrEmpty(value) &&
                                   string.Equals(row.FileName, value, StringComparison.OrdinalIgnoreCase);
                RowsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Kullanıcı tablodan satır seçti: önizle + aktif yap.</summary>
        public void SelectByUser(CatalogRow? row)
        {
            if (row == null || ReferenceEquals(row, SelectedRow)) return;
            SelectedRow = row;
            LoadPreview(row);
            TryApply(row);
        }

        /// <summary>Dosya adına göre katalog kaydını bulur.</summary>
        public CatalogEntry? FindEntry(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            return _entries.FirstOrDefault(e => string.Equals(e.DosyaIsmi, fileName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Kök klasöre göre rol klasörünü çözer ve tarar. Önizleme seçimi korunur; aktif kalibrasyon DEĞİŞMEZ.</summary>
        public void Rescan(string? rootFolder)
        {
            string? keepName = SelectedRow?.FileName;

            string folder = ResolveFolder(rootFolder, out bool includeSubdirectories);
            FolderPath = folder;
            _catalog.IncludeSubdirectories = includeSubdirectories;
            _catalog.SetFolder(folder);

            var expected = CalibrationRoleInfo.ExpectedKind(Role);
            _entries = _catalog.Entries
                .Where(e => e.Kind == expected || e.Kind == CalibrationDocumentKind.Unknown)
                .ToList();

            _rowCache.Clear();
            foreach (var e in _entries)
                _rowCache[e] = new CatalogRow(e);
            foreach (var row in _rowCache.Values)
                row.IsActive = !string.IsNullOrEmpty(_activeFileName) &&
                               string.Equals(row.FileName, _activeFileName, StringComparison.OrdinalIgnoreCase);

            _documentEntry = null;
            BuildCatalogInfo();
            ApplyFilter(keepName);

            if (_catalog.LastScanError != null)
                SetStatus(_catalog.LastScanError, StatusLevel.Error);
        }

        /// <summary>Önceki oturumun seçimini geri yükler: dosya bulunursa seçer ve AKTİF yapar.</summary>
        public bool RestoreSelection(string? fileName)
        {
            var entry = FindEntry(fileName);
            if (entry == null || !_rowCache.TryGetValue(entry, out var row)) return false;

            if (!_rows.Contains(row))
            {
                _searchText = string.Empty;   // süzme dışındaysa göster
                ApplyFilter(row.FileName);
            }

            SelectedRow = row;
            RowsChanged?.Invoke(this, EventArgs.Empty);
            LoadPreview(row);
            return TryApply(row);
        }

        private string ResolveFolder(string? root, out bool includeSubdirectories)
        {
            includeSubdirectories = false;

            if (!string.IsNullOrWhiteSpace(FolderOverride))
            {
                try
                {
                    string ov = FolderOverride!.Trim();
                    if (!Path.IsPathRooted(ov) && !string.IsNullOrWhiteSpace(root))
                        ov = Path.Combine(root!, ov);
                    return ov;
                }
                catch (ArgumentException)
                {
                    // Geçersiz yol → kurala düş.
                }
            }

            if (string.IsNullOrWhiteSpace(root)) return string.Empty;

            foreach (string sub in CalibrationRoleInfo.SubfolderCandidates(Role))
            {
                try
                {
                    string candidate = Path.Combine(root!, sub.Replace('\\', Path.DirectorySeparatorChar));
                    if (Directory.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                    // Geçersiz yol karakteri → kök klasöre düş.
                }
            }

            // Rol alt klasörü yok → kök klasör alt klasörleriyle taranır, belge türüne göre süzülür.
            includeSubdirectories = true;
            return root!;
        }

        private void BuildCatalogInfo()
        {
            int errors = _entries.Count(e => e.HasError);
            int attention = _entries.Count(e =>
                e.Validity.State == ValidityState.Expired || e.Validity.State == ValidityState.DueSoon);

            var parts = new List<string> { $"{_entries.Count} dosya" };
            if (errors > 0) parts.Add($"{errors} hatalı");
            if (attention > 0) parts.Add($"{attention} kalibrasyon takibi gerekiyor");
            parts.Add("Klasör: " + (string.IsNullOrEmpty(FolderPath) ? "—" : FolderPath));
            CatalogInfo = string.Join("  ·  ", parts);
        }

        private void ApplyFilter(string? keepName)
        {
            IEnumerable<CatalogEntry> visible = string.IsNullOrWhiteSpace(_searchText)
                ? _entries
                : _entries.Where(e => e.Matches(_searchText));

            _rows.Clear();
            foreach (var e in visible)
                if (_rowCache.TryGetValue(e, out var row)) _rows.Add(row);

            CountText = $"{_rows.Count} / {_entries.Count}";

            // Öncelik: önceki önizleme → aktif dosya → ilk hatasız → ilk satır.
            CatalogRow? target =
                _rows.FirstOrDefault(r => keepName != null && string.Equals(r.FileName, keepName, StringComparison.OrdinalIgnoreCase))
                ?? _rows.FirstOrDefault(r => r.IsActive)
                ?? _rows.FirstOrDefault(r => !r.Entry.HasError)
                ?? _rows.FirstOrDefault();

            SelectedRow = target;
            RowsChanged?.Invoke(this, EventArgs.Empty);

            if (target == null)
                ClearDocument();
            else if (!ReferenceEquals(target.Entry, _documentEntry))
                LoadPreview(target);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Aktif yapma + sabit kazanç
        // ═══════════════════════════════════════════════════════════════════

        public bool UseConstantGain { get; private set; }
        public double ConstantGainDb { get; set; }

        /// <summary>Sabit kazanç modunu bağlamı değiştirmeden ayarlar (senkron / geri yükleme için).</summary>
        public void SetConstantModeSilently(bool useConstant, double? gainDb = null)
        {
            UseConstantGain = useConstant;
            if (gainDb.HasValue) ConstantGainDb = gainDb.Value;
            GainModeChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kullanıcı kazanç kaynağını değiştirdi (radyo düğmesi).</summary>
        public void SetUseConstantGain(bool value)
        {
            if (value == UseConstantGain) return;
            UseConstantGain = value;
            GainModeChanged?.Invoke(this, EventArgs.Empty);

            if (value)
                ApplyConstant();
            else if (SelectedRow != null)
                TryApply(SelectedRow);
        }

        /// <summary>Seçili satırı (tekrar) aktif yapar.</summary>
        public void ApplySelected()
        {
            if (SelectedRow == null)
            {
                SetStatus("Önce tablodan bir dosya seçin.", StatusLevel.Warning);
                return;
            }

            if (IsGainRole && UseConstantGain)
                SetConstantModeSilently(false);

            TryApply(SelectedRow);
        }

        /// <summary>Sabit kazancı tüm frekanslar için uygular.</summary>
        public void ApplyConstant()
        {
            if (!IsGainRole) return;

            try
            {
                double db = ConstantGainDb;
                _sink.ApplyConstantGain(Role, db);
                if (!UseConstantGain) SetConstantModeSilently(true);
                SetStatus($"Aktif: sabit kazanç {db.ToString("F2", Ci)} dB (tüm frekanslar). Tablodaki seçim yalnız önizleme.",
                          StatusLevel.Info);
                Applied?.Invoke(this, null);
            }
            catch (Exception ex)
            {
                SetStatus("Sabit kazanç uygulanamadı: " + ex.Message, StatusLevel.Error);
            }
        }

        private bool TryApply(CatalogRow row)
        {
            if (IsGainRole && UseConstantGain)
            {
                SetStatus("Sabit kazanç modu açık — seçim yalnız önizleme. Dosyayı kullanmak için " +
                          "\"Dosyadan\" moduna geçin veya \"Seçiliyi aktif yap\"a basın.", StatusLevel.Warning);
                return false;
            }

            if (!ReferenceEquals(_documentEntry, row.Entry))
                LoadPreview(row);

            if (Document == null)
                return false;   // durum mesajı LoadPreview'da

            var blocking = Document.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error && BlockingCodes.Contains(d.Code))
                .ToList();
            if (blocking.Count > 0)
            {
                SetStatus("Hatalı dosya AKTİF YAPILMADI (aktif kalibrasyon değişmedi) — " + FirstMessage(blocking), StatusLevel.Error);
                return false;
            }

            if (ExpiredPolicy == ExpiredCalibrationPolicy.Block && row.Entry.Validity.State == ValidityState.Expired)
            {
                SetStatus($"Süresi geçmiş kalibrasyon AKTİF YAPILMADI (aktif kalibrasyon değişmedi) — {row.Entry.Validity.DisplayText}",
                          StatusLevel.Error);
                return false;
            }

            try
            {
                _sink.ApplyFile(Role, row.Entry.FilePath);
            }
            catch (Exception ex)
            {
                SetStatus("Aktif yapılamadı (aktif kalibrasyon değişmedi): " + ex.Message, StatusLevel.Error);
                return false;
            }

            Applied?.Invoke(this, row.Entry);

            // Durum: uyarı varsa uyarı, yoksa aktif bilgisi.
            var warnings = Document.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info).ToList();
            if (warnings.Count > 0)
                SetStatus("Aktif (uyarılı): " + FirstMessage(warnings), StatusLevel.Warning);
            else if (row.Entry.Validity.State == ValidityState.Expired)
                SetStatus($"Aktif (uyarılı): {row.Entry.Validity.DisplayText}  ·  {row.FileName}", StatusLevel.Warning);
            else
                SetStatus($"Aktif: {row.FileName}  ·  {Document.Rows.Count} veri noktası" +
                          (row.Entry.PdfPath != null ? "  ·  PDF mevcut" : ""), StatusLevel.Info);
            return true;
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Belge (önizleme)
        // ═══════════════════════════════════════════════════════════════════

        public CalibrationDocument? Document { get; private set; }
        public string StatusText { get; private set; } = string.Empty;
        public StatusLevel StatusLevel { get; private set; }
        public string PointCountText { get; private set; } = string.Empty;
        public string MetadataText { get; private set; } = string.Empty;
        public string DiagnosticsText { get; private set; } = string.Empty;
        public string PlotTitle { get; private set; } = string.Empty;

        private void LoadPreview(CatalogRow row)
        {
            _displayUnits.Clear();

            CalibrationDocument doc;
            try
            {
                doc = row.Entry.LoadDocument();
            }
            catch (Exception ex)
            {
                ClearDocument();
                _documentEntry = row.Entry;
                SetStatus("Dosya okunamadı: " + ex.Message, StatusLevel.Error);
                return;
            }

            _documentEntry = row.Entry;
            Document = doc;
            row.UpdateFromDocument(doc.Diagnostics);

            PlotTitle = doc.FileName?.BaseName ?? Path.GetFileNameWithoutExtension(row.FileName);
            PointCountText = $"{doc.Rows.Count} veri noktası";
            MetadataText = BuildMetadataText(doc);
            DiagnosticsText = doc.Diagnostics.ToDisplayText();

            _selectedDataRowIndex = -1;
            RebuildSeriesOptions();
            RebuildUnitOptions();
            ApplyPreferredUnits();
            RebuildDataTable();
            DocumentChanged?.Invoke(this, EventArgs.Empty);
            RowsChanged?.Invoke(this, EventArgs.Empty);   // satır tanı rengi güncellendi

            string prefix = row.IsActive ? string.Empty : "Önizleme (aktif değil) — ";
            if (doc.Diagnostics.HasError())
                SetStatus(prefix + FirstMessage(doc.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList()), StatusLevel.Error);
            else if (doc.Diagnostics.HasWarning())
                SetStatus(prefix + FirstMessage(doc.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).ToList()), StatusLevel.Warning);
            else
                SetStatus(prefix + PointCountText + (row.Entry.PdfPath != null ? "  ·  PDF mevcut" : ""), StatusLevel.Info);

            PlotInvalidated?.Invoke(this, EventArgs.Empty);
        }

        private void ClearDocument()
        {
            Document = null;
            _documentEntry = null;
            _displayUnits.Clear();
            PlotTitle = string.Empty;
            PointCountText = string.Empty;
            MetadataText = string.Empty;
            DiagnosticsText = string.Empty;

            _seriesOptions.Clear();
            SelectedSeries = null;
            _xUnits.Clear();
            _yUnits.Clear();
            SelectedXUnit = null;
            SelectedYUnit = null;

            DataHeaders = Array.Empty<string>();
            DataRows = Array.Empty<DataRow>();
            _selectedDataRowIndex = -1;
            DataTableChanged?.Invoke(this, EventArgs.Empty);
            DocumentChanged?.Invoke(this, EventArgs.Empty);

            if (_entries.Count == 0 && _catalog.LastScanError == null)
                SetStatus("Bu klasörde uygun kalibrasyon dosyası yok.", StatusLevel.Warning);

            PlotInvalidated?.Invoke(this, EventArgs.Empty);
        }

        private static string BuildMetadataText(CalibrationDocument doc)
        {
            var sb = new StringBuilder();
            int pad = doc.MetadataFields.Count == 0 ? 0 : doc.MetadataFields.Max(kv => kv.Key.Length);
            foreach (var kv in doc.MetadataFields)
                sb.Append(kv.Key.PadRight(pad)).Append(" : ").AppendLine(kv.Value);

            if (doc.FileName != null)
            {
                sb.AppendLine();
                sb.AppendLine("— Dosya adından —");
                sb.AppendLine($"Kısa ad      : {doc.FileName.ShortName}");
                sb.AppendLine($"MS-PE No     : {doc.FileName.MsPeNumber}");
                sb.AppendLine($"Seri No      : {doc.FileName.SerialNumber}");
                sb.AppendLine($"CalDate      : {doc.FileName.CalibrationDate:yyyy-MM-dd}");
                sb.AppendLine($"DueDate      : {doc.FileName.DueDate:yyyy-MM-dd}");
            }

            sb.AppendLine($"Yol          : {doc.FilePath}");
            return sb.ToString();
        }

        private static string FirstMessage(IReadOnlyList<CalibrationDiagnostic> list)
        {
            if (list.Count == 0) return string.Empty;
            string first = list[0].Message;
            return list.Count > 1 ? $"{first}  (+{list.Count - 1} tane daha)" : first;
        }

        private void SetStatus(string text, StatusLevel level)
        {
            StatusText = text ?? string.Empty;
            StatusLevel = level;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Grafik: seri + birim seçimi
        // ═══════════════════════════════════════════════════════════════════

        private readonly List<PlotSeriesOption> _seriesOptions = new List<PlotSeriesOption>();
        private readonly List<UnitDefinition> _xUnits = new List<UnitDefinition>();
        private readonly List<UnitDefinition> _yUnits = new List<UnitDefinition>();
        private bool _logX;                 // varsayılan: doğrusal (CalibrationRoleTabOptions.FrequencyAxis)

        /// <summary>Kullanıcı log eksen kutusunu kendisi değiştirdi (o seçim kalıcı; seçeneğin varsayılanı uygulanmaz).</summary>
        public bool LogXUserSet { get; set; }
        private bool _showMarkers;

        public IReadOnlyList<PlotSeriesOption> SeriesOptions => _seriesOptions;
        public IReadOnlyList<UnitDefinition> XUnits => _xUnits;
        public IReadOnlyList<UnitDefinition> YUnits => _yUnits;
        public PlotSeriesOption? SelectedSeries { get; private set; }
        public UnitDefinition? SelectedXUnit { get; private set; }
        public UnitDefinition? SelectedYUnit { get; private set; }

        public bool LogX
        {
            get => _logX;
            set { if (_logX == value) return; _logX = value; PlotInvalidated?.Invoke(this, EventArgs.Empty); RaisePreferencesChanged(); }
        }

        public bool ShowMarkers
        {
            get => _showMarkers;
            set { if (_showMarkers == value) return; _showMarkers = value; PlotInvalidated?.Invoke(this, EventArgs.Empty); RaisePreferencesChanged(); }
        }

        // ── Kalıcı grafik tercihleri (gözlem: Y serisi, birimler, log eksen, nokta işaretleri hatırlansın) ──

        /// <summary>Tercih edilen Y serisi sütun anahtarı; her belge yüklenişinde (varsa) seçilir.</summary>
        public string? PreferredSeriesKey { get; set; }

        /// <summary>Tercih edilen frekans birimi sembolü (ör. "kHz").</summary>
        public string? PreferredXUnitSymbol { get; set; }

        /// <summary>Tercih edilen Y birimi sembolü (yalnız <see cref="PreferredSeriesKey"/> serisi için).</summary>
        public string? PreferredYUnitSymbol { get; set; }

        /// <summary>Kullanıcı grafik tercihlerinden birini değiştirdi (seri, birim, log eksen, nokta işaretleri).</summary>
        public event EventHandler? PlotPreferencesChanged;

        private bool _applyingPreferences;

        private void RaisePreferencesChanged()
        {
            if (!_applyingPreferences) PlotPreferencesChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Tercihleri kalıcı durumdan sessizce yükler (olay yok).</summary>
        public void SetPlotPreferencesSilently(string? seriesKey, string? xUnit, string? yUnit, bool? logX, bool? showMarkers)
        {
            PreferredSeriesKey = string.IsNullOrWhiteSpace(seriesKey) ? null : seriesKey;
            PreferredXUnitSymbol = string.IsNullOrWhiteSpace(xUnit) ? null : xUnit;
            PreferredYUnitSymbol = string.IsNullOrWhiteSpace(yUnit) ? null : yUnit;
            if (logX.HasValue) _logX = logX.Value;          // yalnız kullanıcı seçimi kaydedildiyse gelir
            if (showMarkers.HasValue) _showMarkers = showMarkers.Value;
        }

        /// <summary>Belge yüklenince tercih edilen birimleri uygular (seri seçimi RebuildSeriesOptions'ta).</summary>
        private void ApplyPreferredUnits()
        {
            if (Document == null) return;
            _applyingPreferences = true;
            try
            {
                int fx = Document.IndexOfQuantity(QuantityKind.Frequency);
                if (fx >= 0 && PreferredXUnitSymbol != null)
                {
                    var u = _xUnits.FirstOrDefault(x => string.Equals(x.Symbol, PreferredXUnitSymbol, StringComparison.Ordinal));
                    if (u != null) { SelectedXUnit = u; _displayUnits[fx] = u; }
                }

                if (SelectedSeries != null && PreferredYUnitSymbol != null &&
                    string.Equals(SelectedSeries.Column.Key, PreferredSeriesKey, StringComparison.OrdinalIgnoreCase))
                {
                    var u = _yUnits.FirstOrDefault(x => string.Equals(x.Symbol, PreferredYUnitSymbol, StringComparison.Ordinal));
                    if (u != null)
                    {
                        _displayUnits[SelectedSeries.ColumnIndex] = u;
                        RebuildSeriesOptions();   // başlıklar yeni birimle; seçim korunur, Y birimi _displayUnits'ten eşleşir
                    }
                }
            }
            finally { _applyingPreferences = false; }
        }

        /// <summary>Kullanıcı Y serisini değiştirdi.</summary>
        public void SelectSeries(PlotSeriesOption? option)
        {
            if (option == null || ReferenceEquals(option, SelectedSeries)) return;
            SelectedSeries = option;
            PreferredSeriesKey = option.Column.Key;
            RebuildYUnitOptions();
            PreferredYUnitSymbol = SelectedYUnit?.Symbol;
            RaisePreferencesChanged();
            DocumentChanged?.Invoke(this, EventArgs.Empty);
            PlotInvalidated?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kullanıcı frekans birimini değiştirdi.</summary>
        public void SelectXUnit(UnitDefinition? unit)
        {
            if (unit == null || Document == null || ReferenceEquals(unit, SelectedXUnit)) return;
            SelectedXUnit = unit;
            PreferredXUnitSymbol = unit.Symbol;
            RaisePreferencesChanged();
            int fx = Document.IndexOfQuantity(QuantityKind.Frequency);
            if (fx < 0) return;
            _displayUnits[fx] = unit;
            RebuildDataTable();
            PlotInvalidated?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kullanıcı Y birimini değiştirdi.</summary>
        public void SelectYUnit(UnitDefinition? unit)
        {
            if (unit == null || Document == null || SelectedSeries == null || ReferenceEquals(unit, SelectedYUnit)) return;
            SelectedYUnit = unit;
            PreferredSeriesKey = SelectedSeries.Column.Key;
            PreferredYUnitSymbol = unit.Symbol;
            RaisePreferencesChanged();
            _displayUnits[SelectedSeries.ColumnIndex] = unit;
            RebuildDataTable();
            RebuildSeriesOptions();   // başlıklar yeni birimle
            DocumentChanged?.Invoke(this, EventArgs.Empty);
            PlotInvalidated?.Invoke(this, EventArgs.Empty);
        }

        private UnitDefinition? UnitFor(int columnIndex)
        {
            if (_displayUnits.TryGetValue(columnIndex, out var u)) return u;
            return Document?.Columns[columnIndex].NativeUnit;
        }

        private void RebuildSeriesOptions()
        {
            string? previousKey = SelectedSeries?.Column.Key;
            _seriesOptions.Clear();
            SelectedSeries = null;
            if (Document == null) { RebuildYUnitOptions(); return; }

            int fx = Document.IndexOfQuantity(QuantityKind.Frequency);
            for (int c = 0; c < Document.Columns.Count; c++)
            {
                if (c == fx) continue;   // X ekseni
                _seriesOptions.Add(new PlotSeriesOption(c, Document.Columns[c], UnitFor(c)));
            }

            if (_seriesOptions.Count > 0)
            {
                // Önce önceki seçim; yoksa rolün tercih ettiği sütun (sinyal varsa); yoksa ilk anlamlı sütun.
                PlotSeriesOption? pick = null;
                string? wantKey = previousKey ?? PreferredSeriesKey;   // ilk yüklemede kalıcı tercih
                if (wantKey != null)
                    pick = _seriesOptions.FirstOrDefault(o => string.Equals(o.Column.Key, wantKey, StringComparison.OrdinalIgnoreCase));

                if (pick == null)
                {
                    string pref = CalibrationRoleInfo.PreferredSeriesKey(Role);
                    pick = _seriesOptions.FirstOrDefault(o =>
                        string.Equals(o.Column.Key, pref, StringComparison.OrdinalIgnoreCase) && HasSignal(o.ColumnIndex));
                }

                SelectedSeries = pick ?? _seriesOptions.FirstOrDefault(o => HasSignal(o.ColumnIndex)) ?? _seriesOptions[0];
            }

            RebuildYUnitOptions();
        }

        private void RebuildUnitOptions()
        {
            _xUnits.Clear();
            SelectedXUnit = null;
            if (Document == null) return;

            int fx = Document.IndexOfQuantity(QuantityKind.Frequency);
            if (fx < 0) return;

            _xUnits.AddRange(UnitRegistry.ForQuantity(QuantityKind.Frequency));
            SelectedXUnit = MatchUnit(_xUnits, UnitFor(fx));
        }

        private void RebuildYUnitOptions()
        {
            _yUnits.Clear();
            SelectedYUnit = null;
            if (Document == null || SelectedSeries == null) return;

            var quantity = SelectedSeries.Column.Quantity;
            if (quantity == QuantityKind.None) return;

            _yUnits.AddRange(UnitRegistry.ForQuantity(quantity));
            SelectedYUnit = MatchUnit(_yUnits, UnitFor(SelectedSeries.ColumnIndex));
        }

        private static UnitDefinition? MatchUnit(IEnumerable<UnitDefinition> list, UnitDefinition? unit)
        {
            if (unit == null) return null;
            return list.FirstOrDefault(u => ReferenceEquals(u, unit)) ??
                   list.FirstOrDefault(u => string.Equals(u.Symbol, unit.Symbol, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Sütun anlamlı veri içeriyor mu — tümü sıfır veya tümü NaN ise hayır.</summary>
        private bool HasSignal(int columnIndex)
        {
            if (Document == null) return false;
            foreach (double v in Document.GetColumnValues(columnIndex))
            {
                if (double.IsNaN(v)) continue;
                if (Math.Abs(v) > 1e-9) return true;
            }
            return false;
        }

        /// <summary>Seçili seri için çizim verisini hazırlar (NaN ve log eksende f≤0 ayıklanır).</summary>
        public CalibrationPlotData BuildPlotData()
        {
            if (Document == null || Document.Rows.Count == 0 || SelectedSeries == null)
                return CalibrationPlotData.Empty(PlotTitle);

            int fx = Document.IndexOfQuantity(QuantityKind.Frequency);
            if (fx < 0) return CalibrationPlotData.Empty(PlotTitle);

            var xUnit = UnitFor(fx);
            var yUnit = UnitFor(SelectedSeries.ColumnIndex);

            double[] xs = Document.GetColumnValues(fx, xUnit);
            double[] ys = Document.GetColumnValues(SelectedSeries.ColumnIndex, yUnit);

            var px = new List<double>(xs.Length);
            var py = new List<double>(xs.Length);
            int highlight = -1;

            for (int i = 0; i < xs.Length && i < ys.Length; i++)
            {
                if (double.IsNaN(xs[i]) || double.IsNaN(ys[i])) continue;
                if (LogX && xs[i] <= 0.0) continue;
                if (i == _selectedDataRowIndex) highlight = px.Count;
                px.Add(xs[i]);
                py.Add(ys[i]);
            }

            return new CalibrationPlotData(
                px.ToArray(), py.ToArray(),
                PlotTitle,
                Document.Columns[fx].BuildHeader(xUnit),
                SelectedSeries.Column.BuildHeader(yUnit),
                LogX, ShowMarkers, highlight);
        }

        // ═══════════════════════════════════════════════════════════════════
        //  Veri tablosu (dosyanın tüm kolonları)
        // ═══════════════════════════════════════════════════════════════════

        private int _selectedDataRowIndex = -1;

        public IReadOnlyList<string> DataHeaders { get; private set; } = Array.Empty<string>();
        public IReadOnlyList<DataRow> DataRows { get; private set; } = Array.Empty<DataRow>();

        /// <summary>Veri tablosunda seçili belge satırı (grafikte vurgulanır); yoksa −1.</summary>
        public int SelectedDataRowIndex
        {
            get => _selectedDataRowIndex;
            set
            {
                if (_selectedDataRowIndex == value) return;
                _selectedDataRowIndex = value;
                PlotInvalidated?.Invoke(this, EventArgs.Empty);
            }
        }

        private void RebuildDataTable()
        {
            if (Document == null || Document.Columns.Count == 0)
            {
                DataHeaders = Array.Empty<string>();
                DataRows = Array.Empty<DataRow>();
                DataTableChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            int columnCount = Document.Columns.Count;
            var headers = new string[columnCount];
            var converted = new double[columnCount][];
            var formats = new string[columnCount];

            for (int c = 0; c < columnCount; c++)
            {
                var unit = UnitFor(c);
                headers[c] = Document.Columns[c].BuildHeader(unit);
                converted[c] = Document.GetColumnValues(c, unit);
                formats[c] = "F" + (unit?.DefaultDecimals ?? 3).ToString(CultureInfo.InvariantCulture);
            }

            // Satır bazlı tanılar → satır vurgusu + ipucu.
            var rowDiagnostics = Document.Diagnostics
                .Where(d => d.RowIndex.HasValue)
                .GroupBy(d => d.RowIndex!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            int rowCount = Document.Rows.Count;
            var rows = new DataRow[rowCount];
            for (int r = 0; r < rowCount; r++)
            {
                var cells = new string[columnCount];
                for (int c = 0; c < columnCount; c++)
                {
                    double v = converted[c].Length > r ? converted[c][r] : double.NaN;
                    cells[c] = double.IsNaN(v) ? "—" : v.ToString(formats[c], Ci);
                }

                DiagnosticSeverity? sev = null;
                string? tip = null;
                if (rowDiagnostics.TryGetValue(r, out var list))
                {
                    sev = list.Max(d => d.Severity);
                    tip = string.Join(Environment.NewLine, list.Select(d => d.Message));
                }

                rows[r] = new DataRow(r, cells, sev, tip);
            }

            DataHeaders = headers;
            DataRows = rows;
            if (_selectedDataRowIndex >= rows.Length) _selectedDataRowIndex = -1;
            DataTableChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
