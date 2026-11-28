using Avalonia.Controls;
using mage.Drawing;
using System;
using System.Drawing;
using Bitmap = mage.Drawing.Bitmap;

namespace mage;

/// <summary>Port of <c>mage/FormClipboard.cs</c>: shows the blocks that are currently copied (tile selection or room selection).</summary>
public partial class FormClipboard : Window
{
    public FormClipboard()
    {
        InitializeComponent();
    }

    /// <summary>Copies the selected blocks (selection in blocks of 16x16 pixels) of the 15 bit image <paramref name="src"/> into the preview.</summary>
    public unsafe void UpdateImage(Bitmap src, Rectangle selection)
    {
        if (src == null) { Clear(); return; }
        int width = selection.Width * 16;
        int height = selection.Height * 16;
        Rectangle rect1 = new Rectangle(0, 0, width, height);
        Rectangle rect2 = new Rectangle(selection.X * 16, selection.Y * 16, width, height);
        Bitmap dst = new Bitmap(rect1.Width, rect1.Height, src.PixelFormat);

        BitmapData dstData = dst.LockBits(rect1, ImageLockMode.WriteOnly, dst.PixelFormat);
        BitmapData srcData = src.LockBits(rect2, ImageLockMode.ReadOnly, src.PixelFormat);

        ushort* dstPtr = (ushort*)dstData.Scan0;
        ushort* srcPtr = (ushort*)srcData.Scan0;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                *dstPtr++ = *srcPtr++;
            }
            srcPtr += src.Width - width;
        }

        dst.UnlockBits(dstData);
        src.UnlockBits(srcData);

        pictureBox_clipboard.Image = dst;
        pictureBox_clipboard.Refresh();
    }

    public void Clear()
    {
        pictureBox_clipboard.Image = null;
        pictureBox_clipboard.Refresh();
    }

    /// <summary>The image currently shown (for tests).</summary>
    public Bitmap Image => pictureBox_clipboard.Image;
}
