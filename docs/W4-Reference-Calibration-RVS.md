# W4 — Referans kalibrasyonlu RVS (`ReferenceCalibrationRvsUserControl`)

> **26.12.05.6:** kontrolün yeni adı `ReferenceCalibrationMeasurementControl`; RVS / TVR seçimi eklendi — [Olcum-Turu-RVS-TVR.md](Olcum-Turu-RVS-TVR.md). Eski ad uyumluluk için alt sınıf olarak duruyor; bu belgedeki her şey ikisi için de geçerli.

Proje: `src/AcousticMeasurements.WinForms.ReferenceCalibrationRvs` (net10.0-windows). Kontrol Toolbox'tan sürükle-bırak ile kullanılır.
Tasarım kaynağı: `ReferenceKalibrasyonluRvsNet48UserControlDesign.md` (bkz. `docs/tasarim/`).

## Ne yapar

```
┌ Yöntem: [Bilinen projektör ▾]  (Adım: [Referans koşusu ▾])  [ UYARILARLA HAZIR ]  özet…   [Ayrıntılar ▴] [Ölçümü Başlat ▶] ┐
├ Hazır olma listesi:  ✓/!/✕/⛔ · Kaynak · Kalem · Açıklama   (çift tık → ilgili sekme)                                    ┤
├ [RVS Tx Vp Hesaplaması] [Kalibrasyon Arama/Gözlem] [Signal Editor]                                                          ┤
│     W2 RvsTxVpControl          W1 CalibrationBrowserControl      W3 SignalEditorControl                                       │
├ Log (tüm sekmelerden)                                                                                                       ┤
└─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

**Başlık satırı daralınca (26.12.06.10):** rozet ("HAZIR") ve sağdaki düğmeler ("Ayrıntılar", "Ölçümü Başlat") her
zaman görünür kalır. Kontrol daraldıkça sırasıyla:
1. Rozetin yanındaki özet metni kısalır ("…"), sonra gizlenir. Tam metin rozetin ipucunda (tooltip) görünür.
2. Seçici grupları ("Ölçüm:", "Yöntem:", "Adım:", "Analiz:") sağdan başlayarak alt satıra iner. Etiket ve kutusu hiç ayrılmaz.
3. Çok dar durumda ilk satırda yalnız rozet ve düğmeler kalır; seçiciler alt satırlarda olur.

![Başlık satırı: 1400, 1150, 950, 700 ve 480 px genişlikte (Mono WinForms ile alınmış görüntü; Windows görünümü farklı çizilir, yerleşim aynıdır)](img/baslik-daraltma.png)

Başlığın yüksekliği satır sayısına göre kendiliğinden ayarlanır. Yerleşimi `Ui/HeaderFlowPanel` (hesabı `Ui/HeaderFlowLayout`) yapar.
Önceden başlık tek satırlık bir `TableLayoutPanel`'di: yer kalmayınca özet harf harf alt alta kırılıyor ve düğmeler sağdan kesiliyordu.

Üç sekme DevHost'taki kablolamayla birbirine bağlıdır:
- Kalibrasyon Arama `Context` → RVS Tx Vp ve Signal Editor (PA/Filtre)
- Signal Editor `SignalPlanContext` → RVS Tx Vp
- RVS Tx Vp `Provider` → Signal Editor Calculated Tx

Bağlamlar kontrolün içindedir, `CalibrationContext` ve `SignalPlan` ile dışarı verilir.

## İki yöntem (S#2 Calibration Library)

| Yöntem | Zorunlu | Gerekmez / bilgi | Kural kaynağı |
|---|---|---|---|
| **Bilinen projektör** (varsayılan) | Referans projektör S(f) | Hidrofon (ölçülen cihaz) | `CalibrationReadiness.Apply(MeasurementModeProfile.Rvs, …)` |
| **Yerine koyma — referans koşusu** | RVS karşılaştırma referans hidrofonu M_ref(f) | Projektör (yüklüyse bilgi sütunu) | `CalibrationReadiness.ApplyComparison(referenceRole: true, …)` |
| **Yerine koyma — test koşusu** | — (sonuç referans koşusundan hesaplanır) | Referans hidrofon yalnız ön izleme için | `ApplyComparison(referenceRole: false, …)` |

PA ve Filtre/Ön Amfi iki yöntemde de zincirdedir. Seçilmemişlerse C:\Repos metniyle uyarı verilir: "sabit 40 dB / 20 dB kullanılır".
Kalibrasyon kalemlerinin başlıkları ve açıklamaları C:\Repos `CalibrationReadiness`'tan **birebir** gelir. Kod `_snapshot`'tan bağlıdır ve kopya değildir.

## Birleşik hazır olma (`ValidationReport`)

| Kod | Seviye | Ne zaman |
|---|---|---|
| `CAL_PROJECTOR` / `CAL_HYDROPHONE` | Eksik | Yönteme göre zorunlu kalibrasyon yüklenmemiş |
| `CAL_POWER_AMP` / `CAL_FILTER` | Uyarı | Kazanç seçilmemiş (varsayılan sabit kullanılır) |
| `CAL_*_EXPIRED` | Uyarı / **Hata** | Sonuca giren kalibrasyonun süresi geçmiş. `ExpiredCalibrationPolicy` Warn ise uyarı, Block ise hata |
| `CAL_*_DUE_SOON` | Uyarı | Kalibrasyon tarihi yaklaşıyor |
| `CAL_*_INFO_VALIDITY` | Bilgi | Sonuca girmeyen kalibrasyonun (ör. yerine koymada projektör) tarihi geçmiş. Uyarı sayılmaz |
| `BAND_OUTSIDE` | **Hata** | Pulse frekansı, bilinen tarafın kalibrasyon bandı dışında. Bağlam bant dışında hata fırlatır |
| `SIG_NO_PULSE` | Eksik | Signal Editor'de pulse yok |
| `SIG_ERRORS` / `SIG_WARNINGS` | Hata / Uyarı | PSG sweep + pulse doğrulaması |
| `TXVP_NOT_READY` | Eksik | Çıkış genliği **Calculated Tx** iken RVS Tx Vp hesabı hazır değil |
| `TXVP_WARN` | Uyarı | Calculated Tx kullanılıyor, düşük marjin var veya hedefe ulaşılamıyor |
| `TXVP_UNUSED` | Bilgi | Çıkış genliği Pulse Amplitude, Tx Vp yalnız bilgi |

Durum şu sırayla belirlenir:
1. Hata varsa **GEÇERSİZ**.
2. Hata yok, eksik varsa **EKSİK**.
3. Yalnız uyarı varsa **UYARILARLA HAZIR**.
4. Hiçbiri yoksa **HAZIR**.

`CanMeasure` HAZIR ve UYARILARLA HAZIR durumlarında doğrudur. Değerlendirme her değişiklikte 150 ms gecikmeyle kendiliğinden yapılır; `EvaluateNow()` ile hemen de yapılabilir. Kalibrasyon, Tx Vp hesabı, plan, doğrulama ve yöntem değişiklikleri bu değerlendirmeyi tetikler.
Yeni çıkan her eksik, uyarı ve hata log'a kendi seviyesiyle yazılır. Durum değişince bir özet satırı da eklenir.

## `GetContext()` → `RvsCalibrationContext`

- **Yöntem:** `Method`, `Step`, `MethodDisplayName`, `MeasurementCode` ("RVS").
- **Kalibrasyon:**
  - `Calibration` (canlı)
  - `ActiveFiles` (rol, dosya, S/N, geçerlilik)
  - `ProjectorSource`, `ReferenceHydrophoneSource` vb.
- **RVS Tx Vp:** `TxVpRows`, `TxVpReady`, `TxVpSummary`.
- **Signal Editor:** `Segments` (kopya), `SampleRate`, `OutputAmplitudeSource`, `SignalPlan` (canlı).
- **Doğrulama:** `Validation`, `State`, `CanMeasure`.

"Ölçümü Başlat ▶" yalnız `CanMeasure` doğruysa etkindir. Uyarı varsa önce onay sorulur (`ConfirmWarningsBeforeStart`). Onaydan sonra `MeasurementRequested(Context)` yayınlanır. Ölçümün kendisi W6'da (DAQ, `DaqSweepRunner`) bu olaya bağlanacak.

## Özellikler (Properties penceresi)

- **RVS:** `Method`, `Step`, `ConfirmWarningsBeforeStart`
- **Kalibrasyon:** `CalibrationRootFolder`, `ExpiredCalibrationPolicy`
- **Davranış:** `PersistState`, `StateKey`. Bu ikisi alt kontrollere de aynen verilir.
- **Görünüm:**
  - `ShowHeader`, `ShowMethodSelector`, `ShowReadinessBadge`, `ShowStartButton`
  - `ShowReadinessPanel`, `ReadinessPanelExpanded`, `ReadinessPanelHeight`, `ReadinessShowInfoItems`
  - `ShowTxVpTab`, `ShowCalibrationTab`, `ShowSignalEditorTab`, `SelectedTab`
  - `ShowLog`, `LogHeight`
- **Alt Kontroller (açılır):** `CalibrationBrowser`, `RvsTxVp`, `SignalEditor`, `LogView`. Alt kontrollerin bütün `Show*` özellikleri burada düzenlenir. Örnekler:
  - RVS Tx Vp grafiği: `RvsTxVp.ShowChart`
  - Veri tablosu: `RvsTxVp.ShowResultsGrid`
  - Hesaplama izi: `RvsTxVp.ShowCalculationTrace`
  - Metin rapor: `RvsTxVp.ShowTextReport`
  - Kalibrasyon Arama'nın 6 bölgesi: `CalibrationBrowser.Show*`

**Olaylar:**
- `ReadinessChanged` (varsayılan olay)
- `MethodChanged`
- `MeasurementRequested`
- `CalibrationContextChanged`
- `TxVpCalculated`
- `SignalPlanChanged`
- `LogMessage`

**Kalıcılık:** Yöntem, adım ve seçili sekme `%AppData%\AcousticMeasurements.Production\ReferenceCalibrationRvs.{StateKey}.json` dosyasına yazılır. Kalıcı durum açıksa açılışta bu dosya, tasarımcıda verilen `Method`/`Step` değerlerinin **üzerine yazar**. Alt kontroller kendi dosyalarını aynı `StateKey` ile tutar.

## Doğrulama (bu oturumda, çevrimdışı)

Mantık katmanı, yani `Logic/*` ile C:\Repos `CalibrationReadiness` ve `MeasurementModeProfile`, gerçek kalibrasyon dosyalarıyla derlendi ve çalıştırıldı. Kullanılan dosyalar: D11 58999 projektör (süresi 432 gün geçmiş, bandı 1–30 kHz), D140H 61347 hidrofon (1–115 kHz) ve KrohnHite 61340 PA.

| Senaryo | Sonuç |
|---|---|
| Boş bağlam, bilinen projektör | EKSİK — 2 eksik (projektör, pulse), 2 uyarı (PA/Filtre varsayılan) |
| Projektör (süresi geçmiş) + PA + 3 pulse, Warn | UYARILARLA HAZIR — 2 uyarı |
| Aynısı, Block | GEÇERSİZ — 1 hata |
| Calculated Tx + Tx Vp hazır değil + 900 kHz pulse | GEÇERSİZ — 1 hata (bant), 1 eksik (Tx Vp) |
| Yerine koyma referans, referans hidrofon yok | EKSİK — 1 eksik |
| Yerine koyma referans, referans hidrofon yüklü | UYARILARLA HAZIR (yalnız filtre varsayılan uyarısı; projektörün tarihi bilgi) |
| Yerine koyma test | UYARILARLA HAZIR |

WinForms katmanı burada derlenemedi (NuGet erişimi yok). Derleme Visual Studio'da yapılacak.

## Bilinen sınırlar

- PSG `PulseSegmentEditorControl`'de "TX Source" açılır listesinden Calculated Tx ↔ Pulse Amplitude değişince olay yayınlanıyor mu, belli değil. Yayınlanmıyorsa değerlendirme bir sonraki plan/kalibrasyon değişikliğinde güncellenir. Sağ tık ▸ "Yeniden değerlendir" ile anında güncellenebilir.
- Kazanç (PA/Filtre) bant kapsamı kontrol edilmez. Signal Editor bant dışında kenara kenetler; ölçüm motorundaki davranış W6'da ele alınacak.
- Alt kontroller `DesignerSerializationVisibility.Content` ile açılır. Tasarımcı bu yüzden alt kontrolün `Size`/`Location` gibi özelliklerini de `.Designer.cs`'e yazabilir. Bu zararsızdır, çünkü alt kontroller `Dock = Fill` olduğundan bu değerler kullanılmaz.

## Tasarım sonrası gözlemler (2026-12-04) — yapılanlar

Kaynak: `ReferenceKalibrasyonluRvsUserControlDesignGozlemler.md`.

| Gözlem | Neden | Çözüm |
|---|---|---|
| RVS Tx Vp: açılışta yalnız "Metin rapor" görünüyor | Satır yükseklikleri `Control.Visible` okunarak hesaplanıyordu. Gösterilmemiş sekmede bu değer `false` döner, satırlar 0 kalırdı | Yükseklikler `Show*` alanlarından hesaplanıyor |
| Kalibrasyon Arama: tablo/grafik ancak "Dosya ayrıntıları"na tıklayınca çıkıyor | Aynı neden (`CalibrationRoleTabPanel`) | Aynı çözüm |
| `RootFolder` her açılışta `C:\Repos\…`'a dönüyor | Tasarımcıdaki/varsayılan değer, kalıcı durumun önüne geçiyordu | Öncelik: **kalıcı durum** > tasarımcı `RootFolder` > `DefaultRootFolder` |
| Klasör değişince kayıtlı seçimler seçilmiyor | Geri yükleme yalnız ilk taramada yapılıyordu | Her yeniden taramada bulunamamış seçimler tekrar deneniyor. Yüklü dosya yeni klasörde yoksa da unutulmuyor |
| Rol sekmelerini birleşik kontrolden aç/kapat | — | `Show{Rol}Tab` ve `{Rol}TabEnabled` (birleşik kontrol, "Kalibrasyon Sekmeleri" kategorisi). Çalışma anında `SetCalibrationRoleEnabled(role, bool)`. Devre dışı sekmede katalog gezilip önizlenebilir; "Seçiliyi aktif yap" ve kazanç kaynağı kilitlidir |
| Sekmelerin görünen adlarını değiştir (ör. "RX Referans Hidrofon" → "RX Referans") | — | Ana sekmeler: `Sekmeler.TxVpTitle`, `CalibrationTitle`, `SignalEditorTitle`, `PoolGeometryTitle`, `TestSettingsTitle`, `SubstitutionTitle`. Rol sekmeleri: `CalibrationBrowser.<Rol>.Title` (ör. `CalibrationBrowser.RxReferansHidrofon.Title = "RX Referans"`). Referans Setleri: `ReferansSetleri.Title`. Havuz / Konum iç sekmeleri: `PoolGeometry.SectionTabTitle`, `TimingTabTitle`, `ReflectionsTabTitle`. Boş = varsayılan ad (26.12.06.18). |
| Sekmeleri gözle ayırt et | — | Her sekmenin adının önünde simge; simgenin köşesinde durum noktası: yeşil hazır, sarı uyarı, kırmızı eksik / hata, nokta yok = bu ölçümde kullanılmıyor. Durum hazır olma raporundan gelir; ayrıntı sekmenin ipucunda (fareyi üzerine getirin). Rol sekmelerinde hangi kalibrasyonun bu ölçümde sonuca girdiği, hangisinin yalnız Calculated Tx Vp hesabında kullanıldığı ipucunda yazar. Kapatmak: `Sekmeler.ShowIcons`, `Sekmeler.ShowStatus` (26.12.06.18). |
| Grafiklerde frekans ekseni doğrusal / logaritmik | — | Varsayılan **doğrusal**. Rol sekmeleri: `CalibrationBrowser.<Rol>.FrequencyAxis` (`Linear` / `Logarithmic`); Referans Setleri: `ReferansSetleri.FrequencyAxis`. Kullanıcı grafikteki "Log frekans ekseni" kutusunu değiştirirse rol sekmesinde o seçim kalıcıdır (26.12.06.20). |
| Ölçümün yapıldığı havuz | — | `PoolName` (ör. "Havuz-1"): Referans Setine ve HUT serisine yazılır, Referans Setleri listesinin ilk sütununda görünür. HUT serisi farklı havuzda ölçülmüş setle başlamaz (`RS_POOL`); biri boşsa uyarı (`RS_POOL_UNKNOWN`) (26.12.06.20). |
| Kalibrasyon Arama ▸ "Referans Setleri" sekmesini aç/kapat | — | `ReferansSetleri` (iç içe: `ShowTab`, `Enabled`, `ShowStorePath` (Klasörler bölümü), `AllowFolderChange`, `ShowSelectionLine`, `ShowRefreshButton`, `ShowSelectButtons`, `ShowValidityButtons`, `ShowOpenFolderButton`, `ShowSetList`, `SetListPercent`, `ShowChart`, `ShowChartOptions`, `ChartPercent`, `ShowDetails`; kısa yol `ShowReferenceSetsTab`). Yalnız RVS + referans hidrofonla karşılaştırmada görünür. Kayıtlı setler, L_ref / TVR_k eğrileri, HUT serisinde kullanılacak setin seçimi (`SelectedReferenceSetId`, kalıcı), geçersiz işaretleme. Bkz. [Referans-Seti-Senaryosu.md §14](Referans-Seti-Senaryosu.md) |
| Signal Editor: "TX Gönder" ve "PA Kalibrasyon"/"Filter/PreAmplifier" olmasın | — | Varsayılan gizli: `ShowSendTxButton`, `ShowGainCalibrationButtons` (false) |
| Signal Editor: "Hepsini Kaldır" ve "Kılavuzlar" yok | — | Sweep araç çubuğuna "Hepsini Kaldır" (onaylı), pulse araç çubuğuna "Kılavuzlar" (aç/kapa) eklendi. `ShowClearAllButton`, `ShowGuidesButton`, `ClearAll()` |
| Önceden üretilmiş sweep + pulse'lar | Sweep tablosu kaydedilmiyordu; pulse'lar sweep satırsız kalıyordu | Sweep satırları da oturuma yazılıyor. "Üretildi" işareti yalnız pulse'ları yüklenmiş satırda korunuyor. Sahipsiz pulse varsa log'a uyarı düşüyor |
| Tüm seçimler hatırlansın | Kısmen saklanıyordu | Ayrıntılar aşağıda |

**Hatırlanan seçimler:**
- **Kalibrasyon Arama:** kök klasör, rol başına seçili dosya ve sabit kazanç modu/değeri. Rol başına Y serisi, Y birimi, f birimi, log frekans ekseni, nokta işaretleri ve "Dosya ayrıntıları" açık/kapalı durumu. Son seçili rol sekmesi.
- **RVS Tx Vp:** zincir parametreleri ve frekans kaynağı. Ayar kolonunun açık/kapalı durumu. Hesaplama izi ve metin rapor açık/kapalı durumu.
- **Signal Editor:** sweep satırları ve pulse'lar. Görünüm, TX Source, Preview, Seçimde Zoom ve Kılavuzlar seçimleri. Sweep/pulse bölme oranı.
- **Birleşik kontrol:** yöntem, adım, seçili sekme, hazır olma listesinin açık/kapalı durumu.

Dosyalar: `%AppData%\AcousticMeasurements.Production\` altında `CalibrationBrowser.{StateKey}.json`, `RvsTxVp.{StateKey}.json`, `SignalEditor.{StateKey}.pulses.json` + `.session.json` ve `ReferenceCalibrationRvs.{StateKey}.json`.

**PSG'ye erişim (2026-12-05 güncellemesi):** Aşağıdaki geçici yollar kaldırıldı. PSG editörleri artık repodaki fork'ta ve aynı işler public API ile yapılıyor ([PSG-Fork.md](PSG-Fork.md)). İlk sürümde PSG'nin araç çubukları ve sweep satırları `private` olduğu için, C:\Repos'a dokunmadan iki yol kullanılmıştı:
- Araç çubuğu kontrol ağacından bulunuyor, düğmeler görünen metinleriyle eşleniyor.
- Sweep satırları yansıma (reflection) ile okunup yazılıyor: `PsgSweepAccess`.

C:\Repos'ta adlar değişirse bu özellikler sessizce devre dışı kalır. Kalıcı çözüm önerisi Açık İşler'de.

## Rol sekmesi başına ayarlar (Kalibrasyon Arama/Gözlem)

Her rol sekmesinin kendi ayar grubu vardır. Properties penceresinde **Alt Kontroller ▸ CalibrationBrowser ▸ Rol Sekmeleri** altında açılır:

| Özellik | Sekme |
|---|---|
| `TxProjektor` | TX Projektör |
| `RxReferansHidrofon` | RX Referans Hidrofon |
| `GucAmfisi` | Güç Amfisi |
| `FiltreOnAmfi` | Filtre / Ön Amfi |
| `RvsKarsilastirmaReferansi` | RVS Karşılaştırma Referansı |

Her grupta şu ayarlar var:
- **Sekme:** `ShowTab`, `Enabled`
- **Bölgeler:**
  - `ShowSearchBar`, `ShowSetActiveButton`
  - `ShowGainModeBar` (yalnız Güç Amfisi ve Filtre sekmelerinde)
  - `ShowCatalogGrid`, `CatalogGridPercent`
  - `ShowChart`, `ShowChartOptions`, `ShowDataGrid`
  - `ShowStatusLine`, `ShowDetails`, `DetailsExpanded`

Tasarımcı bu ayarları şöyle yazar:
```csharp
this.referenceCalibrationRvsUserControl1.CalibrationBrowser.TxProjektor.ShowChart = false;
this.referenceCalibrationRvsUserControl1.CalibrationBrowser.RxReferansHidrofon.ShowChartOptions = false;
```
Kodla: `calibrationBrowser.GetTabOptions(CalibrationRole.Projector).ShowDataGrid = false;`

Önceki toplu özellikler (`CalibrationBrowser.ShowChart`, `ShowProjectorTab`, `ProjectorTabEnabled` …) ve birleşik kontroldeki `ShowProjectorTab` / `ProjectorTabEnabled` kısayolları çalışmaya devam ediyor. Bunlar değeri ilgili rol ayarına yazar. Tasarımcı bu kısayolları `.Designer.cs` dosyasına yazmaz; böylece aynı değer iki kez yazılmaz. Eski `.Designer.cs` dosyaları değişmeden derlenir.
