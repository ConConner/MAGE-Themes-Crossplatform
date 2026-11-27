using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using mage.Platform;
using System;
using System.Threading.Tasks;

namespace mage.UI;

/// <summary>
/// Synchronous modal dialogs for ported code that needs the result inline. The calling code is suspended in a
/// nested dispatcher loop (<c>Dispatcher.UIThread.PushFrame</c>) - the UI stays responsive.
/// <code>
/// var dlg = new FormJump();
/// if (dlg.ShowDialogSync(this) == DialogResult.OK) Jump(dlg.Offset);
/// string name = new FormInput().ShowDialogSync&lt;string&gt;(this);   // dialog calls Close("text")
/// </code>
/// </summary>
public static class DialogExtensions
{
    /// <summary>
    /// Shows <paramref name="dlg"/> modally and blocks until it closes. Returns <see cref="MageDialog.DialogResult"/> for
    /// <see cref="MageDialog"/>s, otherwise the <c>DialogResult</c> passed to <c>Close(...)</c> (None if closed without one).
    /// <paramref name="owner"/> may be null: the active / main window is used; with no window at all (start-up) the
    /// dialog is shown centred on the screen.
    /// </summary>
    public static DialogResult ShowDialogSync(this Window dlg, Window owner = null)
    {
        DialogResult result = dlg.ShowDialogSync<DialogResult>(owner);
        if (dlg is MageDialog md) return md.DialogResult;
        return result;
    }

    /// <summary>Same as above for dialogs that close with a custom result object: <c>Close(result)</c>.</summary>
    public static T ShowDialogSync<T>(this Window dlg, Window owner = null)
    {
        if (dlg == null) throw new ArgumentNullException(nameof(dlg));
        owner = WindowManager.ResolveOwner(owner, dlg);

        Window ghost = null;
        if (owner == null)
        {
            // Nothing to be modal to (start-up): use an invisible owner so ShowDialog still works.
            ghost = new Window
            {
                Width = 1, Height = 1, Opacity = 0, ShowInTaskbar = false, SystemDecorations = SystemDecorations.None,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, CanResize = false,
            };
            ghost.Show();
            owner = ghost;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        try
        {
            Task<T> task = dlg.ShowDialog<T>(owner);
            SyncHelper.Wait(task);
            return task.IsCompletedSuccessfully ? task.Result : default;
        }
        finally
        {
            ghost?.Close();
        }
    }
}
