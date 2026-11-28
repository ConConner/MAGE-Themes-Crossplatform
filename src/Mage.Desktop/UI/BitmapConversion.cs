using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.Runtime.InteropServices;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;
using DrawingBitmap = mage.Drawing.Bitmap;

namespace mage.UI;

/// <summary>Conversion between <c>mage.Drawing.Bitmap</c> (Core) and Avalonia bitmaps.</summary>
public static class BitmapConversion
{
    private static readonly Vector Dpi = new(96, 96);

    /// <summary>Creates a new Bgra8888 / Unpremul <see cref="WriteableBitmap"/> holding a copy of the image.</summary>
    public static WriteableBitmap ToAvalonia(this DrawingBitmap src)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        var wb = new WriteableBitmap(new PixelSize(src.Width, src.Height), Dpi, PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        Upload(src, wb);
        return wb;
    }

    /// <summary>
    /// Copies the image into <paramref name="target"/> if it is non-null and has the same size, otherwise replaces
    /// <paramref name="target"/> with a new bitmap (the old one is disposed). Returns the (possibly new) bitmap.
    /// </summary>
    public static WriteableBitmap UpdateAvalonia(this DrawingBitmap src, ref WriteableBitmap target)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        if (target == null || target.PixelSize.Width != src.Width || target.PixelSize.Height != src.Height)
        {
            WriteableBitmap old = target;
            target = src.ToAvalonia();
            old?.Dispose();
        }
        else
        {
            Upload(src, target);
        }
        return target;
    }

    private static void Upload(DrawingBitmap src, WriteableBitmap wb)
    {
        using ILockedFramebuffer fb = wb.Lock();
        src.CopyToBgra32(fb.Address, fb.RowBytes);
    }

    /// <summary>Copies an Avalonia bitmap into a new <c>mage.Drawing.Bitmap</c> (Format32bppArgb).</summary>
    public static DrawingBitmap FromAvalonia(AvBitmap src)
    {
        byte[] data = GetBgra32(src, out int width, out int height);
        return DrawingBitmap.FromBgra32(data, width, height, width * 4);
    }

    /// <summary>Returns tightly packed straight-alpha BGRA bytes of any Avalonia bitmap.</summary>
    public static byte[] GetBgra32(AvBitmap src, out int width, out int height)
    {
        if (src == null) throw new ArgumentNullException(nameof(src));
        width = src.PixelSize.Width;
        height = src.PixelSize.Height;
        using var wb = new WriteableBitmap(src.PixelSize, Dpi, PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer fb = wb.Lock();
        src.CopyPixels(fb, AlphaFormat.Unpremul);

        var result = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            Marshal.Copy(fb.Address + y * fb.RowBytes, result, y * width * 4, width * 4);
        return result;
    }
}
