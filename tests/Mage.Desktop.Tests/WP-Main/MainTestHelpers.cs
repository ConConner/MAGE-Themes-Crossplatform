using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using mage.Platform;
using System;
using System.Collections.Generic;
using System.IO;

namespace mage.Desktop.Tests.WPMain;

/// <summary>Message boxes of the code under test are answered automatically and recorded.</summary>
internal sealed class RecordingUi : IUiServices, IDisposable
{
    private readonly IUiServices previous;
    public List<string> Messages { get; } = new();
    public DialogResult Answer { get; set; } = DialogResult.OK;
    public RecordingUi() { previous = Ui.Services; Ui.Services = this; }
    public DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
    {
        Messages.Add(caption + ": " + text);
        if (Answer != DialogResult.OK) return Answer;
        return buttons is MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel ? DialogResult.Yes : DialogResult.OK;
    }
    public void Post(Action action) => action();
    public void Dispose() => Ui.Services = previous;
}

internal static class MainTestHelper
{
    public static T Find<T>(this Window w, string name) where T : Control
        => w.FindControl<T>(name) ?? throw new InvalidOperationException("control not found: " + name);

    public static FormMain OpenMain(string romPath, int width = 1150, int height = 720)
    {
        TestUtil.CloseAllWindows();
        var main = new FormMain { Width = width, Height = height };
        main.Show();
        main.OpenROM(romPath);
        HeadlessTestHelper.Pump();
        return main;
    }

    /// <summary>Raises the click of a menu item (like a real click would, without opening the menu).</summary>
    public static void Fire(this MenuItem item) => item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));

    public static void Fire(this Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    public static Point WindowPoint(this Window w, Control c, double x, double y) => c.TranslatePoint(new Point(x, y), w) ?? throw new InvalidOperationException("not attached");

    public static void Move(this Window w, Control c, double x, double y, RawInputModifiers mods = RawInputModifiers.None)
    {
        w.MouseMove(w.WindowPoint(c, x, y), mods);
        HeadlessTestHelper.Pump();
    }

    public static void Press(this Window w, Control c, double x, double y, MouseButton b = MouseButton.Left, RawInputModifiers mods = RawInputModifiers.None)
    {
        Point p = w.WindowPoint(c, x, y);
        w.MouseMove(p, mods);
        w.MouseDown(p, b, mods);
    }

    public static void Release(this Window w, Control c, double x, double y, MouseButton b = MouseButton.Left, RawInputModifiers mods = RawInputModifiers.None)
    {
        w.MouseUp(w.WindowPoint(c, x, y), b, mods);
        HeadlessTestHelper.Pump();
    }

    public static void Click(this Window w, Control c, double x, double y, MouseButton b = MouseButton.Left)
    {
        w.Press(c, x, y, b);
        w.Release(c, x, y, b);
    }

    /// <summary>Copies the test ROM to a fresh directory and returns the path (caller deletes the directory).</summary>
    public static string CopyRom(out string dir)
    {
        dir = Path.Combine(Path.GetTempPath(), "mage-main-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string copy = Path.Combine(dir, "test.gba");
        File.Copy(HeadlessTestHelper.RomPath, copy);
        return copy;
    }
}
