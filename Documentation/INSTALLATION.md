# Installation Guide — Photo Watermark Pro

## Option 1: Standalone EXE Installer (Windows 10 / 11 x64)
1. Download or locate `PhotoWatermarkPro-Setup-1.0.0-x64.exe`.
2. Double-click to launch the NitaiStudio setup wizard.
3. Accept the license/third-party notices and choose your install location (default: `%LOCALAPPDATA%\Programs\NitaiStudio\PhotoWatermarkPro` — no administrator privileges required).
4. Start Menu and Desktop shortcuts are created automatically, plus `.pwpproj` project file association.
5. Note: If the framework-dependent package is used, install the **.NET 10 Desktop Runtime (x64)** if prompted.

## Option 2: Microsoft Store (MSIX)
1. Install directly from Microsoft Store once published under publisher **Nitai Studio** (`NitaiStudio.PhotoWatermarkPro`), or sideload a signed `.msix` built via `Installer/build-msix.ps1`.

## Uninstallation
- **Standalone EXE:** Windows Settings → Apps → Installed apps → **Photo Watermark Pro** → Uninstall (or use the Start Menu uninstall shortcut). User settings and exported images are kept safe unless manually removed.
- **MSIX:** Right-click **Photo Watermark Pro** in Start Menu → Uninstall.
