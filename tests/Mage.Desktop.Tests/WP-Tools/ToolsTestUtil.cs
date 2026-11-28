using Avalonia.Controls;
using mage.Theming;
using System;
using System.IO;
using System.Linq;

namespace mage.Desktop.Tests.WpTools;

/// <summary>Helpers shared by the WP-Tools tests.</summary>
internal static class ToolsTestUtil
{
    public const string ScreenDir = "WP-Tools";

    /// <summary>Renders the window and writes /tmp/mage-screens/WP-Tools/&lt;name&gt;.png (never inside the repository).</summary>
    public static string Shot(Window w, string name)
        => HeadlessTestHelper.Screenshot(w, Path.Combine(ScreenDir, name + ".png"));

    public static void Light() => ThemeManager.Apply(ThemeColors.StandardLight);
    public static void Dark() => ThemeManager.Apply(ThemeColors.StandardDark);

    /// <summary>The window stub of FormMain never loads a room: give it one (what the real FormMain does after opening a ROM).</summary>
    public static FormMain MainWithRoom(int area, int room)
    {
        var main = new FormMain();
        typeof(FormMain).GetProperty("Room").GetSetMethod(true).Invoke(main, new object[] { new Room(area, room) });
        return main;
    }

    public static byte[] Snapshot() => ROM.BackupData();

    /// <summary>Puts the ROM back to the pristine state of the test ROM (the same steps as <see cref="HeadlessTestHelper.WithRom(Action)"/>).</summary>
    public static void ReloadRom()
    {
        ROM.Initialize(File.ReadAllBytes(HeadlessTestHelper.RomPath));
        ROM.ResetEditedLists();
    }

    public static int CountDifferences(byte[] a, byte[] b)
    {
        int n = Math.Min(a.Length, b.Length), diff = Math.Abs(a.Length - b.Length);
        for (int i = 0; i < n; i++) if (a[i] != b[i]) diff++;
        return diff;
    }

    /// <summary>Writes a PNG of <paramref name="w"/> x <paramref name="h"/> px with a few flat 5-bit colours in 8x8 blocks (valid for the BG importers).</summary>
    public static string MakePng(string dir, string name, int w, int h, int colors = 4)
    {
        var bmp = new mage.Drawing.Bitmap(w, h);
        System.Drawing.Color[] pal =
        {
            System.Drawing.Color.FromArgb(255, 0, 0, 0), System.Drawing.Color.FromArgb(255, 248, 0, 0),
            System.Drawing.Color.FromArgb(255, 0, 248, 0), System.Drawing.Color.FromArgb(255, 0, 0, 248),
            System.Drawing.Color.FromArgb(255, 248, 248, 0), System.Drawing.Color.FromArgb(255, 0, 248, 248),
        };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // a few distinct 8x8 tiles, each with at most 2 colours
                int tile = ((x / 8) * 7 + (y / 8) * 3) % colors;
                bool inner = (x % 8 < 4) ^ (y % 8 < 4);
                bmp.SetPixel(x, y, pal[inner ? (tile + 1) % pal.Length : tile % pal.Length]);
            }
        string path = Path.Combine(dir, name);
        bmp.Save(path);
        return path;
    }

    public static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mage-tools-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void RaiseClick(this Window w, Control c)
    {
        if (c is MenuItem) c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        else c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }
}
