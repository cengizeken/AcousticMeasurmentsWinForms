# Test Ayarları (W5.2 – 5.4)

Ürün şablonu, Ölçüm Bilgileri, kullanılan cihazlar ve geçti/kaldı kriterleri. Bileşik kontrolde (`ReferenceCalibrationMeasurementControl`) altıncı sekmedir. `TestSettingsControl` olarak tek başına da kullanılabilir.

Kaynak: C:\Repos-CIA "Test Ayarları" (yalnız okundu, değiştirilmedi) ve [Uretim-Ekranlari.md](Uretim-Ekranlari.md) kararları (S-E1 … S-E5). Raporlar (PDF / XLSX) sonraki adımdır.

## 1. Ekran

| Bölüm | İçerik |
|---|---|
| **Ürün** | Ürün şablonu seçici · **Uygula** · **Mevcut ayarlardan kaydet…** · **Yenile** · **Klasörü aç** · özet satırı |
| **Ölçüm Bilgileri** | Operatör Adı, Proje No, Stok No, **Seri No** (sarı), Revizyon No, İş Emri, Test Sıcaklığı (°C), Açıklama (çok satırlı). Derinlik ve Kablo Uzunluğu yok (S-E3, S-E4). Alanlar bir sonraki teste taşınır. |
| **Kullanılan Cihazlar** | Kullanıldı · Cihaz Adı · Tip No · MS-No · Seri No · Kalibrasyon Tarihi · Geçerlilik Bitişi · Kalibrasyon (durum, renkli) · Not · Kaynak. **+ Cihaz ekle**, **Seçiliyi sil**, **Kalibrasyondan yenile**. Kullanılan bir cihazın kalibrasyonu geçmişse üstte kırmızı şerit: "Kalibrasyonu geçmiş cihaz kullanılıyor: …" |
| **Geçti/Kaldı Kriterleri** | **Yükle…** · **Kaldır** · **Şablon oluştur…** · yüklü kriterin özeti |
| **Son Değerlendirme** | GEÇTİ / KALDI / EKSİK / DEĞERLENDİRİLMEDİ · frekans başına f, değer, alt, üst, durum (GEÇTİ / KALDI / HATALI), kural, not · **Sonuç klasörünü aç** |

### Cihazlar: kalibrasyondan + elle

- **Kalibrasyon satırları** seçili kalibrasyon dosyalarından gelir ve salt okunurdur. Yalnız "Kullanıldı" kutusu değişir. Ölçüme göre roller:

  | Ölçüm | Satırlar |
  |---|---|
  | TVR | hidrofon, güç amfisi, filtre/ön amfi |
  | RVS bilinen projektör | projektör, güç amfisi, filtre/ön amfi |
  | RVS yerine koyma | referans hidrofon, güç amfisi, filtre/ön amfi |

  Ad, MS-No, seri no ve tarihler dosya adından okunur (`<Ad>_MS-PE-<no>_SN<seri>_CalDate<yyyyMMdd>_DueDate<yyyyMMdd>`).
- **Elle eklenenler** (DAQ, osiloskop, termometre …) kalıcıdır. Hücreye çift tıklanıp düzenlenir. Tarih biçimi gg.aa.yyyy.
- Durum renkleri: yeşil "Geçerli", turuncu "Geçerli (≤ 30 gün)", kırmızı "SÜRESİ GEÇMİŞ".
- Elle girilen cihazın süresi geçmişse hazır olma listesinde **Uyarı** çıkar. Şu iki durumda **Hata** olur ve ölçüm başlamaz:
  - kontrolün `ExpiredCalibrationPolicy` özelliği `Block` ise,
  - `TestSettings.BlockExpiredDevices = true` ise.
- Kalibrasyon dosyası satırlarının süresi, Kalibrasyon kalemlerinde (CAL_*) zaten denetlenir. Bu satırlar Test Ayarları'nda ikinci kez uyarı üretmez.

## 2. Ürün şablonu (`*.mproduct`)

Ürün şablonu, bir parça no / modelin ölçüm tarifidir. **Uygula** düğmesi şunları ayarlar:

1. Ölçüm türünü ve RVS yöntemini.
2. Analiz reçetesini.
3. Signal Editor planını (pulse listesi ve sweep satırları).
4. Geçti/kaldı kriterini.
5. Varsayılan Ölçüm Bilgilerini: yalnız dolu alanlar uygulanır. Seri No, Operatör ve İş Emri korunur.

Operatör yalnız **Seri No**'yu girer.

- **Klasör:** `%AppData%\AcousticMeasurements\Products`. `ProductFolder` özelliğiyle değiştirilebilir, örneğin ağ paylaşımına.
- **Oluşturma:** ekranı ayarlayın, kriteri yükleyin ve **Mevcut ayarlardan kaydet…** düğmesine basın. Kimlik (stok / parça no), ad, model ve revizyon sorulur. Kriter şablona **gömülür**.
- **Örnek:** [ornekler/70001.mproduct](ornekler/70001.mproduct). Bu örnekte kriter ayrı dosyadadır (`criteriaFile`, ürün dosyasına göre göreli yol).

```jsonc
{
  "schema": "AcousticMeasurements.Product", "schemaVersion": "1.0",
  "id": "70001", "name": "D70 hidrofon", "model": "D70", "revision": "B",
  "measurement": "RVS",                       // RVS | TVR
  "rvsMethod": "ReferenceSubstitution",       // KnownProjector | ReferenceSubstitution
  "recipeKey": null,                          // "Id@Sürüm"; null = varsayılan analiz
  "signal": { … },                            // SignalEditorControl.ExportSignalPlanJson(); yoksa sinyale dokunulmaz
  "criteria": { … },                          // gömülü kriter …
  "criteriaFile": "D70-RVS.mcriteria",        // … ya da dosya (gömülü yoksa)
  "defaultInfo": { "projectNo": "P-123", "stockNo": "70001", "revisionNo": "B" }
}
```

## 3. Geçti/kaldı kriteri (`*.mcriteria`)

Kriter, frekansa bağlı bir eğridir. Kural iki biçimde yazılır:

- **`points`:** her noktada `minDb` / `maxDb` verilir. Biri boş bırakılabilir; o zaman tek taraflı sınır olur.
- **`nominal` + `toleranceMinusDb` / `tolerancePlusDb`:** anma eğrisi ve toleranslar.

Ara frekanslarda değer **log-frekansta doğrusal** ara değerle bulunur (varsayılan `"interpolation": "log"`; `"linear"` de seçilebilir). Kural yalnız kendi aralığında (ilk – son nokta) uygulanır. Aynı frekansa birden çok kural uyuyorsa hepsi sağlanmalıdır. Tabloda en dar sınır görünür.

Genel kurallar:

| Alan | Anlamı |
|---|---|
| `requireAllValid` (varsayılan true) | Kural aralığındaki HATALI nokta KALDI sayılır. false ise nokta bilgi olarak kalır. |
| `requiredFrequenciesHz` | Bu frekanslar ölçülmemiş ya da geçersizse sonuç en iyi ihtimalle **EKSİK** olur. |
| `rules[].required` (varsayılan true) | Kural hiç uygulanamadıysa (aralıkta geçerli nokta yoksa) sonuç **EKSİK** olur. |
| `rules[].quantity` | `TVR`, `RVS` ya da `*`. Yerine koyma sonucu (M_test) RVS'dir. |

Genel sonuç şu sırayla belirlenir:

1. Herhangi bir nokta KALDI ise sonuç **KALDI**.
2. Değilse, eksik zorunlu frekans ya da uygulanmamış zorunlu kural varsa sonuç **EKSİK**.
3. Değilse, en az bir nokta GEÇTİ ise sonuç **GEÇTİ**.
4. Hiçbiri değilse sonuç **DEĞERLENDİRİLMEDİ**. Bu durum, ölçüme uyan kural olmadığında da çıkar; örneğin TVR ölçümüne RVS kriteri yüklendiğinde. Hazır olma listesi bunu ölçümden önce `TEST_CRITERIA_KIND` ile uyarır.

Örnek: [ornekler/D70-RVS.mcriteria](ornekler/D70-RVS.mcriteria). Doğrulama:

| f | Ölçülen | Sınır | Sonuç |
|---|---|---|---|
| 5 kHz | −200,3 dB | −202,43 … −198,43 | GEÇTİ |
| 10 kHz | −200,0 dB | −202,00 … −198,00 | GEÇTİ |
| 20 kHz | −204,5 dB | −203,25 … −199,25 | KALDI ("alt sınırın 1,25 dB altında") |

**Şablon oluştur…:**

- Son ölçüm aynı türdense anma eğrisini o ölçümden alır ve ± 3 dB tolerans koyar.
- Son ölçüm yoksa plan frekanslarında sınırları boş (`null`) yazar. Bu şablon doldurulmadan yüklenmez: **Yükle…** bütün sorunları tek mesajda listeler.

## 4. Ölçüm sırasında ne olur

- **Başlatma:** `GetContext()` Test Ayarları'nın **anlık görüntüsünü** alır (`ctx.Test`, `TestSnapshot`: ürün, bilgiler, cihazlar, kriter, zaman). Ölçüm sırasında ekranda yapılan değişiklik o koşuyu etkilemez.
- **`ctx.Save(request)`:**
  - **TVR ve bilinen projektörle RVS:**
    1. Koşu, kriterle kendiliğinden değerlendirilir.
    2. Sonuç `run.TestEvaluation` alanına yazılır.
    3. Koşu klasörüne `test-result.json` yazılır (`run.TestResultFile`).
    4. Test Ayarları sekmesinin **Son Değerlendirme** bölümü güncellenir.
  - **Yerine koyma koşuları:** seviye (L) taşıdıkları için değerlendirilmez. Değerlendirme sonuçta yapılır: **Yerine Koyma ▸ Sonucu hesapla**. Sonuç penceresinde "Sınır" ve "Geçti/Kaldı" sütunları çıkar. `test-result.json`, test koşusunun klasörüne yazılır. Kalibrasyon dosyası dışa aktarılınca dosya yolu da eklenir.
- **`manifest.json`:** `Test` bloğu eklenir. Blokta ürün, Ölçüm Bilgileri, **kullanılan** cihazlar (kalibrasyon geçerliliğiyle) ve kriter (ad, sürüm, dosya, SHA-256) bulunur.
- **`test-result.json` içeriği:**

  | Alan | İçerik |
  |---|---|
  | `schema` | "AcousticMeasurements.TestResult" 1.0 |
  | ürün ve bilgiler | ürün tanımı, Ölçüm Bilgileri |
  | cihazlar | kullanılan cihazlar |
  | kriter | kriter kimliği |
  | `overall` | GEÇTİ / KALDI / EKSİK / DEĞERLENDİRİLMEDİ |
  | `overallCode` | `pass` / `fail` / `incomplete` / `notEvaluated` |
  | sayılar | geçti, kaldı ve sınırsız nokta sayıları |
  | eksikler | eksik frekanslar, uygulanmamış kurallar |
  | `points` | frekans başına değer, sınır ve durum |
  | `tags` | `urun:`, `seri:`, `proje:`, `olcum:`, `sonuc:` |
  | `warnings` | süresi geçmiş cihazlar dahil |

### Hazır olma kalemleri (kaynak "Test Ayarları")

| Kod | Düzey | Ne zaman |
|---|---|---|
| TEST_SERIAL | Eksik | Seri No boş. Yerine koymanın referans adımında aranmaz. `RequireSerialNo = false` ile kapatılır. |
| TEST_PRODUCT_KIND | Uyarı | Uygulanan ürünün ölçüm türü ekrandakinden farklı. |
| TEST_DEVICE_EXPIRED | Uyarı / Hata | Elle girilen, kullanılan cihazın kalibrasyonu geçmiş. |
| TEST_DEVICE_DUE_SOON | Bilgi | Elle girilen cihazın kalibrasyonu ≤ 30 gün içinde bitiyor. |
| TEST_CRITERIA_NONE | Bilgi | Kriter yüklü değil. Ölçüm DEĞERLENDİRİLMEDİ olur. |
| TEST_CRITERIA_KIND | Uyarı | Kriterde bu ölçüm türüne kural yok. |
| TEST_CRITERIA_RANGE | Bilgi | Bazı plan frekansları hiçbir kuralın aralığında değil (o noktalar sınırsız kalır). |
| TEST_CRITERIA_FREQ | Uyarı | Zorunlu frekans planda yok (sonuç EKSİK olur). |
| TEST_CRITERIA_RULE | Uyarı | Zorunlu kuralın aralığında plan frekansı yok (sonuç EKSİK olur). |

Kaleme tıklanınca Test Ayarları sekmesi açılır.

## 5. Kod ile

```csharp
using AcousticMeasurements.Measurement.Testing;

var t = measurementControl.TestSettings;           // TestSettingsControl
t.SetSerialNo(barkod);                             // barkod okuyucu
t.LoadCriteria(@"\\sunucu\kriter\D70-RVS.mcriteria");
var p = ProductCatalog.Find(t.ProductFolder, "70001");
if (p != null) t.ApplyProduct(p);

var ctx = measurementControl.GetContext();         // ctx.Test dolu
var run = ctx.Save(request);                       // değerlendirir + test-result.json
if (run.TestEvaluation?.Overall == TestOverall.Fail) { /* … */ }
```

Bileşik kontrol olmadan da kullanılabilir. Kriteri `LimitCriteria.Load(path).Evaluate("RVS", noktalar)` ile çalıştırın, sonucu `TestResultWriter.Create(...)` ve `TestResultWriter.Write(...)` ile yazın.

## 6. Kalıcılık

Test Ayarları'nın durumu `%AppData%\AcousticMeasurements.Production\TestSettings.<StateKey>.json` dosyasında saklanır:

- Ölçüm Bilgileri,
- elle girilen cihazlar,
- kullanılmayan kalibrasyon satırları,
- son kriter dosyası,
- seçili ürün.

`StateKey` ve `PersistState`, bileşik kontrolden aynen geçer.

## 7. Bilinen sınırlar

- PDF / XLSX rapor yok (sonraki adım). JSON (`manifest.json` ve `test-result.json`) her zaman yazılır.
- Ürün şablonu PA / filtre kalibrasyon seçimlerini ve havuz geometrisini taşımaz. Bunlar istasyona bağlıdır.
- Kriter düzenleyici ekranı yok. Dosya bir metin düzenleyicide düzenlenir. JSON yorumlarına ve sondaki virgüllere izin verilir.
