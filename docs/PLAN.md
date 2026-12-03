# Üretim Ölçüm Yazılımı ve WinForms Kontrolleri — Plan

Tarih: 2026-12-03 · Durum: **Onaylandı (S1–S7 yanıtlandı) — W0 devam ediyor**

## 1. Amaç

`C:\Repos`'taki .NET 10 + Avalonia **mühendislik arayüzü** şu konuları kapsıyor: RVS (bilinen projektör, yerine koyma), TVR, RVS/TVR yönlülük, amfi çıkışından referans alma, cihaz bağlantıları, havuz/yansıma modeli, ölçüm matematiği ve amplitude estimator'lar. Bu arayüz mühendislerin detaylı araştırma ve inceleme aracı olarak kalır.

Bu repo, aynı altyapının **üretim seviyesi** yüzünü oluşturur. Operatör şu adımları izler:

1. Cihaz bağlantılarını kurar (kayıtlı istasyon profilinden).
2. **Onaylı reçeteyi** seçer.
3. Ölçülen ürünün bilgilerini girer: stok no, seri no, testi yapan, kullanılan cihazlar (zaman otomatik).
4. Tek tuşla ölçümü başlatır.

Yazılım ölçümü yapar, sonuçları hesaplar, **geçti/kaldı** kararını verir, **izlenebilir kayıt** ve **rapor** üretir.

Tasarım dosyasındaki `ReferenceCalibrationRvsUserControl` bu sistemin yapı taşlarından biridir. Diğer WinForms uygulamalarına Toolbox'tan sürükle-bırak ile de eklenebilir.

## 2. Kesin kararlar

| # | Karar |
|---|---|
| K1 | `C:\Repos`'a **dokunulmaz**: yazma, orada derleme ve `ProjectReference` yok. Tüm akış `C:\ReposNet48` üzerinden yürür. Geliştirme `C:\Repos`'ta devam eder |
| K2 | Bu repodaki tüm projeler **.NET 10**: UI `net10.0-windows` + WinForms, mantık `net10.0` |
| K3 | Repo: `github.com/cengizeken/AcousticMeasurmentsWinForms`. Claude repoya yazar, kullanıcı çekip derler |
| K4 | İsimlerde "Aselsan" yok, önek `AcousticMeasurements.*` |
| K5 | "Mantığı taşı, sunumu yeniden yaz": hesap `C:\Repos` DLL'lerinden gelir. Burada yalnız WinForms sunumu ve üretime özgü mantık yazılır |
| K6 | `tools/Sync-CoreLibs.ps1` gereken çekirdek projelerin kaynağını `C:\Repos`'tan **okuyup** `_snapshot\`'a kopyalar, **burada** derler, DLL'leri `lib/core/`'a koyar (S1). `_snapshot` ve `lib/core` git'e girmez; sürümler çalışma anında kayda/rapora yazılır |
| K7 | Geçti/kaldı limitleri **frekans başına** tanımlanır (S2) |
| K8 | Rapor: mevcut şablon kullanılır, PDF için **QuestPDF** (S3) — lisans notu §8 |
| K9 | Kayıtlar **kullanıcının seçtiği dizine** yazılır (S4) |
| K10 | Operatör kimliği: serbest metin "Operatör Adı" (giriş/parola yok). Ölçüm Bilgileri, Kullanılan Cihazlar, Test Kayıtları ve Dışa Aktarma ekranları kullanıcının referans ekranlarına göre — [Uretim-Ekranlari.md](Uretim-Ekranlari.md) (S5) |
| K11 | Üretim zinciri **DAQ** (S6). AWG+osiloskop üretim kapsamı dışı |
| K12 | Reçete onay süreci kullanıcı kurumun kendi dokümanıyla yönetilir (S7). Yazılım yalnız *kullanılan* reçeteyi değiştirilemez biçimde açar ve kimliğini (ad, sürüm, SHA-256) kayda ve rapora yazar |

## 3. `C:\Repos` kütüphanelerinin tüketimi

`tools/Sync-CoreLibs.ps1` betiği dört adımda çalışır. `C:\Repos` yalnızca okunur:

1. Kök projelerden başlayıp `ProjectReference` zincirini izler ve gerekli projeleri bulur.
2. Bu projelerin klasörlerini (`bin`/`obj`/`.vs`/`.git` hariç) ve kökteki `Directory.Build.props` dosyasını `<repo>\_snapshot\` altına aynı göreli yapıyla kopyalar.
3. Kopyayı `_snapshot` içinde `dotnet build -c Release` ile derler.
4. Çekirdek DLL'leri `lib/core/` klasörüne toplar. `lib/MANIFEST.md` dosyasına kaynak sürümü, SHA-256 değerlerini ve kopyalanan projeleri yazar.

Projeler DLL'lere `<Reference HintPath="$(CoreLibDir)X.dll"/>` ile bağlanır. NuGet bağımlılıkları `PackageReference` olarak kalır.

## 4. Çözüm yapısı

```
AcousticMeasurmentsWinForms.sln
├─ lib/core/                                         ← C:\Repos DLL'leri (Sync-CoreLibs.ps1)
├─ src/
│  ├─ AcousticMeasurements.WinForms.Common           net10.0-windows  log, tema, ortak grid/plot yardımcıları, CalibrationContext
│  ├─ AcousticMeasurements.WinForms.Calibration      net10.0-windows  CalibrationBrowserControl (Kalibrasyon Arama/Gözlem)
│  ├─ AcousticMeasurements.WinForms.RvsTxVp          net10.0-windows  RvsTxVpControl (RVS Tx Vp Hesaplaması)
│  ├─ AcousticMeasurements.WinForms.ReferenceCalibrationRvs  net10.0-windows  3 sekmeli bileşik UserControl
│  ├─ AcousticMeasurements.Production                net10.0          UI'sız: test oturumu, ürün bilgisi, istasyon, limitler, sonuç, izlenebilirlik
│  ├─ AcousticMeasurements.Production.Engine         net10.0          UI'sız: C:\Repos ölçüm/kalibrasyon/kayıt servisleri (_snapshot'tan bağlı)
│  ├─ AcousticMeasurements.Production.Reporting      net10.0          PDF / Excel rapor
│  └─ AcousticMeasurements.Production.App            net10.0-windows  WinForms üretim uygulaması (exe)
├─ samples/
│  └─ AcousticMeasurements.WinForms.DevHost          net10.0-windows  Kontrolleri PropertyGrid + log ile deneme formu
└─ tests/
   └─ AcousticMeasurements.Production.Tests          net10.0          xUnit
```

## 5. `ReferenceCalibrationRvsUserControl` özeti

Tasarım dosyası `ReferenceKalibrasyonluRvsNet48UserControlDesign.md` olduğu gibi geçerli. Yalnız hedef **net10.0-windows** oldu.

- **Sekmeler:** RVS Tx Vp Hesaplaması · Kalibrasyon Arama/Gözlem · Signal Editor (PSG WinForms kontrolleri gömülür).
- **Yöntemler:** Bilinen projektör (varsayılan) · Referans hidrofonla karşılaştırma (yerine koyma, `Rvs.Methods`).
- **Çıktı:** `GetContext()` şunları içerir: yöntem, aktif kalibrasyonlar (TX/RX/Amfi/Filtre/RVS ref), Tx Vp noktaları + hesaplama izi, darbe planı, `ValidationReport` (Hata/Uyarı/Eksik).
- **Hazır olma:** `Readiness` = `Ready | ReadyWithWarnings | Incomplete | Invalid`. Host, "Ölçümü başlat" düğmesini buna bağlar.
- **Event'ler:** `MethodChanged`, `CalibrationSelectionChanged`, `CalibrationFolderScanned`, `TxVpCalculated`, `PulsePlanChanged`, `ReadinessChanged`, `LogMessage`. Opsiyonel `ICalibrationLogSink` (null-object varsayılan).
- **Properties penceresi:** kategoriler (Kalibrasyon Klasörleri, Yöntem, Görünüm – Tx Vp, Görünüm – Kalibrasyon Arama, Görünüm – Signal Editor, Davranış, Log). Sekme ve bölge bazında Show/Hide `ExpandableObjectConverter` alt seçenekleriyle yönetilir:
  - **Kalibrasyon Arama:** 6 bölge (özet şerit, klasör çubuğu, kategori sekmeleri + arama + dosya listesi, eğri grafiği, eğri veri tablosu, dosya ayrıntıları) + tanı satırı. Kategori bazında TX/RX/Amfi/Filtre/RVS Ref sekmeleri ayrıca açılıp kapatılabilir.
  - **RVS Tx Vp:** giriş paneli, grafik, veri tablosu, hesaplama izi, metin rapor.
  - Klasör yolları ayrı ayrı ayarlanabilir. `AutoScanOnLoad`, `ExpiredCalibrationPolicy` (Uyar/Engelle) property'leri olur.
- **Responsive düzen:** `TableLayoutPanel` + `SplitContainer` + `AutoScaleMode.Dpi`. Gizlenen bölgenin satırı daralır.
- **Designer:** .NET 10 tasarımcısı ayrı süreçte çalışır. Özel `ControlDesigner` / smart-tag kullanılmaz. Tasarım anında klasör taranmaz.

## 6. Üretim yazılımı — işlevler

| Alan | İçerik |
|---|---|
| İstasyon profili | Kayıtlı cihaz bağlantıları (DAQ, AWG, osiloskop, PA, filtre, pozisyoner), cihazların kalibrasyon durumu |
| Reçete | Mühendislikte üretilen reçete + üretim bölümü (limitler, onay durumu/onaylayan, rapor şablonu). Tanınmayan reçete sürümü açılmaz |
| Ürün bilgisi | Stok no, seri no, parça no, testi yapan, açıklama, (opsiyonel) iş emri |
| Ön kontroller | Cihaz bağlantısı, kalibrasyon geçerliliği (süresi geçmiş → engelle/uyar), su sıcaklığı vb. reçete girdileri, `Readiness` |
| Ölçüm | `DaqSweepRunner` (C:\Repos, birebir) ile reçeteye göre otomatik ölçüm, ilerleme, duraklat/iptal |
| Değerlendirme | Frekans başına limit bandı → nokta ve genel **Geçti/Kaldı** |
| Kayıt | Oturum klasörü: ham veri, sonuçlar, manifest (reçete sürümü, çekirdek DLL sürümü, cihazlar + kalibrasyon dosyaları + seri no'lar, operatör, zaman) |
| Rapor | PDF (müşteri/kalite) + Excel (veri). Kayıttan yeniden üretilebilir |
| Roller | Operatör (ölçüm) · Mühendis (reçete onayı, istasyon ayarı, ayrıntılı görünüm) |

Kapsam: **1. aşamada** RVS bilinen projektör, RVS yerine koyma, TVR ve amfi çıkışından referans. **2. aşamada** RVS/TVR yönlülük (NEOS register belgesi bekleniyor).

## 7. Fazlar

| Faz | İş | Çıktı |
|---|---|---|
| **W0** | ✅ Repo iskeleti, `.sln`, `Directory.Build.props`, `Sync-CoreLibs.ps1`, `lib/MANIFEST.md`, DevHost | Yeşil build (2026-12-03) |
| **W0b** | ✅ İnceleme + `Production.Engine` (UI'sız servisler `_snapshot`'tan bağlanır) — [W0b-Inceleme.md](W0b-Inceleme.md) | `DaqSweepRunner`, kalibrasyon bağlamı, manifest/kayıt WinForms'tan kullanılabilir |
| **W1** | ✅ `CalibrationBrowserControl` (Kalibrasyon Arama/Gözlem, 6 bölge + göster/gizle) — [W1-Kalibrasyon-Arama.md](W1-Kalibrasyon-Arama.md) | ✅ Yeşil derleme, göster/gizle doğrulandı (2026-12-03) |
| **W2** | ✅ `RvsTxVpControl` — [W2-RVS-Tx-Vp.md](W2-RVS-Tx-Vp.md) | Kalibrasyonla aynı bağlam, `Calculated` / `ProviderChanged` |
| **W3** | Signal Editor (PSG WinForms birebir + bağlantılar) — [W3-Signal-Editor.md](W3-Signal-Editor.md) | Kalibrasyon → PA/Filtre, plan → RVS Tx Vp, Calculated Tx ← RVS Tx Vp ✅ |
| **W4** | `ReferenceCalibrationRvsUserControl`: iki yöntem, `ValidationReport`, `Readiness`, log, `GetContext()` — [W4-Reference-Calibration-RVS.md](W4-Reference-Calibration-RVS.md) | Toolbox'tan kullanılabilir bileşik kontrol (PR, derleme bekleniyor) |
| **W5** | `Production` domain: oturum, ürün bilgisi, istasyon profili, reçete üretim bölümü, limit değerlendirme + birim testleri | UI'sız çekirdek |
| **W6** | `Production.App`: istasyon/bağlantı, reçete seçimi, ürün girişi, ön kontrol, ölçüm çalıştırma | Uçtan uca ölçüm (1. aşama yöntemleri) |
| **W7** | Kayıt + `Reporting` (PDF/Excel) | Rapor ve izlenebilirlik |
| **W8** | Yönlülük (pozisyoner) | 2. aşama |

Her fazda: dal + PR, test önerileri (ne çalıştırılacak, beklenen sonuç), muhtemel derleme hatası noktaları, açık işler güncellemesi.

## 8. Kararlar (2026-12-03) ve notlar

| Soru | Yanıt |
|---|---|
| S1 DLL tüketimi | `lib/` + `Sync-CoreLibs.ps1` ✅ |
| S2 Limitler | Her frekans için tanımlanabilir (alt/üst sınır). Limit tanımının dosya biçimi W5'te |
| S3 Rapor | Şablon var. QuestPDF (kullanıcı daha önce kullandı) |
| S4 Kayıt yeri | Kullanıcı seçer (son seçilen dizin hatırlanır) |
| S5 Operatör kimliği | Serbest metin; referans ekranlar alındı → [Uretim-Ekranlari.md](Uretim-Ekranlari.md) |
| S6 Zincir | DAQ |
| S7 Reçete onayı | Kurum süreci, yazılım kapsamı dışı (K12) |

**QuestPDF lisans notu:** Community lisansı yıllık brüt geliri 1 M USD altındaki kuruluşlar içindir. Halka açık şirketler ve kamu kurumları gelirden bağımsız olarak bu lisansa giremez. Diğer kuruluşlar Professional/Enterprise lisans almalıdır. Kodda `QuestPDF.Settings.License` uygun türe ayarlanır. Lisans türü, kullanılacak kurum adına kullanıcı tarafından teyit edilmelidir (Açık İşler).
