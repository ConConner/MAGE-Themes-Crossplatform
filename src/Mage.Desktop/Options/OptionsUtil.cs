using Avalonia.Controls;
using mage.UI;

namespace mage.Options;

public static class OptionsUtil
{
    /// <summary>The window hosting <paramref name="c"/> (file dialogs need an owner); falls back to the active window.</summary>
    public static Window OwnerOf(Control c) => TopLevel.GetTopLevel(c) as Window ?? WindowManager.ActiveWindow;

    /// <summary>
    /// Makes the radio buttons mutually exclusive without <c>GroupName</c>. Avalonia keeps the buttons of a group that were never attached to a visual tree
    /// in one process wide group manager, so unused page instances (the option pages are created eagerly) would uncheck the buttons of the shown page.
    /// </summary>
    public static void ExclusiveRadios(params RadioButton[] buttons)
    {
        bool busy = false;
        foreach (RadioButton b in buttons)
        {
            b.IsCheckedChanged += (s, _) =>
            {
                if (busy || ((RadioButton)s).IsChecked != true) return;
                busy = true;
                foreach (RadioButton other in buttons) if (other != s) other.IsChecked = false;
                busy = false;
            };
        }
    }
}
