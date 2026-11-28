using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;

namespace mage.Bookmarks;

/// <summary>
/// The UI half of <c>RecentOffsets</c> (Core keeps the data): a context menu with the recently used offsets plus "Choose Bookmark..."
/// that opens the bookmark chooser. Used by the offset text boxes of the editors (original: <c>RecentOffsets.Context</c> opened by <c>FlatTextBox</c>).
/// </summary>
public class RecentOffsetsMenu
{
    /// <summary>
    /// Attached property = <c>FlatTextBox.ValueBox</c> of the original: such an offset box (a) opens the recent offsets menu on right click
    /// (instead of the standard cut / copy / paste menu) and (b) remembers a valid value as a recent offset when it loses the focus
    /// (<c>FlatTextBox.textBox_Leave</c> -> <c>Config.AddRecentOffset(Text, value)</c>). Usage: <c>bm:RecentOffsetsMenu.ValueBox="True"</c>.
    /// </summary>
    public static readonly AttachedProperty<bool> ValueBoxProperty =
        AvaloniaProperty.RegisterAttached<RecentOffsetsMenu, TextBox, bool>("ValueBox");

    public static bool GetValueBox(TextBox box) => box.GetValue(ValueBoxProperty);
    public static void SetValueBox(TextBox box, bool value) => box.SetValue(ValueBoxProperty, value);

    static RecentOffsetsMenu()
    {
        ValueBoxProperty.Changed.AddClassHandler<TextBox>((box, e) =>
        {
            box.LostFocus -= ValueBox_LostFocus;
            if (e.NewValue is true)
            {
                var menu = new ContextMenu { Placement = PlacementMode.Bottom };   // original: Context.Show(textBox, new Point(0, Height))
                menu.Opening += (_, _) => menu.ItemsSource = BuildItems(box);
                box.ContextMenu = menu;
                box.LostFocus += ValueBox_LostFocus;
            }
            else box.ClearValue(Control.ContextMenuProperty);
        });
    }

    private static void ValueBox_LostFocus(object sender, RoutedEventArgs e)
    {
        var box = (TextBox)sender;
        if (string.IsNullOrEmpty(box.Text)) return;
        try
        {
            int value = Hex.ToInt(box.Text);
            //TODO: Check here if value is a bookmark   (original comment)
            RecentOffsets.AddRecentOffset(box.Text, value);
        }
        catch { }
    }

    /// <summary>Test hook: when set, <c>Choose Bookmark...</c> returns this bookmark instead of showing <see cref="FormBookmarks"/>.</summary>
    public static Func<Bookmark> ChooseBookmarkOverride { get; set; }

    /// <summary>Builds the menu for <paramref name="target"/> (the text box that receives the chosen offset).</summary>
    public static ContextMenu Create(TextBox target)
    {
        var menu = new ContextMenu();
        menu.ItemsSource = BuildItems(target);
        return menu;
    }

    private static List<Control> BuildItems(TextBox target)
    {
        var items = new List<Control>();
        foreach (KeyValuePair<string, int> kvp in RecentOffsets.GetRecentOffsets())
        {
            var button = new MenuItem { Header = kvp.Key, Tag = kvp.Value.ToString() };
            button.Click += (_, _) => RecentOffsetButtonPressed(button, target);
            items.Add(button);
        }
        if (items.Count >= 1) items.Add(new Separator());

        var bookmarkButton = new MenuItem { Header = "Choose Bookmark..." };
        bookmarkButton.Click += (_, _) => BookmarkButton_Click(target);
        items.Add(bookmarkButton);
        return items;
    }

    /// <summary>Opens the menu below <paramref name="anchor"/> (the text box itself or its drop-down button).</summary>
    public static void Show(Control anchor, TextBox target)
    {
        ContextMenu menu = Create(target);
        menu.Placement = Avalonia.Controls.PlacementMode.Bottom;
        menu.Open(anchor);
    }

    private static void RecentOffsetButtonPressed(MenuItem button, TextBox target)
    {
        int value = 0;
        if (int.TryParse(button.Tag as string, out value))
        {
            target.Text = Hex.ToString(value);
        }
    }

    private static void BookmarkButton_Click(TextBox target)
    {
        Bookmark bookmark;
        if (ChooseBookmarkOverride != null) bookmark = ChooseBookmarkOverride();
        else
        {
            FormBookmarks dialog = new FormBookmarks(true);
            if (dialog.ShowDialogSync(TopLevel.GetTopLevel(target) as Window) != DialogResult.OK) return;
            bookmark = dialog.ResultValue?.Tag as Bookmark;
        }
        if (bookmark == null) return;

        target.Text = Hex.ToString(bookmark.Value);
        RecentOffsets.AddRecentOffset(bookmark.PathString, bookmark.Value);
    }
}
