# Build Instructions — Photo Watermark Pro

## Prerequisites

### On Windows 10 / 11 x64 (Full Native Build, UI Testing, MSIX & Inno Setup)
- .NET 10 SDK (`10.0.x`)
- Windows 10/11 SDK (provides `makeappx.exe` and `signtool.exe`)
- Optional: Inno Setup 6 (`ISCC.exe`) or NSIS 3.x (`makensis.exe`)

### On Linux x64 (Core Tests, Cross-Compiled Release x64 WPF Publish & NSIS EXE)
- .NET 10 SDK (`10.0.x`) — WPF compiles via `<EnableWindowsTargeting>true</EnableWindowsTargeting>`
- `nsis` (`makensis`) for standalone Windows `.exe` installer generation
- `python3` for `Installer/validate-manifest.py`

## Commands

```bash
# 1. Run automated Core engine tests
dotnet test Tests/PhotoWatermarkPro.Tests/PhotoWatermarkPro.Tests.csproj -c Release

# 2. Validate Microsoft Store MSIX identity & assets
python3 Installer/validate-manifest.py

# 3. Publish Release win-x64 (framework-dependent or add --self-contained true)
dotnet publish src/PhotoWatermarkPro/PhotoWatermarkPro.csproj -c Release -r win-x64 --self-contained false -o publish/win-x64

# 4. Build standalone Windows EXE installer (NSIS, works on Linux & Windows)
makensis Installer/PhotoWatermarkPro.nsi
```

### Windows-Only MSIX Packaging & Signing
```powershell
# Generate unsigned MSIX (ready for Microsoft Store Partner Center upload)
./Installer/build-msix.ps1 -PublishDir "..\publish\win-x64"

# Or run the full Windows pipeline
./Installer/generate-installer.ps1
```
