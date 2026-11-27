using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DrawingBitmap = mage.Drawing.Bitmap;

namespace mage.UI;

/// <summary>
/// Clipboard access without having to know the <c>TopLevel</c>. Text via the normal Avalonia clipboard; images are
/// published as PNG (platform formats "image/png" and "PNG" plus Avalonia's bitmap format) and read back from any of them.
/// <code>
/// ClipboardService.SetText("hello");  string s = ClipboardService.GetText();
/// ClipboardService.SetImage(bmp);     mage.Drawing.Bitmap b = ClipboardService.GetImage();   // null if no image
/// await ClipboardService.SetTextAsync("x");
/// </code>
/// </summary>
public static class ClipboardService
{
    private static readonly DataFormat<byte[]> MimePng = DataFormat.CreateBytesPlatformFormat("image/png");
    private static readonly DataFormat<byte[]> WinPng = DataFormat.CreateBytesPlatformFormat("PNG");

    /// <summary>Clipboard of the given window or of the active / main window; null if no window is open.</summary>
    public static IClipboard GetClipboard(TopLevel topLevel = null)
    {
        if (topLevel == null) topLevel = WindowManager.ActiveWindow;
        return topLevel?.Clipboard;
    }

    // ---- text ---------------------------------------------------------------------------------------

    public static async Task SetTextAsync(string text)
    {
        IClipboard c = GetClipboard();
        if (c == null) return;
        if (text == null) await c.ClearAsync(); else await c.SetTextAsync(text);
    }

    public static async Task<string> GetTextAsync()
    {
        IClipboard c = GetClipboard();
        return c == null ? null : await c.TryGetTextAsync();
    }

    public static void SetText(string text) => SyncHelper.Wait(SetTextAsync(text));
    public static string GetText() => SyncHelper.Wait(GetTextAsync());

    /// <summary>True if the clipboard holds text.</summary>
    public static bool ContainsText() => !string.IsNullOrEmpty(GetText());

    // ---- images -------------------------------------------------------------------------------------

    public static async Task SetImageAsync(DrawingBitmap image)
    {
        IClipboard c = GetClipboard();
        if (c == null) return;
        if (image == null) { await c.ClearAsync(); return; }

        byte[] png;
        using (var ms = new MemoryStream())
        {
            image.Save(ms, mage.Drawing.ImageFormat.Png);
            png = ms.ToArray();
        }
        await SetPngAsync(c, png);
    }

    /// <summary>Puts encoded PNG bytes on the clipboard (shared by <see cref="SetImageAsync"/> and the tests).</summary>
    public static async Task SetPngAsync(IClipboard clipboard, byte[] png)
    {
        var item = new DataTransferItem();
        item.Set(MimePng, png);
        item.Set(WinPng, png);
        var data = new DataTransfer();
        data.Add(item);
        await clipboard.SetDataAsync(data);
    }

    /// <summary>Reads the clipboard image, null if there is none.</summary>
    public static async Task<DrawingBitmap> GetImageAsync()
    {
        byte[] png = await GetPngAsync(GetClipboard());
        if (png != null)
            return DrawingBitmap.Decode(png);

        IClipboard c = GetClipboard();
        if (c == null) return null;
        Avalonia.Media.Imaging.Bitmap bmp = await c.TryGetBitmapAsync();
        return bmp == null ? null : BitmapConversion.FromAvalonia(bmp);
    }

    /// <summary>The encoded PNG bytes on the clipboard (formats "image/png" or "PNG"), or null.</summary>
    public static async Task<byte[]> GetPngAsync(IClipboard clipboard)
    {
        if (clipboard == null) return null;
        byte[] data = await clipboard.TryGetValueAsync(MimePng);
        data ??= await clipboard.TryGetValueAsync(WinPng);
        return data;
    }

    public static void SetImage(DrawingBitmap image) => SyncHelper.Wait(SetImageAsync(image));
    public static DrawingBitmap GetImage() => SyncHelper.Wait(GetImageAsync());

    /// <summary>True if the clipboard holds an image.</summary>
    public static bool ContainsImage()
    {
        IClipboard c = GetClipboard();
        if (c == null) return false;
        var formats = SyncHelper.Wait(c.GetDataFormatsAsync());
        return formats.Any(f => f == MimePng || f == WinPng || f == DataFormat.Bitmap);
    }

    public static void Clear()
    {
        IClipboard c = GetClipboard();
        if (c != null) SyncHelper.Wait(c.ClearAsync());
    }
}
