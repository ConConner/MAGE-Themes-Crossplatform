using System.Linq;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Platform;
using mage.UI;
using Xunit;

namespace mage.Desktop.Tests;

public class DialogTests
{
    private sealed class OkDialog : MageDialog
    {
        public Button Ok = new() { Content = "OK" };
        public Button Cancel = new() { Content = "Cancel" };
        public OkDialog()
        {
            Width = 200; Height = 100;
            Content = new StackPanel { Children = { Ok, Cancel } };
            Ok.Click += (_, _) => DialogResult = DialogResult.OK;
            AcceptButton = Ok;
            CancelButton = Cancel;
            Cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        }
    }

    private sealed class CustomResultDialog : Window
    {
        public CustomResultDialog() { Width = 100; Height = 100; }
    }

    [AvaloniaFact]
    public void ShowDialogSyncReturnsDialogResult()
    {
        var dlg = new OkDialog();
        TestUtil.WhenShown<OkDialog>(d => d.DialogResult = DialogResult.OK);
        var owner = new Window { Width = 300, Height = 200 };
        owner.Show();
        DialogResult r = dlg.ShowDialogSync(owner);
        Assert.Equal(DialogResult.OK, r);
        Assert.False(dlg.IsVisible);
        owner.Close();
    }

    [AvaloniaFact]
    public void ShowDialogSyncWithoutOwnerStillBlocksAndReturns()
    {
        TestUtil.CloseAllWindows();
        var dlg = new OkDialog();
        TestUtil.WhenShown<OkDialog>(d => MageDialog.Click(d.Ok));
        Assert.Equal(DialogResult.OK, dlg.ShowDialogSync(null));
    }

    [AvaloniaFact]
    public void ClosingWithTitleBarGivesCancel()
    {
        var dlg = new OkDialog();
        TestUtil.WhenShown<OkDialog>(d => d.Close());
        Assert.Equal(DialogResult.Cancel, dlg.ShowDialogSync(null));
    }

    [AvaloniaFact]
    public void GenericVariantReturnsCloseArgument()
    {
        var dlg = new CustomResultDialog();
        TestUtil.WhenShown<CustomResultDialog>(d => d.Close("hello"));
        Assert.Equal("hello", dlg.ShowDialogSync<string>(null));
    }

    [AvaloniaFact]
    public void NonMageDialogReturnsDialogResultPassedToClose()
    {
        var dlg = new CustomResultDialog();
        TestUtil.WhenShown<CustomResultDialog>(d => d.Close(DialogResult.Retry));
        Assert.Equal(DialogResult.Retry, dlg.ShowDialogSync(null));
    }

    [AvaloniaFact]
    public void AcceptAndCancelButtonsReactToEnterAndEscape()
    {
        var dlg = new OkDialog();
        TestUtil.WhenShown<OkDialog>(d => d.KeyPress(Avalonia.Input.Key.Escape, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Escape, null));
        Assert.Equal(DialogResult.Cancel, dlg.ShowDialogSync(null));

        var dlg2 = new OkDialog();
        TestUtil.WhenShown<OkDialog>(d =>
        {
            d.Focus();
            d.KeyPress(Avalonia.Input.Key.Enter, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Enter, "\r");
        });
        Assert.Equal(DialogResult.OK, dlg2.ShowDialogSync(null));
    }

    [AvaloniaFact]
    public void XamlResultAttachedPropertyClosesDialog()
    {
        var dlg = new MageDialog { Width = 100, Height = 100 };
        var b = new Button { Content = "x" };
        MageDialog.SetResult(b, DialogResult.Yes);
        dlg.Content = b;
        TestUtil.WhenShown<MageDialog>(d => MageDialog.Click(b));
        Assert.Equal(DialogResult.Yes, dlg.ShowDialogSync(null));
    }
}

public class WindowManagerTests
{
    [AvaloniaFact]
    public void ShowSingleReusesTheOpenInstance()
    {
        TestUtil.CloseAllWindows();
        var a = WindowManager.ShowSingle<ControlGallery>();
        HeadlessTestHelper.Pump();
        var b = WindowManager.ShowSingle<ControlGallery>();
        Assert.Same(a, b);
        Assert.Contains(a, WindowManager.OpenWindows);
        a.Close();
        HeadlessTestHelper.Pump();
        Assert.DoesNotContain(a, WindowManager.OpenWindows);
        var c = WindowManager.ShowSingle<ControlGallery>();
        Assert.NotSame(a, c);
        WindowManager.CloseAll();
        HeadlessTestHelper.Pump();
        Assert.Empty(WindowManager.OpenWindows);
    }

    [AvaloniaFact]
    public void ShowCreatesNewInstancesEachTime()
    {
        TestUtil.CloseAllWindows();
        var a = WindowManager.Show<MessageBoxHost>();
        var b = WindowManager.Show<MessageBoxHost>();
        Assert.NotSame(a, b);
        Assert.Equal(2, WindowManager.GetOpen<MessageBoxHost>().Count());
        TestUtil.CloseAllWindows();
    }

    public class MessageBoxHost : Window { public MessageBoxHost() { Width = 50; Height = 50; } }
}
