# lib/

- `core/`: çekirdek DLL'ler. `tools/Sync-CoreLibs.ps1` bunları `_snapshot\` içinde derleyip buraya koyar. **Git'e girmez.**
- `MANIFEST.md`: kaynak sürüm, hash ve kopyalanan projeler listesi. Betik üretir, git'e girmez.

`C:\Repos`'a dokunulmaz. Uygulama çalışırken yüklenen çekirdek sürümlerini kayda ve rapora yazar.
