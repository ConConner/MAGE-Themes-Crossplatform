using mage.Drawing;
using mage.Utility;
using System.Drawing;
using System.IO;
using System.Text;
using Xunit;

namespace mage.Core.Tests;

public class GifWriterTests
{
    // GifWriter "steals" blocks from the GIF encoder of Image.Save(..., ImageFormat.Gif) at the fixed byte offsets of the
    // GDI+ layout (global colour table at 13, graphic control extension at 781, image block at 789). This test checks the
    // Mage.Drawing encoder is compatible with that.
    [DrawingFact]
    public void WritesAnimatedGifFromDrawingEncoder()
    {
        using var ms = new MemoryStream();
        using (var writer = new GifWriter(ms, 100, 0))
        {
            for (int i = 0; i < 3; i++)
            {
                var frame = new Bitmap(16, 16);
                using (var g = Graphics.FromImage(frame))
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, i * 100, 40, 200 - i * 50)), 0, 0, 16, 16);
                writer.WriteFrame(frame);
            }
        }

        byte[] data = ms.ToArray();
        Assert.Equal("GIF89a", Encoding.ASCII.GetString(data, 0, 6));
        Assert.Equal(0x3B, data[^1]);

        // 3 graphic control extensions (0x21 0xF9 0x04) = 3 frames
        int gce = 0;
        for (int i = 0; i + 2 < data.Length; i++)
            if (data[i] == 0x21 && data[i + 1] == 0xF9 && data[i + 2] == 0x04) gce++;
        Assert.Equal(3, gce);

        // the first frame decodes
        using var decoded = Image.FromStream(new MemoryStream(data));
        Assert.Equal(16, decoded.Width);
    }
}
