# Dağıtım: kontrolleri başkalarına verme (NuGet)

Kontroller tek bir NuGet paketi olarak dağıtılır: **`AcousticMeasurements.WinForms.Controls`**.
Kullanıcıların bilgisayarında repo, `C:\Repos` ya da `lib\core` olması gerekmez. Proje klasörleri herhangi bir yerde olabilir.

## Neden paket?

DLL'ler klasör yoluyla (HintPath) referans verilirse iki sorun çıkar:
1. **Yol herkeste farklıdır.**
2. **HintPath referansları geçişli değildir.** Designer bir enum'u `.Designer.cs`'e yazınca kullanıcının o DLL'i ayrıca eklemesi gerekir. DevHost'taki `Calibration.Catalog` sorunu buydu.

Paket bu iki sorunu da çözer:
- `lib\` altındaki **bütün** DLL'ler kullanıcının projesine derleme referansı olarak eklenir.
- NuGet bağımlılıkları otomatik gelir: ScottPlot, SkiaSharp, Newtonsoft, CommunityToolkit.Mvvm, MathNet ve System.IO.Ports.

## Paketi üreten (siz)

```powershell
cd C:\ReposNet48\AcousticMeasurmentsWinForms
.\tools\Sync-CoreLibs.ps1                      # C:\Repos değiştiyse (lib\core güncellenir)
# Directory.Build.props → <Version> artır (her dağıtımda yeni sürüm)
.\tools\Pack-Controls.ps1 -Feed \\sunucu\paylasim\nuget
```

- Paket `artifacts\nuget\` klasörüne yazılır. `-Feed` verilirse ortak klasöre de kopyalanır.
- Betik, pakete giren DLL'leri listeler.
- **Aynı sürüm numarasını iki kez yayımlamayın.** NuGet önbelleği aynı sürümü yeniden indirmez; kullanıcı eski DLL'lerle kalır.

Besleme (feed) için üç seçenek var:

| Besleme | Ne zaman |
|---|---|
| Ağ paylaşımı (`\\sunucu\...\nuget`) | En basit yol. Klasöre `.nupkg` kopyalamak yeterli |
| Azure DevOps Artifacts / GitHub Packages | Kimlik doğrulama ve sürüm geçmişi istenirse |
| Yerel klasör | Tek bilgisayarda deneme |

## Kullanan (diğer geliştiriciler)

1. **Beslemeyi ekleyin (bir kez):** Visual Studio ▸ Tools ▸ Options ▸ NuGet Package Manager ▸ Package Sources ▸ **+** ▸ Source: `\\sunucu\paylasim\nuget`
2. **Projeyi hazırlayın:** Yeni WinForms projesi açın, hedefi **.NET 10** seçin (`net10.0-windows`).
3. **Paketi kurun:** Manage NuGet Packages ▸ kaynak: eklenen besleme ▸ `AcousticMeasurements.WinForms.Controls` ▸ Install
4. **Toolbox'a getirin:** Projeyi bir kez derleyin. Kontroller Toolbox'ta paket adının altında görünür.
5. **Kalibrasyon klasörünü ayarlayın:** Properties ▸ `RootFolder` / `DefaultRootFolder` (birleşik kontrolde `CalibrationRootFolder`). Kullanıcı çalışma anında "Gözat…" ile de seçebilir; seçim `%AppData%`'da saklanır.

`.csproj` karşılığı:

```xml
<PackageReference Include="AcousticMeasurements.WinForms.Controls" Version="26.12.3.6" />
```

(NuGet `26.12.03.6` sürümünü `26.12.3.6` olarak yazar.)

## Makineye bağlı olan / olmayan şeyler

| Konu | Durum |
|---|---|
| DLL yolları | Yok. NuGet önbelleğinden gelir (`%UserProfile%\.nuget\packages`) |
| Kalıcı ayarlar | Her kullanıcının `%AppData%\AcousticMeasurements.Production\` klasörü |
| Kalibrasyon klasörü | **Ayarlanmalı.** Varsayılan `DefaultRootFolder = C:\Repos\KalibrasyonDosyalari`; bu klasör yoksa kontrol "Klasör bulunamadı" der ve log'a *Eksik* yazar |
| `C:\Repos`, `_snapshot`, `lib\core` | Yalnız paketi **üreten** bilgisayarda gerekir |

## Dikkat

- Paket **bu repodaki kontrollerin derlenmiş hâlidir**. `C:\Repos`'ta çekirdek değişirse önce `Sync-CoreLibs`, sonra sürüm artırıp `Pack-Controls` çalıştırılır.
- Paket projesi (`pack\…`) solution'da yoktur, normal derlemeyi yavaşlatmaz. Yalnız `Pack-Controls.ps1` derler.
- Paketteki NuGet bağımlılık sürümleri kontrol projelerindekilerle **aynı** tutulmalıdır. Bir projede paket sürümü değişirse `pack\…csproj` de güncellenmelidir.
