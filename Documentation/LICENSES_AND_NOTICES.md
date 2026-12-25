# Third-Party Licenses & Notices — Photo Watermark Pro

Photo Watermark Pro by NitaiStudio uses **only commercially permissive, royalty-free open-source libraries**. No GPL/AGPL dependencies and no revenue-capped split licenses (such as SixLabors.ImageSharp v3+/v4+) are used.

| Library | Version | License | Purpose | Commercial Redistribution |
| --- | --- | --- | --- | --- |
| SkiaSharp | 4.159.0 | MIT License | 2D rendering, JPEG/PNG/WEBP decode & encode | Permitted (retain copyright notice) |
| SkiaSharp.HarfBuzz | 4.159.0 | MIT License | HarfBuzz complex script text shaping (Bengali, Hindi, Latin) | Permitted (retain copyright notice) |
| SkiaSharp.NativeAssets.* | 4.159.0 | MIT License | Native Skia binaries (Win32 x64 & Linux x64) | Permitted (retain copyright notice) |
| Svg.Skia | 6.0.0 | MIT License | Safe vector SVG logo rendering (no JS/script package) | Permitted (retain copyright notice) |
| BitMiracle.LibTiff.NET | 2.4.660 | New BSD (BSD-3-Clause) | TIFF decoding & Deflate alpha encoding with DPI | Permitted (retain copyright notice) |
| MetadataExtractor | 2.10.0 | Apache-2.0 | Reading EXIF, IPTC, XMP, ICC, and camera metadata | Permitted (retain notice & Apache-2.0) |
| Microsoft.Data.Sqlite | 10.0.16 | MIT License | Local SQLite database provider | Permitted |
| Microsoft.Extensions.* | 10.0.16 | MIT License | Dependency injection & structured logging | Permitted |
| CommunityToolkit.Mvvm | 8.4.2 | MIT License | MVVM observable properties & relay commands | Permitted |
| xUnit / Test SDK / Coverlet | 2.9.3 / 18.13.0 | Apache-2.0 / MIT | Test-time only (not shipped in app) | N/A |

## License Decision Note
During architecture evaluation, **SixLabors.ImageSharp** was evaluated and deliberately **not selected** because v3/v4 uses the Six Labors Split License requiring paid commercial licensing above USD \$1M gross annual revenue. **SkiaSharp (MIT)** + **HarfBuzz (MIT)** + **Svg.Skia (MIT)** + **LibTiff.NET (New BSD)** + **MetadataExtractor (Apache-2.0)** provides unrestricted commercial distribution across all revenue tiers with native CPU performance suited for 4 GB RAM Windows PCs.
