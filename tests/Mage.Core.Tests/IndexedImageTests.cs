using mage.Drawing;
using mage.Properties;
using System;
using System.Drawing;
using System.IO;
using Xunit;

namespace mage.Core.Tests;

/// <summary>Decoded palette PNGs are indexed bitmaps (like in GDI+): Core callers must cope with that.</summary>
public class IndexedImageTests
{
    [Fact]
    public void PaletteResourcesDecodeToIndexedBitmapsThatStillConvert()
    {
        Bitmap play = Resources.test_play;            // 4 bit palette PNG
        Bitmap item = Resources.item_zero;            // 8 bit palette PNG
        Assert.Equal(PixelFormat.Format4bppIndexed, play.PixelFormat);
        Assert.Equal(PixelFormat.Format8bppIndexed, item.PixelFormat);
        Assert.Equal(play.Width * play.Height * 4, play.ToBgra32().Length);
        using Bitmap copy = new Bitmap(item);          // new Bitmap(Image) converts to 32bpp
        Assert.Equal(PixelFormat.Format32bppArgb, copy.PixelFormat);
        Assert.Equal(item.GetPixel(1, 1), copy.GetPixel(1, 1));
    }

    [Fact]
    public void BitmapFromFileKeepsIndicesAndPortImageReadsIndexedBitmaps()
    {
        using Bitmap src = new Bitmap(16, 8, PixelFormat.Format4bppIndexed);
        var pal = src.Palette;
        pal.Entries[5] = Color.FromArgb(255, 248, 8, 80);
        src.Palette = pal;
        src.SetIndex(3, 2, 5);
        string path = Path.Combine(Path.GetTempPath(), "mage-core-idx-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            src.Save(path, ImageFormat.Png);
            using Bitmap loaded = Draw.BitmapFromFile(path);
            Assert.Equal(PixelFormat.Format4bppIndexed, loaded.PixelFormat);
            Assert.Equal(5, loaded.GetIndex(3, 2));
            PortImage pi = new PortImage(loaded);   // GetPixel based, works for indexed images
            Assert.NotNull(pi);
        }
        finally { File.Delete(path); }
    }
}
