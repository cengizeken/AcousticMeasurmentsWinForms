# PSG WinForms fork (C seçeneği)

**Tarih:** 2026-12-05 · **Proje:** `src/AcousticMeasurements.WinForms.Psg` · **Namespace:** `AcousticMeasurements.WinForms.Psg.{Controls,Helpers,Services}`

PSG'nin WinForms katmanı (Sweep ve Pulse editörleri) C:\Repos'tan **bir kez** kopyalandı ve artık **bu repoda** geliştiriliyor.
- **C:\Repos'a hiçbir şey yazılmadı.** Kopya `_snapshot`'tan alındı; `_snapshot` C:\Repos'un salt-okunur kopyasıdır.
- **Ortak kalanlar:** PSG'nin **Domain / Application / Infrastructure** katmanları (`PulseSegment`, `PulseSweepSegment`, doğrulama, üretim servisleri) eskisi gibi `lib\core`'dan geliyor ve C:\Repos ile ortak kalıyor.
- **Değişiklikleri bulmak:** Fork sonrası yapılan değişiklikler kodda `[AM]` ile işaretli.

## Kopyalanan dosyalar

Kaynak klasör: `…\PulseSignalGenerator\src\WinForms\`

| Dosya | C:\Repos'taki son değişiklik | SHA-256 (kopyalanan hâl) |
|---|---|---|
| `Controls/PulseSegmentEditorControl.cs` | 2026-10-20 19:20 UTC | `22ac88d7dff844f25317dca3f42378dd123fad4d5d96c0871ce4e242f46a5d62` |
| `Controls/PulseSweepEditorControl.cs` | 2026-10-20 19:21 UTC | `38c450fc9edc69ca68de91967f60ee6e06aaf4a2d57cf4df04f932fda1c2f9d9` |
| `Controls/ConstantGainDialog.cs` | 2026-08-14 13:21 UTC | `11e87bcdb5c6374aee51fdc39e156a7787bb051a6cc0d7e696939b2436e456ac` |
| `Helpers/DgvHelper.cs` | 2026-08-18 14:41 UTC | `45a3409d4969b659914430f1052a73a34d13553f441915ff57da784f9043695d` |
| `Services/PulsePlotService.cs` | 2026-08-14 13:22 UTC | `144ea5d95ca1866a11c4fa915dd808b60107ed2bc79d91ba39f5561ef96f4a82` |
Kopyalanırken yapılan tek değişiklik namespace (`PulseSignalGenerator.WinForms.*` → `AcousticMeasurements.WinForms.Psg.*`) ve dosya başlığı. C:\Repos'taki csproj'un `TvrDashboard.Core` referansı alınmadı, çünkü WinForms kodunda kullanılmıyor.

## Fork sonrası eklenenler (`[AM]`)

| Kontrol | Eklenen | Önceki geçici çözüm (kaldırıldı) |
|---|---|---|
| `PulseSegmentEditorControl` | `ShowSendTxButton`, `ShowGainCalibrationButtons`, `ShowGuidesButton` özellikleri; "Kılavuzlar" düğmesi (`ShowPulseGuides` ile eşli) | `PsgToolbar`: araç çubuğu düğmeleri metinle eşleniyordu |
| `PulseSweepEditorControl` | `GetSweepRows()`, `SetSweepRows(rows, sampleRate)`, `ClearAll()`, `SweepRowState`, "Hepsini Kaldır" düğmesi + `ShowClearAllButton` | `PsgSweepAccess`: özel alanlara yansıma (reflection) ile erişim |

Fork'taki varsayılanlar PSG ile aynı: düğmelerin hepsi görünür. `SignalEditorControl` "TX Gönder" ile PA/Filtre düğmelerini varsayılan olarak gizler.

## C:\Repos'taki PSG güncellemelerini almak

- **Domain/Application/Infrastructure değişiklikleri:** `Sync-CoreLibs.ps1` ile kendiliğinden gelir.
- **WinForms editör değişiklikleri:** Kendiliğinden **gelmez**. Gerekirse şöyle alınır:
  1. `Sync-CoreLibs.ps1` çalıştırın (C:\Repos → `_snapshot`).
  2. `_snapshot\PulseSignalGenerator\src\WinForms\…` ile `src\AcousticMeasurements.WinForms.Psg\…` dosyalarını karşılaştırın. Namespace satırları ve `[AM]` blokları beklenen farklardır.
  3. İstenen değişiklikleri elle taşıyın, yukarıdaki tabloyu güncelleyin.

`Sync-CoreLibs` hâlâ `lib\core\PulseSignalGenerator.WinForms.dll` üretir, ama bu repoda hiçbir proje onu kullanmaz ve NuGet paketine girmez.

## 26.12.05.8 — `TryPeekTxSignal(source)` [AM]

`PulseSegmentEditorControl.TryPeekTxSignal(TxAmplitudeSource)`: `BuildTxSignal`'ın **yan etkisiz** karşılığı. Doğrulama / çizim
yapmaz, `ValidationChanged` / `WaveformChanged` yaymaz; segmentlerin güncel örneklerinden ve son doğrulama sonucundan paket üretir
(geçersizse `null`). Neden: `BuildTxSignal` her çağrıda `ValidateAndRender()` çalıştırıp olay yayıyor; hazır olma değerlendirmesi
onu çağırınca olay → PlanChanged → değerlendirme → `BuildTxSignal` sonsuz döngüsü kuruluyordu (Tx Vp tablosu sürekli yenileniyordu).
