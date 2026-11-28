using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;
using Xunit.Abstractions;
namespace mage.Desktop.Tests.WPMain;
public class Scratch2
{
    private readonly ITestOutputHelper o;
    public Scratch2(ITestOutputHelper o) { this.o = o; }
    [AvaloniaFact]
    public void ScrollWindowApply()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        using var ui = new RecordingUi();
        var main = MainTestHelper.OpenMain(rom);
        for (int a = 0; a < 3; a++) for (int r = 0; r < 6; r++) { try { var x = new Room(a, r); if (x.scrollList.Count > 0) { main.JumpToRoom(a, r); goto found; } } catch { } }
        found:
        var win = new FormEditScroll(main, 0);
        var apply = win.Find<Button>("button_apply");
        o.WriteLine("after ctor: " + apply.IsEnabled + " status=" + win.Find<TextBlock>("statusLabel_changes").Text);
        win.Show();
        o.WriteLine("after show: " + apply.IsEnabled + " status=" + win.Find<TextBlock>("statusLabel_changes").Text);
        HeadlessTestHelper.Pump();
        o.WriteLine("after pump: " + apply.IsEnabled + " status=" + win.Find<TextBlock>("statusLabel_changes").Text);
    }
}
