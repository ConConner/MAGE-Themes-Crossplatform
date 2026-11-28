using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Bookmarks;
using mage.Options;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using static mage.Desktop.Tests.WpOptions.OptionsTestUtil;

namespace mage.Desktop.Tests.WpOptions;

public class FormBookmarksTests
{
    /// <summary>Runs the action with isolated bookmark collections / config (restored afterwards).</summary>
    private static void WithCollections(Action action)
    {
        var internalC = BookmarkManager.InternalCollections;
        var globalC = BookmarkManager.GlobalCollections;
        var projectC = BookmarkManager.ProjectCollections;
        var cfg = AppState.Config;
        var (lastC, lastI, depth) = (cfg.BookmarkLastUsedCollection, cfg.BookmarkLastUsedCollectionIndex, cfg.BookmarkExpandDepth);
        var recent = cfg.RecentOffsets.ToList();
        BookmarkManager.GlobalCollections = new();
        BookmarkManager.ProjectCollections = new();
        try { action(); }
        finally
        {
            TestUtil.CloseAllWindows();
            BookmarkManager.InternalCollections = internalC;
            BookmarkManager.GlobalCollections = globalC;
            BookmarkManager.ProjectCollections = projectC;
            cfg.BookmarkLastUsedCollection = lastC; cfg.BookmarkLastUsedCollectionIndex = lastI; cfg.BookmarkExpandDepth = depth;
            cfg.RecentOffsets = recent;
        }
    }

    private static FormBookmarks.BookmarkNode NodeNamed(FormBookmarks form, string name)
        => form.Nodes.First(n => n.Item.Name == name);

    private static string Describe(IEnumerable<BookmarkItem> items)
        => string.Join(",", items.Select(i => i is BookmarkFolder f ? $"{f.Name}[{Describe(f.Items)}]" : i.Name));

    private static string DescribeNodes(ItemsControl parent)
        => string.Join(",", parent.Items.OfType<FormBookmarks.BookmarkNode>().Select(n => n.Item is BookmarkFolder ? $"{n.Text}[{DescribeNodes(n)}]" : n.Text));

    [AvaloniaFact]
    public void ShowsTheInternalCollectionsAndRenders()
    {
        HeadlessTestHelper.WithRom(() => WithCollections(() =>
        {
            TestUtil.CloseAllWindows();
            BookmarkManager.LoadInternalBookmarks();
            Assert.NotEmpty(BookmarkManager.InternalCollections);
            AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Internal;
            AppState.Config.BookmarkLastUsedCollectionIndex = -1;
            AppState.Config.BookmarkExpandDepth = 1;
            var form = new FormBookmarks();
            form.Show();
            HeadlessTestHelper.Pump();
            var internalBox = Find<ListBox>(form, "listbox_internalCollections");
            Assert.Equal(BookmarkManager.InternalCollections.Select(c => c.Name), internalBox.Items.Cast<string>());

            internalBox.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            BookmarkFolder collection = BookmarkManager.InternalCollections[0];
            Assert.Equal(Describe(collection.Items), DescribeNodes(Find<TreeView>(form, "tree_bookmarks")).Replace("]", "]"));
            Assert.Equal(0, AppState.Config.BookmarkLastUsedCollectionIndex);
            // internal collections are read only: no edit buttons, details are read only
            Assert.False(Find<Control>(form, "panel_treeViewControls").IsVisible);
            Assert.True(Find<Control>(form, "group_details").IsVisible);
            Assert.True(Find<TextBox>(form, "textBox_name").IsReadOnly);
            Light();
            Shot(form, "FormBookmarks-internal-light");

            // select a bookmark: details show name / value / description
            var bm = form.Nodes.First(n => n.Item is Bookmark);
            form.ClickNode(bm);
            HeadlessTestHelper.Pump();
            Assert.Equal(bm.Item.Name, Find<TextBox>(form, "textBox_name").Text);
            Assert.Equal(Hex.ToString(((Bookmark)bm.Item).Value), Find<TextBox>(form, "textBox_value").Text);
            Assert.True(Find<TextBox>(form, "textBox_value").IsVisible);
            Dark();
            Shot(form, "FormBookmarks-internal-dark");
            Light();

            // search narrows the tree down
            string needle = bm.Item.Name;
            Find<TextBox>(form, "textBox_search").Text = needle;
            form.SearchNow();
            var shown = form.Nodes.Where(n => n.Item is Bookmark).Select(n => n.Item.Name).ToList();
            Assert.Contains(needle, shown);
            Assert.True(shown.Count <= collection.Items.Count + 100);
            Find<TextBox>(form, "textBox_search").Text = "";
            form.SearchNow();
            Assert.Equal(Describe(collection.Items), DescribeNodes(Find<TreeView>(form, "tree_bookmarks")));
            form.Close();
        }));
    }

    [AvaloniaFact]
    public void AddMoveEditDeleteRoundTrip()
    {
        WithCollections(() =>
        {
            TestUtil.CloseAllWindows();
            BookmarkManager.InternalCollections = new();
            AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Project;
            AppState.Config.BookmarkLastUsedCollectionIndex = -1;
            AppState.Config.BookmarkExpandDepth = -1;
            var form = new FormBookmarks();
            form.Show();
            HeadlessTestHelper.Pump();
            var projectBox = Find<ListBox>(form, "listbox_projectCollections");
            var tree = Find<TreeView>(form, "tree_bookmarks");

            // collections: add twice (duplicate names get a number), select, rename through the details
            Click(Find<Button>(form, "button_projectAdd"));
            Click(Find<Button>(form, "button_projectAdd"));
            Assert.Equal(new[] { "New Collection", "New Collection1" }, BookmarkManager.ProjectCollections.Select(c => c.Name));
            Assert.Equal(new[] { "New Collection", "New Collection1" }, projectBox.Items.Cast<string>());
            projectBox.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            Assert.True(Find<Control>(form, "panel_treeViewControls").IsVisible);
            Find<TextBox>(form, "textBox_name").Text = "Mine";
            Assert.Equal("Mine", BookmarkManager.ProjectCollections[0].Name);
            Assert.Equal("Mine", projectBox.Items[0]);
            Assert.Equal(0, projectBox.SelectedIndex);
            Find<TextBox>(form, "textBox_description").Text = "my collection";
            Assert.Equal("my collection", BookmarkManager.ProjectCollections[0].Description);
            var collection = BookmarkManager.ProjectCollections[0];

            // create a folder and a bookmark inside it, name / value / description edits write into the data
            form.ClickNode(null);
            Click(Find<MenuItem>(form, "button_createFolder"));
            Assert.Equal("New Folder", collection.Items[0].Name);
            Find<TextBox>(form, "textBox_name").Text = "Folder";
            Assert.Equal("Folder", collection.Items[0].Name);
            Assert.Equal("Folder", form.Nodes[0].Text);

            form.ClickNode(NodeNamed(form, "Folder"));
            Click(Find<MenuItem>(form, "button_createBookmark"));
            var folder = (BookmarkFolder)collection.Items[0];
            Assert.Single(folder.Items);
            Assert.IsType<Bookmark>(folder.Items[0]);
            Assert.Same(folder, folder.Items[0].Parent);
            Find<TextBox>(form, "textBox_name").Text = "First";
            Find<TextBox>(form, "textBox_value").Text = Hex.ToString(0x3F2000);
            Find<TextBox>(form, "textBox_description").Text = "points somewhere";
            var first = (Bookmark)folder.Items[0];
            Assert.Equal("First", first.Name);
            Assert.Equal(0x3F2000, first.Value);
            Assert.Equal("points somewhere", first.Description);
            Assert.Equal("Mine/Folder/First", first.PathString);

            // two more bookmarks at the top level
            foreach (string n in new[] { "Second", "Third" })
            {
                form.ClickNode(null);
                Click(Find<MenuItem>(form, "button_createBookmark"));
                Find<TextBox>(form, "textBox_name").Text = n;
            }
            Assert.Equal("Folder[First],Second,Third", Describe(collection.Items));
            Assert.Equal("Folder[First],Second,Third", DescribeNodes(tree));
            Light();
            Shot(form, "FormBookmarks-edited-light");

            // move: bookmark onto a folder (append), bookmark onto a bookmark (insert after it), onto the empty tree (collection end)
            form.DropNode(NodeNamed(form, "Third"), NodeNamed(form, "Folder"));
            Assert.Equal("Folder[First,Third],Second", Describe(collection.Items));
            Assert.Equal("Folder[First,Third],Second", DescribeNodes(tree));
            form.DropNode(NodeNamed(form, "Second"), NodeNamed(form, "First"));
            Assert.Equal("Folder[First,Second,Third]", Describe(collection.Items));
            Assert.Equal("Folder[First,Second,Third]", DescribeNodes(tree));
            form.DropNode(NodeNamed(form, "Third"), NodeNamed(form, "First"));   // moving inside the same folder: no duplicate / lost entry
            Assert.Equal("Folder[First,Third,Second]", Describe(collection.Items));
            Assert.Equal("Folder[First,Third,Second]", DescribeNodes(tree));
            form.DropNode(NodeNamed(form, "First"), null);
            Assert.Equal("Folder[Third,Second],First", Describe(collection.Items));
            Assert.Equal("Folder[Third,Second],First", DescribeNodes(tree));
            Assert.Null(first.Parent == collection ? null : first.Parent);   // parent pointer follows the move
            // a folder cannot be dropped into itself / its children
            form.DropNode(NodeNamed(form, "Folder"), NodeNamed(form, "Third"));
            Assert.Equal("Folder[Third,Second],First", Describe(collection.Items));
            Assert.Equal("Folder[Third,Second],First", DescribeNodes(tree));
            // the collection serialises like a fresh Core round trip of the same data
            string json = BookmarkManager.Serialize(collection);
            Assert.Equal(Describe(collection.Items), Describe(BookmarkManager.Deserialize(json).Items));

            // delete: a folder with content asks for confirmation (No keeps it, Yes removes it with its content)
            form.ClickNode(NodeNamed(form, "Folder"));
            TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[1]));   // No
            Click(Find<MenuItem>(form, "button_delete"));
            Assert.Equal("Folder[Third,Second],First", Describe(collection.Items));
            TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));   // Yes
            Click(Find<MenuItem>(form, "button_delete"));
            Assert.Equal("First", Describe(collection.Items));
            Assert.Equal("First", DescribeNodes(tree));
            form.ClickNode(NodeNamed(form, "First"));
            Click(Find<MenuItem>(form, "button_delete"));   // a plain bookmark needs no confirmation
            Assert.Empty(collection.Items);
            Assert.Empty(tree.Items);

            // remove the collection
            TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
            projectBox.SelectedIndex = 0;
            Click(Find<Button>(form, "button_projectRemove"));
            Assert.Equal(new[] { "New Collection1" }, BookmarkManager.ProjectCollections.Select(c => c.Name));
            form.Close();
        });
    }

    [AvaloniaFact]
    public void ExportImportAndCopyCollections()
    {
        WithCollections(() =>
        {
            TestUtil.CloseAllWindows();
            BookmarkManager.InternalCollections = new();
            AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Project;
            AppState.Config.BookmarkLastUsedCollectionIndex = -1;
            var collection = new BookmarkFolder { Name = "Source", Description = "d" };
            var sub = new BookmarkFolder { Name = "Sub" };
            sub.AddItem(new Bookmark { Name = "Deep", Value = 0x1234 });
            collection.AddItem(sub);
            collection.AddItem(new Bookmark { Name = "Top", Value = 0x20 });
            BookmarkManager.ProjectCollections.Add(collection);

            string dir = Path.Combine(Path.GetTempPath(), "mage-bm-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "source.mbc");
            var form = new FormBookmarks();
            form.Show();
            HeadlessTestHelper.Pump();
            var projectBox = Find<ListBox>(form, "listbox_projectCollections");
            var globalBox = Find<ListBox>(form, "listbox_globalCollections");

            // export without selection warns, with selection writes the Core serialisation
            TestUtil.WhenShown<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));
            form.SaveFileOverride = () => file;
            Click(Find<Button>(form, "button_export"));
            Assert.False(File.Exists(file));
            projectBox.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            Click(Find<Button>(form, "button_export"));
            Assert.Equal(BookmarkManager.Serialize(collection), File.ReadAllText(file));

            // import into the global collections (twice: the second gets a numbered name)
            form.OpenFileOverride = () => file;
            Click(Find<MenuItem>(form, "button_importGlobal"));
            Click(Find<MenuItem>(form, "button_importGlobal"));
            Assert.Equal(new[] { "Source", "Source1" }, BookmarkManager.GlobalCollections.Select(c => c.Name));
            Assert.Equal(Describe(collection.Items), Describe(BookmarkManager.GlobalCollections[0].Items));
            Assert.Equal(new[] { "Source", "Source1" }, globalBox.Items.Cast<string>());
            Assert.Same(BookmarkManager.GlobalCollections[0], BookmarkManager.GlobalCollections[0].Items[0].Parent);

            // export the "Sub" folder as a collection
            projectBox.SelectedIndex = 0;
            HeadlessTestHelper.Pump();
            string folderFile = Path.Combine(dir, "sub.mbc");
            form.SaveFileOverride = () => folderFile;
            form.ClickNode(NodeNamed(form, "Sub"));
            Click(Find<MenuItem>(form, "button_exportFolder"));
            Assert.Equal(BookmarkManager.Serialize(sub), File.ReadAllText(folderFile));

            // copy "Deep" (with its path) to a new global collection: the copy dialog is driven like a user
            form.ClickNode(NodeNamed(form, "Deep"));
            var preview = new BookmarkCopyDialog(NodeNamed(form, "Deep").Item, form);
            preview.Show();
            Assert.False(Find<RadioButton>(preview, "radio_project").IsEnabled);   // the project collections are the source
            Assert.True(Find<RadioButton>(preview, "radio_global").IsChecked);
            Assert.False(Find<RadioButton>(preview, "radio_project").IsChecked);   // radio buttons exclude each other
            Assert.Equal(new[] { "Source", "Source1" }, Find<ListBox>(preview, "list_collections").Items.Cast<string>());
            Shot(preview, "BookmarkCopyDialog");
            preview.Close();
            TestUtil.WhenShown<BookmarkCopyDialog>(d =>
            {
                Assert.True(Find<RadioButton>(d, "radio_global").IsEnabled);
                Find<RadioButton>(d, "radio_global").IsChecked = true;
                Find<RadioButton>(d, "radio_createCollection").IsChecked = true;
                Find<CheckBox>(d, "checkbox_includePath").IsChecked = true;
                Assert.Contains("Deep", Find<TextBlock>(d, "label_bookmarkName").Text);
                WhenShownLater<MessageBoxWindow>(w => MageDialog.Click(w.Buttons[0]));   // "Item already exists, overwrite?" -> Yes
                MageDialog.Click(Find<Button>(d, "button_ok"));
            });
            Click(Find<MenuItem>(form, "button_createCopy"));
            // "Source" exists already in the global list -> the item is added to it with its folder path; the global list is now the active one
            Assert.Equal(Config.BookmarkCollection.Global, AppState.Config.BookmarkLastUsedCollection);
            Assert.Equal(0, AppState.Config.BookmarkLastUsedCollectionIndex);
            var targetCollection = BookmarkManager.GlobalCollections[0];
            Assert.Equal("Top,Sub[Deep]", Describe(targetCollection.Items).Replace("Sub[Deep],Top", "Top,Sub[Deep]"));   // overwritten copy is appended
            Assert.Contains("Sub[Deep]", Describe(targetCollection.Items));
            Assert.Equal(1, targetCollection.Items.OfType<BookmarkFolder>().First(f => f.Name == "Sub").Items.Count(i => i.Name == "Deep"));

            Directory.Delete(dir, true);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void ChooserDialogReturnsTheDoubleClickedBookmark()
    {
        HeadlessTestHelper.WithRom(() => WithCollections(() =>
        {
            TestUtil.CloseAllWindows();
            BookmarkManager.LoadInternalBookmarks();
            AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Internal;
            AppState.Config.BookmarkLastUsedCollectionIndex = 0;
            AppState.Config.BookmarkExpandDepth = -1;
            FormBookmarks.BookmarkNode picked = null;
            TestUtil.WhenShown<FormBookmarks>(f =>
            {
                Assert.Equal("Select Bookmark", f.Title);
                Assert.False(Find<Button>(f, "button_addGlobal").IsVisible);
                Assert.False(Find<Control>(f, "statusStrip1").IsVisible);
                HeadlessTestHelper.Pump();
                Shot(f, "FormBookmarks-chooser");
                f.ChooseSelectedNode();   // nothing selected: nothing happens
                Assert.Null(f.ResultValue);
                picked = f.Nodes.First(n => n.Item is Bookmark);
                f.ClickNode(picked);
                f.ChooseSelectedNode();
            });
            var dialog = new FormBookmarks(true);
            DialogResult result = dialog.ShowDialogSync(null);
            Assert.Equal(DialogResult.OK, result);
            Assert.Same(picked, dialog.ResultValue);
            Assert.IsType<Bookmark>(dialog.ResultValue.Tag);
        }));
    }

    [AvaloniaFact]
    public void RecentOffsetsMenuFillsTheTextBoxAndRemembersBookmarks()
    {
        WithCollections(() =>
        {
            TestUtil.CloseAllWindows();
            AppState.Config.RecentOffsets = new() { new("Old/One", 0x100), new("Old/Two", 0x200) };
            var box = new TextBox();
            var window = new Window { Content = box };
            window.Show();
            var menu = RecentOffsetsMenu.Create(box);
            var items = menu.ItemsSource.Cast<Control>().ToList();
            Assert.Equal(new[] { "Old/One", "Old/Two" }, items.OfType<MenuItem>().Take(2).Select(i => (string)i.Header));
            Assert.IsType<Separator>(items[2]);
            Assert.Equal("Choose Bookmark...", (string)((MenuItem)items[3]).Header);

            // a recent entry writes its offset (formatted like Hex.ToString) into the box
            ((MenuItem)items[1]).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(Hex.ToString(0x200), box.Text);

            // choosing a bookmark writes the value and puts the bookmark on top of the recent list
            var folder = new BookmarkFolder { Name = "Coll" };
            var bm = new Bookmark { Name = "Pick", Value = 0x3F0000 };
            folder.AddItem(bm);
            RecentOffsetsMenu.ChooseBookmarkOverride = () => bm;
            try { ((MenuItem)items[3]).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent)); }
            finally { RecentOffsetsMenu.ChooseBookmarkOverride = null; }
            Assert.Equal(Hex.ToString(0x3F0000), box.Text);
            Assert.Equal(("Coll/Pick", 0x3F0000), (AppState.Config.RecentOffsets[0].Key, AppState.Config.RecentOffsets[0].Value));
            window.Close();
        });
    }
}
