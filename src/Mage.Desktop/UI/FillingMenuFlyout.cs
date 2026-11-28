using Avalonia.Controls;
using System;

namespace mage.UI;

/// <summary>
/// A <see cref="MenuFlyout"/> that is filled right before it opens - the replacement for WinForms <c>DropDownOpening</c>.
/// Items added in <see cref="Avalonia.Controls.Primitives.FlyoutBase.Opening"/> are never shown (the popup opens as an empty 2px strip),
/// so <see cref="Filling"/> is raised before the popup is shown instead.
/// <code>&lt;ui:FillingMenuFlyout Filling="button_undo_DropDownOpening" /&gt;</code>
/// </summary>
public class FillingMenuFlyout : MenuFlyout
{
    /// <summary>Raised before every opening; the handler (re)fills <see cref="MenuFlyout.Items"/>. Sender is this flyout.</summary>
    public event EventHandler Filling;

    protected override bool ShowAtCore(Control placementTarget, bool showAtPointer = false)
    {
        Filling?.Invoke(this, EventArgs.Empty);
        return base.ShowAtCore(placementTarget, showAtPointer);
    }
}
