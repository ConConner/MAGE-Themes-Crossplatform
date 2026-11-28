using System;
using System.Drawing;

namespace mage.Drawing;

/// <summary>
/// First-frame GIF decoder that yields a Format8bppIndexed bitmap (GDI+ behaviour). Only handles the common case of a
/// first frame that covers the whole logical screen; everything else returns null so the caller falls back to the
/// generic 32bpp decoder (StbImageSharp).
/// </summary>
internal static class GifDecoder
{
    public static Bitmap TryDecode(byte[] d)
    {
        try { return DecodeCore(d); }
        catch (Exception ex) when (ex is IndexOutOfRangeException or ArgumentException or OverflowException) { return null; }
    }

    private static Bitmap DecodeCore(byte[] d)
    {
        if (d == null || d.Length < 13) return null;
        if (d[0] != 'G' || d[1] != 'I' || d[2] != 'F' || d[3] != '8' || (d[4] != '7' && d[4] != '9') || d[5] != 'a') return null;
        int screenW = d[6] | (d[7] << 8), screenH = d[8] | (d[9] << 8);
        int flags = d[10];
        int pos = 13;
        uint[] global = null;
        if ((flags & 0x80) != 0)
        {
            int n = 2 << (flags & 7);
            global = ReadTable(d, ref pos, n);
        }
        int transparent = -1;
        while (pos < d.Length)
        {
            int b = d[pos++];
            if (b == 0x3B) return null; // trailer before any image
            if (b == 0x21) // extension
            {
                int label = d[pos++];
                if (label == 0xF9 && d[pos] >= 4)
                {
                    if ((d[pos + 1] & 1) != 0) transparent = d[pos + 4];
                }
                SkipSubBlocks(d, ref pos);
                continue;
            }
            if (b != 0x2C) return null;
            int left = d[pos] | (d[pos + 1] << 8), top = d[pos + 2] | (d[pos + 3] << 8);
            int w = d[pos + 4] | (d[pos + 5] << 8), h = d[pos + 6] | (d[pos + 7] << 8);
            int ifl = d[pos + 8];
            pos += 9;
            if (w <= 0 || h <= 0 || left != 0 || top != 0 || w != screenW || h != screenH) return null;
            uint[] table = global;
            if ((ifl & 0x80) != 0) table = ReadTable(d, ref pos, 2 << (ifl & 7));
            if (table == null) return null;
            bool interlaced = (ifl & 0x40) != 0;

            int minCode = d[pos++];
            if (minCode < 2 || minCode > 11) return null;
            var indices = Lzw(d, ref pos, minCode, w * h);
            if (indices == null) return null;

            var bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
            byte[] dst = bmp.Data;
            int stride = bmp.Stride;
            for (int row = 0; row < h; row++)
            {
                int srcRow = interlaced ? InterlacedRow(row, h) : row;
                Buffer.BlockCopy(indices, srcRow * w, dst, row * stride, w);
            }
            var pal = bmp.Palette;
            for (int i = 0; i < pal.Entries.Length && i < table.Length; i++)
            {
                uint c = table[i];
                if (i == transparent) c &= 0x00FFFFFFu;
                pal.Entries[i] = Color.FromArgb(unchecked((int)c));
            }
            bmp.Palette = pal;
            return bmp;
        }
        return null;
    }

    /// <summary>Index in the stored (interlaced) row order of the given real row.</summary>
    private static int InterlacedRow(int realRow, int h)
    {
        // stored order: rows 0,8,16.. then 4,12.. then 2,6,10.. then 1,3,5..
        int idx = 0;
        int[] starts = { 0, 4, 2, 1 }, steps = { 8, 8, 4, 2 };
        for (int p = 0; p < 4; p++)
        {
            if (realRow >= starts[p] && (realRow - starts[p]) % steps[p] == 0)
                return idx + (realRow - starts[p]) / steps[p];
            idx += h > starts[p] ? (h - starts[p] + steps[p] - 1) / steps[p] : 0;
        }
        return realRow;
    }

    private static uint[] ReadTable(byte[] d, ref int pos, int n)
    {
        var t = new uint[n];
        for (int i = 0; i < n; i++, pos += 3)
            t[i] = 0xFF000000u | ((uint)d[pos] << 16) | ((uint)d[pos + 1] << 8) | d[pos + 2];
        return t;
    }

    private static void SkipSubBlocks(byte[] d, ref int pos)
    {
        while (true) { int n = d[pos++]; if (n == 0) return; pos += n; }
    }

    private static byte[] Lzw(byte[] d, ref int pos, int minCode, int pixelCount)
    {
        var outp = new byte[pixelCount];
        int clear = 1 << minCode, end = clear + 1;
        var prefix = new short[4096];
        var suffix = new byte[4096];
        var stack = new byte[4097];
        int codeSize = minCode + 1, next = clear + 2, prev = -1;
        int outPos = 0, blockLeft = 0;
        uint bits = 0; int nbits = 0;
        byte first = 0;
        while (outPos < pixelCount)
        {
            // refill from sub-blocks
            while (nbits < codeSize)
            {
                // Need next byte: handled by blocks iterator below
                if (blockLeft == 0) { blockLeft = d[pos++]; if (blockLeft == 0) { pos--; goto done; } }
                bits |= (uint)d[pos++] << nbits; nbits += 8; blockLeft--;
            }
            int code = (int)(bits & ((1u << codeSize) - 1)); bits >>= codeSize; nbits -= codeSize;
            if (code == end) break;
            if (code == clear) { codeSize = minCode + 1; next = clear + 2; prev = -1; continue; }
            int sp = 0;
            int cur = code;
            if (prev == -1)
            {
                if (code >= clear) return null;
                outp[outPos++] = (byte)code; first = (byte)code; prev = code; continue;
            }
            if (code >= next)
            {
                if (code > next) return null;
                stack[sp++] = first; cur = prev;
            }
            while (cur >= clear) { stack[sp++] = suffix[cur]; cur = prefix[cur]; }
            first = (byte)cur;
            stack[sp++] = first;
            while (sp > 0 && outPos < pixelCount) outp[outPos++] = stack[--sp];
            if (next < 4096)
            {
                prefix[next] = (short)prev; suffix[next] = first; next++;
                if (next == (1 << codeSize) && codeSize < 12) codeSize++;
            }
            prev = code;
        }
    done:
        // skip to the end of the image data (terminator block)
        pos += blockLeft;
        while (pos < d.Length) { int n = d[pos++]; if (n == 0) break; pos += n; }
        return outPos < pixelCount ? null : outp;
    }

}
