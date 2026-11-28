using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using mage.Platform;
using mage.UI;
using System.Drawing;
using AColor = Avalonia.Media.Color;

namespace mage.Dialogs;

/// <summary>
/// Replacement for the WinForms <c>ColorDialog</c> (used by RoomViewSettings and RoomPixelImageExportDialog): a modal dialog with Avalonia's <see cref="ColorView"/>
/// (no alpha). <code>if (ColorPickDialog.Pick(owner, ref color)) ...</code>
/// </summary>
public class ColorPickDialog : MageDialog
{
    private readonly ColorView view;

    public ColorPickDialog(Color initial)
    {
        Title = "Color";
        SizeToContent = SizeToContent.WidthAndHeight;
        view = new ColorView
        {
            IsAlphaVisible = false,
            IsAlphaEnabled = false,
            IsColorSpectrumSliderVisible = true,
            IsColorPaletteVisible = false,
            IsComponentSliderVisible = true,
            Color = AColor.FromRgb(initial.R, initial.G, initial.B),
        };
        var ok = new Button { Content = "OK", MinWidth = 75, IsDefault = true };
        var cancel = new Button { Content = "Cancel", MinWidth = 75 };
        MageDialog.SetResult(ok, DialogResult.OK);
        MageDialog.SetResult(cancel, DialogResult.Cancel);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } };
        Content = new StackPanel { Margin = new Thickness(12), Spacing = 10, Children = { view, buttons } };
        AcceptButton = ok;
        CancelButton = cancel;
    }

    /// <summary>The color the user picked (valid when the dialog result is OK).</summary>
    public Color Color => Color.FromArgb(view.Color.R, view.Color.G, view.Color.B);

    /// <summary>Shows the dialog; returns true and updates <paramref name="color"/> when OK was pressed.</summary>
    public static bool Pick(Avalonia.Controls.Window owner, ref Color color)
    {
        var dlg = new ColorPickDialog(color);
        if (dlg.ShowDialogSync(owner) != DialogResult.OK) return false;
        color = dlg.Color;
        return true;
    }
}
