using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Platform;
using mage.UI;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace mage.Desktop.Tests;

public class MessageBoxTests
{
    [AvaloniaFact]
    public void UiServicesAreInstalledByApp()
    {
        Assert.IsType<AvaloniaUiServices>(Ui.Services);
    }

    [AvaloniaTheory]
    [InlineData(MessageBoxButtons.OK, 0, DialogResult.OK)]
    [InlineData(MessageBoxButtons.OKCancel, 1, DialogResult.Cancel)]
    [InlineData(MessageBoxButtons.YesNo, 0, DialogResult.Yes)]
    [InlineData(MessageBoxButtons.YesNo, 1, DialogResult.No)]
    [InlineData(MessageBoxButtons.YesNoCancel, 2, DialogResult.Cancel)]
    [InlineData(MessageBoxButtons.AbortRetryIgnore, 1, DialogResult.Retry)]
    [InlineData(MessageBoxButtons.RetryCancel, 0, DialogResult.Retry)]
    public void ClickedButtonIsReturned(MessageBoxButtons set, int buttonIndex, DialogResult expected)
    {
        TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[buttonIndex]));
        DialogResult r = MessageBox.Show("text", "caption", set, MessageBoxIcon.Information);
        Assert.Equal(expected, r);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void ButtonLabelsFollowTheButtonSet()
    {
        var w = new MessageBoxWindow("t", "c", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
        Assert.Equal(new object[] { "Yes", "No", "Cancel" }, w.Buttons.Select(b => b.Content).ToArray());
    }

    [AvaloniaFact]
    public void EnterPressesTheDefaultButton()
    {
        TestUtil.WhenShown<MessageBoxWindow>(w =>
        {
            Assert.True(w.Buttons[1].IsFocused || w.AcceptButton == w.Buttons[1]);
            w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        });
        // second button is the default: "No"
        DialogResult r = MessageBox.Show("Really?", "c", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        Assert.Equal(DialogResult.No, r);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void EnterWithoutFocusUsesAcceptButton()
    {
        TestUtil.WhenShown<MessageBoxWindow>(w =>
        {
            ((Control)w.Content).Focus();   // focus something else than a button
            w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
        });
        DialogResult r = MessageBox.Show("Really?", "c", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
        Assert.Equal(DialogResult.Yes, r);   // default button 1
        TestUtil.CloseAllWindows();
    }

    [AvaloniaTheory]
    [InlineData(MessageBoxButtons.OK, DialogResult.OK)]
    [InlineData(MessageBoxButtons.OKCancel, DialogResult.Cancel)]
    [InlineData(MessageBoxButtons.YesNo, DialogResult.No)]
    [InlineData(MessageBoxButtons.YesNoCancel, DialogResult.Cancel)]
    public void EscapeReturnsCancelLikeResult(MessageBoxButtons set, DialogResult expected)
    {
        TestUtil.WhenShown<MessageBoxWindow>(w => w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null));
        DialogResult r = MessageBox.Show("text", "c", set);
        Assert.Equal(expected, r);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaTheory]
    [InlineData(MessageBoxButtons.OK, DialogResult.OK)]
    [InlineData(MessageBoxButtons.YesNo, DialogResult.No)]
    [InlineData(MessageBoxButtons.OKCancel, DialogResult.Cancel)]
    public void ClosingWithTheTitleBarReturnsTheDocumentedResult(MessageBoxButtons set, DialogResult expected)
    {
        TestUtil.WhenShown<MessageBoxWindow>(w => w.Close());
        DialogResult r = MessageBox.Show("text", "c", set);
        Assert.Equal(expected, r);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public async Task AsyncVariantReturnsClickedResult()
    {
        TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
        DialogResult r = await MessageBoxAsync.Show(null, "async", "c", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        Assert.Equal(DialogResult.Yes, r);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void LongTextIsWrappedAndWindowStaysWithinMaxWidth()
    {
        var w = new MessageBoxWindow(new string('x', 40).Replace("x", "word ") + "end", "caption", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
        w.Show();
        HeadlessTestHelper.Pump();
        Assert.True(w.Bounds.Width <= 600.5, "width " + w.Bounds.Width);
        Assert.True(w.Bounds.Height > 100);
        w.Close();
    }

    [AvaloniaFact]
    public void MessageBoxScreenshots()
    {
        foreach (var icon in new[] { MessageBoxIcon.Information, MessageBoxIcon.Question, MessageBoxIcon.Warning, MessageBoxIcon.Error, MessageBoxIcon.None })
        {
            var w = new MessageBoxWindow("This is the message text. It can be long enough to wrap onto a second line when the window gets too wide, and it is selectable.\n\nSecond paragraph.",
                "MAGE - " + icon, MessageBoxButtons.YesNoCancel, icon, MessageBoxDefaultButton.Button1);
            HeadlessTestHelper.Screenshot(w, $"messagebox_{icon}.png");
            w.Close();
        }
    }
}
