using mage.Options;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mage.Bookmarks;

/// <summary>
/// Data part of the "recent offsets" context menu of the offset text boxes.
/// TODO-PORT(UI): the original also owned the WinForms ContextMenuStrip (<c>Context</c>, built on Opening from
/// <see cref="GetRecentOffsets"/>, plus a "Choose Bookmark..." entry that opens FormBookmarks(true) and, for the chosen
/// bookmark, writes <c>Hex.ToString(bookmark.Value)</c> into the text box and calls <see cref="AddRecentOffset"/>).
/// The desktop re-implements that menu on top of these two functions.
/// </summary>
public static class RecentOffsets
{
    /// <summary>The recently used offsets (label, value), newest first.</summary>
    public static IReadOnlyList<KeyValuePair<string, int>> GetRecentOffsets()
    {
        return AppState.Config.RecentOffsets.ToList();
    }

    /// <summary>Remembers an offset that was chosen from a bookmark (Config.AddRecentOffset).</summary>
    public static void AddRecentOffset(string label, int value)
    {
        Config.AddRecentOffset(AppState.Config, label, value);
    }
}
