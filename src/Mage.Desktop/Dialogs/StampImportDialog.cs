using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using mage.Platform;
using mage.UI;

namespace mage.Dialogs;

/// <summary>
/// Asks whether imported stamps replace the existing collection or are added to it.
/// Replaces the WinForms <c>TaskDialog</c> with two command links of the original stamp editor.
/// Result: <see cref="DialogResult.Yes"/> = replace, <see cref="DialogResult.No"/> = add, <see cref="DialogResult.Cancel"/>.
/// </summary>
public sealed class StampImportDialog : MageDialog
{
    public Button ReplaceButton { get; }
    public Button AddButton { get; }

    public StampImportDialog(string heading, int existingStamps)
    {
        Title = "Import stamp collection";
        SizeToContent = SizeToContent.WidthAndHeight;
        MinWidth = 380;
        MaxWidth = 520;

        ReplaceButton = CommandLink("Import as new collection",
            $"Replaces the {existingStamps} existing stamp{(existingStamps == 1 ? "" : "s")} of this tileset.", DialogResult.Yes);
        AddButton = CommandLink("Add to existing collection",
            "Keeps the existing stamps and adds the imported ones after them.", DialogResult.No);
        Button cancel = new()
        {
            Content = "Cancel",
            MinWidth = 80,
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        AcceptButton = ReplaceButton;
        CancelButton = cancel;

        Content = new StackPanel
        {
            Margin = new Thickness(20, 16, 20, 12),
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = heading, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) },
                ReplaceButton,
                AddButton,
                new Border { Height = 6 },
                cancel,
            },
        };
        Opened += (_, _) => ReplaceButton.Focus();
    }

    private Button CommandLink(string title, string description, DialogResult result)
    {
        Button b = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 8),
            Content = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = "➜  " + title, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Margin = new Thickness(22, 0, 0, 0) },
                },
            },
        };
        b.Click += (_, _) => DialogResult = result;
        return b;
    }
}
