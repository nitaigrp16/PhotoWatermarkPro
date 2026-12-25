# Photo Watermark Pro

**Protect. Brand. Publish.**  
*Professional Photo Watermarking, Branding & Batch Image Protection Software*  
**By NitaiStudio | Made in India**

- **Website:** https://www.nitaistudio.org
- **Support:** support@nitaistudio.org
- **Version:** 1.0.0
- **Platforms:** Windows 10 x64, Windows 11 x64

---

## Official Microsoft Store Identity

| Field | Value |
| --- | --- |
| Application Name | `Photo Watermark Pro` |
| Package/Identity/Name | `NitaiStudio.PhotoWatermarkPro` |
| Package/Identity/Publisher | `CN=BEDDC7D9-AC5D-4D93-AEC9-C98C64F43592` |
| PublisherDisplayName | `Nitai Studio` |
| Package Family Name (PFN) | `NitaiStudio.PhotoWatermarkPro_pd867tecq7eyy` |
| Package SID | `S-1-15-2-2983232094-4255784119-1985166702-3564308746-3441466309-1803982729-3026931854` |

---

## Key Features

- **Text Watermark Engine:** SkiaSharp + HarfBuzz shaped multi-line text (including Bengali, Hindi, Latin), installed font selector, bold/italic/underline, opacity, character & line spacing, word wrapping, rotation, drop shadow, stroke/outline, rounded background label, and gradient fill.
- **Logo & Image Watermark Engine:** Transparent PNG, WEBP, JPG, and safe vector SVG (no JavaScript engine) preserving original alpha channels, scaling, aspect ratio lock, rotation, silhouette outline glow, shadow, background card, border, and Brand Kit integration.
- **Repeating / Tiled Watermarks:** Diagonal, horizontal, vertical, and custom-angle repeating grids with dimension-consistent spacing across mixed image resolutions.
- **Advanced Positioning:** 9-point preset grid, custom X/Y normalized coordinates, pixel offsets, safe margin, direct mouse dragging on the live canvas, and magnetic snap-to-guides with visual center lines.
- **Memory-Aware Batch Processing:** Bounded concurrency (1–4 workers for 4 GB RAM PCs), folder import, per-item template assignment, filename templates (`{prefix}{name}{suffix}_{seq:000}`), Pause/Resume/Cancel/Retry Failed, Skip/AutoRename/Overwrite conflict handling.
- **WYSIWYG Before/After Preview:** Shared rendering pipeline for preview and final export, Split Slider, Side-by-Side, Original, Watermarked, Zoom/Pan, estimated vs actual file size, and full EXIF/IPTC/ICC metadata table.
- **Template Library & Brand Kit:** 7 built-in templates, full CRUD, schema-validated JSON import/export, and Brand Kit asset references (no binary duplication).
- **Non-Destructive Adjustments:** Resize, Crop, Rotate 90°/180°, Flip H/V, Brightness, Contrast, Saturation.
- **Real Format Export & Metadata Privacy:** Genuine encoders for JPEG, PNG, WEBP, BMP (24/32-bit), and TIFF (Deflate + alpha + DPI). Supports Preserve All, Remove GPS Only (scrubs TIFF GPS IFD pointer & entries), or Remove All metadata, plus ICC preservation.
- **Privacy-First:** 100% local image processing. No cloud uploads, no accounts, no ads, no subscriptions.

## Quick Architecture

- `src/PhotoWatermarkPro.Core` — Cross-platform .NET 10 engine (SkiaSharp, HarfBuzz, Svg.Skia, LibTiff.NET, MetadataExtractor, SQLite, DI, Logging, Localization).
- `src/PhotoWatermarkPro` — Native Windows 10/11 WPF x64 desktop UI (MVVM, Fluent Dark/Light/System themes, 14 functional screens).
- `Tests/PhotoWatermarkPro.Tests` — Automated xUnit test suite covering rendering, transparency, positioning, batch, codecs, metadata, templates, Brand Kit, projects, history, and undo/redo.
- `Installer/` — Official `AppxManifest.xml`, 36 MSIX Store visual assets, NSIS `.nsi`, Inno Setup `.iss`, PowerShell scripts, and manifest validator.
- `Documentation/` — Build, installation, user guide, privacy policy, third-party licenses, changelog, support, and Microsoft Store checklist.

See [Documentation/BUILD_INSTRUCTIONS.md](Documentation/BUILD_INSTRUCTIONS.md) to build and package.
