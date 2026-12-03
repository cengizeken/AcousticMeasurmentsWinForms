# Üretim Yazılımı — Operatör Ekranları (referans)

Kaynak: kullanıcının mevcut bir test yazılımından ekran görüntüleri (2026-12-03), `docs/tasarim/uretim/`. Bu ekranlar **görünüm ve davranış referansıdır**. İçerik akustik ölçüme uyarlanır.

## 1. Ölçüm Bilgileri — ![](tasarim/uretim/olcum-bilgileri.png)

Raporun ilk tablosudur. Alanlar bir sonraki teste **taşınır** (kalıcı). Referans ekrandaki **Derinlik** ve **Kablo Uzunluğu** alanları **yoktur** (S-E3, S-E4): derinlik havuz geometrisinden (reçete/Hazırlık) gelir, kablo uzunluğu kullanılmaz. **Test Başlama Zamanı** test başlarken otomatik yazılır.

| Alan | Not |
|---|---|
| Operatör Adı | Serbest metin (giriş/parola yok — S5) |
| Proje No, Stok No, Seri No, Revizyon No, İş Emri | Serbest metin |
| Test Sıcaklığı | **Ortam sıcaklığı** (°C). Yalnız rapora yazılır, hesaba girmez (S-E2) |
| Açıklama | Çok satırlı |

## 2. Kullanılan Cihazlar — ![](tasarim/uretim/cihazlar-test-kayitlari.png)

- Liste **kalıcıdır**. Bu testte kullanılanlar işaretlenir. Hücreye çift tıklanarak düzenlenir. **+ Cihaz ekle / Seçiliyi sil** düğmeleri vardır.
- Sütunlar: Kullanıldı · Cihaz Adı · Tip No · MS-No · Seri No · Kalibrasyon Tarihi · Geçerlilik Bitişi · Kalibrasyon (durum) · Not.
- Durum renkleri:
  - geçerli,
  - **turuncu** "Geçerli (≤ 30 gün)",
  - **kırmızı** "SÜRESİ GEÇMİŞ".
- Kalibrasyonu geçmiş bir cihaz *kullanılıyor* işaretliyse üstte kırmızı uyarı şeridi çıkar: "Kalibrasyonu geçmiş cihaz kullanılıyor: …".
- Akustik uyarlama: DAQ, güç amfisi, filtre/ön amfi ve ölçüm cihazları bu listede durur. Transdüserlerin (TX projektör, RX/referans hidrofon) kalibrasyonu ise kalibrasyon dosyasından gelir (Kalibrasyon Arama). İkisi de aynı **geçerlilik kuralıyla** (≤ 30 gün uyarı, geçmiş → engelle/uyar, `ExpiredCalibrationPolicy`) değerlendirilir ve rapora girer.

## 3. Test Kayıtları

- Sütunlar: # · Saat · Grup · Ölçüm · Değer · Sınır · Durum · Adım · Anahtar · Not.
- Akustik uyarlama: her **frekans noktası** bir satırdır.
  - Grup = RVS / TVR / Yöntem,
  - Ölçüm = örn. "RVS @ 12.5 kHz",
  - Değer = dB,
  - Sınır = frekansa özel alt–üst limit (K7),
  - Durum = GEÇTİ / KALDI / HATALI (ölçüm kalitesi).
- Uyarı ve olaylar (darbe eksik, kalibrasyon uyarısı vb.) da "Olaylar" grubunda satır olarak düşer.

## 4. Dışa Aktarma ve Rapor — ![](tasarim/uretim/disa-aktarma-rapor.png)

- **Rapora girecek gruplar**: onay kutuları, **Tümü / Hiçbiri**. `records.json` her zaman tüm kayıtları içerir. Grup seçimi yalnız PDF/XLSX raporunu ve manifest özetini daraltır.
  - Akustik grup önerisi: Ölçüm Bilgileri · Kullanılan Cihazlar · Kalibrasyon Dosyaları · Reçete · Sonuç Tablosu (frekans başına) · Sonuç Grafiği · Limit Değerlendirmesi · Olaylar/Uyarılar · Çekirdek Yazılım Sürümleri.
- **Biçimler**: JSON (manifest + records, her zaman, kapatılamaz) · PDF · XLSX.
- **Klasör**: kullanıcı seçer (S4), `…` ile göz atılır.
- **Rapor**: rapor adı (sağ üst) · logo (sol üst; PNG, JPG veya SVG) · alt bilgi metni (çok satırlı).
- Düğmeler: **Dışa aktar** (test bitmeden pasif) · **Klasörü aç**.
- Ayarlar kalıcıdır.

## 5. Görünüm

- **Açık (standart Windows) tema** (S-E1). Koyu tema ve tema seçeneği yok; referans ekranlar yalnız düzen ve davranış için kullanılır.
- Kart düzeni korunur: kalın başlık, soluk gri açıklama satırı, isteğe bağlı renkli sol kenar çizgisi. Ortak kart kontrolü `AcousticMeasurements.WinForms.Common` içinde olacak. Yüksek DPI uyumlu.

## 6. Kararlar (2026-12-03)

| Soru | Karar |
|---|---|
| S-E1 Tema | Açık (beyaz) tema. Koyu/açık seçeneği gerekmiyor |
| S-E2 Test Sıcaklığı | Ortam sıcaklığı. Yalnız rapor bilgisi |
| S-E3 Derinlik | Alan **kaldırıldı**. Bilgi havuz geometrisinde var |
| S-E4 Kablo Uzunluğu | Alan **kaldırıldı**. Hesapta kullanılmaz |
| S-E5 Rapor grupları | §4'teki akustik grup listesi yeterli |
