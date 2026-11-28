using Avalonia.Controls;
using mage.UI;

namespace mage.Options;

internal static class OptionsUtil
{
    /// <summary>The window hosting <paramref name="c"/> (file dialogs need an owner); falls back to the active window.</summary>
    public static Window OwnerOf(Control c) => TopLevel.GetTopLevel(c) as Window ?? WindowManager.ActiveWindow;
}
