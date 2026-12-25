# Microsoft Store Submission Checklist — Photo Watermark Pro

## Official Identity (Verified)
- [x] Application Name: `Photo Watermark Pro`
- [x] Package/Identity/Name: `NitaiStudio.PhotoWatermarkPro`
- [x] Package/Identity/Publisher: `CN=BEDDC7D9-ACD5-4D93-AEC9-C98C64F43592`
- [x] PublisherDisplayName: `Nitai Studio`
- [x] Package Family Name (PFN): `NitaiStudio.PhotoWatermarkPro_pd867tecq7eyy`
- [x] Package SID: `S-1-15-2-2983232094-4255784119-1985166702-3564308746-3441466309-1803982729-3026931854`
- [x] Architecture: `x64` (`Windows.Desktop`, MinVersion `10.0.17763.0`)
- [x] Capability: `runFullTrust` (declared in `AppxManifest.xml` — justify in Partner Center as local file/photo desktop editor)

## Visual Assets & Packaging
- [x] Multi-resolution `.ico` (16/24/32/48/64/128/256)
- [x] `StoreLogo`, `Square44x44Logo` (+ targetsize/unplated), `Square71x71Logo`, `Square150x150Logo`, `Wide310x150Logo`, `Square310x310Logo`, `SplashScreen` generated in `Installer/Package/Assets/`
- [x] Privacy Policy documented (`Documentation/PRIVACY_POLICY.md`)
- [x] Third-party commercial licenses verified (`Documentation/LICENSES_AND_NOTICES.md`)
- [ ] Run `Installer/build-msix.ps1` on Windows 10/11 (or push to GitHub Actions `windows-latest`) to produce `PhotoWatermarkPro-1.0.0-x64.msix` via `makeappx.exe`
- [ ] Run Windows App Certification Kit (WACK) on Windows 10/11
- [ ] Capture live WPF screenshots on Windows 10/11 for Partner Center Store listing
- [ ] Submit `.msix` + privacy policy URL (`https://www.nitaistudio.org/privacy`) in Microsoft Partner Center
