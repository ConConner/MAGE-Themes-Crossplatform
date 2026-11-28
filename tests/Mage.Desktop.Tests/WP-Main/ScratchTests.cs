using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.WPMain;

public class ScratchTests
{
    private readonly ITestOutputHelper o;
    public ScratchTests(ITestOutputHelper o) { this.o = o; }

    [AvaloniaFact]
    public void MenuToggle()
    {
        var mi = new MenuItem { Header = "x", ToggleType = MenuItemToggleType.CheckBox };
        var menu = new Menu { Items = { new MenuItem { Header = "File", Items = { mi } } } };
        var w = new Window { Content = menu };
        w.Show();
        bool seen = false;
        mi.Click += (_, _) => { seen = mi.IsChecked; };
        mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        o.WriteLine($"RaiseEvent: checked after = {mi.IsChecked}, seen in handler = {seen}");
        mi.IsChecked = false;
        bool seen2=false; mi.Click += (_, _) => { seen2 = mi.IsChecked; };
        typeof(MenuItem).GetMethod("Avalonia.Input.IClickableControl.RaiseClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mi, null);
        o.WriteLine($"RaiseClick: checked after = {mi.IsChecked}, seen in handler = {seen2}");
        mi.IsChecked = false;
        var m = typeof(MenuItem).GetMethod("RaiseClick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        o.WriteLine("RaiseClick method: " + (m != null));
        foreach (var mm in typeof(MenuItem).GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
            if (mm.Name.Contains("Click") || mm.Name.Contains("Toggle")) o.WriteLine(mm.ToString());
    }
}
