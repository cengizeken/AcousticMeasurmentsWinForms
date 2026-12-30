# Referans Seti ile çok konumlu yerine koyma (Y1 senaryosu)

Durum: **PR 1–4 tamam** (model ve denetimler, seri API'si, Kalibrasyon Arama ▸ Referans Setleri, örnek ve rehber) · 2026-12-26
Soru-cevap kaynağı: `docs/Referans-Hidrofon-ile-karsilastirma-yontemi-senaryo-sorulari.md` (Cengiz)
Yöntem arka planı: [Yerine-Koyma-IEC-60565-1.md](Yerine-Koyma-IEC-60565-1.md)

---

## 1. Amaç

Referans hidrofonla karşılaştırma (yerine koyma) yöntemiyle, **n farklı TX–RX mesafesinde** RVS ölçmek. Hedef, her konumda
referans hidrofonu ve HUT'u (hydrophone under test) tek tek suya daldırıp çıkarmamak. Bunun yerine:

1. Referans hidrofon bir kez daldırılır, Y1 onu n konumda gezdirir → **Referans Seti** (RS) kaydedilir.
2. Sonra (aynı gün ya da **1 yıl içinde**) HUT daldırılır ve aynı konumlarda gezdirilir. Kaydedilmiş RS ile **her konum için
   ayrı** bir M_test(f) hesaplanır.

Aynı RS ile farklı günlerde birden fazla HUT ve aynı HUT'un tekrarları ölçülebilir.

## 2. Roller

| | Y1 (.NET 10 WinForms; kontrolü kendi formunda barındırır) | Kütüphane (`ReferenceCalibrationMeasurementControl`) |
|---|---|---|
| Başlatma | "Start Reference Calibration", "Start HUT Measurement" butonları | — |
| Konumlandırma | Robot kolu; konum kimliği, koordinatlar, **d** | — |
| TX | DAQ AO ile gönderir (dalgayı kütüphaneden alır) | TX dalgası (Signal Editor, RVS Tx Vp), PA denetimi |
| RX | Referans: **DAQ AI**. HUT: **FTDI** (sayısal hidrofon). | — |
| Hesap | — | L, M_test,k, TVR_k, denetimler, eşleştirme |
| Kayıt, gösterim | Sonucu kendi ekranında gösterir | Koşu klasörleri, Referans Seti, Kalibrasyon Arama'da gösterim, sonuç dosyaları |

İkisi aynı süreçte çalışır; haberleşme metot çağrılarıyla yapılır (§7), ayrı bir protokol yoktur.

## 3. Kavramlar

| Kavram | Tanım |
|---|---|
| **Konum (k)** | Y1'in verdiği kimlik (ör. `K3`), d (m) ve isteğe bağlı koordinatlar. Projektör ve hidrofon havuzun ortasında; konumlar arasında yalnız d değişir. **d'nin kaynağı Y1'dir.** Havuz / Konum sekmesi yalnız yankısız süre (EFZ) denetimi için kullanılır. |
| **Referans Ölçümü (RO)** | Referans hidrofonun bir konumdaki koşusu (C:\Repos biçiminde koşu klasörü, `…_DAQ-RVS`). |
| **Referans Seti (RS)** | Aynı referans hidrofon, projektör, sinyal planı ve zincirle alınmış n RO'dan oluşan küme. Kimliği: referans hidrofon (model, SN, kalibrasyon dosyası) · projektör (ad, SN) · sinyal planı · PA / Filtre kalibrasyonları · konum listesi · tarih · su sıcaklığı. **Gerçek kalibrasyon dosyalarından ayrı bir türdür.** |
| **HUT Serisi** | Bir RS'e bağlı, tek bir HUT'un bir ya da daha çok konumda ölçümü. Her konum kendi RO'su ile eşleşir. Etiket: HUT adı, SN, tarih, tekrar no. |

Farklı frekanslarla ya da farklı mesafelerle alınmış referans ölçümleri **farklı Referans Setleri** olur; ayırt edilebilirliği
setin kimliği sağlar.

## 4. Akış

### 4.1 Referans Seti oluşturma (Y1: "Start Reference Calibration")

```mermaid
sequenceDiagram
    participant Y as Y1
    participant L as Kütüphane
    Y->>L: BeginReferenceSet(etiket, projektör)
    Note over L: ayarlar dondurulur, kontrol kilitlenir, zincir = DAQ AI
    L-->>Y: TX dalgası (örnekler, fs)
    loop her konum k
        Y->>Y: robot → k
        Y->>Y: DAQ AO TX, DAQ AI RX
        Y->>L: AddPosition(k, d, TxRxData)
        L-->>Y: PositionResult (L_ref, TVR_k, geçerli mi)
    end
    Y->>L: Complete()
    Note over L: tüm konumlar tam geçerli → RS kaydedilir; değilse tamamlanmaz
```

- Bir konumda **herhangi bir frekans** geçersizse set **tamamlanamaz**. Y1 o konumu yeniden ölçer (`AddPosition` aynı konum için
  yeniden çağrılınca yeni ölçüm eskisinin yerine geçer). Böylece kaydedilen her RS eksiksizdir.
- Seri yarıda kesilirse RS kaydedilmez.

### 4.2 HUT serisi (Y1: "Start HUT Measurement")

```mermaid
sequenceDiagram
    participant Y as Y1
    participant L as Kütüphane
    Note over L: Kalibrasyon Arama'da RS seçilir (seçilmezse son tamamlanan RS)
    Y->>L: BeginHutSeries(RS, HUT etiketi, HUT kazanç ayarı)
    Note over L: set denetimleri (§6) · zincir = sayısal (FTDI)
    L-->>Y: TX dalgası (RS ile aynı plan)
    loop seçilen konumlar (sıra serbest: kn → k0 da olur)
        Y->>Y: robot → k · DAQ AO TX · FTDI RX
        Y->>L: AddPosition(k, d, TxRxData)
        Note over L: RO(k) ile eşleştir · d toleransı · M_test,k
        L-->>Y: PositionResult (frekans, M_test,k, geçerli mi)
    end
    Y->>L: Complete()
    L-->>Y: HutSeriesResult (konum başına M_test, dosyalar, özet)
```

- HUT, setteki konumların **bir kısmında** ölçülebilir. Sette olmayan bir konum hata verir.
- Seri yarıda kesilirse ölçülen konumlar kaydedilir, seri "eksik" olarak işaretlenir.
- **Doğrulama ölçümü yoktur** (karar: gerek yok). Gerektiğinde referans seti yeniden ölçülür; daldırıldıktan sonra 4–5 konum
  kısa sürer.

## 5. Hesap

Her koşuda L = 20·lg(U_hidrofon / V_sürüş). Burada U_hidrofon, o koşunun kendi RX kazancıyla düzeltilmiş hidrofon çıkışıdır.

| Koşu | RX zinciri | RX kazancı |
|---|---|---|
| RO (referans) | DAQ AI | Filtre / Ön Amfi kalibrasyonu |
| HUT | FTDI, sayısal hidrofon; veriler **volt** olarak gelir | `RxInputGainDb` = HUT kazanç ayarı (ölçümlerde **0 dB**) |

```
M_test,k(f) = M_ref(f) + (L_HUT,k(f) − L_ref,k(f))          (d birbirini götürür)
TVR_k(f)    = L_ref,k(f) − M_ref(f) + 20·lg d_k               (yalnız gösterim ve denetim)
```

- **HUT sayısal hidrofon:** Sonuç, HUT'un iç elektroniği dahil duyarlılığıdır (V/µPa, kazanç ayarı 0 dB iken). Kazanç ayarı
  seriye yazılır; ayar 0 dB'den farklıysa sonuçta açıkça belirtilir.
- **Zincirler farklı:** RO DAQ AI ile, HUT FTDI ile ölçüldüğü için zincirler L farkında birbirini götürmez. Filtre / Ön Amfi
  kalibrasyonu sonuca doğrudan girer, belirsizlik bütçesine eklenir.
- **TVR_k tutarlılığı:** Uzak alanda ve yansıma yokken bütün konumlarda TVR_k aynı olmalı. RS tamamlanırken konumlar arası en
  büyük fark raporlanır. Bu bir kalite göstergesidir, engel değildir.

## 6. Denetimler

| Denetim | Ne zaman | Davranış |
|---|---|---|
| RS'de geçersiz frekans | RS `Complete` | **Engel**: set tamamlanmaz |
| RS yaşı > 1 yıl | HUT `Begin` | **Engel** |
| Projektör farklı | HUT `Begin` | **Engel** |
| Sinyal planı farklı (frekans, PW, PRI, Vp) | HUT `Begin` | **Engel**. HUT frekansları RS frekansları içinde olmalı. |
| Konum RS'te yok | HUT `AddPosition` | **Engel** (o konum için hata) |
| \|d_HUT − d_RO\| > 5 mm | HUT `AddPosition` | **Engel** (o konum için hata) |
| Gönderilen TX kontrolün dalgasıyla aynı değil | her `AddPosition` | **Engel** (mevcut TX denetimi, `TxCheck = Strict`) |
| Su sıcaklığı farkı > 2 °C | HUT `Begin` | Uyarı |
| PA kalibrasyonu RS'ten farklı | HUT `Begin` | Uyarı |
| Referans hidrofon kalibrasyon dosyası değişti | HUT `Begin` | Uyarı (mevcut) |
| HUT kazanç ayarı ≠ 0 dB | HUT `Begin` | Uyarı (sonuca yazılır) |

Eşikler (1 yıl, 5 mm, 2 °C) ayarlanabilir olacak; değerler başlangıç değeridir.

**Bilinen sınır:** Yazılım, aradaki sürede kurulumun değiştiğini (projektörün söküp takılması, robotun yeniden ayarlanması)
kendisi algılayamaz. HUT serisi başlarken "kurulum RS'ten bu yana değişmedi" onayı istenecek. Kurulum değiştiyse RS
Kalibrasyon Arama'dan "geçersiz" işaretlenir ve yeni bir set ölçülür.

## 7. API taslağı (adlar kesinleşmedi)

```csharp
// Y1: "Start Reference Calibration"
ReferenceSetSeries rs = control.BeginReferenceSet(new ReferenceSetStart
{
    Label = "D140H SN57771 · havuz-ortası",
    ProjectorName = "D11", ProjectorSerial = "50923",
    WaterTemperatureC = 18.4                  // null = Havuz / Konum sekmesindeki değer
});
foreach (var k in konumlar)
{
    robot.MoveTo(k);
    TxRxData data = y1.SendAndReceiveDaq(rs.TxSamples, rs.TxSampleRateHz);   // DAQ AO + DAQ AI
    PositionResult r = rs.AddPosition(k.Id, k.DistanceM, data);              // aynı konum tekrar → yerine geçer
    y1.Show(r);
}
ReferenceSet set = rs.Complete();             // eksik / geçersiz konum varsa hata, kaydedilmez

// Y1: "Start HUT Measurement"
HutSeries hut = control.BeginHutSeries(new HutSeriesStart
{
    ReferenceSet = null,                      // null = Kalibrasyon Arama'da seçili, yoksa son tamamlanan RS
    HutLabel = "D70 SN777", Repeat = 1,
    HutGainDb = 0,                            // HUT kazanç ayarı
    SetupUnchangedConfirmed = true            // §6 bilinen sınır
});
foreach (var k in seçilenKonumlar)            // sıra serbest
{
    robot.MoveTo(k);
    TxRxData data = y1.SendAndReceiveFtdi(hut.TxSamples, hut.TxSampleRateHz);  // DAQ AO + FTDI
    PositionResult r = hut.AddPosition(k.Id, k.DistanceM, data);              // M_test,k
    y1.Show(r);
}
HutSeriesResult sonuc = hut.Complete();
```

- `Begin…` çağrısı ayarları dondurur (`GetContext()`), kontrolü kilitler, RX zinciri türünü serinin türünden belirler
  (referans: DAQ AI, HUT: sayısal). Kontrolün `DigitalRxSensor` ayarı seri sürerken kullanılmaz.
- `AddPosition` her konumun sonucunu hemen döner; hesap `RvsMeasurementFlow`'un mevcut adımlarıyla yapılır.
- Bütün metotlar UI iş parçacığında çağrılır. `AddPosition` uzun sürerse `AddPositionAsync` de olacak.

## 8. Saklama ve gösterim

```
<RunRoot>\
  20270110_101500_DAQ-RVS_RS-K1\    ← RO K1 (normal koşu klasörü; Workbench / Offline Analysis açar)
  20270110_101500_DAQ-RVS_RS-K2\    ← RO K2 … (zaman damgası serinin başlangıcı; yeniden ölçüm …_RS-K2_2)
  ReferenceSets\
    RS_D140H-SN57771_D11-SN50923_20270110_101500\
      reference-set.json           ← kimlik, konumlar (k, d, koordinat, RO klasörü), L_ref, TVR_k, tutarlılık, durum
  20270201_093000_DIG-RVS_HUT-K1\   ← HUT K1 …
  HutSeries\
    HUT_D70-SN777_20270201_093000_r1\
      hut-series.json              ← RS bağlantısı, konum başına M_test, uyarılar, özet
      *.json                       ← konum başına hidrofon kalibrasyon dosyası (Calibration Library biçimi)
```

**Kalibrasyon Arama/Gözlem:**
- Yeni bir "Referans Setleri" grubu; gerçek kalibrasyon dosyalarıyla karışmaz.
- Setin bilgileri listelenir: tarih, referans hidrofon, projektör, konumlar, geçerlilik süresi, durum.
- Seçilince her konum için **L_ref** ve **TVR_k** eğrileri ile konumlar arası TVR tutarlılığı çizilir.
- "Bu seti HUT ölçümünde kullan" seçimi ve "geçersiz işaretle" eylemi buradan yapılır.

**Sonuç:** Her konum için ayrı M_test,k(f) dosyası, ayrıca bir özet. Özette konumlar arası ortalama ve saçılım yalnız bilgi
olarak yer alır.

## 9. Kabul ölçütleri (benzetimle)

1. Konumlar arası d farklı (ör. 1,0 / 1,5 / 2,0 / 2,5 m), referans −190 dB, HUT −185 dB: her konumda M_test,k = −185 ±0,05 dB.
2. RO DAQ AI ile (Filtre 20 dB), HUT FTDI ile (kazanç 0 dB) ölçülünce sonuç yine −185 dB.
3. HUT serisi RS'teki konumların yalnız bir kısmında ve ters sırada ölçülünce eşleştirme doğru.
4. Engeller (§6): her biri için doğru mesaj; engelde koşu, sonuç ya da set kaydedilmez.
5. RS'te bir konumda tek frekans geçersizse `Complete` hata verir; konum yeniden ölçülünce tamamlanır.
6. RS diske yazılıp uygulama yeniden açıldıktan sonra (1 yıl içi tarih) HUT serisi aynı sonucu verir.
7. Kalibrasyon Arama'da set ve eğriler görünür; gerçek kalibrasyon listesinde görünmez.

## 10. Geliştirme planı (PR'lar)

| PR | Kapsam |
|---|---|
| 1 ✓ | Measurement.Core: `ReferenceSet` modeli, `reference-set.json` okuma / yazma, eşleştirme ve denetimler (UI'sız, testli). Bkz. §11. |
| 2 ✓ | Seri API'si: `BeginReferenceSet` / `BeginHutSeries`, `AddPosition`, `Complete`; seri başına RX zinciri; konum başına M_test ve dosyalar. Bkz. §12. |
| 3 ✓ | Kalibrasyon Arama: "Referans Setleri" grubu, L_ref / TVR_k çizimi, seçim ve geçersiz işaretleme. Bkz. §14. |
| 4 ✓ | Örnek proje (`samples/ReferansSetiY1Benzetim`, §13) ve rehber bölümü ([Kendi-DAQ-Surucunuzle-RVS-TVR.md](Kendi-DAQ-Surucunuzle-RVS-TVR.md) bölüm 10) |

## 11. PR 1: yapılanlar (Measurement.Core, `AcousticMeasurements.Measurement.ReferenceSets`)

| Tip | Görevi |
|---|---|
| `ReferenceSet`, `ReferencePosition`, `ReferencePoint` | reference-set.json içeriği: kimlik, durum, geçerlilik, cihazlar, kalibrasyon parmak izleri, sinyal planı, su, konumlar (d, koordinat, RO koşu klasörü, frekans başına L_ref · M_ref · TVR_k), TVR tutarlılığı |
| `DeviceIdentity`, `CalibrationFingerprint`, `SignalPlanFingerprint` | Karşılaştırma: ad + SN (büyük / küçük harf yok sayılır); kalibrasyonda SHA-256 varsa SHA, yoksa etiket + yol |
| `ReferenceSetBuilder` | Konum konum kurma. `AddOrReplace` (aynı konum → yerine geçer), `Check`, `Complete` (engel varsa `ReferenceSetException`). TVR_k = L_ref − M_ref + 20·lg d; konumlar arası TVR farkı. |
| `ReferenceSetStore` | `<RunRoot>\ReferenceSets\<Id>\reference-set.json`. `Save` / `Load` / `List` / `Latest` / `Invalidate` / `Revalidate`. Koşu klasörleri RunRoot altındaysa göreli yazılır. Dosya önce geçici adla yazılıp sonra değiştirilir. |
| `ReferenceSetChecks` | `CheckHutSeries` (§6'daki engel ve uyarılar), `MatchPosition` (konum kimliği + d toleransı), `ComparePlans` (HUT frekansları set içinde; PW, PRI, Vp, fs aynı) |
| `ReferenceSetLimits` | Eşikler: d ±5 mm, su 2 °C, frekans 0,5 Hz, PW / PRI 1 µs, Vp 0,05 dB, süre bildirimi 30 gün |

Yerine koyma hesabı (M_test,k) bu PR'da yok. PR 2'de, eşleşen RO koşu klasörü ile HUT koşu klasörü mevcut
`SubstitutionCalculator`'a verilerek yapılacak; böylece RX kazancı, elektriksel yükleme ve belirsizlik bugünkü hesapla aynı kalır.

**Denetimler:** `dotnet run --project tests\ReferenceSetChecks` → 43 denetim, "TÜMÜ GEÇTİ".

## 12. PR 2: seri API'si (ReferenceCalibrationRvs, `Logic/RvsMeasurementSeries.cs`)

§7'deki taslak şu adlarla gerçekleşti:

```csharp
// Y1: "Start Reference Calibration"
ReferenceSetSeries rs = control.BeginReferenceSet(new ReferenceSetSeriesStart
{
    Label = "D140H SN57771 · havuz ortası",
    ProjectorName = "D11", ProjectorSerial = "50923",      // zorunlu (setin kimliği)
    ReferenceName = "D140H", ReferenceSerial = "57771",     // boş = referans kalibrasyon dosyasından
    WaterTemperatureC = null                                // null = Havuz / Konum sekmesi
});
rs.Log += (s, line) => y1.Log(line);
foreach (var k in konumlar)
{
    robot.MoveTo(k);
    TxRxData data = y1.SendAndReceiveDaq(rs.TxSamples, rs.TxSampleRateHz);       // DAQ AO + DAQ AI
    SeriesPositionResult r = rs.AddPosition(k.Id, k.DistanceM, data);           // L_ref, TVR_k; aynı konum → yerine geçer
    if (!r.IsValid) { /* Y1 bu konumu yeniden ölçer */ }
}
ReferenceSet set = rs.Complete();      // geçersiz konum varsa ReferenceSetException, seri sürer

// Y1: "Start HUT Measurement"
HutSeries hut = control.BeginHutSeries(new HutSeriesStart
{
    ReferenceSet = null,               // null = depodaki kullanılabilir en yeni set
    HutLabel = "D70 SN777", Repeat = 1, HutGainDb = 0, PartNumber = "70001",
    ProjectorName = "D11", ProjectorSerial = "50923",
    SetupUnchangedConfirmed = true
});                                    // engel varsa ReferenceSetException (hut.StartCheck'te uyarılar)
foreach (var k in seçilenKonumlar)
{
    robot.MoveTo(k);
    TxRxData data = y1.SendAndReceiveFtdi(hut.TxSamples, hut.TxSampleRateHz);   // DAQ AO + FTDI
    SeriesPositionResult r = hut.AddPosition(k.Id, k.DistanceM, data);          // M_test,k; sette yok / d farkı → ReferenceSetException
}
HutSeriesResult sonuc = hut.Complete();
```

**Davranış**
- **Kilit:** `Begin…` kontrolü kilitler (`Enabled = false`); `Complete`, `Cancel` ya da `Dispose` kilidi açar. Seri sürerken ikinci bir
  seri başlatılamaz. `control.IsSeriesActive` / `control.ActiveSeries` durumu verir.
- **Gerekenler:** Ölçüm RVS, Yöntem "Referans hidrofon ile karşılaştırma", referans hidrofon kalibrasyonu yüklü, TX dalgası hazır,
  hazır olma listesinde eksik / hata yok. Kontrolün yerine koyma **oturumuna ait** kalemler (Adım 1 / 2 durumu) seride yok sayılır.
- **RX zinciri:** referans serisinde DAQ AI (Filtre / Ön Amfi kalibrasyonu), HUT serisinde sayısal. Kontrolün `DigitalRxSensor`
  ayarı seri boyunca kullanılmaz.
- **HUT kazancı:** `HutSeriesStart.HutGainDb` her konumda RX kazancı olarak kullanılır; `TxRxData.RxInputGainDb` yok sayılır
  (farklıysa uyarı).
- **d:** Y1'in verdiği d analizde ve kayıtta kullanılır. Havuz / Konum sekmesi yalnız yankısız süre içindir.
- **Kontrolün oturumu:** seri koşuları kontrolün yerine koyma oturumuna bağlanmaz. Elektriksel yükleme ayarları Yerine Koyma
  sekmesinden alınır (referans için referans, HUT için test ayarı).
- **Koşu kayıtları:** RO `…_DAQ-RVS`, HUT `…_DIG-RVS`. Manifestte "Series" bloğu (seri kimliği, rol, konum, d) ve "RvsComparison"
  (seri kimliğiyle) yer alır. Workbench "Kayıtlar" ve Offline Analysis açar.
- **M_test:** `SubstitutionCalculator.Compute(RO klasörü, HUT klasörü, M_ref)`; RX kazancı, yükleme ve belirsizlik bugünkü hesapla
  aynı. L_ref de aynı hesaptan (RO kendisiyle) alınır.
- **Dosyalar:**
  - `<RunRoot>\ReferenceSets\RS_…\reference-set.json`
  - `<RunRoot>\HutSeries\HUT_<etiket>_<tarih>_r<tekrar>\hut-series.json` (özet; iptalde durum "Eksik")
  - `…\<konum>\<Calibration Library adı>.json` (konum başına M_test,k)
- **İş parçacığı:** `Begin…` UI iş parçacığında. `AddPosition` her iş parçacığından çağrılabilir; `AddPositionAsync` arka planda çalışır.

**Doğrulama (benzetim):** referans 4 konum (1,0 / 1,5 / 2,0 / 2,5 m), DAQ AI, Filtre 20 dB → L_ref = −100 − 20·lg d,
TVR_k = 90,00 dB (konumlar arası fark 0,01 dB). Kaydı erken kesilen konum geçersiz → `Complete` engellendi → yeniden ölçülünce
tamamlandı. HUT (sayısal, 5 dB daha duyarlı) ters sırada 3 konumda, d farkı 2 mm → her konumda M_test = −185 ±0,1 dB; 6 mm fark ve
sette olmayan konum hata verdi; iptalde özet "Eksik". Kontrolün oturumuna dokunulmadığı denetlendi.

## 13. Deneme: `samples/ReferansSetiY1Benzetim`

Y1'in yerini tutan bir panel, kontrolle aynı formda. Robot, DAQ ve FTDI benzetimle çalışır (`Y1Simulator.cs`). Ölçüm akışı
(`MainForm.cs`) gerçek Y1'de yazılacak kodun aynısıdır; yalnız `_y1.MoveTo / SendAndReceiveDaq / SendAndReceiveFtdi` çağrıları
gerçek sürücülere gider.

**Benzetimin fiziği:** hidrofon çıkışı / DAQ çıkışı = −60 dB − 20·lg d. HUT referanstan "HUT, referanstan (dB)" kadar daha
duyarlı (varsayılan 5 dB). Beklenen sonuç: **M_test(f) = M_ref(f) + 5 dB, her konumda**.

### Adımlar

1. Visual Studio'da `ReferansSetiY1Benzetim` projesini başlangıç projesi yapın ve çalıştırın.
2. Kontrolde (sol taraf) ayarları yapın:

   | Yer | Ayar |
   |---|---|
   | Başlık | Ölçüm: **RVS** · Yöntem: **Referans hidrofon ile karşılaştırma** |
   | Kalibrasyon Arama/Gözlem ▸ RVS Karşılaştırma Referansı | Referans hidrofonun kalibrasyon dosyası (ör. D140H) |
   | Kalibrasyon Arama/Gözlem ▸ Güç Amfisi | İstediğiniz (sonucu etkilemez) |
   | Kalibrasyon Arama/Gözlem ▸ Filtre / Ön Amfi | **Seçmeyin.** Benzetim referans zincirinde 20 dB (varsayılan) varsayar. |
   | Signal Editor, RVS Tx Vp, Havuz / Konum | Her zamanki gibi; hazır olma rozeti "HAZIR" ya da "UYARILARLA HAZIR" olmalı |

3. Sağ panelde konumları kontrol edin (her satır: kimlik ve d, metre). Varsayılan: K1 1.0 · K2 1.5 · K3 2.0 · K4 2.5.
4. **"1 · Referans Seti ölç"**: her konum için çıktıda L_ref ve TVR satırları görünür. TVR bütün konumlarda yaklaşık aynı olmalı
   (benzetimde M_ref'e bağlı sabit bir değer). Sonunda "Referans Seti kaydedildi: RS_…" ve konumlar arası TVR farkı yazılır.
5. **"Kurulum referans setinden bu yana değişmedi"** kutusunu işaretleyin. **"2 · HUT ölç"**: her konum için M_test satırları,
   sonunda konumlar arası özet görünür. Ortalama M_ref(f) + 5 dB olmalı.
6. **"Sonuç grafiği (M_test)"**: HUT ölçülürken ayrı bir formda konum başına M_test eğrileri canlı çizilir, seri bitince ortalama
   eklenir (kontrolün `HutPositionMeasured` / `HutSeriesCompleted` olayları). **"Kayıtlı HUT serisini aç…"**: bir `hut-series.json`
   seçin, aynı formda çizilir (`HutSeriesResult.Load`). Ayrıntı: [rehber 10.8](Kendi-DAQ-Surucunuzle-RVS-TVR.md).
7. **"Kayıt klasörünü aç"**: kayıt kökü açılır. Burada şunlar olmalı:

   | Yer | İçerik |
   |---|---|
   | `ReferenceSets\RS_…\reference-set.json` | Set: konumlar, d, L_ref, TVR, plan, kalibrasyon parmak izleri |
   | `<seri başlangıcı>_DAQ-RVS_RS-K1\` … (n tane) | Referans koşuları (Workbench / Offline Analysis açar). Yeniden ölçülen konum: `…_RS-K3_2`. |
   | `<seri başlangıcı>_DIG-RVS_HUT-K1\` … | HUT koşuları |
   | `HutSeries\HUT_D70-SN777_…_r1\hut-series.json` | HUT serisinin özeti |
   | `HutSeries\HUT_…\K1\D70_….json` … | Konum başına hidrofon kalibrasyon dosyası (Calibration Library biçimi) |

   Kayıt kökü kontrolün `RunRoot` özelliğidir; boşsa `%AppData%\PulseSweep`. Çıktının ilk satırı bu yolu yazar.

### Denenebilecek hata durumları

| Ne yapın | Beklenen |
|---|---|
| Kutuyu işaretlemeden "2 · HUT ölç" | "HUT serisi başlatılamaz: Kurulum onayı …" |
| HUT'tan önce K2'nin d'sini 1.51 yapın | K2 için "Konum atlandı: … fark +10.0 mm > ±5.0 mm"; diğer konumlar ölçülür |
| HUT'tan önce bir satır ekleyin: `K9 3.0` | K9 için "Konum atlandı: Bu konum sette yok …" |
| Seri sürerken "İptal" | Referans: set kaydedilmez. HUT: ölçülen konumlar "Eksik" özetiyle kaydedilir. Kontrolün kilidi açılır. |
| Signal Editor'da bir frekansı değiştirip "2 · HUT ölç" | "Sinyal planı farklı …" (set başka planla ölçüldü) |
| Projektör seri numarasını değiştirip "2 · HUT ölç" | "Projektör farklı …" |

## 14. PR 3: Kalibrasyon Arama ▸ "Referans Setleri" sekmesi

Kalibrasyon Arama/Gözlem'de rol sekmelerinden sonra **"Referans Setleri"** sekmesi var. Sekme yalnız **RVS + Referans hidrofon
ile karşılaştırma** yönteminde görünür. Gizlemek için `ReferansSetleri.ShowTab = false` (kısa yol `ShowReferenceSetsTab`) yapın.

**Bölgeleri göster / gizle** (rol sekmelerindeki `CalibrationBrowser.TxProjektor.ShowChart` … ile aynı desen; Properties ▸ Görünüm ▸
`ReferansSetleri`, 26.12.06.14):

| Özellik | Bölge |
|---|---|
| `ShowTab` / `Enabled` | Sekme görünsün / etkin (kapalıyken gezilir, seçim ve geçerlilik düğmeleri kilitli) |
| `ShowStorePath`, `ShowSelectionLine` | "Kayıt yeri" ve "HUT serisinde kullanılacak" satırları |
| `ShowRefreshButton`, `ShowSelectButtons`, `ShowValidityButtons`, `ShowOpenFolderButton` | Düğmeler (seçim düğmeleri gizliyse çift tıkla seçim de kapalı) |
| `ShowSetList`, `SetListPercent` | Liste ve dikey payı (10–90). Liste gizliyse grafik ve ayrıntı HUT'ta kullanılacak seti gösterir. |
| `ShowChart`, `ShowChartOptions`, `ChartPercent` | Grafik, grafik seçenekleri, grafiğin yatay payı |
| `ShowDetails` | Ayrıntı metni |

```csharp
control.ReferansSetleri.ShowValidityButtons = false;   // operatör geçersiz işaretleyemesin
control.ReferansSetleri.ShowSetList = false;           // yalnız kullanılacak setin eğrileri
``` Setler `<RunRoot>\ReferenceSets`
altındadır ve gerçek kalibrasyon dosyalarının listesine girmez.

| Bölge | İçerik |
|---|---|
| Üst | Kayıt yeri · **HUT serisinde kullanılacak set** (seçili ya da otomatik, en yeni geçerli) · düğmeler |
| Liste | ✓ (HUT'ta kullanılacak) · Durum (Geçerli, *n* gün kaldı / Süresi doldu / Geçersiz: neden / Okunamadı) · Tamamlandı · Referans hidrofon · Projektör · Konumlar · Frekanslar · TVR farkı · Geçerlilik · Kimlik |
| Grafik | Seçili set için **L_ref** ya da **TVR_k** (konum başına bir eğri) veya **konumlar arası TVR farkı**. Log frekans ekseni seçilebilir. |
| Ayrıntı | Kimlik, durum, cihazlar, kalibrasyon parmak izleri, sinyal planı, su, tutarlılık, konum başına d / koordinat / koşu klasörü |

| Düğme | Ne yapar |
|---|---|
| Yenile | Listeyi diskten yeniden okur. Sekmeye girince, RunRoot değişince ve bir Referans Seti serisi bitince kendiliğinden yenilenir. |
| HUT ölçümünde bunu kullan (ya da çift tık) | Seçimi kaydeder (kalıcı). Kullanılamayan bir set seçilirse önce uyarır; HUT serisi o setle başlamaz. |
| Otomatik (en yeni geçerli) | Seçimi kaldırır: HUT serisi kullanılabilir en yeni seti alır (PR 2'deki davranış). |
| Geçersiz işaretle… | Neden sorulur ("Kurulum değişti." önerilir); set HUT serisinde kullanılamaz. |
| Geçerli yap | Yanlışlıkla geçersiz işaretlenen seti geri alır. |
| Klasörü aç | Setin klasörünü Explorer'da açar. |

**HUT serisinde hangi set kullanılır:**

1. `HutSeriesStart.ReferenceSet` doluysa o set.
2. Boşsa sekmede seçili set. Süresi dolmuş ya da geçersiz olsa da bu set alınır; HUT denetimleri (`RS_EXPIRED` / `RS_INVALIDATED`)
   seriyi engeller ve neden mesajda yazar. Seçili set diskte yoksa `InvalidOperationException` atılır.
3. Seçim yoksa kullanılabilir en yeni set.

**Host için API:**

```csharp
control.SelectedReferenceSetId = "RS_D140H-SN57771_D11-SN50923_20270110_101500";  // null = otomatik
control.ReferenceSetSelectionChanged += (s, e) => { /* … */ };
ReferenceSet? set = control.GetSelectedReferenceSet();      // BeginHutSeries'in kullanacağı set
control.ReferenceSets.Reload();                              // panel (ReferenceSetBrowserPanel)
control.ShowReferenceSetsTab = false;                        // sekmeyi gizle
```

Mantık Measurement.Core'dadır, UI'sızdır ve testlidir: `ReferenceSetView` (durum, liste satırları, eğriler, ayrıntı, `Resolve`;
`tests/ReferenceSetChecks` "Görünüm" bölümü). `CalibrationBrowserControl`'a host sekmesi için `AddCustomTab` /
`SetCustomTabVisible` / `SelectCustomTab` eklendi. Ek sekme seçiliyken kalıcı "seçili rol" kaydı değişmez.

**Deneme (`samples/ReferansSetiY1Benzetim`):**

1. "1 · Referans Seti ölç" ile iki set ölçün (iki ölçüm arasında projektörü değiştirmeyin).
2. Kalibrasyon Arama/Gözlem ▸ Referans Setleri: iki set listelenir; üstte "otomatik, en yeni geçerli → (yeni set)" yazar.
   TVR_k, L_ref ve TVR farkı grafiklerini deneyin.
3. Eski seti seçip "HUT ölçümünde bunu kullan" deyin, listede ✓ görünür. "2 · HUT ölç" bu setle ölçer: çıktıdaki ve
   `hut-series.json`'daki set kimliği eski settir.
4. Eski seti "Geçersiz işaretle…" ile işaretleyin. "2 · HUT ölç" → "HUT serisi başlatılamaz … Set geçersiz işaretlenmiş: …".
5. "Geçerli yap" ya da "Otomatik (en yeni geçerli)" ile geri dönün. Uygulamayı kapatıp açın: seçim korunur.

## 15. Kayıt yerleri: hangi klasörde ne var

Ölçüm verileri **kayıt kökünde** durur: kontrolün `RunRoot` özelliği, boşsa `%AppData%\PulseSweep`. Örnek uygulamada çıktının
ilk satırı bu yolu yazar. Klasör adları 26.12.06.15 ve sonrası içindir. Aşağıdaki ağaç varsayılan yerleşimdir; Referans Setleri
ve HUT serileri ayrı klasörlere de alınabilir (§15.4).

```
<RunRoot>\                                       (boş = %AppData%\PulseSweep)
│
├─ 20261228_200500_DAQ-RVS_RS-K1\                ← Referans Seti: K1'deki referans ölçümü (RX = DAQ AI)
├─ 20261228_200500_DAQ-RVS_RS-K2\
├─ 20261228_200500_DAQ-RVS_RS-K3\
├─ 20261228_200500_DAQ-RVS_RS-K3_2\              ← K3 yeniden ölçüldüyse; sette en son ölçülen kullanılır
├─ 20261228_200500_DAQ-RVS_RS-K4\
│
├─ 20261228_210000_DIG-RVS_HUT-K1\               ← HUT serisi: K1'deki HUT ölçümü (RX = FTDI, sayısal)
├─ 20261228_210000_DIG-RVS_HUT-K2\  …
│
├─ 20261228_153012_DAQ-RVS\                      ← seri dışı tek ölçümler (ek yok)
├─ 20261228_153140_DIG-TVR\  …
│
├─ ReferenceSets\
│   └─ RS_D140H-SN57771_D11-SN50923_20261228_200500\
│       └─ reference-set.json                    ← Referans Seti
│
└─ HutSeries\
    └─ HUT_D70-SN777_20261228_210000_r1\
        ├─ hut-series.json                       ← HUT serisinin özeti
        ├─ K1\D70_….json                         ← K1 için hidrofon kalibrasyon dosyası (M_test)
        ├─ K2\D70_….json
        └─ …
```

Klasör adındaki zaman damgası serinin başlangıcıdır; bir serinin koşuları yan yana sıralanır. Her ölçümün gerçek zamanı
`manifest.json`'dadır. Workbench "Kayıtlar" ve Offline Analysis klasör adına değil `manifest.json`'a bakar.

### 15.1 Bir koşu klasörünün içi

`…_DAQ-RVS_RS-K1`, `…_DIG-RVS_HUT-K1` ve tek ölçümler için:

| Dosya | İçerik |
|---|---|
| `manifest.json` | Ölçümün kimliği ve kurulumu: zaman, DAQ / sensör, kanallar, sinyal planı, kalibrasyon zinciri, su, geometri. `RvsComparison` bloğu (rol: referans / test) ve `Series` bloğu (seri kimliği, konum, d). Workbench "Kayıtlar" ve Offline Analysis bunu okur. |
| `records.jsonl` | Ham veri: pulse başına TX ve RX dilimi. Offline Analysis ve yeniden analiz bunu kullanır. |
| `results.json` | Frekans başına sonuç satırları. Referans koşusunda L_ref (seviye), HUT koşusunda L_HUT. RVS (M_test) burada **değildir**. |
| `recipe.json` | Reçeteli analizde reçetenin kopyası |
| `test-result.json` | Yalnız TVR ve bilinen projektörle RVS'de, Test Ayarları kullanıldıysa: geçti / kaldı değerlendirmesi |

### 15.2 Seri dosyaları

| Dosya | İçerik | Okuyan |
|---|---|---|
| `ReferenceSets\RS_…\reference-set.json` | Kimlik, durum (geçerli / geçersiz, geçerlilik süresi), cihazlar ve kalibrasyon parmak izleri, sinyal planı, su. Konum başına d, koordinat, koşu klasörü (göreli), L_ref(f), TVR_k(f). Konumlar arası TVR tutarlılığı. | Referans Setleri sekmesi, `ReferenceSetStore`, `BeginHutSeries` |
| `HutSeries\HUT_…\hut-series.json` | Kullanılan Referans Seti, HUT etiketi, tekrar, kazanç, başlangıç uyarıları. Konum başına M_test(f) (`mTestDb`), geçerlilik, koşu ve referans klasörü (göreli). Frekans başına konumlar arası özet (ortalama, fark, std). | `HutSeriesResult.Load` / `List`, `control.ListHutSeries()` |
| `HutSeries\HUT_…\<konum>\….json` | O konumun **hidrofon kalibrasyon dosyası** (Calibration Library biçimi) | Kalibrasyon Arama (kalibrasyon köküne kopyalanırsa), Calibration Library |

**Konum başına nihai RVS:** `hut-series.json`'daki `mTestDb` değerleri ve konum klasörlerindeki kalibrasyon dosyaları. Koşu
klasörlerinde yalnız seviyeler (L) vardır. Canlı almak için kontrolün `HutPositionMeasured` / `HutSeriesCompleted` olayları
([rehber 10.8](Kendi-DAQ-Surucunuzle-RVS-TVR.md)).

### 15.3 Kayıt kökü dışındaki yerler (ayarlar)

| Yer | İçerik |
|---|---|
| Kalibrasyon kökü (Kalibrasyon Arama ▸ kök klasör; varsayılan `C:\Repos\KalibrasyonDosyalari`) | Projektör, hidrofon, PA, filtre kalibrasyon dosyaları. HUT dosyaları buraya **kendiliğinden kopyalanmaz**. Yerine Koyma sekmesinden dışa aktarılanlar buraya yazılabilir. |
| `%AppData%\AcousticMeasurements.Production\ReferenceCalibrationRvs.<StateKey>.json` | Kontrolün kalıcı ayarları (yöntem, adım, reçete, seçili Referans Seti …) |
| `%AppData%\AcousticMeasurements.Production\CalibrationBrowser.<StateKey>.json` | Kalibrasyon Arama'daki seçili dosyalar ve sekme ayarları |
| `%AppData%\AcousticMeasurements\RvsComparison-<anahtar>.json` | Yerine Koyma sekmesinin tek konumluk oturumu (adım, koşu listesi). Seriler bunu kullanmaz. |
| `%AppData%\AcousticMeasurements\Products`, `…\Criteria` | Ürün tanımları ve geçti / kaldı kriterleri (Test Ayarları) |

### 15.4 Klasörleri ayırmak (26.12.06.17)

Kontrolün üç klasörü vardır; boş bırakılanlar `RunRoot`'tan türer:

| Özellik | Varsayılan | İçerik |
|---|---|---|
| `RunRoot` | `%AppData%\PulseSweep` | Ölçüm koşuları (`…_RS-K1`, `…_HUT-K1`, tek ölçümler) |
| `ReferenceSetsFolder` | `<RunRoot>\ReferenceSets` | Referans Setleri |
| `HutSeriesFolder` | `<RunRoot>\HutSeries` | HUT serileri |

- **Birden fazla form:** aynı klasörleri kullanan kontroller setleri paylaşır. Her forma ayrı setler için her kontrole ayrı
  `ReferenceSetsFolder` (ve isterseniz `HutSeriesFolder`, `RunRoot`) verin. Her kontrolün *seçili seti* zaten ayrıdır (`StateKey`).
- **Ekrandan:** Referans Setleri sekmesinin üstündeki **Klasörler** bölümü: her klasör için "Değiştir…" ve "Varsayılan".
  Seçim o kontrol için (`StateKey`) kalıcıdır ve tasarımcı değerinin önüne geçer; "Ekrandan seçilen klasörleri bırak" bağlantısı
  tasarım değerlerine döndürür (koddan `ResetFolders()`). Bölüm `ReferansSetleri.ShowStorePath` ile gizlenir; yalnız göstermek
  için `ReferansSetleri.AllowFolderChange = false`.
- **Satır satır gizlemek** (26.12.06.20): `ReferansSetleri.ShowReferenceSetsFolder`, `ShowHutSeriesFolder`, `ShowRunsFolder`.
- **Koddan:** `control.ReferenceSetsFolder = @"D:\Olcumler\FormA\ReferansSetleri";` (ayrıca `HutSeriesFolder`, `RunRoot`). Kullanılan yollar: `control.EffectiveFolders`.
  Çalışırken koddan verilen değer de kalıcıdır (ekrandan seçilmiş gibi).
- Seri sürerken klasör değiştirilemez.
- Önceki setler ve seriler eski yerlerinde kalır; görmek için klasörü oraya ayarlayın ya da klasörleri taşıyın.

**Taşıma / yedekleme:** `<RunRoot>`'u bütün olarak taşıyın. `reference-set.json` ve `hut-series.json` koşu yollarını `RunRoot`'a göre göreli,
`RunRoot`'un yerini de kendilerine göre göreli (`runFoldersBase`) saklar. Bu yüzden klasörler ayrı olsa da hepsi birlikte
taşınırsa yeni yerde açılır. Yalnız set ya da seri klasörü taşınırsa kontrolün o anki `RunRoot`'u kullanılır; koşular
oradaysa yine bulunur.

## 16. Bütün akış yalnız kodla ve Geçti / Kaldı (26.12.06.21)

Kullanıcı etkileşimi olmadan, ekranda yapılan her seçim koddan verilebilir. Çalışan örnek: **`samples/ReferansSetiKodla`**.
Kontrol formda gizlidir (`Visible = false`); robot, DAQ ve FTDI benzetimle çalışır.

| Adım | Kod |
|---|---|
| Ölçüm türü ve yöntem | `control.Kind = AcousticMeasurementKind.Rvs; control.Method = RvsCalibrationMethod.ReferenceSubstitution;` |
| Havuz, klasörler | `control.PoolName = "Havuz-1"; control.ReferenceSetsFolder = …; control.HutSeriesFolder = …;` |
| Kalibrasyon dosyası | `control.CalibrationBrowser.SelectFile(CalibrationRole.ReferenceHydrophone, "D140H_SN57771.json")` → `bool` |
| Sabit kazanç | `control.CalibrationBrowser.SetConstantGain(CalibrationRole.FilterPreAmplifier, 20.0)` (PA ve Filtre / Ön Amfi) |
| Sinyal planı | `control.SignalEditor.ImportSignalPlanJson(json)` (ya da StateKey'in kayıtlı planı) |
| Ürün / bilgiler | `control.TestSettings.ApplyProduct(urun); control.TestSettings.SetInfo(bilgi);` |
| Hazır mı | `var rep = control.EvaluateNow(); if (!rep.CanMeasure) …` (`rep.Problems`) |
| Referans Seti | `BeginReferenceSet` → `AddPosition` × n → `Complete` |
| Kriter | `LimitCriteria.Load(@"…\D70.mcriteria")` (ya da Test Ayarları sekmesinde seçili kriter) |
| HUT serisi + Geçti / Kaldı | `BeginHutSeries(new HutSeriesStart { …, Test = new TestSnapshot { Criteria = kriter } })` → `AddPosition` × k → `Complete` |

**`SelectFile`** dosyayı rol sekmesinin katalogunda (kalibrasyon kök klasörü altında taranan dosyalar) adına göre bulur ve
kullanıcının listeden seçmesiyle aynı biçimde etkin yapar; bulunamazsa `false` döner ve günlüğe yazar. Tam yol verilirse yalnız
dosya adı kullanılır. Etkin dosya: `GetSelectedFileName(rol)`.

**`ApplySnapshot`** (eski yol): bütün rollerin seçimini tek seferde uygulayan toplu yöntemdir. Reçeteler bunu kullanır;
`ExportSnapshot()` ile alınan bir "kurulum anlık görüntüsü" (kök klasör + rol başına dosya adı / sabit kazanç) başka zaman
aynen geri yüklenir. Tek bir dosya seçmek için `SelectFile` daha basittir.

### 16.1 Geçti / Kaldı

Kriter kaynağı: `HutSeriesStart.Test` (kodla); boşsa kontrolün **Test Ayarları** sekmesindeki kriter. Sekme gizliyse ya da kriter
seçilmemişse değerlendirme yapılmaz (DEĞERLENDİRİLMEDİ). Büyüklük `RVS`, birim `dB re 1 V/µPa`; değerlendirilen eğri konumun M_test'idir.

| Düzey | Sonuç | Nerede |
|---|---|---|
| Konum | `SeriesPositionResult.Overall` (+ `Evaluation`: frekans başına sınırlar ve sonuç) | `HutSeries\HUT_…\<konum>\test-result.json` (TVR / bilinen projektördeki biçim) |
| Seri | `HutSeriesResult.Overall` | `hut-series.json` ▸ `test.overall` |
| Ortalama eğri | `HutSeriesResult.MeanOverall` (bilgi) | `hut-series.json` ▸ `test.meanOverall` |

**Seri kuralı** (`HutSeriesResult.Combine`): bir konum KALDI → seri **KALDI**; yoksa seri eksikse (iptal) ya da bir konum EKSİK /
değerlendirilmediyse → **EKSİK**; bütün konumlar GEÇTİ → **GEÇTİ**. `HutSeriesResult.VerdictText(o)` Türkçe metni verir.
Olaylarda ve `HutSeriesResult.Load`'da da aynı sonuçlar vardır.

Örnek uygulama iki HUT serisi ölçer: HUT referanstan 5 dB duyarlı (kriter: M_ref + 5 dB ± 1 dB) → **GEÇTİ**; 8 dB → **KALDI**.
