using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using mage.Theming;
using System.IO;

namespace mage.Desktop.Tests.WpEditorsSamus;

/// <summary>Helpers shared by the WP-Editors-Samus tests.</summary>
internal static class SamusTestUtil
{
    public const string ScreenDir = "WP-Editors-Samus";

    /// <summary>Shows the window, renders it and writes /tmp/mage-screens/WP-Editors-Samus/&lt;name&gt;.png (never inside the repository).</summary>
    public static string Shot(Window w, string name)
        => HeadlessTestHelper.Screenshot(w, Path.Combine(ScreenDir, name + ".png"));

    public static void Light() => ThemeManager.Apply(ThemeColors.StandardLight);
    public static void Dark() => ThemeManager.Apply(ThemeColors.StandardDark);

    /// <summary>The complete ROM image (what ends up in the .gba file).</summary>
    public static byte[] RomImage()
    {
        byte[] data = new byte[ROM.Stream.Length];
        for (int i = 0; i < data.Length; i++) data[i] = ROM.Stream.Read8(i);
        return data;
    }

    /// <summary>Runs the dispatcher loop for the given time so that DispatcherTimers tick (RunJobs does not process timers).</summary>
    public static void RunLoop(int milliseconds)
    {
        using var cts = new System.Threading.CancellationTokenSource();
        Avalonia.Threading.DispatcherTimer.RunOnce(cts.Cancel, System.TimeSpan.FromMilliseconds(milliseconds));
        Avalonia.Threading.Dispatcher.UIThread.MainLoop(cts.Token);
    }

    /// <summary>Button/MenuItem have no PerformClick: raises the click event like a user click.</summary>
    public static void RaiseClick(this Control c)
    {
        if (c is MenuItem) c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        else if (c is SplitButton) c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(SplitButton.ClickEvent));
        else c.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    }
}
