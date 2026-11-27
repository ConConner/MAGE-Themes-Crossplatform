using Avalonia.Threading;
using mage.Platform;
using System;

namespace mage.UI;

/// <summary>
/// Desktop implementation of <see cref="IUiServices"/>; installed into <c>mage.Platform.Ui.Services</c> by <c>App</c>.
/// Core code calls <c>mage.Platform.MessageBox.Show(...)</c> and ends up here.
/// </summary>
public sealed class AvaloniaUiServices : IUiServices
{
    public DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
    {
        if (!Dispatcher.UIThread.CheckAccess())
            return Dispatcher.UIThread.Invoke(() => ShowMessage(text, caption, buttons, icon, defaultButton));

        var window = new MessageBoxWindow(text, caption, buttons, icon, defaultButton);
        return window.ShowDialogSync(null);
    }

    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
