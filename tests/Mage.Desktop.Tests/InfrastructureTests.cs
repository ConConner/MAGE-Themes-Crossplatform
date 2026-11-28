using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using mage.Theming;
using mage.UI;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using DColor = System.Drawing.Color;
using DrawingBitmap = mage.Drawing.Bitmap;

namespace mage.Desktop.Tests;

public class FileDialogFilterTests
{
    [Fact]
    public void ParsesWinFormsFilterStrings()
    {
        var types = FileDialogs.ParseFilter("GBA ROM (*.gba)|*.gba|All files (*.*)|*.*");
        Assert.Equal(2, types.Count);
        Assert.Equal("GBA ROM (*.gba)", types[0].Name);
        Assert.Equal(new[] { "*.gba" }, types[0].Patterns);
        Assert.Equal("All files (*.*)", types[1].Name);
        Assert.Equal(new[] { "*" }, types[1].Patterns);      // *.* -> all files (also files without extension)
        Assert.Contains("*/*", types[1].MimeTypes);
    }

    [Fact]
    public void ParsesMultiplePatternsAndWhitespace()
    {
        var types = FileDialogs.ParseFilter("Images|*.png; *.gif;*.bmp|Text|*.txt");
        Assert.Equal(2, types.Count);
        Assert.Equal(new[] { "*.png", "*.gif", "*.bmp" }, types[0].Patterns);
        Assert.Equal("Text", types[1].Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyFilterGivesNoTypes(string filter) => Assert.Empty(FileDialogs.ParseFilter(filter));

    [Fact]
    public void IgnoresDanglingDescription()
    {
        var types = FileDialogs.ParseFilter("A|*.a|B");   // odd count: the unmatched "B" is dropped
        Assert.Single(types);
    }

    [Theory]
    [InlineData("GBA ROM (*.gba)|*.gba|All files (*.*)|*.*", ".gba")]
    [InlineData("All files (*.*)|*.*", null)]
    [InlineData("Images|*.png;*.gif", ".png")]
    [InlineData(null, null)]
    public void DefaultExtensionIsTheFirstConcretePattern(string filter, string expected)
        => Assert.Equal(expected, FileDialogs.DefaultExtension(filter));
}

public class IconTests
{
    [AvaloniaFact]
    public void GetReturnsCachedBitmaps()
    {
        var a = Icons.Get("toolbar_save");
        Assert.Same(a, Icons.Get("toolbar_save"));
        Assert.Same(a, Icons.Get("toolbar_save.png"));
        Assert.Same(a, Icons.Get("TOOLBAR_SAVE"));   // names are not case sensitive (Windows resources were)
        Assert.Equal(new PixelSize(16, 16), a.PixelSize);
    }

    [AvaloniaFact]
    public void MissingIconsAreReported()
    {
        Assert.True(Icons.Exists("toolbar_save"));
        Assert.False(Icons.Exists("does_not_exist"));
        Assert.Null(Icons.TryGet("does_not_exist"));
        Assert.ThrowsAny<Exception>(() => Icons.Get("does_not_exist"));
    }

    [AvaloniaFact]
    public void EveryAssetCanBeDecoded()
    {
        var uris = AssetLoader.GetAssets(new Uri("avares://MAGE/Assets/Icons/"), null).ToList();
        Assert.True(uris.Count > 100, "icons found: " + uris.Count);
        foreach (Uri u in uris.Where(x => x.AbsolutePath.EndsWith(".png")))
        {
            using var s = AssetLoader.Open(u);
            using var bmp = new Avalonia.Media.Imaging.Bitmap(s);
            Assert.True(bmp.PixelSize.Width > 0, u.ToString());
        }
    }

    [AvaloniaFact]
    public void AppIconLoads()
    {
        Assert.NotNull(Icons.AppIcon);
    }

    [AvaloniaFact]
    public void OriginalResourceNamesExist()
    {
        // a sample of names used by the WinForms code (Properties.Resources / Resources.Icons)
        foreach (string n in new[] { "toolbar_save", "toolbar_open", "toolbar_undo", "toolbar_redo", "shortcut_solid", "zoom_in", "zoom_out", "pencil", "eyedropper", "fill_bucket", "arrows", "clipNums", "scrollNums", "flip_h", "GBA-Icon", "mage" })
            Assert.True(Icons.Exists(n), n);
    }
}

public class BitmapConversionTests
{
    [AvaloniaFact]
    public void GetBgra32ReturnsStraightAlphaPixels()
    {
        var icon = Icons.Get("toolbar_save");
        byte[] data = BitmapConversion.GetBgra32(icon, out int w, out int h);
        Assert.Equal(16, w);
        Assert.Equal(16, h);
        Assert.Equal(16 * 16 * 4, data.Length);
        Assert.Contains(data.Where((_, i) => i % 4 == 3), a => a == 255);   // has opaque pixels
    }

    [AvaloniaFact]
    public void RoundTripThroughAvalonia()
    {
        var src = new DrawingBitmap(3, 2);
        src.SetPixel(0, 0, DColor.FromArgb(255, 1, 2, 3));
        src.SetPixel(2, 1, DColor.FromArgb(128, 200, 100, 50));
        var wb = src.ToAvalonia();
        Assert.Equal(new PixelSize(3, 2), wb.PixelSize);
        var back = BitmapConversion.FromAvalonia(wb);
        Assert.Equal(DColor.FromArgb(255, 1, 2, 3), back.GetPixel(0, 0));
        Assert.Equal(src.GetPixel(2, 1), back.GetPixel(2, 1));
    }

    [AvaloniaFact]
    public void UpdateReusesTargetWhenSizesMatch()
    {
        var a = new DrawingBitmap(4, 4);
        Avalonia.Media.Imaging.WriteableBitmap target = null;
        var first = a.UpdateAvalonia(ref target);
        var second = a.UpdateAvalonia(ref target);
        Assert.Same(first, second);
        var b = new DrawingBitmap(5, 4);
        var third = b.UpdateAvalonia(ref target);
        Assert.NotSame(first, third);
        Assert.Equal(new PixelSize(5, 4), target.PixelSize);
    }
}

public class ColorConversionTests
{
    [Fact]
    public void ConvertsBothWaysIncludingAlpha()
    {
        var d = DColor.FromArgb(10, 20, 30, 40);
        Avalonia.Media.Color a = d.ToAvalonia();
        Assert.Equal((10, 20, 30, 40), (a.A, a.R, a.G, a.B));
        Assert.Equal(d, a.ToDrawing());
        Assert.Equal(d.ToArgb(), a.ToArgb());
    }

    [AvaloniaFact]
    public void BrushesCarryTheColour()
    {
        var b = (ISolidColorBrush)DColor.Red.ToBrush();
        Assert.Equal(Avalonia.Media.Colors.Red, b.Color);
        var pen = DColor.Blue.ToPen(2);
        Assert.Equal(2, pen.Thickness);
    }
}

public class HotKeyTests
{
    [Fact]
    public void PrimaryIsControlOnThisPlatform()
    {
        Assert.Equal(OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control, HotKeys.Primary);
        Assert.True(HotKeys.IsPrimary(HotKeys.Primary | KeyModifiers.Shift));
        Assert.False(HotKeys.IsPrimary(KeyModifiers.Shift));
    }

    [Theory]
    [InlineData("Ctrl+S", Key.S, true, false, false)]
    [InlineData("Control, Shift, Z", Key.Z, true, true, false)]
    [InlineData("Ctrl+Shift+Z", Key.Z, true, true, false)]
    [InlineData("F5", Key.F5, false, false, false)]
    [InlineData("Alt+Enter", Key.Enter, false, false, true)]
    [InlineData("Ctrl+D1", Key.D1, true, false, false)]
    [InlineData("Ctrl+Oemplus", Key.OemPlus, true, false, false)]
    [InlineData("Ctrl+Del", Key.Delete, true, false, false)]
    [InlineData("Shift+Return", Key.Enter, false, true, false)]
    [InlineData("ctrl+pageup", Key.PageUp, true, false, false)]
    [InlineData("Ctrl+7", Key.D7, true, false, false)]
    public void ParsesWinFormsStyleText(string text, Key key, bool primary, bool shift, bool alt)
    {
        KeyGesture g = HotKeys.Parse(text);
        Assert.Equal(key, g.Key);
        Assert.Equal(primary, (g.KeyModifiers & HotKeys.Primary) != 0);
        Assert.Equal(shift, (g.KeyModifiers & KeyModifiers.Shift) != 0);
        Assert.Equal(alt, (g.KeyModifiers & KeyModifiers.Alt) != 0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Foo")]
    [InlineData("A+B")]
    public void RejectsGarbage(string text)
    {
        Assert.False(HotKeys.TryParse(text, out _));
        Assert.Throws<FormatException>(() => HotKeys.Parse(text ?? ""));
    }

    [Fact]
    public void ObjCBridgeMarshalsStringsAndArraysOnMac()
    {
        // used by the native emulator picker (NSOpenPanel) and the Dock icon; Foundation calls are safe off the main thread
        if (!OperatingSystem.IsMacOS()) return;
        string result = mage.UI.ObjC.WithPool(() =>
        {
            IntPtr a = mage.UI.ObjC.NSString("app"), b = mage.UI.ObjC.NSString("public.unix-executable ü");
            IntPtr array = mage.UI.ObjC.NSArray(a, b);
            nint count = mage.UI.ObjC.SendReturnNInt(array, mage.UI.ObjC.Sel("count"));
            IntPtr last = mage.UI.ObjC.Send(array, mage.UI.ObjC.Sel("lastObject"));
            return count + ":" + mage.UI.ObjC.ToManagedString(last);
        });
        Assert.Equal("2:public.unix-executable ü", result);
    }

    [Fact]
    public void PickedPathsLoseTheTrailingSeparator()
    {
        Assert.Equal("/Applications/Mesen.app", mage.UI.FileDialogs.TrimTrailingSeparator("/Applications/Mesen.app/"));
        Assert.Equal("/", mage.UI.FileDialogs.TrimTrailingSeparator("/"));
    }

    [Fact]
    public void XamlCtrlGestureLabelsBecomeCmdOnMac()
    {
        var ctrlX = KeyGesture.Parse("Ctrl+Shift+X");
        Assert.Equal(new KeyGesture(Key.X, KeyModifiers.Meta | KeyModifiers.Shift), HotKeys.ToPlatform(ctrlX, mac: true));
        Assert.Same(ctrlX, HotKeys.ToPlatform(ctrlX, mac: false));
        var f5 = KeyGesture.Parse("F5");
        Assert.Same(f5, HotKeys.ToPlatform(f5, mac: true));
        Assert.Null(HotKeys.ToPlatform(null, mac: true));
    }

    [AvaloniaFact]
    public void BoundHotKeyRunsTheAction()
    {
        var w = new Window { Width = 100, Height = 100, Content = new TextBox() };
        int count = 0;
        w.BindHotKey("Ctrl+K", () => count++);
        w.Show();
        HeadlessTestHelper.Pump();
        w.KeyPress(Key.K, TestUtil.Primary, PhysicalKey.K, null);
        Assert.Equal(1, count);
        w.Close();
    }
}

public class ThemeTests
{
    [AvaloniaFact]
    public void ApplyDarkSelectsDarkVariantAndPublishesKeys()
    {
        try
        {
            ThemeManager.Apply(ThemeColors.StandardDark);
            Assert.Equal(ThemeVariant.Dark, Application.Current.RequestedThemeVariant);
            Assert.Equal(ThemeColors.StandardDark, ThemeManager.Current);

            Assert.True(Application.Current.TryGetResource(ThemeKeys.BackgroundBrush, ThemeVariant.Dark, out object bg));
            Assert.Equal(Avalonia.Media.Color.Parse("#1E1E1E"), ((ISolidColorBrush)bg).Color);
            Assert.True(Application.Current.TryGetResource(ThemeKeys.Accent, ThemeVariant.Dark, out object accent));
            Assert.Equal(Avalonia.Media.Color.Parse("#7160E8"), (Avalonia.Media.Color)accent);

            ThemeManager.Apply(ThemeColors.StandardLight);
            Assert.Equal(ThemeVariant.Light, Application.Current.RequestedThemeVariant);
            Assert.True(Application.Current.TryGetResource(ThemeKeys.BackgroundBrush, ThemeVariant.Light, out object lbg));
            Assert.Equal(Avalonia.Media.Color.Parse("#F0F0F0"), ((ISolidColorBrush)lbg).Color);
        }
        finally { ThemeManager.Apply(ThemeColors.StandardLight); }
    }

    [AvaloniaFact]
    public void VariantIsChosenByBackgroundLuminance()
    {
        Assert.False(ThemeColors.StandardLight.IsDarkTheme);
        Assert.True(ThemeColors.StandardDark.IsDarkTheme);
        var midDark = ThemeColors.StandardDark with { BackgroundColor = DColor.FromArgb(0x70, 0x70, 0x70) };
        Assert.True(midDark.IsDarkTheme);
        var midLight = ThemeColors.StandardDark with { BackgroundColor = DColor.FromArgb(0xC0, 0xC0, 0xC0) };
        Assert.False(midLight.IsDarkTheme);
    }

    [AvaloniaFact]
    public void ContrastingTextColorForAccent()
    {
        // same algorithm as ColorTheme.GetContrastingColor: best contrast among the theme colours + black + white
        // (for #0078D7 black narrowly beats white: 4.6 vs 4.57)
        Assert.Equal(DColor.Black.ToArgb(), ThemeColors.StandardLight.TextColorHighlight.ToArgb());
        var yellowAccent = ThemeColors.StandardLight with { AccentColor = DColor.Yellow };
        var c = yellowAccent.TextColorHighlight;
        Assert.True(c.R < 100 && c.G < 100, "dark text on yellow, got " + c);
    }

    [AvaloniaFact]
    public void WindowBackgroundFollowsTheTheme()
    {
        try
        {
            ThemeManager.Apply(ThemeColors.StandardDark);
            var w = new Window { Width = 100, Height = 80 };
            byte[] shot = RenderUtil.Capture(w, out int sw, out _);
            DColor px = RenderUtil.PixelAt(shot, sw, 50, 40);
            Assert.True(Math.Abs(px.R - 0x1E) <= 2 && Math.Abs(px.G - 0x1E) <= 2 && Math.Abs(px.B - 0x1E) <= 2, "window background " + px);
            w.Close();

            ThemeManager.Apply(ThemeColors.StandardLight);
            var w2 = new Window { Width = 100, Height = 80 };
            shot = RenderUtil.Capture(w2, out sw, out _);
            px = RenderUtil.PixelAt(shot, sw, 50, 40);
            Assert.True(Math.Abs(px.R - 0xF0) <= 2, "window background " + px);
            w2.Close();
        }
        finally { ThemeManager.Apply(ThemeColors.StandardLight); }
    }

    [AvaloniaFact]
    public void CustomAccentIsUsedByStandardControls()
    {
        try
        {
            var theme = ThemeColors.StandardLight with { AccentColor = DColor.FromArgb(0xE0, 0x30, 0x30) };
            ThemeManager.Apply(theme);
            var button = new Button { Content = "Accent", Classes = { "accent" }, Width = 100, Height = 40, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            var w = new Window { Width = 160, Height = 80, Content = button };
            byte[] shot = RenderUtil.Capture(w, out int sw, out _);
            DColor px = RenderUtil.PixelAt(shot, sw, 4, 20);
            Assert.True(px.R > 180 && px.G < 90, "accent button pixel " + px);
            w.Close();
        }
        finally { ThemeManager.Apply(ThemeColors.StandardLight); }
    }

    [AvaloniaFact]
    public void ThemeChangedEventIsRaised()
    {
        int n = 0;
        EventHandler h = (_, _) => n++;
        ThemeManager.ThemeChanged += h;
        try { ThemeManager.Apply(ThemeColors.StandardLight); }
        finally { ThemeManager.ThemeChanged -= h; }
        Assert.Equal(1, n);
    }
}

public class ClipboardTests
{
    [AvaloniaFact]
    public async Task TextRoundTrip()
    {
        var w = new Window { Width = 100, Height = 100 };
        w.Show();
        HeadlessTestHelper.Pump();
        if (ClipboardService.GetClipboard() == null) { w.Close(); return; }   // platform without clipboard
        await ClipboardService.SetTextAsync("hello clipboard");
        Assert.Equal("hello clipboard", await ClipboardService.GetTextAsync());
        ClipboardService.SetText("sync text");
        Assert.Equal("sync text", ClipboardService.GetText());
        w.Close();
    }

    [AvaloniaFact]
    public async Task PngBytesRoundTrip()
    {
        var w = new Window { Width = 100, Height = 100 };
        w.Show();
        HeadlessTestHelper.Pump();
        var clip = ClipboardService.GetClipboard();
        if (clip == null) { w.Close(); return; }
        byte[] png = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4 };
        await ClipboardService.SetPngAsync(clip, png);
        byte[] back = await ClipboardService.GetPngAsync(clip);
        Assert.Equal(png, back);
        w.Close();
    }

    [AvaloniaFact]
    public void ImageRoundTrip()
    {
        var w = new Window { Width = 100, Height = 100 };
        w.Show();
        var bmp = new DrawingBitmap(4, 3);
        bmp.SetPixel(1, 1, DColor.FromArgb(255, 9, 8, 7));
        ClipboardService.SetImage(bmp);
        Assert.True(ClipboardService.ContainsImage());
        var back = ClipboardService.GetImage();
        Assert.Equal(4, back.Width);
        Assert.Equal(DColor.FromArgb(255, 9, 8, 7), back.GetPixel(1, 1));
        w.Close();
    }
}

public class FileDialogSmokeTests
{
    [AvaloniaFact]
    public async Task NoStorageProviderDoesNotCrash()
    {
        // The headless platform has no file picker: the call must still return (null) instead of throwing or hanging.
        var w = new Window { Width = 100, Height = 100 };
        w.Show();
        HeadlessTestHelper.Pump();
        try
        {
            string path = await FileDialogs.OpenFileAsync(w, "Open", "All files (*.*)|*.*");
            Assert.Null(path);
        }
        catch (NotSupportedException) { /* acceptable: headless storage provider throws */ }
        w.Close();
    }
}
