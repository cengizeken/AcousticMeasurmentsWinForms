# lib/

- `core/` — `C:\Repos`'tan senkronlanan çekirdek DLL'ler. **Git'e girmez**; her makinede `tools/Sync-CoreLibs.ps1` ile üretilir.
- `MANIFEST.md` — son senkronun kaynak sürümü, tarih ve hash listesi (betik üretir, git'e girmez).

Çalışma anında uygulama, yüklenen çekirdek assembly sürümlerini kayıt manifestine ve rapora yazar (izlenebilirlik).
