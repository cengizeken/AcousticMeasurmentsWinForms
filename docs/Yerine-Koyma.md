# Yerine koyma: referans hidrofon ile karşılaştırmalı RVS

Bu yöntem IEC 60565-1'deki karşılaştırma, yerine koyma yöntemidir. Test hidrofonu, kalibre bir referans hidrofonla aynı konumda ölçülür.
Projektör kalibrasyonu gerekmez.

| Adım | Ne yapılır | Sonuç |
|---|---|---|
| 1 · Referans | Kalibre referans hidrofon takılır, ölçülür, kaydedilir. | Koşu oturuma bağlanır, rol kendiliğinden **Test** olur. |
| 2 · Test | Referans çıkarılır. Test hidrofonu **aynı yere ve yöne** takılır, aynı sinyal planıyla ölçülür, kaydedilir. | Koşu oturuma eklenir. Başka hidrofonlar da sırayla ölçülebilir. |
| 3 · Sonuç | Referans + test koşusu C:\Repos `ComparisonSubstitutionMethod` (`comparison-substitution@1`) ile hesaplanır. | M_test(f) ve belirsizlik çıkar. Sonuç **kalibrasyon dosyası** olarak kaydedilir. |

```
L      = 20·log10(U_uç / V_sürüş) + ΔL_yük       her frekansta pulse'ların medyanı
U_uç   = U_ölçülen / G_zincir                    her koşu kendi kazancıyla (Filtre/Ön Amfi ya da sensör giriş kazancı)
ΔL_yük = 20·log10((C_h + C_kablo + C_giriş) / C_h)  yalnız pasif hidrofonda
M_test = M_ref + (L_test − L_ref)
```

V_sürüş'e oranlandığı için PA ya da sürüş genliği iki koşuda farklı olabilir; etkisi sadeleşir. Projektörün S(f) eğrisi, mesafe ve
emilim aynı konumda iki koşuda da aynı olduğundan sonuçtan düşer.

## Ekranda

1. **Yöntem:** "Referans hidrofon ile karşılaştırma (yerine koyma)" seçilince **Yerine Koyma** sekmesi açılır ve başlıkta **Adım** görünür.
2. **Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı:** referans hidrofonun dosyasını (ör. D140H) seçin. Bu dosya Adım 1 için zorunludur, M_ref buradan okunur.
3. **Yerine Koyma sekmesi**

   | Bölge | İçerik |
   |---|---|
   | Oturum | Kimlik (`KARS-…`), adım başlığı, yönerge, son koşudan sonraki "sıradaki adım" mesajı. **Yeni oturum**, **Referans koşusu seç…** ve **Test koşusu ekle…** düğmeleri; son ikisi daha önce kaydedilmiş koşularla sonradan eşleştirme içindir. |
   | Referans hidrofon / Test hidrofonu | Etiket ve elektriksel tür. Pasif hidrofonda C_h (nF), ek kablo (m × pF/m) ve giriş kapasitansı (pF) girilir; düzeltme dB olarak yanında görünür. Dahili preamp'lı hidrofonda düzeltme yoktur. |
   | Oturumun koşuları | Referans ve test koşuları listelenir. **Sonucu hesapla / dışa aktar…** sonuç penceresini açar. |

4. **Sonuç penceresi**
   - Tablo: frekans başına M_ref, L_ref, L_test, ΔL, M_test, U, pulse sayıları ve HATALI gerekçeleri.
   - Belirsizlik girdileri: referans sertifikasının U değeri, konumlandırma, zincir kazancı ve ortam.
   - Kalibrasyon dosyası alanları: kısa ad, MS-PE parça no, seri no, tarih, geçerlilik süresi.
   - **Kalibrasyon dosyası olarak kaydet…** dosyayı C:\Repos ad kuralıyla (`D70_MS-PE-70001_SN777_CalDate…_DueDate….json`) varsayılan olarak hidrofon kalibrasyon klasörüne yazar. Ardından Kalibrasyon Arama yeniden taranır.

## Hazır olma listesi (kaynak: "Yerine koyma")

| Kod | Seviye | Ne zaman |
|---|---|---|
| `SUB_SESSION` | bilgi | Oturum, adım, test koşusu sayısı |
| `SUB_GATE` | **eksik** | Referans adımında referans hidrofon kalibrasyonu yok · testte etiket boş · pasifte C_h yok |
| `SUB_LOADING` | bilgi | Elektriksel yükleme özeti |
| `SUB_REF_EXISTS` | bilgi | Referans adımında, oturumda zaten referans koşusu var (yeniden ölçülürse yenisi kullanılır) |
| `SUB_REF_RUN` | bilgi | Test adımında oturumun referans koşusu (etiket, OK sayısı, frekans sayısı) |
| `SUB_REF_CAL_CHANGED` | uyarı | Referans koşusu başka bir referans dosyasıyla ölçülmüş |
| `SUB_POSITION` | uyarı | **Konum farkı**: Havuz / Konum mesafesi referanstakinden 10 mm'den fazla farklı. Sonuçta bu, tüm noktaları HATALI yapar. |
| `SUB_WARN` | uyarı | Referans bandı dışında frekans, referans koşusunda olmayan frekans, referans koşusu yok |
| `SUB_RX_GAIN_DIFF` | bilgi | Filtre / Ön Amfi kazancı referans koşusundakinden farklı. Sonuç değişmez, ama iki kazancın doğruluğu sonuca girer. |
| `SUB_PA_GAIN_DIFF` | bilgi | PA kazancı farklı (V_sürüş oranıyla sadeleşir) |

Bunların yanında C:\Repos `CalibrationReadiness.ApplyComparison` kalemleri de listelenir: referans adımında referans hidrofon
zorunludur, projektör zorunlu değildir.

## Kod ile (kendi DAQ / sayısal sensör yolunuz)

```csharp
// Adım 1 ve 2 aynı kodla yapılır: rol oturumdan gelir.
var ctx    = control.GetContext();                 // ctx.IsSubstitution, ctx.Comparison (rol, oturum, etiket, yükleme)
var setup  = ctx.ToMeasurementSetup(digitalRx: false); // projektör yüklü değilse birim projektör (S = 1) — V_hyd, V_sürüş etkilenmez
var result = RxMeasurement.Analyze(setup, capture);
var run    = ctx.SaveRun(setup, result, capture, RunAcquisition.Daq);
Console.WriteLine(run.SubstitutionMessage);        // "✓ Referans ölçümü kaydedildi. ŞİMDİ: …"

// Satırlarda: LevelDb = L (dB), testte PreviewSensitivityDb = M_test ön izlemesi.
// result.Points[i].ValueDb yerine koymada RVS DEĞİLDİR (birim projektörle hesaplanır).

// Sonuç ve kalibrasyon dosyası
var sr   = control.GetContext().ComputeSubstitution();   // son test koşusu; SubstitutionCalculator.Compute(...) ile de
foreach (var p in sr.Points)
    Console.WriteLine($"{p.FrequencyHz,8:F0} Hz  {(p.IsValid ? $"{p.SensitivityDb:F2} dB" : "HATALI: " + string.Join("; ", p.Reasons))}");
var info = SubstitutionExport.CreateInfo(sr);       // tarih, su sıcaklığı, mesafe, referans dosyası, etiketten kısa ad / SN
info.PartNumber = "70001";
var file = SubstitutionExport.Write(sr, info, SubstitutionExport.DefaultFolder(control.CalibrationRootFolder));
```

Kontrol olmadan da kullanılabilir:

| Tür | Ne yapar |
|---|---|
| `SubstitutionSession.Load(anahtar)` ya da `new SubstitutionSession()` | Oturum. Bellekte ya da `%AppData%\AcousticMeasurements\RvsComparison-WF-<anahtar>.json` |
| `session.Snapshot(cal)` | `MeasurementRunRequest.Comparison` için anlık görüntü |
| `session.OnRunSaved(snapshot, run)` | Koşuyu oturuma bağlar, rolü günceller |
| `session.Check(cal, frekanslar, mesafe, rxKazanç, paKazanç)` | Yukarıdaki hazır olma kalemleri |
| `SubstitutionCalculator.Compute(refKlasör, testKlasör, refHidrofon, refDosyaAdı)` | İki kayıtlı koşudan doğrudan sonuç. Eski TVR ya da bilinen-projektör RVS koşuları da referans olabilir. |
| `SubstitutionExport.Write / WriteTo / ToJson` | C:\Repos `HydrophoneCalibrationExporter` ile kalibrasyon dosyası |

## C:\Repos ile uyum

- Oturum durumu C:\Repos'un `RvsComparisonWorkflow` nesnesidir. Manifest'e yazılan `RvsComparison` bloğu `RvsComparisonSupport.ManifestBlock`'tan gelir. M_test ön izlemesi `RvsComparisonPreview` ile hesaplanır.
- Hesap C:\Repos'un kendi çekirdeğiyle yapılır: `RvsRunObservationReader` → `ComparisonSubstitutionMethod`. Kopya değildir. C:\Repos'ta bu hesabın "RVS Karşılaştırma" sayfası (I-4) henüz yok; aynı çekirdeği kullanacak.
- Kalibrasyon dosyasını C:\Repos'un `HydrophoneCalibrationExporter`'ı yazar. Dosya C:\Repos `TabulatedHydrophoneSensitivity` ile geri okunur, adı Calibration Library ayrıştırıcısıyla doğrulanır.
- Koşu klasörleri Workbench "Kayıtlar" ve Offline Analysis'te açılır. Offline Analysis yerine koyma koşusunu bilinen-projektör RVS gibi analiz eder; karşılaştırma hesabını yapmaz.
- **Yan düzeltme:** manifest "Calibration" bloğu artık gerçekte kullanılan RX zincirini yazar. Sayısal sensörde "Sayısal sensör giriş kazancı X dB" görünür; önceden yanlışlıkla "Sabit 20 dB (varsayılan)" yazıyordu. Segmentlerdeki kazanç değerleri zaten doğruydu.

## Doğrulama (benzetim, C:\Repos okuyucularıyla)

Kurulum: 3 × 3 × 3 m havuz, 1 m mesafe, 6 frekans (5–20 kHz). Projektör S(f) analiz tarafından bilinmiyor. Referans: gerçek
`D140H_MS-PE-61347_SN50412_CalDate20250918…json`. Test hidrofonu: M(f) = −203 + 2·cos(f/5 kHz) dB, **pasif** (5 nF + 10 m × 100 pF/m + 100 pF → +1,727 dB).
Test koşusu referanstan farklı **sensör kazancı** (20 dB / 0 dB), farklı **PA** (37 / 40 dB) ve farklı **genlikle** (0,8 / 0,5 Vp) ölçüldü.

| Kontrol | Sonuç |
|---|---|
| Referans kaydı → rol Test | geçti |
| Kazanç farkı kalemleri (RX, PA) | geçti |
| M_test ön izlemesi (satır) | gerçeğe < 0,1 dB |
| Sonuç (`ComparisonSubstitutionMethod`) | 6/6 geçerli, gerçeğe **0,0000 dB** |
| Yükleme düzeltmesi çekirdeğe ulaştı | +1,727 dB |
| Kalibrasyon dosyası → C:\Repos `TabulatedHydrophoneSensitivity` | geri okuma farkı 0,0004 dB (yazım hassasiyeti 0,001 dB) |
| Dosya adı → Calibration Library ayrıştırıcısı | `D70` / MS-PE 70001 / SN 777 / +24 ay |
| İkinci test hidrofonu (−190 dB), oturum diskten yeniden yüklendi | 2 test koşusu, sonuç −190,000 dB |
| Konum 20 mm farklı | hazırlıkta `SUB_POSITION` uyarısı, sonuçta tüm noktalar HATALI |
| Referans hidrofon yok / test etiketi boş | `SUB_GATE` eksik |
| Kayıtlı klasörlerden sonradan eşleştirme | aynı sonuç |
| Offline Analysis manifest doğrulaması (referans + test) | VALID |

## Sınırlar

- Benzetimde her frekansta tek pulse var. Gerçek ölçümde aynı frekansı birkaç kez tekrarlamak tekrarlanabilirlik belirsizliğini (Tip A) verir.
- TVR için yerine koyma (referans projektörle karşılaştırma) yok; C:\Repos'ta da yok.
- Eşzamanlı karşılaştırma (iki RX kanalı aynı anda, C:\Repos I-5) yok.
- Konum denetimi Havuz / Konum mesafesiyle yapılır. Hidrofonun gerçek yerini doğrulamaz, teknisyen aynı yere takmalıdır.
