using Avalonia.Controls;
using mage.Platform;
using System.Threading.Tasks;

namespace mage.UI;

/// <summary>
/// Async message boxes (preferred in new UI code: <c>await MessageBoxAsync.Show(this, "Saved")</c>).
/// Same window as <c>mage.Platform.MessageBox.Show</c> but does not block the caller.
/// </summary>
public static class MessageBoxAsync
{
    public static Task<DialogResult> Show(Window owner, string text, string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
    {
        var window = new MessageBoxWindow(text, caption, buttons, icon, defaultButton);
        owner = WindowManager.ResolveOwner(owner, window);
        if (owner == null)
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var tcs = new TaskCompletionSource<DialogResult>();
            window.Closed += (_, _) => tcs.TrySetResult(window.DialogResult);
            window.Show();
            return tcs.Task;
        }
        return ShowCore(window, owner);
    }

    public static Task<DialogResult> Show(string text, string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        => Show(null, text, caption, buttons, icon, defaultButton);

    private static async Task<DialogResult> ShowCore(MessageBoxWindow window, Window owner)
    {
        await window.ShowDialog(owner);
        return window.DialogResult;
    }
}
