# Privacy Policy — Photo Watermark Pro

**Effective Date:** December 25, 2026  
**Publisher:** Nitai Studio (NitaiStudio)  
**Website:** https://www.nitaistudio.org  
**Support:** support@nitaistudio.org

Photo Watermark Pro is built with a strict **privacy-first, offline-first** architecture:

1. **Zero Image Uploads:** All image decoding, watermarking, editing, metadata processing, and encoding happen 100% locally on your Windows PC.
2. **Zero Account or Cloud Dependency:** No login, subscription, API key, or internet connection is required.
3. **Zero Ads or Tracking:** No advertising SDKs, analytics trackers, or telemetry beacons are included.
4. **Local Application Data Only:** Stored exclusively in `%LOCALAPPDATA%\NitaiStudio\PhotoWatermarkPro`:
   - `photowatermarkpro.db` (SQLite): processing history metadata (never image contents), templates, Brand Kit references.
   - `settings.json`: user preferences (theme, defaults, recent file paths).
   - `logs/`: rotating 14-day local diagnostic logs containing errors/timings only (never image pixels or contents).
   - `temp/`: temporary staging files deleted immediately after atomic export moves.
5. **GPS Privacy Protection:** Users can choose **Remove GPS Only** or **Remove All** metadata policies during export to scrub GPS coordinates before publishing images online.
