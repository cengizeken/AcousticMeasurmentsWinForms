# AcousticMeasurmentsWinForms

Sualtı akustik ölçümleri için **üretim seviyesi** otomatik ölçüm yazılımı ve yeniden kullanılabilir **.NET 10 WinForms** kontrolleri.

Bu repo, mühendislik arayüzünün (`C:\Repos`, .NET 10 + Avalonia) **tüketicisidir**:

- Mühendislik arayüzünde ölçüm yöntemi araştırılır ve doğrulanır, sonuç bir **reçete** olarak kaydedilir.
- Bu repodaki üretim yazılımı o reçeteyi kullanır. Operatör yalnızca cihaz bağlantısı, reçete seçimi ve ürün bilgilerini girer. Ölçüm, sonuç, geçti/kaldı kararı ve rapor otomatik üretilir.

## Temel kural

**`C:\Repos`'a dokunulmaz.** Oraya hiçbir dosya yazılmaz ve orada derleme yapılmaz; `C:\Repos` yalnızca okunur. Tüm akış `C:\ReposNet48` üzerinden yürür:

- `tools/Sync-CoreLibs.ps1` gerekli çekirdek projelerin **kaynak kopyasını** `C:\Repos`'tan okuyarak `_snapshot\` klasörüne alır. Kopya bu repodadır ve git'e girmez.
- Betik kopyayı **burada** derler ve çıkan DLL'leri `lib\core\` klasörüne koyar. Ayrıca `lib\MANIFEST.md` dosyasını üretir.
- Bu repodaki projeler çekirdeğe `lib\core\` üzerinden DLL olarak bağlanır.

## İlk kurulum / derleme

1. Repoyu `C:\ReposNet48\AcousticMeasurmentsWinForms` klasörüne klonlayın. Repo `C:\Repos` dışında olmalı; betik bunu denetler.
2. Repo kökünde şu komutu çalıştırın: `powershell -ExecutionPolicy Bypass -File tools\Sync-CoreLibs.ps1`
   - Bağımlılıklar okunur, kaynaklar `_snapshot\` klasörüne kopyalanır, kopya `dotnet build -c Release` ile derlenir ve `lib\core\` dolar.
   - Seçenekler: `-SkipCopy` mevcut kopyayı yeniden derler, `-SkipBuild` derlemeden yalnız `lib\core`'u yeniden toplar.
3. `AcousticMeasurmentsWinForms.sln` dosyasını Visual Studio 2022 veya 2026'da açıp derleyin. Başlangıç projesi: `AcousticMeasurements.WinForms.DevHost`.
   Kendi DAQ'ı olan yazılımlara gömme örneği: `samples\OwnDaqIntegration` (rehber: `docs\Kendi-DAQ-Surucunuzle-RVS-TVR.md`).

`C:\Repos`'ta yapılan bir değişikliği üretim tarafına almak için 2. adımı tekrarlamanız yeterli.

## Kontrolleri başkalarına dağıtma

Kontroller tek NuGet paketi olarak verilir: `tools\Pack-Controls.ps1` → `AcousticMeasurements.WinForms.Controls.<sürüm>.nupkg`. Kullanıcıların bilgisayarında repo, `C:\Repos` ya da `lib\core` gerekmez. Ayrıntılar: [docs/Dagitim-NuGet.md](docs/Dagitim-NuGet.md)

## Belgeler

- [docs/PLAN.md](docs/PLAN.md): mimari, fazlar, kararlar
- [docs/R0-Envanter.md](docs/R0-Envanter.md): `C:\Repos` kütüphane envanteri
- [docs/ACIK_ISLER.md](docs/ACIK_ISLER.md): açık, bekleyen ve ertelenen işler

## Çalışma düzeni

1. Claude değişiklikleri bu repoya dal ve PR olarak yazar.
2. Kullanıcı çeker (pull), `C:\ReposNet48\...` altında Visual Studio ile derler, hata/çıktıyı geri bildirir.
3. Her teslimatta test önerileri ve muhtemel derleme hatası noktaları verilir.
