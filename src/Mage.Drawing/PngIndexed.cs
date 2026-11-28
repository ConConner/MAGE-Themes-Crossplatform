using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;

namespace mage.Drawing;

/// <summary>
/// Own PNG reader / writer for palette (colour type 3) images, because GDI+ saves 4bpp / 8bpp indexed bitmaps as
/// palette PNGs and decodes palette PNGs to indexed bitmaps (StbImageSharp can do neither). Non-palette PNGs,
/// interlaced palette PNGs and anything unexpected are left to the generic (32bpp) path.
/// </summary>
internal static class PngIndexed
{
    private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    // ------------------------------------------------------------------ CRC32

    private static readonly uint[] CrcTable = MakeCrcTable();
    private static uint[] MakeCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }
    internal static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte b in type) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        foreach (byte b in data) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    // ------------------------------------------------------------------ encoder

    /// <summary>Writes a 4bpp / 8bpp indexed bitmap as palette PNG (bit depth 4 / 8, PLTE and tRNS when needed).</summary>
    public static void Write(Bitmap bmp, Stream stream)
    {
        int w = bmp.Width, h = bmp.Height;
        bool fourBpp = bmp.PixelFormat == PixelFormat.Format4bppIndexed;
        int bitDepth = fourBpp ? 4 : 8;
        int rowBytes = fourBpp ? (w + 1) / 2 : w;
        uint[] pal = bmp.PaletteArgb;
        byte[] data = bmp.Data;
        int stride = bmp.Stride;

        stream.Write(Signature);
        var ihdr = new byte[13];
        WriteBE(ihdr, 0, (uint)w); WriteBE(ihdr, 4, (uint)h);
        ihdr[8] = (byte)bitDepth; ihdr[9] = 3; // colour type 3, deflate, adaptive filtering, no interlace
        WriteChunk(stream, "IHDR", ihdr);

        var plte = new byte[pal.Length * 3];
        int lastAlpha = -1;
        for (int i = 0; i < pal.Length; i++)
        {
            plte[i * 3] = (byte)(pal[i] >> 16); plte[i * 3 + 1] = (byte)(pal[i] >> 8); plte[i * 3 + 2] = (byte)pal[i];
            if ((pal[i] >> 24) != 255) lastAlpha = i;
        }
        WriteChunk(stream, "PLTE", plte);
        if (lastAlpha >= 0)
        {
            var trns = new byte[lastAlpha + 1];
            for (int i = 0; i <= lastAlpha; i++) trns[i] = (byte)(pal[i] >> 24);
            WriteChunk(stream, "tRNS", trns);
        }

        // filtered scanlines, filter type chosen per row by the minimum sum of absolute values heuristic
        var raw = new byte[(rowBytes + 1) * h];
        var cand = new byte[5][];
        for (int i = 0; i < 5; i++) cand[i] = new byte[rowBytes];
        var zero = new byte[rowBytes];
        for (int y = 0; y < h; y++)
        {
            var cur = new ReadOnlySpan<byte>(data, y * stride, rowBytes);
            var prev = y == 0 ? zero : new ReadOnlySpan<byte>(data, (y - 1) * stride, rowBytes).ToArray();
            int best = 0; long bestSum = long.MaxValue;
            for (int f = 0; f < 5; f++)
            {
                var o = cand[f];
                for (int x = 0; x < rowBytes; x++)
                {
                    int a = x > 0 ? cur[x - 1] : 0, b = prev[x], c = x > 0 ? prev[x - 1] : 0;
                    int pred = f switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) >> 1, _ => Paeth(a, b, c) };
                    o[x] = (byte)(cur[x] - pred);
                }
                long sum = 0;
                for (int x = 0; x < rowBytes; x++) sum += Math.Abs((int)(sbyte)o[x]);
                if (sum < bestSum) { bestSum = sum; best = f; }
            }
            raw[y * (rowBytes + 1)] = (byte)best;
            Buffer.BlockCopy(cand[best], 0, raw, y * (rowBytes + 1) + 1, rowBytes);
        }
        using (var ms = new MemoryStream())
        {
            using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
            WriteChunk(stream, "IDAT", ms.ToArray());
        }
        WriteChunk(stream, "IEND", Array.Empty<byte>());
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void WriteBE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        var head = new byte[8];
        WriteBE(head, 0, (uint)data.Length);
        for (int i = 0; i < 4; i++) head[4 + i] = (byte)type[i];
        s.Write(head);
        s.Write(data);
        var crc = new byte[4];
        WriteBE(crc, 0, Crc32(head.AsSpan(4, 4), data));
        s.Write(crc);
    }

    // ------------------------------------------------------------------ decoder

    /// <summary>Decodes a non-interlaced palette PNG (bit depth 1, 2, 4, 8) to a 4bpp / 8bpp indexed bitmap.
    /// Returns null when the data is not such a PNG (the caller then uses the generic decoder).</summary>
    public static Bitmap TryDecode(byte[] png)
    {
        try { return DecodeCore(png); }
        catch (Exception ex) when (ex is InvalidDataException or IndexOutOfRangeException or ArgumentException or OverflowException) { return null; }
    }

    private static uint ReadBE(byte[] b, int o) => ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

    private static Bitmap DecodeCore(byte[] png)
    {
        if (png == null || png.Length < 8 + 25) return null;
        for (int i = 0; i < 8; i++) if (png[i] != Signature[i]) return null;

        int pos = 8;
        int w = 0, h = 0, bitDepth = 0, colorType = -1, interlace = 0;
        byte[] plte = null, trns = null;
        var idat = new MemoryStream();
        bool haveIhdr = false, sawIend = false;
        while (pos + 12 <= png.Length)
        {
            long len = ReadBE(png, pos);
            if (len > png.Length - pos - 12) throw new InvalidDataException();
            string type = new string(new[] { (char)png[pos + 4], (char)png[pos + 5], (char)png[pos + 6], (char)png[pos + 7] });
            int dp = pos + 8, dl = (int)len;
            switch (type)
            {
                case "IHDR":
                    if (dl < 13) throw new InvalidDataException();
                    w = (int)ReadBE(png, dp); h = (int)ReadBE(png, dp + 4);
                    bitDepth = png[dp + 8]; colorType = png[dp + 9]; interlace = png[dp + 12];
                    if (png[dp + 10] != 0 || png[dp + 11] != 0) return null;
                    haveIhdr = true;
                    if (colorType != 3) return null; // not a palette image: leave it to the generic decoder
                    break;
                case "PLTE": plte = new byte[dl]; Buffer.BlockCopy(png, dp, plte, 0, dl); break;
                case "tRNS": trns = new byte[dl]; Buffer.BlockCopy(png, dp, trns, 0, dl); break;
                case "IDAT": idat.Write(png, dp, dl); break;
            }
            pos += 12 + dl;
            if (type == "IEND") { sawIend = true; break; }
        }
        if (!haveIhdr || colorType != 3 || interlace != 0 || plte == null) return null;
        if (w <= 0 || h <= 0 || (bitDepth != 1 && bitDepth != 2 && bitDepth != 4 && bitDepth != 8)) return null;
        _ = sawIend;

        int rowBytes = (int)(((long)w * bitDepth + 7) / 8);
        long expected = (long)(rowBytes + 1) * h;
        if (expected > int.MaxValue / 2) return null;
        var raw = new byte[expected];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress))
        {
            int got = 0;
            while (got < raw.Length)
            {
                int n = z.Read(raw, got, raw.Length - got);
                if (n <= 0) throw new InvalidDataException("Truncated PNG image data.");
                got += n;
            }
        }

        // unfilter in place (bytes per pixel is 1 for palette images)
        for (int y = 0; y < h; y++)
        {
            int ro = y * (rowBytes + 1), po = ro - (rowBytes + 1);
            int ft = raw[ro];
            if (ft > 4) throw new InvalidDataException("Bad PNG filter type.");
            for (int x = 0; x < rowBytes; x++)
            {
                int i = ro + 1 + x;
                int a = x > 0 ? raw[i - 1] : 0;
                int b = y > 0 ? raw[po + 1 + x] : 0;
                int c = x > 0 && y > 0 ? raw[po + x] : 0;
                int pred = ft switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) >> 1, _ => Paeth(a, b, c) };
                raw[i] = (byte)(raw[i] + pred);
            }
        }

        var fmt = bitDepth == 8 ? PixelFormat.Format8bppIndexed : PixelFormat.Format4bppIndexed;
        var bmp = new Bitmap(w, h, fmt);
        byte[] dst = bmp.Data;
        int ds = bmp.Stride;
        for (int y = 0; y < h; y++)
        {
            int ro = y * (rowBytes + 1) + 1;
            int d = y * ds;
            switch (bitDepth)
            {
                case 8: Buffer.BlockCopy(raw, ro, dst, d, w); break;
                case 4: Buffer.BlockCopy(raw, ro, dst, d, rowBytes); break; // same layout, high nibble = left pixel
                default:
                    {
                        int mask = (1 << bitDepth) - 1;
                        for (int x = 0; x < w; x++)
                        {
                            int bit = x * bitDepth;
                            int v = (raw[ro + (bit >> 3)] >> (8 - bitDepth - (bit & 7))) & mask;
                            if ((x & 1) == 0) dst[d + (x >> 1)] = (byte)(v << 4);
                            else dst[d + (x >> 1)] |= (byte)v;
                        }
                        break;
                    }
            }
        }

        var pal = bmp.Palette; // default sized (16 / 256, opaque black)
        int count = Math.Min(plte.Length / 3, pal.Entries.Length);
        for (int i = 0; i < count; i++)
        {
            int a = trns != null && i < trns.Length ? trns[i] : 255;
            pal.Entries[i] = Color.FromArgb(a, plte[i * 3], plte[i * 3 + 1], plte[i * 3 + 2]);
        }
        bmp.Palette = pal;
        return bmp;
    }
}
