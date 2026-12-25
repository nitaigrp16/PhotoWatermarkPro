# Support — Photo Watermark Pro

**Developer:** NitaiStudio (Made in India)  
**Website:** https://www.nitaistudio.org  
**Support Email:** support@nitaistudio.org

## Before Contacting Support
1. Reproduce the issue and check **Settings → Open Diagnostics Logs** (`%LOCALAPPDATA%\NitaiStudio\PhotoWatermarkPro\logs`). Logs do not contain image contents or pixels.
2. Note your Windows version (10 or 11 x64), app version (`1.0.0`), input image format, and output format.
3. For batch failures, check the **Error** column inside Batch Watermark and try **Retry Failed**.

## Common Questions
- **Original images overwritten?** Never by default. Exports use a separate directory or append `_watermarked` / `(1)`.
- **Transparent PNG turned opaque in JPEG?** JPEG does not support alpha transparency; choose PNG, WEBP, or TIFF to preserve transparency.
- **Large images slow on 4 GB RAM PC?** Set **Settings → Batch Concurrency** to `1` and enable Resize if exporting thousands of high-MP photos.
