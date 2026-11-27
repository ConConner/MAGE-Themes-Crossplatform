// STUB (WP-Integration): replaced by WP-Options – keep the public members listed below, they are used by: nothing in the original except the window opening itself (constructor kept for completeness)
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Bookmarks;

/// <summary>
/// STUB (class) for <c>mage/Bookmarks/RecentOffsetsMenu.cs</c>, owned by <b>WP-Options</b>. Only the members used from outside the class exist; bodies do nothing.
/// NEW (WP-Integration; not in the original): the UI half of <c>Bookmarks/RecentOffsets.cs</c> (Core keeps only the data functions
/// <c>RecentOffsets.GetRecentOffsets/AddRecentOffset</c>). The original owned a static WinForms <c>ContextMenuStrip Context</c> that the
/// <c>FlatTextBox</c> opened with <c>RecentOffsets.ContextTextBox = this</c>. WP-Options implements it: a flyout/context menu of the recent
/// offsets plus "Choose Bookmark..." (<c>FormBookmarks(true)</c>, then <c>RecentOffsets.AddRecentOffset(bookmark.PathString, bookmark.Value)</c>).
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Options")]
public class RecentOffsetsMenu
{
    public static void Show(Avalonia.Controls.Control anchor, Avalonia.Controls.TextBox target) { /* STUB */ }
}
