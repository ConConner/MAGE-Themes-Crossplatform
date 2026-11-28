using System;
using System.Collections.Generic;
using System.IO;

namespace mage.Drawing;

/// <summary>
/// Minimal single frame GIF89a encoder. The byte layout is deliberately identical to what GDI+ produces so that
/// <c>mage.Utility.GifWriter</c> (which splices headers out of a single frame GIF at fixed offsets) keeps working:
/// <code>
///   0   "GIF89a"
///   6   logical screen descriptor (7 bytes, packed byte at offset 10 = 0xF7: global table, 256 entries)
///  13   global colour table, always 256 entries (768 bytes)
/// 781   graphic control extension (8 bytes: 21 F9 04 packed delayLo delayHi transparentIndex 00), always present
/// 789   image descriptor (10 bytes) + LZW minimum code size (always 8) + data sub blocks
///  end  0x3B
/// </code>
/// Pixels with alpha &lt; 128 become the transparent index (index 0 when the image has any). Up to 256 distinct
/// colours (255 plus the transparent one) are kept exactly, otherwise the colours are median-cut quantised.
/// </summary>
internal static class GifEncoder
{
    public static void Write(Stream stream, uint[] argb, int width, int height)
    {
        if (width > 65535 || height > 65535) throw new ArgumentException("Image too large for GIF.");
        byte[] indices = BuildPalette(argb, out uint[] palette, out int transparentIndex);

        var w = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        w.Write((byte)'G'); w.Write((byte)'I'); w.Write((byte)'F'); w.Write((byte)'8'); w.Write((byte)'9'); w.Write((byte)'a');
        w.Write((ushort)width);
        w.Write((ushort)height);
        w.Write((byte)0xF7);   // global colour table, colour resolution 8 bit, 256 entries
        w.Write((byte)0);      // background colour index
        w.Write((byte)0);      // pixel aspect ratio
        for (int i = 0; i < 256; i++)
        {
            uint c = palette[i];
            w.Write((byte)(c >> 16)); w.Write((byte)(c >> 8)); w.Write((byte)c);
        }
        // graphic control extension
        w.Write((byte)0x21); w.Write((byte)0xF9); w.Write((byte)4);
        w.Write((byte)(transparentIndex >= 0 ? 0x01 : 0x00));
        w.Write((ushort)0);
        w.Write((byte)(transparentIndex >= 0 ? transparentIndex : 0));
        w.Write((byte)0);
        // image descriptor
        w.Write((byte)0x2C);
        w.Write((ushort)0); w.Write((ushort)0);
        w.Write((ushort)width); w.Write((ushort)height);
        w.Write((byte)0);      // no local table, not interlaced
        w.Write((byte)8);      // LZW minimum code size
        LzwEncode(indices, w);
        w.Write((byte)0);      // block terminator
        w.Write((byte)0x3B);   // trailer
        w.Flush();
    }

    // ------------------------------------------------------------------------------ palette

    /// <summary>Returns one palette index per pixel; palette always has 256 entries (0x00RRGGBB).</summary>
    private static byte[] BuildPalette(uint[] px, out uint[] palette, out int transparentIndex)
    {
        int n = px.Length;
        bool hasTransparent = false;
        var exact = new Dictionary<uint, int>();
        bool overflow = false;
        for (int i = 0; i < n; i++)
        {
            uint c = px[i];
            if ((c >> 24) < 128) { hasTransparent = true; continue; }
            if (!overflow)
            {
                c &= 0xFFFFFFu;
                if (!exact.ContainsKey(c))
                {
                    exact.Add(c, 0);
                    if (exact.Count > 256) overflow = true;
                }
            }
        }
        int firstColor = hasTransparent ? 1 : 0;
        int capacity = 256 - firstColor;
        palette = new uint[256];
        transparentIndex = hasTransparent ? 0 : -1;
        var result = new byte[n];

        if (!overflow && exact.Count <= capacity)
        {
            var map = new Dictionary<uint, byte>(exact.Count);
            int next = firstColor;
            // keep first-appearance order for stable output
            for (int i = 0; i < n && map.Count < exact.Count; i++)
            {
                uint c = px[i];
                if ((c >> 24) < 128) continue;
                c &= 0xFFFFFFu;
                if (!map.ContainsKey(c)) { palette[next] = c; map.Add(c, (byte)next); next++; }
            }
            for (int i = 0; i < n; i++)
            {
                uint c = px[i];
                result[i] = (c >> 24) < 128 ? (byte)0 : map[c & 0xFFFFFFu];
            }
            return result;
        }

        // ---- quantise: histogram on 5 bits per channel, median cut, nearest colour lookup per bin
        var count = new int[32768];
        var sumR = new long[32768]; var sumG = new long[32768]; var sumB = new long[32768];
        for (int i = 0; i < n; i++)
        {
            uint c = px[i];
            if ((c >> 24) < 128) continue;
            int r = (int)(c >> 16) & 0xFF, g = (int)(c >> 8) & 0xFF, b = (int)c & 0xFF;
            int bin = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
            count[bin]++; sumR[bin] += r; sumG[bin] += g; sumB[bin] += b;
        }
        var bins = new List<int>();
        for (int i = 0; i < 32768; i++) if (count[i] > 0) bins.Add(i);

        var boxes = new List<List<int>> { bins };
        while (boxes.Count < capacity)
        {
            // pick the splittable box with the most pixels
            int bi = -1; long bestPixels = -1;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Count < 2) continue;
                long total = 0; foreach (int b in boxes[i]) total += count[b];
                if (total > bestPixels) { bestPixels = total; bi = i; }
            }
            if (bi < 0) break;
            var box = boxes[bi];
            int minR = 31, maxR = 0, minG = 31, maxG = 0, minB = 31, maxB = 0;
            foreach (int b in box)
            {
                int r = b >> 10, g = (b >> 5) & 31, bl = b & 31;
                if (r < minR) minR = r; if (r > maxR) maxR = r;
                if (g < minG) minG = g; if (g > maxG) maxG = g;
                if (bl < minB) minB = bl; if (bl > maxB) maxB = bl;
            }
            int axis = (maxR - minR >= maxG - minG && maxR - minR >= maxB - minB) ? 0 : (maxG - minG >= maxB - minB ? 1 : 2);
            Func<int, int> key = axis == 0 ? (b => b >> 10) : axis == 1 ? (b => (b >> 5) & 31) : (b => b & 31);
            box.Sort((a, b) => key(a).CompareTo(key(b)));
            long half = bestPixels / 2, acc = 0; int cut = 0;
            for (; cut < box.Count - 1; cut++)
            {
                acc += count[box[cut]];
                if (acc >= half) { cut++; break; }
            }
            if (cut <= 0 || cut >= box.Count) cut = box.Count / 2;
            var left = box.GetRange(0, cut);
            var right = box.GetRange(cut, box.Count - cut);
            boxes[bi] = left;
            boxes.Add(right);
        }

        var binToIndex = new byte[32768];
        for (int i = 0; i < boxes.Count; i++)
        {
            long cnt = 0, r = 0, g = 0, b = 0;
            foreach (int bin in boxes[i]) { cnt += count[bin]; r += sumR[bin]; g += sumG[bin]; b += sumB[bin]; }
            palette[firstColor + i] = cnt == 0 ? 0u : ((uint)(r / cnt) << 16) | ((uint)(g / cnt) << 8) | (uint)(b / cnt);
            foreach (int bin in boxes[i]) binToIndex[bin] = (byte)(firstColor + i);
        }
        for (int i = 0; i < n; i++)
        {
            uint c = px[i];
            if ((c >> 24) < 128) { result[i] = 0; continue; }
            int bin = ((int)((c >> 19) & 31) << 10) | ((int)((c >> 11) & 31) << 5) | (int)((c >> 3) & 31);
            result[i] = binToIndex[bin];
        }
        return result;
    }

    // ------------------------------------------------------------------------------ LZW

    /// <summary>Classic GIF LZW (minimum code size 8) written as 255 byte sub blocks (terminator not included).</summary>
    private static void LzwEncode(byte[] data, BinaryWriter w)
    {
        const int initBits = 9, clearCode = 256, eoiCode = 257, maxMax = 4096, hashSize = 1 << 14;
        var hashKey = new int[hashSize];
        var hashVal = new int[hashSize];
        Array.Fill(hashKey, -1);

        var block = new byte[255];
        int blockLen = 0;
        uint cur = 0; int curBits = 0;
        int nBits = initBits, maxCode = (1 << initBits) - 1, freeEnt = eoiCode + 1;
        bool clearFlg = false;

        void WriteByte(byte b)
        {
            block[blockLen++] = b;
            if (blockLen == 255) { w.Write((byte)255); w.Write(block, 0, 255); blockLen = 0; }
        }

        void Output(int code)
        {
            cur |= (uint)code << curBits;
            curBits += nBits;
            while (curBits >= 8) { WriteByte((byte)cur); cur >>= 8; curBits -= 8; }
            if (freeEnt > maxCode || clearFlg)
            {
                if (clearFlg) { nBits = initBits; maxCode = (1 << nBits) - 1; clearFlg = false; }
                else { nBits++; maxCode = nBits == 12 ? maxMax : (1 << nBits) - 1; }
            }
            if (code == eoiCode)
            {
                if (curBits > 0) { WriteByte((byte)cur); cur = 0; curBits = 0; }
                if (blockLen > 0) { w.Write((byte)blockLen); w.Write(block, 0, blockLen); blockLen = 0; }
            }
        }

        Output(clearCode);
        if (data.Length == 0) { Output(eoiCode); return; }
        int prefix = data[0];
        for (int i = 1; i < data.Length; i++)
        {
            int c = data[i];
            int key = (prefix << 8) | c;
            int h = (int)(((uint)key * 2654435761u) >> 18) & (hashSize - 1);
            int found = -1;
            while (hashKey[h] != -1)
            {
                if (hashKey[h] == key) { found = hashVal[h]; break; }
                h = (h + 1) & (hashSize - 1);
            }
            if (found >= 0) { prefix = found; continue; }

            Output(prefix);
            prefix = c;
            if (freeEnt < maxMax)
            {
                hashKey[h] = key; hashVal[h] = freeEnt++;
            }
            else
            {
                Array.Fill(hashKey, -1);
                freeEnt = eoiCode + 1;
                clearFlg = true;
                Output(clearCode);
            }
        }
        Output(prefix);
        Output(eoiCode);
    }
}
