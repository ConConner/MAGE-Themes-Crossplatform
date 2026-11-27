// STUB (WP-Integration): replaced by WP-Main – window part of the stub (menu / status bar). The members used by other windows are in FormMain.cs.
using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.Linq;

namespace mage;

public partial class FormMain : Window
{
    public FormMain()
    {
        InitializeComponent();
        Instance = this;
        BuildStubMenu();
        NativeMenuHelper.AttachNativeMenu(this, menuStrip_main);   // macOS: system menu bar
        Closed += (_, _) => { if (Instance == this) Instance = null; };
    }

    /// <summary>Debug → Stub windows: one entry per <see cref="StubAttribute"/> class (opens it with default constructor arguments).</summary>
    private void BuildStubMenu()
    {
        foreach (var group in StubInfo.AllStubTypes().Where(t => typeof(Window).IsAssignableFrom(t)).GroupBy(StubInfo.OwnerOf).OrderBy(g => g.Key))
        {
            var groupItem = new MenuItem { Header = group.Key };
            foreach (Type t in group.OrderBy(t => t.Name))
            {
                var item = new MenuItem { Header = t.Name };
                item.Click += (_, _) => OpenStub(t);
                groupItem.Items.Add(item);
            }
            menuItem_stubs.Items.Add(groupItem);
        }
    }

    private void OpenStub(Type type)
    {
        if (StubInfo.Instantiate(type) is Window w)
        {
            w.Show(this);
            label_status.Text = "Opened stub " + type.Name;
        }
    }

    private async void menuItem_open_Click(object sender, RoutedEventArgs e)
    {
        string path = await FileDialogs.OpenFileAsync(this, "Open ROM", "GBA ROM files (*.gba)|*.gba|All files (*.*)|*.*");
        if (path == null) { label_status.Text = "Open cancelled"; return; }
        OpenROM(path);
        label_status.Text = filename == null ? "Could not open " + path : "Opened " + path;
    }

    private void menuItem_exit_Click(object sender, RoutedEventArgs e) => Close();

    private void menuItem_controlGallery_Click(object sender, RoutedEventArgs e)
        => WindowManager.ShowSingle<ControlGallery>(this);

    private void menuItem_messageBox_Click(object sender, RoutedEventArgs e)
    {
        DialogResult r = MessageBox.Show("Do you want to continue?", "Message box test", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        label_status.Text = "Result: " + r;
    }

    private async void menuItem_about_Click(object sender, RoutedEventArgs e)
        => await MessageBoxAsync.Show(this, "MAGE - Metroid Advance Game Editor\n(stub window of WP-Integration)", "About", icon: MessageBoxIcon.Information);
}
