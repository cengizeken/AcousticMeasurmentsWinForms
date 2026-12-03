# AcousticMeasurmentsWinForms

Sualtı akustik ölçümleri için **üretim seviyesi** otomatik ölçüm yazılımı ve yeniden kullanılabilir **.NET 10 WinForms** kontrolleri.

Bu repo, mühendislik arayüzünün (`C:\Repos`, .NET 10 + Avalonia) **tüketicisidir**:

- Mühendislik arayüzünde ölçüm yöntemi araştırılır ve doğrulanır, sonuç bir **reçete** olarak kaydedilir.
- Bu repodaki üretim yazılımı o reçeteyi kullanır. Operatör yalnızca cihaz bağlantısı, reçete seçimi ve ürün bilgilerini girer. Ölçüm, sonuç, geçti/kaldı kararı ve rapor otomatik üretilir.

## Temel kural

**`C:\Repos` salt-okunurdur.** Bu repo oraya hiçbir dosya yazmaz, oradaki projeleri derlemez ve `ProjectReference` ile bağlanmaz. Çekirdek kütüphaneler `lib/` altına **DLL olarak** alınır (bkz. `tools/Sync-CoreLibs.ps1`, `lib/MANIFEST.md`).

## İlk kurulum / derleme

1. `C:\Repos`'ta `AcousticMeasurements.sln`'i **Release** derleyin.
2. Bu reponun kökünde: `powershell -ExecutionPolicy Bypass -File tools\Sync-CoreLibs.ps1`
   → `lib\core\` dolar, `lib\MANIFEST.md` üretilir (`C:\Repos`'a yazılmaz).
3. `AcousticMeasurmentsWinForms.sln`'i Visual Studio 2022/2026'da açıp derleyin. Başlangıç projesi: `AcousticMeasurements.WinForms.DevHost`.

## Belgeler

- [docs/PLAN.md](docs/PLAN.md): mimari, fazlar, kararlar
- [docs/R0-Envanter.md](docs/R0-Envanter.md): `C:\Repos` kütüphane envanteri
- [docs/ACIK_ISLER.md](docs/ACIK_ISLER.md): açık, bekleyen ve ertelenen işler

## Çalışma düzeni

1. Claude değişiklikleri bu repoya dal ve PR olarak yazar.
2. Kullanıcı çeker (pull), `C:\ReposNet48\...` altında Visual Studio ile derler, hata/çıktıyı geri bildirir.
3. Her teslimatta test önerileri ve muhtemel derleme hatası noktaları verilir.
