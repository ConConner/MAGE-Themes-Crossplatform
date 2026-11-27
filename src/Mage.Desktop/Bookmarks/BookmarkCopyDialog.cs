// STUB (WP-Integration): replaced by WP-Options – keep the public members listed below, they are used by: Bookmarks/FormBookmarks.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Bookmarks;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Bookmarks/BookmarkCopyDialog.cs</c>, owned by <b>WP-Options</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Options")]
public class BookmarkCopyDialog : MageDialog
{
    public BookmarkCopyDialog(BookmarkItem sourceItem, FormBookmarks parent)
    {
        StubInfo.Apply(this);
    }

    public BookmarkCopyDialogResult CopyDialogResult;


    public struct BookmarkCopyDialogResult
    {
        public Avalonia.Controls.ListBox GoalListBox;   // original: WinForms ListBox
        public List<BookmarkFolder> GoalCollections;
        public bool CreateNewCollection;
        public BookmarkFolder SelectedCollection;
        public bool IncludePath;
    }
}
