# Açık İşler

Son güncelleme: 2026-12-26

## Karar bekleyen (kullanıcı)
- [x] S1 – S7 yanıtlandı (2026-12-03, bkz. [PLAN.md §8](PLAN.md))
- [x] Operatör ekranları alındı (S5) → [Uretim-Ekranlari.md](Uretim-Ekranlari.md)
- [x] S-E1 … S-E5 yanıtlandı (açık tema; ortam sıcaklığı; Derinlik ve Kablo Uzunluğu alanları yok; rapor grupları uygun) — [Uretim-Ekranlari.md §6](Uretim-Ekranlari.md)
- [ ] QuestPDF lisans türünün (Community / Professional / Enterprise) kurum adına teyidi
- [ ] K12 önerisi: reçete üretimde salt-okunur açılır, kimliği (ad, sürüm, SHA-256) kayda/rapora yazılır — onay?

## Bekleyen girdiler
- [x] Workbench ekran görüntüleri (Kalibrasyon Arama, RVS Tx Vp, Signal Editor) alındı
- [ ] `S#2 Kalibrasyon (Calibration Library)` kartının ekran görüntüsü
- [ ] Rapor şablonu dosyası (var — paylaşılacak)
- [ ] NEOS PLC register belgesi (yönlülük, W8)

## Teknik
- [x] Referans Seti ile çok konumlu yerine koyma (Y1 senaryosu, 2026-12-26): tasarım [Referans-Seti-Senaryosu.md](Referans-Seti-Senaryosu.md). PR 1 model, kayıt, denetimler (`tests/ReferenceSetChecks`) · PR 2 seri API'si (`BeginReferenceSet` / `BeginHutSeries`) · örnek `samples/ReferansSetiY1Benzetim` (§13) · PR 3 Kalibrasyon Arama ▸ "Referans Setleri" sekmesi (§14) · PR 4 rehber bölüm 10 ([Kendi-DAQ-Surucunuzle-RVS-TVR.md](Kendi-DAQ-Surucunuzle-RVS-TVR.md); eski 10–12 → 11–13). Sürüm 26.12.06.13. Referans Setleri sekmesi bölgeleri göster / gizle (`ReferansSetleri.*`, 26.12.06.14).
- [x] Başlık satırı daralma hatası (2026-12-25): form daralınca özet alt alta kırılıyor, "Ayrıntılar" ve "Ölçümü Başlat" kayboluyordu. Yeni `HeaderFlowPanel`: düğmeler hep görünür, özet kısalır / gizlenir, seçiciler alt satıra iner. Sürüm 26.12.06.10.
- [x] "Ölçümü Başlat" başka formda (2026-12-24): örnek `samples/DisTxRxOlayAyriForm` (`MeasurementService`, `KumandaForm`), rehber §9.10. Kütüphane değişmedi.
- [ ] Karar: kontrole public `RequestMeasurement()` eklensin mi? (Başka formdan başlatırken hazır olma / uyarı sorusu kontrolün kendisinde kalır; şimdilik `MeasurementService` yapıyor.)
- [x] Gönder / al dışarıda (2026-12-23): `RvsMeasurementFlow.Run(ctx, tx[], rx[], …)` ve `Run(ctx, TxRxData)`; `TxRxData` (EventArgs, `WaitForAsync`); TX denetimi (`TxCheck` Strict / Warn / Off); örnek `samples/DisTxRxOlay`; rehber §9 (eski 9–11 → 10–12).
- [ ] Dış dizilerle ölçüm gerçek dış sistemle denenecek (olay iş parçacığı, zaman aşımı, TX denetimi toleransı)
- [x] TX DAQ AO, RX sayısal sensör (2026-12-22): kontrolde `DigitalRxSensor`, RX kaynakları ve DAQ arayüzleri kütüphanede (Measurement.Core `Acquisition`: `IDaqTx`, `IDaqAi`, `IMeasurementDaq`, `IRxSource`, `ExternalRxSource`, `DaqRxSource`, `TxRxAcquisition`), akış ReferenceCalibrationRvs'te (`RvsMeasurementFlow`; Bölüm 4 örneği de buna bağlandı), örnek `samples/DaqTxSayisalRx`, rehber §8 (TVR / RVS bilinen projektör / RVS yerine koyma). `RxPulseLocator` ilk pulse yanlış alarmı düzeltildi (`FirstPulseBelowPeakDb`). Sayısal sensörde frekansa bağlı RX eğrisi (`RvsFlowOptions.ConfigureSetup`) artık koşu kaydına da yazılıyor.
- [ ] Sayısal sensörlü akış gerçek sensörle denenecek (Ethernet / FTDI sürücüsüyle; `InputGainDb` ve volt dönüşümü bilinen bir sinyalle doğrulanmalı)
- [ ] Sayısal sensörde frekansa bağlı iç kazanç: şimdilik `RvsFlowOptions.ConfigureSetup` ile koddan verilir; kontrolde bir "sensör kazanç dosyası" seçimi gerekli mi?

- [ ] R0-2 ayrıntılı inceleme ([R0-Envanter.md §5](R0-Envanter.md#5-r0-2de-yapılacak-ayrıntılı-inceleme))
- [ ] `C:\Repos\ReferenceKalibrasyonluRvsNet48UserControlDesign\ReferenceCalibrationRvsUserControl-Plan.md` dosyası, `C:\Repos` salt-okunur kuralından önce yazıldı. Güncel plan bu repodadır, eski dosya kullanıcı tarafından silinebilir.

- [ ] W4: PSG "TX Source" değişiminde olay yayınlanıyor mu? Yayınlanmıyorsa hazır olma bir sonraki değişiklikte güncellenir ([W4 §Bilinen sınırlar](W4-Reference-Calibration-RVS.md#bilinen-sınırlar))
- [ ] W4: PA/Filtre kazanç dosyalarının bant kapsamı (ölçüm motorunda davranış) — W6

- [ ] Dağıtım: NuGet besleme yeri (ağ paylaşımı / Azure Artifacts / GitHub Packages) — [Dagitim-NuGet.md](Dagitim-NuGet.md)
- [ ] Dağıtım: `DefaultRootFolder` varsayılanı (`C:\Repos\KalibrasyonDosyalari`) başka bilgisayarlarda yok — boş mu bırakılsın, kurum ortak klasörü mü olsun?

- [ ] Gözlem: "Signal Editör'de daha önceden üretilen bir Sweep Segment varsa ve pulse segmentler pulse editörde yer alıyorsa;??" — sweep satırları artık kaydediliyor ve geri yükleniyor (W4 §Tasarım sonrası gözlemler). Kastedilen başka bir davranışsa netleştirilecek.

- [x] PSG WinForms editörleri bu repoya alındı (C seçeneği, 2026-12-05) — [PSG-Fork.md](PSG-Fork.md). Sweep kaydet/yükle, Hepsini Kaldır ve düğme göster/gizle artık fork'ta public API; C:\Repos için PSG önerileri kapandı.

- [x] Sayısal sensör ile RVS/TVR: `Measurement.Core` + `RxCapture` sözleşmesi — [Sayisal-Sensor-Sozlesmesi.md](Sayisal-Sensor-Sozlesmesi.md) (benzetimle doğrulandı)
- [x] Havuz / Konum sekmesi + `GetContext().ToMeasurementSetup()` köprüsü (3. madde) — [Havuz-Konum.md](Havuz-Konum.md)
- [x] RVS / TVR seçimi + `ReferenceCalibrationMeasurementControl` adı (4. madde) — [Olcum-Turu-RVS-TVR.md](Olcum-Turu-RVS-TVR.md)
- [x] `GetContext()` TX paketini dondurur (`TxPackage`, `DaqPlan`); `DAQ_LIMIT` / `PA_LIMIT`; `RxMeasurement`; rehber [Kendi-DAQ-Surucunuzle-RVS-TVR.md](Kendi-DAQ-Surucunuzle-RVS-TVR.md)
- [x] Reçeteli analiz (W5.1): Analiz seçicisi, hazır olma kalemleri, `ToMeasurementSetup` reçeteyi taşır, simülasyonla doğrulandı — [Receteli-Analiz.md](Receteli-Analiz.md)
- [x] Koşu kaydı C:\Repos biçiminde (Kayıtlar / Offline Analysis / yeniden analiz / yerine koyma okuyucusu ile doğrulandı) — [Kosu-Kaydi.md](Kosu-Kaydi.md)
- [x] Yerine koyma oturumu: referans → test, `ComparisonSubstitutionMethod`, kalibrasyon dosyası, Yerine Koyma sekmesi (2. adım) — [Kendi-DAQ rehberi §7, Ek A](Kendi-DAQ-Surucunuzle-RVS-TVR.md)
- [ ] Yerine koyma: gerçek havuzda referans (D140H) + test hidrofonu denemesi (kullanıcı)
- [ ] Yerine koyma: hidrofon başına hazır yükleme ayarı (C_h, kablo) saklama — şimdilik oturumda rol başına tek ayar
- [ ] Yerine koyma: sonuç grafiği (M_test(f) ve M_ref(f)) — şimdilik tablo
- [ ] `DigitalMeasurementResult.Points[i].ValueDb` yerine koymada birim projektörle hesaplanıyor; ileride L'ye çevrilmiş bir alan eklenebilir
- [x] Kendi-DAQ rehberi sıfırdan: kütüphaneler, TVR / RVS bilinen projektör / yerine koyma, kopyala-yapıştır örnek (`samples\OwnDaqIntegration`), Yerine-Koyma.md ile birleştirildi
- [x] Düzeltme: PSG `TaperPercent` ORANDIR (0–1) — reçete uygunluk kontrolü ×1/100 alıyordu; koşu yazıcısının plan yolu ×100 yazıyordu
- [ ] OwnDaqIntegration örneğinin Windows'ta çalıştırılması (SimulatedDaq ile) ve gerçek DAQ adaptörüyle denenmesi (kullanıcı / ekip)
- [ ] NuGet paketinin 26.12.06.3 ile yeniden üretilmesi (yerine koyma ve rehber API'leri bu sürümde)
- [ ] Gerçek bir koşuyu Offline Analysis'te açarak doğrulama (kullanıcı)
- [ ] Reçete: ManualTime penceresi (başlangıç + süre) > PW denetimi (C:\Repos RecipeSuitability'de de yok)
- [x] W5.2–5.4: Test Ayarları sekmesi / `TestSettingsControl` — ürün şablonu (`*.mproduct`), Ölçüm Bilgileri, cihazlar (kalibrasyondan + elle), frekansa bağlı geçti/kaldı kriteri (`*.mcriteria`), `test-result.json`, manifest `Test` bloğu — [Test-Ayarlari.md](Test-Ayarlari.md)
- [x] Düzeltme: aynı saniyede kaydedilen iki koşu aynı klasöre yazılıyordu (yerine koymada referans koşusu ezilebiliyordu) — artık `_2`, `_3` eklenir
- [ ] Test Ayarları: PDF / XLSX rapor (Uretim-Ekranlari.md §4) — sonraki adım
- [ ] Test Ayarları: Test Kayıtları tablosu (Uretim-Ekranlari.md §3) — şimdilik "Son Değerlendirme" tablosu
- [ ] Test Ayarları: kriter düzenleyici ekranı (şimdilik metin düzenleyici + Şablon oluştur…)
- [ ] Test Ayarları: ortak ürün / kriter klasörü (ağ paylaşımı) kararı — `ProductFolder`, `CriteriaFolder`
- [x] NuGet paketinin 26.12.06.4 ile yeniden üretilmesi (Test Ayarları)
- [x] Kart tasarımı 1: `UiTheme`, `CardPanel` (çerçeve rengi / çizgi türü / kalınlık / köşe / gölge), `StatusBadge`, özet şeridi (Tiles / Compact / StatusBar, göster/gizle, sağ tık menüsü, başka formda kullanım), Test Ayarları kartlı — [Kart-Tasarim.md](Kart-Tasarim.md)
- [x] Kart tasarımı 1 düzeltmeleri: yüksek DPI'da kesilen alt kontroller, saydam zeminde siyah şerit, şeridi yeniden gösterememe, görünmeyen Son Değerlendirme; Ölçüm Bilgileri etiketleri kutunun solunda, kısa alanlar
- [ ] Kart tasarımı 2: Kalibrasyon Arama/Gözlem sekmesi
- [x] Yerine koyma yönteminin IEC 60565-1:2020'ye göre doğrulaması, örnek hesap ve literatür — [Yerine-Koyma-IEC-60565-1.md](Yerine-Koyma-IEC-60565-1.md)
- [ ] Yerine koyma / IEC 60565-1 9.3.7: en az 4 bağımsız (sök-tak) tekrarın ortalaması ve s'si; Tür A bileşeni olarak bütçeye
- [ ] Yerine koyma / 9.3.8: ikinci referans hidrofonla tekrar ve iki referansın karşılaştırılması
- [ ] Yerine koyma / 9.3.5: projektör akımının izlenmesi (akım probu ya da seri direnç); en azından V_sürüş farkı için uyarı
- [ ] Yerine koyma / 9.3.8 Not 1: harmonik distorsiyon denetimi (2. ve 3. harmonik temel frekansın 10 dB altında)
- [ ] Yerine koyma / Ek C: karmaşık empedanslı yükleme düzeltmesi (C.1, C.4, C.5) — rezonansa yakın frekanslar için
- [ ] Yerine koyma / 5.3: uzak alan denetimi (formül 9 ve 10) hazır olma listesine
- [ ] Kart tasarımı 3: Signal Editor çevresi, Havuz / Konum, RVS Tx Vp Hesaplaması
- [ ] Kart tasarımı 4: Yerine Koyma paneli ve sonuç penceresi
- [ ] Kart tasarımı 5: başlık satırı (ölçüm seçiciler, Ölçümü Başlat), hazır olma listesi, sekme başlıkları (özel çizim)
- [ ] PA çıkışının monitör kanalıyla ölçülmesi (AO/AI senkron, C:\Repos DaqSweepRunner yolu) — W6
- [ ] TVR için yerine koyma (referans projektör ile karşılaştırma) yöntemi yok — C:\Repos'ta da yok; gerekirse eklenir
- [ ] Ad temizliği: proje/ad alanı (`…WinForms.ReferenceCalibrationRvs`) ve `Rvs*` mantık türleri (`RvsCalibrationContext`, `RvsReadinessEvaluator`…) uyumluluk için eski adlarıyla duruyor; büyük sürüm geçişinde yeniden adlandırılabilir
- [ ] Havuz / Konum: C:\Repos EFZ "Konum haritası" (EfzReceiverMap — RX'in yankısız bölge haritası) henüz taşınmadı
- [ ] Havuz / Konum: robot (NEOS) konumundan TX/RX'in otomatik okunması — W8 (yönlülük) ile birlikte
- [ ] Havuz / Konum: tek StateKey altında tek geometri saklanır; birden çok havuz/düzen profili gerekirse (ör. "Havuz A – 1 m", "Havuz A – 2 m") seçici eklenebilir
- [ ] Sayısal sensör: gerçek cihaz verisiyle ilk deneme (bir RxCapture örneği + aynı anda DAQ ile alınmış analog karşılaştırma idealdir)

## C:\Repos tarafı için öneriler (kullanıcının kararı; biz C:\Repos'a dokunmayız)
- [ ] Workbench RVS Tx Vp grafiği boş görünüyor (W2 ekran görüntüsü) — sonuç olayının görünüm bağlanmadan önce yayınlanması olası neden
- [ ] Kalibrasyon Arama: "RX Referans Hidrofon" / "RVS Karşılaştırma Referansı" karışıklığı (2026-12-27). (1) RVS Tx Vp (Calculated Tx) hesabı her ölçümde RX Referans Hidrofon'u ister; karşılaştırma yönteminde bu boşsa RVS Karşılaştırma Referansı'ndaki dosyayı kullansın ve kalibrasyon kartında kaynağını yazsın (aynı dosyayı iki kez seçme zorunluluğu kalksın). (2) Her rol sekmesinde "bu ölçümde ne için kullanılıyor" şeridi (sonuca girer / yalnız Calculated Tx Vp / kullanılmaz) ve başlık ipucu.
- [x] Seri koşu klasörleri (2026-12-28): `<seri başlangıcı>_DAQ-RVS_RS-K1` … / `_DIG-RVS_HUT-K1` …; yeniden ölçüm `_RS-K3_2`. Önceden her konum kendi saniyesini alıyordu, "_2/_3" yalnız aynı saniyeye düşenlere ekleniyordu. 26.12.06.15.
- [x] HUT sonuçlarını başka forma göndermek / sonradan okumak (2026-12-28): kontrol olayları `HutPositionMeasured`, `HutSeriesCompleted`, `ReferencePositionMeasured`, `ReferenceSetCompleted` (UI iş parçacığında); seri olayları `PositionMeasured` / `Completed`; `HutSeriesResult.Load` / `List`, `control.ListHutSeries()`. Örnek: `SonucGrafikForm`. Rehber 10.8. 26.12.06.16.
- [x] Klasörler ve düzeltmeler (2026-12-29, 26.12.06.17): `ReferenceSetsFolder`, `HutSeriesFolder` (boş = RunRoot altı), ekrandan seçim (Referans Setleri ▸ Klasörler, StateKey'e göre kalıcı, `ResetFolders`), `EffectiveFolders`; `runFoldersBase` ile birlikte taşınan klasörler çözülür. Set kimliğinde ve cihaz metninde seri no tekrarı giderildi (ör. RS_D140H-SN50412-SN50412_… → RS_D140H-SN50412_…; eski setlerin klasör adı değişmez). Referans Setleri listesinde konumlar d ile ("K1 1.000 m, …").
- [x] Sekmelere görünen ad, simge ve durum noktası (2026-12-29, 26.12.06.18): `Sekmeler.*Title`, `CalibrationBrowser.<Rol>.Title`, `ReferansSetleri.Title`, `PoolGeometry.*TabTitle`; `TabDecorator` (WinForms.Common, ImageList, owner-draw yok); `TabStatusMap` (hazır olma raporu → nokta + ipucu). 26.12.06.19: durum değişince sekmelerin aynı simgeyi göstermesi düzeltildi (ImageList her değişimde baştan doldurulur), simgeler kart simgeleri gibi (yuvarlak zemin, vurgu rengi, 20 px). RX Referans Hidrofon / RVS Karşılaştırma Referansı karışıklığının (2) maddesi kısmen: ipucu "sonuca girer / yalnız Calculated Tx Vp / kullanılmaz" der; ayrı şerit henüz yok.
- [x] Güncelleme talepleri 1–3 (2026-12-30, 26.12.06.20): grafiklerde frekans ekseni varsayılan doğrusal, `FrequencyAxis` (rol sekmeleri ve Referans Setleri; kullanıcı seçimi kalıcı); Klasörler bölümünde satır satır göster/gizle; `PoolName` (sete ve HUT serisine yazılır, listede ilk sütun, `RS_POOL` / `RS_POOL_UNKNOWN`).
- [x] Güncelleme talebi 7 (2026-12-30, 26.12.06.21): `CalibrationBrowser.SelectFile` / `SetConstantGain` / `GetSelectedFileName`; HUT serisinde Geçti / Kaldı (konum: `Overall`, `Evaluation`, test-result.json; seri: `Overall` = `Combine`, `MeanOverall`; kriter `HutSeriesStart.Test` ya da Test Ayarları); örnek `samples/ReferansSetiKodla`; Referans-Seti-Senaryosu §16.
- [ ] UI'sız servislerin (DaqSweepRunner, MeasurementCalibrationContext, …) Avalonia'sız bir kütüphaneye taşınması (W0b §4)
