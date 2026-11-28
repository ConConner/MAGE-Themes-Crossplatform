using System;
using System.IO;
using StbImageSharp;
using StbImageWriteSharp;

namespace mage.Drawing;

/// <summary>Image file encode / decode glue (StbImageSharp, StbImageWriteSharp and our own GIF encoder).</summary>
internal static class ImageCodec
{
    public static Bitmap Decode(byte[] encoded)
    {
        if (encoded == null) throw new ArgumentNullException(nameof(encoded));
        // GDI+ decodes palette PNGs / GIFs to indexed bitmaps (indices + palette preserved).
        var indexed = PngIndexed.TryDecode(encoded) ?? GifDecoder.TryDecode(encoded);
        if (indexed != null) return indexed;
        ImageResult img;
        try
        {
            img = ImageResult.FromMemory(encoded, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new ArgumentException("Parameter is not valid: the data is not a supported image.", ex);
        }
        if (img == null || img.Width <= 0 || img.Height <= 0) throw new ArgumentException("Parameter is not valid: the data is not a supported image.");
        byte[] px = img.Data;
        // RGBA -> BGRA in place
        for (int i = 0; i + 3 < px.Length; i += 4) (px[i], px[i + 2]) = (px[i + 2], px[i]);
        return Bitmap.FromBgra32(px, img.Width, img.Height, img.Width * 4);
    }

    public static ImageFormat FormatFromExtension(string filename)
    {
        switch (Path.GetExtension(filename ?? "").ToLowerInvariant())
        {
            case ".gif": return ImageFormat.Gif;
            case ".bmp": return ImageFormat.Bmp;
            case ".jpg":
            case ".jpeg": return ImageFormat.Jpeg;
            default: return ImageFormat.Png;
        }
    }

    public static void Encode(Bitmap bmp, Stream stream, ImageFormat format)
    {
        if (ReferenceEquals(format, ImageFormat.Png) && Image.IsIndexed(bmp.PixelFormat))
        {
            PngIndexed.Write(bmp, stream); // GDI+ writes palette PNGs for indexed bitmaps
            return;
        }

        int w = bmp.Width, h = bmp.Height;
        byte[] bgra = bmp.ToBgra32();

        if (ReferenceEquals(format, ImageFormat.Gif))
        {
            var argb = new uint[w * h];
            Buffer.BlockCopy(bgra, 0, argb, 0, bgra.Length);
            GifEncoder.Write(stream, argb, w, h);
            return;
        }

        bool hasAlphaFormat = !bmp.IsOpaqueFormat;
        bool needAlpha = false;
        if (hasAlphaFormat)
            for (int i = 3; i < bgra.Length; i += 4) if (bgra[i] != 255) { needAlpha = true; break; }

        var writer = new ImageWriter();
        if (ReferenceEquals(format, ImageFormat.Png) || ReferenceEquals(format, ImageFormat.Bmp))
        {
            // PNG keeps the alpha channel of formats that have one (GDI+ does too); BMP only when really used.
            bool alpha = ReferenceEquals(format, ImageFormat.Png) ? hasAlphaFormat : needAlpha;
            var data = Pack(bgra, alpha);
            var comp = alpha ? StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha : StbImageWriteSharp.ColorComponents.RedGreenBlue;
            if (ReferenceEquals(format, ImageFormat.Png)) writer.WritePng(data, w, h, comp, stream);
            else writer.WriteBmp(data, w, h, comp, stream);
        }
        else if (ReferenceEquals(format, ImageFormat.Jpeg))
        {
            writer.WriteJpg(Pack(bgra, false), w, h, StbImageWriteSharp.ColorComponents.RedGreenBlue, stream, 90);
        }
        else throw new NotSupportedException("Image format " + format + " is not supported.");
    }

    /// <summary>BGRA -> RGBA (alpha = true) or RGB.</summary>
    private static byte[] Pack(byte[] bgra, bool alpha)
    {
        int n = bgra.Length / 4;
        var o = new byte[n * (alpha ? 4 : 3)];
        if (alpha)
        {
            for (int i = 0, j = 0; i < bgra.Length; i += 4, j += 4)
            {
                o[j] = bgra[i + 2]; o[j + 1] = bgra[i + 1]; o[j + 2] = bgra[i]; o[j + 3] = bgra[i + 3];
            }
        }
        else
        {
            for (int i = 0, j = 0; i < bgra.Length; i += 4, j += 3)
            {
                o[j] = bgra[i + 2]; o[j + 1] = bgra[i + 1]; o[j + 2] = bgra[i];
            }
        }
        return o;
    }
}
