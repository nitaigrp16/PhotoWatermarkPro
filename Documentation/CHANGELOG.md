# Changelog — Photo Watermark Pro

## [1.0.0] — 2026-12-25
### Added
- Complete native Windows 10/11 WPF x64 desktop application with Fluent Dark, Light, and System themes.
- All 14 functional navigation screens: Dashboard, Watermark Editor, Text Watermark, Logo Watermark, Image Watermark, Batch Watermark, Repeating Watermark, Template Library, Brand Kit, Image Preview, Processing History, Settings, Help & Support, and About.
- Shared WYSIWYG SkiaSharp + HarfBuzz watermarking pipeline matching live preview and final export pixel-for-pixel.
- Full text effects (multi-line, fonts, weight, bold, italic, underline, opacity, letter/line spacing, wrap, shadow, stroke, rounded label background, linear gradient).
- Alpha-preserving logo/image watermarking with safe SVG vector rendering (`Svg.Skia`), silhouette outline, shadow, border, and background card.
- Diagonal/horizontal/vertical/custom-angle repeating pattern engine with proportional resolution scaling.
- Memory-aware bounded-concurrency batch processing engine with Pause, Resume, Cancel, Retry Failed, Skip/AutoRename/Overwrite, and per-item template assignment.
- Real encoding for JPEG, PNG, WEBP, BMP (24/32-bit), and TIFF (Deflate + alpha + DPI).
- Lossless binary metadata preservation for JPEG/PNG/WebP with TIFF GPS IFD scrubbing and orientation reset.
- 7 built-in templates, JSON import/export with schema validation, Brand Kit manager, `.pwpproj` projects, bounded undo/redo, SQLite processing history, and 6-language localization JSON infrastructure.
- Official Microsoft Store identity (`NitaiStudio.PhotoWatermarkPro`), 36 MSIX visual assets, NSIS Windows x64 installer, and Inno Setup script.
