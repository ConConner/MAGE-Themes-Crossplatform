using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;
using System.Collections.Generic;

namespace mage.Bookmarks;

/// <summary>Asks where to copy a bookmark / folder to (global or project collections, new or existing collection, with or without path).</summary>
public partial class BookmarkCopyDialog : MageDialog
{
    public struct BookmarkCopyDialogResult
    {
        public ListBox GoalListBox;
        public List<BookmarkFolder> GoalCollections;
        public bool CreateNewCollection;
        public BookmarkFolder SelectedCollection;
        public bool IncludePath;
    }

    public BookmarkCopyDialogResult CopyDialogResult;
    private new FormBookmarks Parent;

    /// <summary>For the XAML runtime loader / previewer only.</summary>
    public BookmarkCopyDialog() : this(new Bookmark { Name = "" }, null) { }

    public BookmarkCopyDialog(BookmarkItem sourceItem, FormBookmarks parent)
    {
        InitializeComponent();
        AcceptButton = button_ok;
        CancelButton = button_cancel;
        mage.Options.OptionsUtil.ExclusiveRadios(radio_global, radio_project);
        mage.Options.OptionsUtil.ExclusiveRadios(radio_createCollection, radio_addToExisting);
        button_ok.Click += button_ok_Click;
        button_cancel.Click += button_cancel_Click;
        radio_global.IsCheckedChanged += radio_global_CheckedChanged;
        radio_createCollection.IsCheckedChanged += radio_createCollection_CheckedChanged;

        Parent = parent;

        // Set label
        if (sourceItem is BookmarkFolder folder) label_bookmarkName.Text = $"Folder: {folder.Name} ({folder.CountBookmarks()})";
        if (sourceItem is Bookmark) label_bookmarkName.Text = $"Bookmark: {sourceItem.Name}";

        radio_project.IsChecked = true;
        radio_createCollection.IsChecked = true;

        if (parent != null)
        {
            radio_global.IsEnabled = parent.LastCollectionUsed.Box != parent.listbox_globalCollections;
            if (parent.LastCollectionUsed.Box == parent.listbox_projectCollections)
            {
                radio_project.IsEnabled = false;
                radio_global.IsChecked = true;
            }
        }
        // PORT-NOTE: the original filled the list only when the radio buttons changed, so "add to existing" showed an empty list for the
        // initially selected project collections until the user toggled the target; fill it for the initial state, too
        radio_global_CheckedChanged(null, null);
    }

    private void button_ok_Click(object sender, RoutedEventArgs e)
    {
        // Get selected collection from listbox
        BookmarkFolder selectedCollection = null;
        List<BookmarkFolder> collectionSource = radio_global.IsChecked == true ? BookmarkManager.GlobalCollections : BookmarkManager.ProjectCollections;
        if (list_collections.SelectedIndex != -1) selectedCollection = collectionSource[list_collections.SelectedIndex];

        CopyDialogResult = new()
        {
            GoalListBox = radio_global.IsChecked == true ? Parent.listbox_globalCollections : Parent.listbox_projectCollections,
            GoalCollections = collectionSource,
            CreateNewCollection = radio_createCollection.IsChecked == true,
            SelectedCollection = selectedCollection,
            IncludePath = checkbox_includePath.IsChecked == true
        };

        DialogResult = DialogResult.OK;
    }

    private void button_cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DialogResult.Cancel;
    }

    private void radio_global_CheckedChanged(object sender, RoutedEventArgs e)
    {
        List<BookmarkFolder> collectionsSource = BookmarkManager.ProjectCollections;
        if (radio_global.IsChecked == true) collectionsSource = BookmarkManager.GlobalCollections;

        list_collections.Items.Clear();
        foreach (BookmarkFolder collection in collectionsSource) list_collections.Items.Add(collection.Name);
    }

    private void radio_createCollection_CheckedChanged(object sender, RoutedEventArgs e)
    {
        list_collections.IsEnabled = radio_addToExisting.IsChecked == true;
    }
}
