// STUB (WP-Integration): replaced by WP-Options – keep the public members listed below, they are used by: FormMain.cs, Bookmarks/BookmarkCopyDialog.cs, Bookmarks/BookmarkManager.cs (now Core: BookmarkManager.BookmarksChanged -> mage.UI.CoreHooks -> UpdateBookmarkEditor)
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Bookmarks;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Bookmarks/FormBookmarks.cs</c>, owned by <b>WP-Options</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Options")]
public class FormBookmarks : MageDialog, Editor
{
    public FormBookmarks(bool isDialog = false)
    {
        StubInfo.Apply(this);
    }

    public void UpdateEditor() { /* STUB (mage.Editor) */ }

    public static void UpdateBookmarkEditor() { foreach (FormBookmarks editor in mage.UI.WindowManager.GetOpen<FormBookmarks>()) editor.UpdateEditor(); }   // wired to BookmarkManager.BookmarksChanged by CoreHooks

    public CollectionBox LastCollectionUsed { get; set; }

    public Avalonia.Controls.ListBox listbox_globalCollections = new Avalonia.Controls.ListBox();   // original: WinForms ListBox

    public Avalonia.Controls.ListBox listbox_projectCollections = new Avalonia.Controls.ListBox();

    public Avalonia.Controls.TreeViewItem ResultValue = null;   // original: TreeNode (selected bookmark, its Tag is the Bookmark)


    /// <summary>Last used collection list box + its selected index (original nested struct).</summary>
    public struct CollectionBox
    {
        public Avalonia.Controls.ListBox Box;   // original: WinForms ListBox
        public int SelectedIndex;
    }
}
