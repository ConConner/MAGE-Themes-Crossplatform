using Avalonia.Controls;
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
    /// <summary>Test hook: when set, <c>Choose Bookmark...</c> returns this bookmark instead of showing <see cref="FormBookmarks"/>.</summary>
    public static Func<Bookmark> ChooseBookmarkOverride { get; set; }

    /// <summary>Builds the menu for <paramref name="target"/> (the text box that receives the chosen offset).</summary>
    public static ContextMenu Create(TextBox target)
    {
        var menu = new ContextMenu();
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

        menu.ItemsSource = items;
        return menu;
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
