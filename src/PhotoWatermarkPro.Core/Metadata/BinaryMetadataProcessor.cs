using System.Buffers.Binary;
using System.Text;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.Metadata;

/// <summary>
/// Extracted raw metadata segments from a source image so they can be re-injected
/// cleanly into JPEG, PNG, or WebP output files with optional GPS scrubbing and
/// EXIF orientation reset.
/// </summary>
public sealed class RawMetadataBundle
{
    public byte[]? ExifPayload { get; set; }     // Raw TIFF header bytes (without "Exif\0\0" prefix)
    public byte[]? XmpPayload { get; set; }      // Raw XMP XML bytes
    public byte[]? IccProfile { get; set; }      // Raw ICC profile bytes
    public byte[]? IptcApp13 { get; set; }       // JPEG APP13 payload ("Photoshop 3.0\0...")
    public List<(string Keyword, string Text)> PngTexts { get; set; } = new();
    public double DpiX { get; set; } = 96;
    public double DpiY { get; set; } = 96;
    public bool HasAny => ExifPayload is { Length: > 0 } || XmpPayload is { Length: > 0 } ||
                          IccProfile is { Length: > 0 } || IptcApp13 is { Length: > 0 } ||
                          PngTexts.Count > 0;
}

/// <summary>
/// Lossless binary metadata segment reader/writer for JPEG, PNG, and WebP.
/// Supports preserving metadata, stripping all metadata, scrubbing GPS IFD entries,
/// resetting orientation to 1 after pixel baking, and preserving ICC color profiles.
/// </summary>
public static class BinaryMetadataProcessor
{
    private static readonly byte[] JpegExifPrefix = Encoding.ASCII.GetBytes("Exif\0\0");
    private static readonly byte[] JpegXmpPrefix = Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0");
    private static readonly byte[] JpegIccPrefix = Encoding.ASCII.GetBytes("ICC_PROFILE\0");
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static RawMetadataBundle ExtractFromFile(string filePath)
    {
        var bundle = new RawMetadataBundle();
        if (!File.Exists(filePath)) return bundle;

        var bytes = File.ReadAllBytes(filePath);
        if (bytes.Length < 12) return bundle;

        if (bytes[0] == 0xFF && bytes[1] == 0xD8)
            ExtractJpeg(bytes, bundle);
        else if (StartsWith(bytes, PngSignature))
            ExtractPng(bytes, bundle);
        else if (IsWebP(bytes))
            ExtractWebP(bytes, bundle);

        return bundle;
    }

    public static byte[] ApplyToEncodedBytes(
        byte[] encodedBytes,
        SupportedImageFormat targetFormat,
        RawMetadataBundle? sourceMetadata,
        MetadataPolicy policy,
        bool preserveColorProfile,
        bool resetOrientationToNormal = true)
    {
        if (sourceMetadata is null || encodedBytes.Length < 12)
            return encodedBytes;

        bool keepMeta = policy != MetadataPolicy.RemoveAll;
        bool scrubGps = policy == MetadataPolicy.RemoveGpsOnly;
        bool keepIcc = preserveColorProfile && sourceMetadata.IccProfile is { Length: > 0 };

        if (!keepMeta && !keepIcc)
            return encodedBytes;

        var effective = new RawMetadataBundle
        {
            DpiX = sourceMetadata.DpiX,
            DpiY = sourceMetadata.DpiY,
            IccProfile = keepIcc ? sourceMetadata.IccProfile : null
        };

        if (keepMeta)
        {
            if (sourceMetadata.ExifPayload is { Length: > 8 })
            {
                var exifCopy = (byte[])sourceMetadata.ExifPayload.Clone();
                if (scrubGps) ScrubGpsFromTiff(exifCopy);
                if (resetOrientationToNormal) SetTiffOrientation(exifCopy, 1);
                effective.ExifPayload = exifCopy;
            }

            if (sourceMetadata.XmpPayload is { Length: > 0 })
            {
                effective.XmpPayload = scrubGps
                    ? ScrubGpsFromXmp(sourceMetadata.XmpPayload)
                    : sourceMetadata.XmpPayload;
            }

            if (!scrubGps && sourceMetadata.IptcApp13 is { Length: > 0 })
            {
                effective.IptcApp13 = sourceMetadata.IptcApp13;
            }

            foreach (var txt in sourceMetadata.PngTexts)
            {
                if (scrubGps && txt.Keyword.Contains("gps", StringComparison.OrdinalIgnoreCase))
                    continue;
                effective.PngTexts.Add(txt);
            }
        }

        if (!effective.HasAny) return encodedBytes;

        return targetFormat switch
        {
            SupportedImageFormat.Jpeg => InjectJpeg(encodedBytes, effective),
            SupportedImageFormat.Png => InjectPng(encodedBytes, effective),
            SupportedImageFormat.WebP => InjectWebP(encodedBytes, effective),
            _ => encodedBytes
        };
    }

    public static void ScrubGpsFromTiff(byte[] tiff)
    {
        if (tiff.Length < 8) return;
        bool isLittle = tiff[0] == (byte)'I' && tiff[1] == (byte)'I';
        bool isBig = tiff[0] == (byte)'M' && tiff[1] == (byte)'M';
        if (!isLittle && !isBig) return;

        ushort magic = ReadU16(tiff, 2, isLittle);
        if (magic != 42) return;

        uint ifd0Offset = ReadU32(tiff, 4, isLittle);
        if (ifd0Offset >= tiff.Length - 2) return;

        ushort entryCount = ReadU16(tiff, (int)ifd0Offset, isLittle);
        int cursor = (int)ifd0Offset + 2;

        for (int i = 0; i < entryCount && cursor + 12 <= tiff.Length; i++, cursor += 12)
        {
            ushort tag = ReadU16(tiff, cursor, isLittle);
            if (tag == 0x8825) // GPSInfoIFDPointer
            {
                uint gpsOffset = ReadU32(tiff, cursor + 8, isLittle);
                // Zero out the GPS IFD entries and pointer target
                if (gpsOffset > 0 && gpsOffset + 2 <= tiff.Length)
                {
                    ushort gpsCount = ReadU16(tiff, (int)gpsOffset, isLittle);
                    int gpsCursor = (int)gpsOffset + 2;
                    for (int g = 0; g < gpsCount && gpsCursor + 12 <= tiff.Length; g++, gpsCursor += 12)
                    {
                        ushort type = ReadU16(tiff, gpsCursor + 2, isLittle);
                        uint count = ReadU32(tiff, gpsCursor + 4, isLittle);
                        int byteLen = TypeSize(type) * (int)Math.Min(count, 256);
                        if (byteLen > 4)
                        {
                            uint valOffset = ReadU32(tiff, gpsCursor + 8, isLittle);
                            if (valOffset + byteLen <= tiff.Length)
                                Array.Clear(tiff, (int)valOffset, byteLen);
                        }
                        Array.Clear(tiff, gpsCursor, 12);
                    }
                    tiff[gpsOffset] = 0;
                    tiff[gpsOffset + 1] = 0;
                }
                // Replace tag ID with harmless zeroed tag + zero value offset so decoders never see GPS IFD
                Array.Clear(tiff, cursor, 12);
            }
        }
    }

    public static void SetTiffOrientation(byte[] tiff, ushort orientation)
    {
        if (tiff.Length < 8) return;
        bool isLittle = tiff[0] == (byte)'I' && tiff[1] == (byte)'I';
        bool isBig = tiff[0] == (byte)'M' && tiff[1] == (byte)'M';
        if (!isLittle && !isBig) return;

        uint ifd0Offset = ReadU32(tiff, 4, isLittle);
        if (ifd0Offset >= tiff.Length - 2) return;

        ushort entryCount = ReadU16(tiff, (int)ifd0Offset, isLittle);
        int cursor = (int)ifd0Offset + 2;

        for (int i = 0; i < entryCount && cursor + 12 <= tiff.Length; i++, cursor += 12)
        {
            ushort tag = ReadU16(tiff, cursor, isLittle);
            if (tag == 0x0112) // Orientation
            {
                WriteU16(tiff, cursor + 8, orientation, isLittle);
                break;
            }
        }
    }

    private static byte[] ScrubGpsFromXmp(byte[] xmp)
    {
        var text = Encoding.UTF8.GetString(xmp);
        // Remove GPS XML attributes/elements cleanly
        var lines = text.Split('\n')
            .Where(l => !l.Contains("exif:GPS", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var cleaned = string.Join('\n', lines);
        return Encoding.UTF8.GetBytes(cleaned);
    }

    #region JPEG
    private static void ExtractJpeg(byte[] data, RawMetadataBundle bundle)
    {
        var iccChunks = new SortedDictionary<int, byte[]>();
        int pos = 2;
        while (pos + 4 <= data.Length)
        {
            if (data[pos] != 0xFF) break;
            byte marker = data[pos + 1];
            if (marker == 0xDA || marker == 0xD9) break; // SOS or EOI
            if (marker == 0xFF) { pos++; continue; }
            if (marker is >= 0xD0 and <= 0xD7 || marker == 0x01) { pos += 2; continue; }

            int segLen = (data[pos + 2] << 8) | data[pos + 3];
            int payloadStart = pos + 4;
            int payloadLen = segLen - 2;
            if (payloadLen < 0 || payloadStart + payloadLen > data.Length) break;

            var payload = data.AsSpan(payloadStart, payloadLen);

            if (marker == 0xE1)
            {
                if (payload.StartsWith(JpegExifPrefix) && bundle.ExifPayload is null)
                    bundle.ExifPayload = payload[JpegExifPrefix.Length..].ToArray();
                else if (payload.StartsWith(JpegXmpPrefix) && bundle.XmpPayload is null)
                    bundle.XmpPayload = payload[JpegXmpPrefix.Length..].ToArray();
            }
            else if (marker == 0xE2 && payload.StartsWith(JpegIccPrefix) && payload.Length > JpegIccPrefix.Length + 2)
            {
                int seqNo = payload[JpegIccPrefix.Length];
                iccChunks[seqNo] = payload[(JpegIccPrefix.Length + 2)..].ToArray();
            }
            else if (marker == 0xED && bundle.IptcApp13 is null)
            {
                bundle.IptcApp13 = payload.ToArray();
            }

            pos = payloadStart + payloadLen;
        }

        if (iccChunks.Count > 0)
        {
            using var ms = new MemoryStream();
            foreach (var chunk in iccChunks.Values)
                ms.Write(chunk);
            bundle.IccProfile = ms.ToArray();
        }
    }

    private static byte[] InjectJpeg(byte[] jpeg, RawMetadataBundle meta)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) return jpeg;

        // Skip Skia's own APP0/APP1/APP2/APP13 headers only if replacing the same segment type
        int bodyStart = 2;
        using var prefixSegments = new MemoryStream();
        using var retainedHeaders = new MemoryStream();

        int pos = 2;
        while (pos + 4 <= jpeg.Length && jpeg[pos] == 0xFF)
        {
            byte marker = jpeg[pos + 1];
            if (marker == 0xDA || marker == 0xD9) break;
            if (marker == 0xFF) { pos++; continue; }
            int segLen = (jpeg[pos + 2] << 8) | jpeg[pos + 3];
            int totalSegLen = 2 + segLen;
            if (pos + totalSegLen > jpeg.Length) break;

            bool drop = false;
            if (marker == 0xE1 && meta.ExifPayload is not null &&
                jpeg.AsSpan(pos + 4, Math.Min(6, segLen - 2)).StartsWith(JpegExifPrefix))
                drop = true;
            if (marker == 0xE1 && meta.XmpPayload is not null &&
                jpeg.AsSpan(pos + 4, Math.Min(JpegXmpPrefix.Length, segLen - 2)).StartsWith(JpegXmpPrefix))
                drop = true;
            if (marker == 0xE2 && meta.IccProfile is not null &&
                jpeg.AsSpan(pos + 4, Math.Min(JpegIccPrefix.Length, segLen - 2)).StartsWith(JpegIccPrefix))
                drop = true;
            if (marker == 0xED && meta.IptcApp13 is not null)
                drop = true;

            if (!drop)
                retainedHeaders.Write(jpeg, pos, totalSegLen);

            pos += totalSegLen;
            bodyStart = pos;
            if (marker != 0xE0 && marker != 0xE1 && marker != 0xE2 && marker != 0xED)
                break;
        }

        // Write EXIF APP1
        if (meta.ExifPayload is { Length: > 0 } && meta.ExifPayload.Length + JpegExifPrefix.Length <= 65533)
        {
            WriteJpegSegment(prefixSegments, 0xE1, JpegExifPrefix, meta.ExifPayload);
        }
        // Write XMP APP1
        if (meta.XmpPayload is { Length: > 0 } && meta.XmpPayload.Length + JpegXmpPrefix.Length <= 65533)
        {
            WriteJpegSegment(prefixSegments, 0xE1, JpegXmpPrefix, meta.XmpPayload);
        }
        // Write ICC APP2 chunks (max 65519 bytes per chunk)
        if (meta.IccProfile is { Length: > 0 })
        {
            const int maxChunk = 65000;
            int totalChunks = (int)Math.Ceiling(meta.IccProfile.Length / (double)maxChunk);
            if (totalChunks <= 255)
            {
                for (int i = 0; i < totalChunks; i++)
                {
                    int offset = i * maxChunk;
                    int len = Math.Min(maxChunk, meta.IccProfile.Length - offset);
                    var header = new byte[JpegIccPrefix.Length + 2];
                    JpegIccPrefix.CopyTo(header, 0);
                    header[^2] = (byte)(i + 1);
                    header[^1] = (byte)totalChunks;
                    WriteJpegSegment(prefixSegments, 0xE2, header, meta.IccProfile.AsSpan(offset, len));
                }
            }
        }
        // Write IPTC APP13
        if (meta.IptcApp13 is { Length: > 0 and <= 65533 })
        {
            WriteJpegSegment(prefixSegments, 0xED, ReadOnlySpan<byte>.Empty, meta.IptcApp13);
        }

        using var output = new MemoryStream(jpeg.Length + (int)prefixSegments.Length);
        output.WriteByte(0xFF);
        output.WriteByte(0xD8);
        retainedHeaders.WriteTo(output);
        prefixSegments.WriteTo(output);
        output.Write(jpeg, bodyStart, jpeg.Length - bodyStart);
        return output.ToArray();
    }

    private static void WriteJpegSegment(Stream target, byte marker, ReadOnlySpan<byte> prefix, ReadOnlySpan<byte> payload)
    {
        int len = prefix.Length + payload.Length + 2;
        target.WriteByte(0xFF);
        target.WriteByte(marker);
        target.WriteByte((byte)((len >> 8) & 0xFF));
        target.WriteByte((byte)(len & 0xFF));
        if (!prefix.IsEmpty) target.Write(prefix);
        if (!payload.IsEmpty) target.Write(payload);
    }
    #endregion

    #region PNG
    private static void ExtractPng(byte[] data, RawMetadataBundle bundle)
    {
        int pos = 8;
        while (pos + 12 <= data.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4));
            var type = Encoding.ASCII.GetString(data, pos + 4, 4);
            int dataStart = pos + 8;
            if (dataStart + len + 4 > data.Length) break;
            var payload = data.AsSpan(dataStart, (int)len);

            if (type == "eXIf" && bundle.ExifPayload is null)
            {
                bundle.ExifPayload = payload.ToArray();
            }
            else if (type == "iCCP" && bundle.IccProfile is null)
            {
                int nullIdx = payload.IndexOf((byte)0);
                if (nullIdx >= 0 && nullIdx + 2 < payload.Length && payload[nullIdx + 1] == 0)
                {
                    try
                    {
                        using var input = new MemoryStream(payload[(nullIdx + 2)..].ToArray());
                        using var zlib = new System.IO.Compression.ZLibStream(input, System.IO.Compression.CompressionMode.Decompress);
                        using var outMs = new MemoryStream();
                        zlib.CopyTo(outMs);
                        bundle.IccProfile = outMs.ToArray();
                    }
                    catch { /* ignore malformed ICC */ }
                }
            }
            else if (type == "tEXt")
            {
                int nullIdx = payload.IndexOf((byte)0);
                if (nullIdx > 0 && nullIdx < payload.Length)
                {
                    var key = Encoding.Latin1.GetString(payload[..nullIdx]);
                    var val = Encoding.Latin1.GetString(payload[(nullIdx + 1)..]);
                    bundle.PngTexts.Add((key, val));
                }
            }
            else if (type == "pHYs" && len == 9)
            {
                uint xppm = BinaryPrimitives.ReadUInt32BigEndian(payload[..4]);
                uint yppm = BinaryPrimitives.ReadUInt32BigEndian(payload.Slice(4, 4));
                if (payload[8] == 1 && xppm > 0 && yppm > 0)
                {
                    bundle.DpiX = Math.Round(xppm * 0.0254, 1);
                    bundle.DpiY = Math.Round(yppm * 0.0254, 1);
                }
            }
            else if (type == "IEND")
            {
                break;
            }

            pos = dataStart + (int)len + 4;
        }
    }

    private static byte[] InjectPng(byte[] png, RawMetadataBundle meta)
    {
        if (!StartsWith(png, PngSignature) || png.Length < 33) return png;

        using var outMs = new MemoryStream(png.Length + 4096);
        outMs.Write(PngSignature);

        int pos = 8;
        bool injected = false;
        while (pos + 12 <= png.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(pos, 4));
            string type = Encoding.ASCII.GetString(png, pos + 4, 4);
            int totalChunkLen = (int)len + 12;
            if (pos + totalChunkLen > png.Length) break;

            // Drop duplicate chunks we are re-injecting
            bool skip = (type == "eXIf" && meta.ExifPayload is not null) ||
                        (type == "iCCP" && meta.IccProfile is not null);
            if (!skip)
                outMs.Write(png, pos, totalChunkLen);

            if (type == "IHDR" && !injected)
            {
                injected = true;
                if (meta.IccProfile is { Length: > 0 })
                {
                    using var compMs = new MemoryStream();
                    using (var z = new System.IO.Compression.ZLibStream(compMs, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
                        z.Write(meta.IccProfile);
                    var profileName = Encoding.Latin1.GetBytes("ICC Profile");
                    var iccpPayload = new byte[profileName.Length + 2 + compMs.Length];
                    profileName.CopyTo(iccpPayload, 0);
                    iccpPayload[profileName.Length] = 0;
                    iccpPayload[profileName.Length + 1] = 0;
                    compMs.ToArray().CopyTo(iccpPayload, profileName.Length + 2);
                    WritePngChunk(outMs, "iCCP", iccpPayload);
                }

                if (meta.ExifPayload is { Length: > 0 })
                    WritePngChunk(outMs, "eXIf", meta.ExifPayload);

                foreach (var (k, v) in meta.PngTexts.Take(32))
                {
                    var keyBytes = Encoding.Latin1.GetBytes(k);
                    var valBytes = Encoding.Latin1.GetBytes(v);
                    var payload = new byte[keyBytes.Length + 1 + valBytes.Length];
                    keyBytes.CopyTo(payload, 0);
                    valBytes.CopyTo(payload, keyBytes.Length + 1);
                    WritePngChunk(outMs, "tEXt", payload);
                }
            }

            pos += totalChunkLen;
            if (type == "IEND") break;
        }

        return outMs.ToArray();
    }

    private static void WritePngChunk(Stream target, string type, ReadOnlySpan<byte> payload)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(lenBytes, (uint)payload.Length);
        var typeBytes = Encoding.ASCII.GetBytes(type);

        var crcData = new byte[4 + payload.Length];
        typeBytes.CopyTo(crcData, 0);
        payload.CopyTo(crcData.AsSpan(4));
        uint crc = ComputeCrc32(crcData);

        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);

        target.Write(lenBytes);
        target.Write(typeBytes);
        target.Write(payload);
        target.Write(crcBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
        }
        return ~crc;
    }
    #endregion

    #region WebP
    private static bool IsWebP(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 12 &&
        bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F' &&
        bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';

    private static void ExtractWebP(byte[] data, RawMetadataBundle bundle)
    {
        int pos = 12;
        while (pos + 8 <= data.Length)
        {
            var fourcc = Encoding.ASCII.GetString(data, pos, 4);
            uint len = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos + 4, 4));
            int payloadStart = pos + 8;
            if (payloadStart + len > data.Length) break;
            var payload = data.AsSpan(payloadStart, (int)len);

            if (fourcc == "EXIF" && bundle.ExifPayload is null)
            {
                // Some encoders prepend "Exif\0\0" inside WebP EXIF chunks
                bundle.ExifPayload = payload.StartsWith(JpegExifPrefix)
                    ? payload[JpegExifPrefix.Length..].ToArray()
                    : payload.ToArray();
            }
            else if (fourcc == "ICCP" && bundle.IccProfile is null)
            {
                bundle.IccProfile = payload.ToArray();
            }
            else if (fourcc == "XMP " && bundle.XmpPayload is null)
            {
                bundle.XmpPayload = payload.ToArray();
            }

            pos = payloadStart + (int)len + ((int)len & 1);
        }
    }

    private static byte[] InjectWebP(byte[] webp, RawMetadataBundle meta)
    {
        if (!IsWebP(webp)) return webp;

        var chunks = new List<(string FourCc, byte[] Payload)>();
        bool hasAlpha = false;
        int width = 0, height = 0;

        int pos = 12;
        while (pos + 8 <= webp.Length)
        {
            var fourcc = Encoding.ASCII.GetString(webp, pos, 4);
            uint len = BinaryPrimitives.ReadUInt32LittleEndian(webp.AsSpan(pos + 4, 4));
            int payloadStart = pos + 8;
            if (payloadStart + len > webp.Length) break;
            var payload = webp.AsSpan(payloadStart, (int)len).ToArray();

            if (fourcc == "VP8X" && payload.Length >= 10)
            {
                hasAlpha = (payload[0] & 0x10) != 0;
                width = (payload[4] | (payload[5] << 8) | (payload[6] << 16)) + 1;
                height = (payload[7] | (payload[8] << 8) | (payload[9] << 16)) + 1;
            }
            else if (fourcc == "ALPH")
            {
                hasAlpha = true;
                chunks.Add((fourcc, payload));
            }
            else if (fourcc is "EXIF" or "ICCP" or "XMP ")
            {
                // replaced below
            }
            else
            {
                if (width == 0 && height == 0)
                {
                    if (fourcc == "VP8L" && payload.Length >= 5 && payload[0] == 0x2F)
                    {
                        uint bits = BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(1, 4));
                        width = (int)(bits & 0x3FFF) + 1;
                        height = (int)((bits >> 14) & 0x3FFF) + 1;
                        hasAlpha = ((bits >> 28) & 1) == 1;
                    }
                    else if (fourcc == "VP8 " && payload.Length >= 10 && payload[3] == 0x9D && payload[4] == 0x01 && payload[5] == 0x2A)
                    {
                        width = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(6, 2)) & 0x3FFF;
                        height = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(8, 2)) & 0x3FFF;
                    }
                }
                chunks.Add((fourcc, payload));
            }

            pos = payloadStart + (int)len + ((int)len & 1);
        }

        if (width <= 0 || height <= 0) return webp;

        byte flags = 0;
        if (hasAlpha) flags |= 0x10;
        if (meta.IccProfile is { Length: > 0 }) flags |= 0x20;
        if (meta.ExifPayload is { Length: > 0 }) flags |= 0x08;
        if (meta.XmpPayload is { Length: > 0 }) flags |= 0x04;

        var vp8x = new byte[10];
        vp8x[0] = flags;
        int wMinus = width - 1;
        int hMinus = height - 1;
        vp8x[4] = (byte)(wMinus & 0xFF);
        vp8x[5] = (byte)((wMinus >> 8) & 0xFF);
        vp8x[6] = (byte)((wMinus >> 16) & 0xFF);
        vp8x[7] = (byte)(hMinus & 0xFF);
        vp8x[8] = (byte)((hMinus >> 8) & 0xFF);
        vp8x[9] = (byte)((hMinus >> 16) & 0xFF);

        using var riffBody = new MemoryStream(webp.Length + 4096);
        riffBody.Write(Encoding.ASCII.GetBytes("WEBP"));
        WriteRiffChunk(riffBody, "VP8X", vp8x);
        if (meta.IccProfile is { Length: > 0 })
            WriteRiffChunk(riffBody, "ICCP", meta.IccProfile);
        foreach (var (fourcc, payload) in chunks)
            WriteRiffChunk(riffBody, fourcc, payload);
        if (meta.ExifPayload is { Length: > 0 })
            WriteRiffChunk(riffBody, "EXIF", meta.ExifPayload);
        if (meta.XmpPayload is { Length: > 0 })
            WriteRiffChunk(riffBody, "XMP ", meta.XmpPayload);

        var body = riffBody.ToArray();
        var result = new byte[8 + body.Length];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(result, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), (uint)body.Length);
        body.CopyTo(result, 8);
        return result;
    }

    private static void WriteRiffChunk(Stream target, string fourcc, byte[] payload)
    {
        target.Write(Encoding.ASCII.GetBytes(fourcc));
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(lenBytes, (uint)payload.Length);
        target.Write(lenBytes);
        target.Write(payload);
        if ((payload.Length & 1) == 1)
            target.WriteByte(0);
    }
    #endregion

    private static bool StartsWith(byte[] data, byte[] prefix) =>
        data.Length >= prefix.Length && data.AsSpan(0, prefix.Length).SequenceEqual(prefix);

    private static ushort ReadU16(byte[] buf, int offset, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(offset, 2))
               : BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(offset, 2));

    private static uint ReadU32(byte[] buf, int offset, bool little) =>
        little ? BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(offset, 4))
               : BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4));

    private static void WriteU16(byte[] buf, int offset, ushort val, bool little)
    {
        if (little) BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(offset, 2), val);
        else BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(offset, 2), val);
    }

    private static int TypeSize(ushort tiffType) => tiffType switch
    {
        1 or 2 or 6 or 7 => 1,
        3 or 8 => 2,
        4 or 9 or 11 => 4,
        5 or 10 or 12 => 8,
        _ => 1
    };
}
