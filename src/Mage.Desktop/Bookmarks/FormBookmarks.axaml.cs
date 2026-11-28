using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FuzzySharp;
using mage.Options;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace mage.Bookmarks;

/// <summary>
/// Bookmark manager (non-modal) / bookmark chooser (<c>new FormBookmarks(true)</c>, modal): three collection lists (internal / global / project),
/// the bookmark tree of the selected collection and the details of the selected item (port of <c>mage/Bookmarks/FormBookmarks.cs</c>).
/// </summary>
public partial class FormBookmarks : MageDialog, Editor
{
    /// <summary>A tree item (original: <c>TreeNode</c> with <c>Tag</c> = the <see cref="BookmarkItem"/>).</summary>
    public class BookmarkNode : TreeViewItem
    {
        protected override Type StyleKeyOverride => typeof(TreeViewItem);

        /// <summary>The parent node (null = top level).</summary>
        public BookmarkNode ParentNode { get; internal set; }
        public BookmarkItem Item => Tag as BookmarkItem;
        private readonly TextBlock text = new() { VerticalAlignment = VerticalAlignment.Center };

        public BookmarkNode(BookmarkItem item)
        {
            Tag = item;
            bool isFolder = item is BookmarkFolder;
            var icon = new Avalonia.Controls.Shapes.Path
            {
                Width = 14, Height = 14, Stretch = Stretch.Uniform,
                Data = Geometry.Parse(isFolder
                    ? "M10,4H4C2.9,4 2,4.9 2,6V18C2,19.1 2.9,20 4,20H20C21.1,20 22,19.1 22,18V8C22,6.9 21.1,6 20,6H12L10,4Z"
                    : "M17,3H7C5.9,3 5,3.9 5,5V21L12,18L19,21V5C19,3.9 18.1,3 17,3Z"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            icon.Bind(Shape.FillProperty, icon.GetResourceObservable(isFolder ? "MageAccentBrush" : "MageForegroundBrush"));
            Text = item.Name;
            Header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { icon, text } };
        }

        /// <summary>Displayed text (original <c>TreeNode.Text</c>).</summary>
        public string Text
        {
            get => text.Text;
            set => text.Text = value;
        }
    }

    // Struct for keeping track of last selected values
    public struct CollectionBox
    {
        public ListBox Box;
        public int SelectedIndex;
    }

    private bool init = false;

    // Dialog Values
    public TreeViewItem ResultValue = null;
    private bool isDialog = false;

    private List<BookmarkFolder> CurrentCollections = BookmarkManager.InternalCollections;
    Subject<string> searchSubject;
    BookmarkNode SelectedTreeNode;
    BookmarkNode ContextMenuTreeNode;
    BookmarkItem SelectedItem;

    // Last used Collection
    CollectionBox lastCollectionUsed = new() { Box = null, SelectedIndex = -1 };
    public CollectionBox LastCollectionUsed
    {
        get => lastCollectionUsed;
        set
        {
            var old = lastCollectionUsed;
            lastCollectionUsed = value;

            if (value.Box != old.Box)
            {
                if (value.Box == listbox_internalCollections)
                {
                    AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Internal;
                    CurrentCollections = BookmarkManager.InternalCollections;
                }
                if (value.Box == listbox_globalCollections)
                {
                    AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Global;
                    CurrentCollections = BookmarkManager.GlobalCollections;
                }
                if (value.Box == listbox_projectCollections)
                {
                    AppState.Config.BookmarkLastUsedCollection = Config.BookmarkCollection.Project;
                    CurrentCollections = BookmarkManager.ProjectCollections;
                }
            }

            if (value.SelectedIndex != -1 && value.SelectedIndex < value.Box.Items.Count)
            {
                BookmarkFolder collection = CurrentCollections[value.SelectedIndex];
                DisplayBookmarkDetails(collection);

                if (value.Box == old.Box && value.SelectedIndex == old.SelectedIndex) return;

                AppState.Config.BookmarkLastUsedCollectionIndex = value.SelectedIndex;

                if ((value.SelectedIndex != old.SelectedIndex) || (value.Box != old.Box))
                {
                    value.Box.SelectedIndex = value.SelectedIndex;
                    PopulateTreeViewFromCollection(collection);
                }
            }
            else if (value.SelectedIndex == -1)
            {
                tree_bookmarks.Items.Clear();
                panel_treeViewControls.IsVisible = false;
                AppState.Config.BookmarkLastUsedCollectionIndex = value.SelectedIndex;
                DisplayBookmarkDetails(null);
            }
        }
    }
    BookmarkFolder CurrentSelectedCollection => CurrentCollections[LastCollectionUsed.SelectedIndex];
    bool AllowedToEdit => LastCollectionUsed.Box != listbox_internalCollections && !isDialog;

    //Config
    int expandDepth = 1;
    int ExpandDepth
    {
        get => expandDepth;
        set
        {
            expandDepth = value;
            AppState.Config.BookmarkExpandDepth = value;

            allLayersToolStripMenuItem.IsChecked = false;
            Layer1ToolStripMenuItem.IsChecked = false;
            Layer2ToolStripMenuItem.IsChecked = false;
            layer3ToolStripMenuItem.IsChecked = false;
            layer4ToolStripMenuItem.IsChecked = false;

            switch (expandDepth)
            {
                case -1:
                    allLayersToolStripMenuItem.IsChecked = true;
                    break;
                case 0:
                    Layer1ToolStripMenuItem.IsChecked = true;
                    break;
                case 1:
                    Layer2ToolStripMenuItem.IsChecked = true;
                    break;
                case 2:
                    layer3ToolStripMenuItem.IsChecked = true;
                    break;
                case 3:
                    layer4ToolStripMenuItem.IsChecked = true;
                    break;
            }
        }
    }

    public FormBookmarks() : this(false) { }

    public FormBookmarks(bool isDialog = false)
    {
        InitializeComponent();
        WireEvents();

        // Handling Search textbox
        searchSubject = new Subject<string>();
        searchSubject
            .Throttle(TimeSpan.FromMilliseconds(500))
            .Subscribe(s => Dispatcher.UIThread.Post(() => doSearch(s)));
        Closed += (_, _) => searchSubject.Dispose();

        group_details.IsVisible = false;

        this.isDialog = isDialog;
        if (isDialog) HandleDialog();

        tree_bookmarks.Items.Clear();
        LoadColletions();

        // Load Config
        ExpandDepth = AppState.Config.BookmarkExpandDepth;
        LastCollectionUsed = new()
        {
            Box = FromBoxEnumToObject(AppState.Config.BookmarkLastUsedCollection),
            SelectedIndex = AppState.Config.BookmarkLastUsedCollectionIndex
        };
    }

    private void WireEvents()
    {
        // TextChanged is raised asynchronously in Avalonia (after the assignment returned), so the `init` guard of the ported handlers would
        // not work: the property change notifications are synchronous like the WinForms events.
        void OnText(TextBox box, Action handler) => box.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) handler(); };
        OnText(textBox_search, TextBox_search_TextChanged);
        OnText(textBox_name, TextBox_name_TextChanged);
        OnText(textBox_description, TextBox_description_TextChanged);
        OnText(textBox_value, TextBox_value_TextChanged);

        listbox_internalCollections.SelectionChanged += listbox_internalCollections_SelectedIndexChanged;
        listbox_globalCollections.SelectionChanged += listbox_globalCollections_SelectedIndexChanged;
        listbox_projectCollections.SelectionChanged += listbox_projectCollections_SelectedIndexChanged;

        tree_bookmarks.SelectionChanged += tree_bookmarks_AfterSelect;
        tree_bookmarks.AddHandler(PointerPressedEvent, tree_bookmarks_PointerPressed, RoutingStrategies.Tunnel, true);
        tree_bookmarks.AddHandler(PointerMovedEvent, tree_bookmarks_PointerMoved, RoutingStrategies.Tunnel, true);
        tree_bookmarks.AddHandler(PointerReleasedEvent, (_, _) => dragStart = null, RoutingStrategies.Tunnel, true);
        tree_bookmarks.DoubleTapped += tree_bookmarks_NodeMouseDoubleClick;
        tree_bookmarks.AddHandler(DragDrop.DragOverEvent, tree_bookmarks_DragOver);
        tree_bookmarks.AddHandler(DragDrop.DropEvent, tree_bookmarks_DragDrop);

        button_createBookmark.Click += button_createBookmark_Click;
        button_tool_createBookmark.Click += button_createBookmark_Click;
        button_createFolder.Click += button_createFolder_Click;
        button_tool_createFolder.Click += button_createFolder_Click;
        button_createCopy.Click += button_createCopy_Click;
        button_exportFolder.Click += button_exportFolder_Click;
        button_delete.Click += button_delete_Click;
        button_tool_delete.Click += button_delete_Click;

        button_addGlobal.Click += button_addGlobal_Click;
        button_globalRemove.Click += button_globalRemove_Click;
        button_projectAdd.Click += button_projectAdd_Click;
        button_projectRemove.Click += button_projectRemove_Click;

        button_export.Click += button_export_Click;
        button_importGlobal.Click += button_importGlobal_Click;
        button_importProject.Click += button_importProject_Click;

        button_expand.Click += button_expand_Click;
        button_collapse.Click += button_collapse_Click;
        foreach (MenuItem m in new[] { allLayersToolStripMenuItem, Layer1ToolStripMenuItem, Layer2ToolStripMenuItem, layer3ToolStripMenuItem, layer4ToolStripMenuItem })
            m.Click += allLayersToolStripMenuItem_Click;
    }

    public void UpdateEditor()
    {
        LoadColletions();
        if (LastCollectionUsed.SelectedIndex == -1) return;
        PopulateTreeViewFromCollection(CurrentCollections[LastCollectionUsed.SelectedIndex]);
    }

    public static void UpdateBookmarkEditor()
    {
        foreach (FormBookmarks editor in WindowManager.GetOpen<FormBookmarks>().ToList())
        {
            editor.UpdateEditor();
        }
    }

    private ListBox FromBoxEnumToObject(Config.BookmarkCollection collection)
    {
        if (collection == Config.BookmarkCollection.Internal) return listbox_internalCollections;
        if (collection == Config.BookmarkCollection.Global) return listbox_globalCollections;
        if (collection == Config.BookmarkCollection.Project) return listbox_projectCollections;
        return null;
    }

    private void LoadColletions()
    {
        listbox_globalCollections.Items.Clear();
        listbox_internalCollections.Items.Clear();
        listbox_projectCollections.Items.Clear();

        foreach (BookmarkFolder collection in BookmarkManager.InternalCollections)
            listbox_internalCollections.Items.Add(collection.Name);
        foreach (BookmarkFolder collection in BookmarkManager.GlobalCollections)
            listbox_globalCollections.Items.Add(collection.Name);
        foreach (BookmarkFolder collection in BookmarkManager.ProjectCollections)
            listbox_projectCollections.Items.Add(collection.Name);
    }

    private void AddCollection(BookmarkFolder collection, ListBox collectionsBox, List<BookmarkFolder> goalCollections)
    {
        string originalName = collection.Name;
        int duplicate = 0;
        while (collectionsBox.Items.Contains(collection.Name))
        {
            duplicate++;
            collection.Name = originalName + duplicate;
        }

        goalCollections.Add(collection);
        LoadColletions();
    }


    private void listbox_internalCollections_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (listbox_internalCollections.SelectedIndex == -1) return;

        CurrentCollections = BookmarkManager.InternalCollections;
        LastCollectionUsed = new()
        {
            Box = listbox_internalCollections,
            SelectedIndex = listbox_internalCollections.SelectedIndex
        };

        listbox_globalCollections.SelectedIndex = -1;
        listbox_projectCollections.SelectedIndex = -1;

        selectedCollection();
    }
    private void listbox_globalCollections_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (listbox_globalCollections.SelectedIndex == -1) return;

        CurrentCollections = BookmarkManager.GlobalCollections;
        LastCollectionUsed = new()
        {
            Box = listbox_globalCollections,
            SelectedIndex = listbox_globalCollections.SelectedIndex
        };

        listbox_internalCollections.SelectedIndex = -1;
        listbox_projectCollections.SelectedIndex = -1;

        selectedCollection();
    }
    private void listbox_projectCollections_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (listbox_projectCollections.SelectedIndex == -1) return;

        CurrentCollections = BookmarkManager.ProjectCollections;
        LastCollectionUsed = new()
        {
            Box = listbox_projectCollections,
            SelectedIndex = listbox_projectCollections.SelectedIndex
        };

        listbox_internalCollections.SelectedIndex = -1;
        listbox_globalCollections.SelectedIndex = -1;

        selectedCollection();
    }
    private void selectedCollection()
    {
        SelectedTreeNode = null;
        tree_bookmarks.SelectedItem = null;

        panel_treeViewControls.IsVisible = AllowedToEdit;
        button_tool_delete.IsVisible = false;

        SelectedItem = CurrentCollections[LastCollectionUsed.Box.SelectedIndex];
    }

    // ---- tree helpers (TreeNode.Nodes / Parent / Index / Remove / Expand of the original) -------------------------------------------------

    private ItemCollection NodesOf(BookmarkNode parent) => parent == null ? tree_bookmarks.Items : parent.Items;

    private static void RemoveNode(BookmarkNode node, ItemCollection siblings)
    {
        siblings.Remove(node);
        node.ParentNode = null;
    }

    private IEnumerable<BookmarkNode> AllNodes(ItemCollection nodes)
    {
        foreach (BookmarkNode n in nodes.OfType<BookmarkNode>())
        {
            yield return n;
            foreach (BookmarkNode c in AllNodes(n.Items)) yield return c;
        }
    }

    /// <summary>All nodes of the tree (depth first); used by the tests.</summary>
    internal IReadOnlyList<BookmarkNode> Nodes => AllNodes(tree_bookmarks.Items).ToList();

    private void PopulateTreeViewFromCollection(BookmarkFolder collection)
    {
        tree_bookmarks.SelectedItem = null;
        tree_bookmarks.Items.Clear();
        foreach (BookmarkItem item in collection.Items) AddNodesFromFolderRecursive(item, null, "");
    }

    private BookmarkNode CreateBookmarkItemNode(BookmarkItem bookmarkItem) => new BookmarkNode(bookmarkItem);

    private void AddNodesFromFolderRecursive(BookmarkItem item, BookmarkNode parentNode, string pathName, int nestedLevel = 0)
    {
        string searchString = textBox_search.Text ?? "";
        bool doSearch = searchString != "";
        BookmarkNode itemNode = CreateBookmarkItemNode(item);

        pathName += item.Name;

        if (item is BookmarkFolder)
        {
            BookmarkFolder folder = item as BookmarkFolder;
            foreach (BookmarkItem bmi in folder!.Items)
                AddNodesFromFolderRecursive(bmi, itemNode, pathName, nestedLevel + 1);

            if (doSearch && (itemNode.Items.Count < 1)) return;
        }

        if (item is Bookmark && doSearch && !satisfiesSearch(pathName, searchString)) return;

        itemNode.ParentNode = parentNode;
        NodesOf(parentNode).Add(itemNode);
        if (nestedLevel < expandDepth || expandDepth == -1) itemNode.IsExpanded = true;
    }

    private BookmarkNode NodeFromEvent(object source)
        => (source as Visual)?.GetSelfAndVisualAncestors().OfType<BookmarkNode>().FirstOrDefault();

    // original: NodeMouseClick selects the node, MouseDown (MouseClick handler) remembers the node under the mouse for the context menu / tool buttons
    private void tree_bookmarks_PointerPressed(object sender, PointerPressedEventArgs e)
    {
        BookmarkNode hit = NodeFromEvent(e.Source);
        ClickNode(hit);

        if (hit != null && e.GetCurrentPoint(tree_bookmarks).Properties.IsLeftButtonPressed)
            dragStart = (hit, e.GetPosition(tree_bookmarks));
    }

    /// <summary>A mouse click on <paramref name="node"/> (null = empty space): selects it (NodeMouseClick) and updates the context menu / tool buttons (MouseClick).</summary>
    internal void ClickNode(BookmarkNode node)
    {
        if (node != null) tree_bookmarks.SelectedItem = node;
        UpdateContextState(node);
    }

    /// <summary>Port of <c>tree_bookmarks_MouseClick</c>: <paramref name="node"/> is the node under the mouse (null = empty space).</summary>
    private void UpdateContextState(BookmarkNode node)
    {
        ContextMenuTreeNode = node;
        button_createFolder.IsEnabled = AllowedToEdit;
        button_createBookmark.IsEnabled = AllowedToEdit;
        button_tool_createFolder.IsEnabled = AllowedToEdit;
        button_tool_createBookmark.IsEnabled = AllowedToEdit;
        button_createCopy.IsEnabled = node != null && !isDialog;
        button_exportFolder.IsEnabled = node != null && node.Tag is BookmarkFolder;
        button_delete.IsEnabled = button_tool_delete.IsVisible = node != null && AllowedToEdit;
    }

    private void tree_bookmarks_AfterSelect(object sender, SelectionChangedEventArgs e)
    {
        if (tree_bookmarks.SelectedItem is not BookmarkNode node) return;
        listbox_globalCollections.SelectedItem = null;
        listbox_projectCollections.SelectedItem = null;
        listbox_internalCollections.SelectedItem = null;
        SelectedTreeNode = node;
        SelectedItem = node.Tag as BookmarkItem;

        DisplayBookmarkDetails(node.Tag as BookmarkItem);
    }

    private void DisplayBookmarkDetails(BookmarkItem item)
    {
        if (item == null)
        {
            init = true;
            group_details.IsVisible = false;
            textBox_name.Text = String.Empty;
            textBox_description.Text = String.Empty;
            textBox_value.Text = String.Empty;
            init = false;
            return;
        }

        init = true;
        bool isBookmark = item is Bookmark;

        group_details.IsVisible = true;

        textBox_name.IsReadOnly = !AllowedToEdit;
        textBox_description.IsReadOnly = !AllowedToEdit;
        textBox_value.IsReadOnly = !AllowedToEdit;

        textBox_value.IsVisible = isBookmark;
        label_value.IsVisible = isBookmark;
        textBox_value.Text = String.Empty;

        textBox_name.Text = item.Name;
        textBox_description.Text = item.Description;

        if (!isBookmark)
        {
            init = false;
            return;
        }
        textBox_value.Text = Hex.ToString((item as Bookmark).Value);

        init = false;
    }


    #region Search
    private void TextBox_search_TextChanged() => searchSubject?.OnNext(textBox_search.Text ?? "");

    private bool satisfiesSearch(string string1, string string2)
    {
        string1 = string1.ToLower().Trim();
        string2 = string2.ToLower().Trim();
        return Fuzz.PartialRatio(string1, string2) >= 70;
    }

    private void doSearch(string searchString)
    {
        if (LastCollectionUsed.SelectedIndex == -1 || LastCollectionUsed.SelectedIndex >= CurrentCollections.Count) return;
        BookmarkFolder collection = CurrentSelectedCollection;
        if (collection == null) return;

        PopulateTreeViewFromCollection(collection);
    }

    /// <summary>Runs the search for the current text without the 500 ms throttle (used by the tests).</summary>
    internal void SearchNow() => doSearch(textBox_search.Text ?? "");

    #endregion

    #region Edit Bookmarks
    private void TextBox_name_TextChanged()
    {
        if (init) return;
        if (SelectedTreeNode == null && SelectedItem == null) return;
        SelectedItem.Name = textBox_name.Text ?? "";

        if (SelectedTreeNode != null)
        {
            SelectedTreeNode.Text = SelectedItem.Name;
        }
        if (LastCollectionUsed.Box != null && LastCollectionUsed.Box.SelectedIndex != -1)
        {
            // replacing the item drops the selection of the list box: put it back without raising the selection logic again
            ListBox box = LastCollectionUsed.Box;
            int index = box.SelectedIndex;
            init = true;
            box.Items[index] = SelectedItem.Name;
            box.SelectedIndex = index;
            init = false;
        }
    }

    private void TextBox_value_TextChanged()
    {
        if (init) return;
        if (LastCollectionUsed.Box.SelectedIndex != -1) return;
        if (SelectedTreeNode == null && SelectedItem == null) return;

        if (SelectedItem is not Bookmark bookmark) return;   // PORT-NOTE: the original threw when a folder was selected (the box is hidden then)
        int value = bookmark.Value;
        try { value = Hex.ToInt(textBox_value.Text ?? ""); }
        catch { }
        finally { bookmark.Value = value; }
    }

    private void TextBox_description_TextChanged()
    {
        if (init) return;
        if (SelectedTreeNode == null && SelectedItem == null) return;
        SelectedItem.Description = textBox_description.Text ?? "";
    }
    #endregion

    #region Drag & Drop
    private (BookmarkNode node, Point position)? dragStart;
    private BookmarkNode draggedNode;

    private async void tree_bookmarks_PointerMoved(object sender, PointerEventArgs e)
    {
        if (dragStart == null) return;
        PointerPoint p = e.GetCurrentPoint(tree_bookmarks);
        if (!p.Properties.IsLeftButtonPressed) { dragStart = null; return; }
        Point d = p.Position - dragStart.Value.position;
        if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;

        BookmarkNode node = dragStart.Value.node;
        dragStart = null;
        // ItemDrag: the original dragged with DragDropEffects.None when editing is not allowed
        if (!AllowedToEdit) return;
        draggedNode = node;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(node.Item?.Name ?? ""));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        }
        finally { draggedNode = null; }
    }

    private void tree_bookmarks_DragOver(object sender, DragEventArgs e)
    {
        e.DragEffects = AllowedToEdit && draggedNode != null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void tree_bookmarks_DragDrop(object sender, DragEventArgs e)
    {
        if (!AllowedToEdit || draggedNode == null) return;

        // GetNodeAt
        var hit = tree_bookmarks.InputHitTest(e.GetPosition(tree_bookmarks)) as Visual;
        BookmarkNode targetNode = NodeFromEvent(hit);
        BookmarkNode dragged = draggedNode;

        dropNode(dragged, targetNode);

        tree_bookmarks.SelectedItem = dragged;
        e.Handled = true;
    }

    /// <summary>Drops <paramref name="draggedNode"/> onto <paramref name="targetNode"/> (null = the empty tree = the collection root). Public for the tests.</summary>
    internal void DropNode(BookmarkNode draggedNode, BookmarkNode targetNode)
    {
        if (!AllowedToEdit) return;
        dropNode(draggedNode, targetNode);
        tree_bookmarks.SelectedItem = draggedNode;
    }

    private int IndexOf(BookmarkNode node) => NodesOf(node.ParentNode).IndexOf(node);

    private void dropNode(BookmarkNode draggedNode, BookmarkNode targetNode, int insertionIndex = -1)
    {
        if (draggedNode == null) return;
        if (targetNode == null) //Dropped on treeview root
        {
            moveBookmark(draggedNode, CurrentSelectedCollection, insertionIndex);
            return;
        }
        if (draggedNode.Equals(targetNode)) return;

        // Check if target node is folder or bookmark
        BookmarkItem targetNodeItem = targetNode.Tag as BookmarkItem;
        if (targetNodeItem == null) return;

        if (targetNodeItem is Bookmark)
        {
            // Stop dropping here and try it on the parent
            dropNode(draggedNode, targetNode.ParentNode, IndexOf(targetNode) + 1);
            return;
        }

        // targetNodeItem IS Folder
        if (canDropOnNode(draggedNode, targetNode)) moveBookmark(draggedNode, targetNode, insertionIndex);
    }

    /// <summary>Removes the item from its old folder (original: after inserting; the list index is looked up first so that moving inside the same folder
    /// removes the old entry and not the freshly inserted one - PORT-NOTE).</summary>
    private void detachItem(BookmarkNode nodeToMove, out BookmarkFolder oldFolder, out int oldIndex)
    {
        BookmarkItem itemToMove = nodeToMove.Item;
        oldFolder = nodeToMove.ParentNode?.Tag as BookmarkFolder ?? CurrentSelectedCollection;
        oldIndex = oldFolder.Items.IndexOf(itemToMove);
    }

    private void moveBookmark(BookmarkNode nodeToMove, BookmarkNode newParentNode, int index = -1)
    {
        if (nodeToMove.Tag is not BookmarkItem) throw new ArgumentException($"Node {nodeToMove} does not contain a valid BookmarkItem");
        if (newParentNode.Tag is not BookmarkFolder && newParentNode != null) throw new ArgumentException($"The newParentNode needs to contain a valid BookmarkFolder");

        BookmarkItem itemToMove = nodeToMove.Item;
        BookmarkFolder newParentFolder = newParentNode.Tag as BookmarkFolder;
        detachItem(nodeToMove, out BookmarkFolder oldParentFolder, out int oldIndex);
        ItemCollection oldSiblings = NodesOf(nodeToMove.ParentNode);

        // remove the old entry first (so the indices of the new parent are the final ones), then append / insert
        oldParentFolder.Items.RemoveAt(oldIndex);
        RemoveNode(nodeToMove, oldSiblings);
        if (index != -1 && oldParentFolder == newParentFolder && oldIndex < index) index--;   // the removed entry was in front of the insertion point
        if (index > newParentFolder.Items.Count) index = -1;
        if (index != -1)
        {
            newParentNode.Items.Insert(index, nodeToMove);
            newParentFolder.InsertItem(index, itemToMove);
        }
        else
        {
            newParentNode.Items.Add(nodeToMove);
            newParentFolder.AddItem(itemToMove);
        }
        nodeToMove.ParentNode = newParentNode;
        nodeToMove.IsExpanded = true;
    }
    private void moveBookmark(BookmarkNode nodeToMove, BookmarkFolder newParenFolder, int index = -1)
    {
        if (nodeToMove.Tag is not BookmarkItem) throw new ArgumentException($"Node {nodeToMove} does not contain a valid BookmarkItem");

        BookmarkItem itemToMove = nodeToMove.Item;
        detachItem(nodeToMove, out BookmarkFolder oldParentFolder, out int oldIndex);
        ItemCollection oldSiblings = NodesOf(nodeToMove.ParentNode);

        oldParentFolder.Items.RemoveAt(oldIndex);
        RemoveNode(nodeToMove, oldSiblings);
        if (index != -1 && oldParentFolder == newParenFolder && oldIndex < index) index--;
        if (index > newParenFolder.Items.Count) index = -1;
        if (index != -1)
        {
            tree_bookmarks.Items.Insert(index, nodeToMove);
            newParenFolder.InsertItem(index, itemToMove);
        }
        else
        {
            tree_bookmarks.Items.Add(nodeToMove);
            newParenFolder.AddItem(itemToMove);
        }
        nodeToMove.ParentNode = null;
        nodeToMove.IsExpanded = true;
    }

    private bool canDropOnNode(BookmarkNode node, BookmarkNode target)
    {
        BookmarkNode parent = target;
        bool canDrop = true;
        while (canDrop && parent != null)
        {
            canDrop = !Object.ReferenceEquals(node, parent);
            parent = parent.ParentNode;
        }

        return canDrop;
    }
    #endregion

    #region Dialog
    private void HandleDialog()
    {
        Title = "Select Bookmark";
        statusStrip1.IsVisible = false;
        button_addGlobal.IsVisible = false;
        button_projectAdd.IsVisible = false;
        button_globalRemove.IsVisible = false;
        button_projectRemove.IsVisible = false;
    }
    private void tree_bookmarks_NodeMouseDoubleClick(object sender, TappedEventArgs e)
    {
        // the double click has to be on the selected node (not on a collection list / empty space)
        if (NodeFromEvent(e.Source) != tree_bookmarks.SelectedItem) return;
        ChooseSelectedNode();
    }

    /// <summary>Chooses the selected bookmark in dialog mode (double click).</summary>
    internal void ChooseSelectedNode()
    {
        if (!isDialog || tree_bookmarks.SelectedItem is not BookmarkNode node) return;
        if (node.Tag is not Bookmark) return;

        ResultValue = node;
        DialogResult = DialogResult.OK;
    }
    #endregion

    #region export/import
    /// <summary>Test hooks: replace the file dialogs (null = real dialogs).</summary>
    public Func<string> SaveFileOverride { get; set; }
    public Func<string> OpenFileOverride { get; set; }

    private string SaveCollectionFile(string defaultName)
        => SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, "Export bookmarks", "MAGE Bookmark Collection (*.mbc)|*.mbc", defaultName);

    private string OpenCollectionFile()
        => OpenFileOverride != null ? OpenFileOverride() : FileDialogs.OpenFile(this, "Import bookmark collection", "MAGE Bookmark Collection (*.mbc)|*.mbc");

    private void button_export_Click(object sender, RoutedEventArgs e)
    {
        if (LastCollectionUsed.SelectedIndex == -1)
        {
            MessageBox.Show("No bookmark collection selected", "Select Collection", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            return;
        }
        BookmarkFolder collection = CurrentCollections[LastCollectionUsed.SelectedIndex];

        string file = SaveCollectionFile(collection.Name);
        if (file != null)
        {
            //convert key pair to json object
            string data = BookmarkManager.Serialize(collection);
            File.WriteAllText(file, data);
        }
    }

    private void ImportCollection(ListBox goalBox, List<BookmarkFolder> goalCollection)
    {
        string file = OpenCollectionFile();
        if (file != null)
        {
            if (!File.Exists(file)) return;
            string json = File.ReadAllText(file);
            try
            {
                BookmarkFolder collection = BookmarkManager.Deserialize(json);
                AddCollection(collection, goalBox, goalCollection);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Collection import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void button_exportFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ContextMenuTreeNode?.Tag is not BookmarkFolder folder) return;

        string file = SaveCollectionFile(folder.Name);
        if (file != null)
        {
            //convert key pair to json object
            string data = BookmarkManager.Serialize(folder);
            File.WriteAllText(file, data);
        }
    }

    private void button_importGlobal_Click(object sender, RoutedEventArgs e)
    {
        ImportCollection(listbox_globalCollections, BookmarkManager.GlobalCollections);
    }

    private void button_importProject_Click(object sender, RoutedEventArgs e)
    {
        ImportCollection(listbox_projectCollections, BookmarkManager.ProjectCollections);
    }
    #endregion


    #region MENU STRIP
    private void allLayersToolStripMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender == null) return;
        MenuItem item = sender as MenuItem;
        int depth = -1;
        if (int.TryParse(item.Tag as string, out depth)) ExpandDepth = depth;
    }

    private void button_expand_Click(object sender, RoutedEventArgs e)
    {
        foreach (BookmarkNode n in AllNodes(tree_bookmarks.Items)) n.IsExpanded = true;
    }

    private void button_collapse_Click(object sender, RoutedEventArgs e)
    {
        foreach (BookmarkNode n in AllNodes(tree_bookmarks.Items)) n.IsExpanded = false;
    }
    #endregion

    #region adding/removing
    private void AddNewBookmarkItem(BookmarkItem item, BookmarkNode node)
    {
        // Find a parent to add the bookmark to
        BookmarkItem currentNodeItem = null;
        BookmarkNode parentNode = null;
        BookmarkFolder parentFolder = null;

        if (node != null) currentNodeItem = node.Tag as BookmarkItem;
        if (currentNodeItem != null && currentNodeItem is BookmarkFolder)
        {
            parentNode = node;
            parentFolder = currentNodeItem as BookmarkFolder;
        }
        else
        {
            if (node != null) parentNode = node.ParentNode;
            parentFolder = CurrentSelectedCollection;
            if (parentNode != null) parentFolder = parentNode.Tag as BookmarkFolder;
        }

        // Add bookmark to Collection and TreeView
        BookmarkNode newItemNode = CreateBookmarkItemNode(item);
        newItemNode.ParentNode = parentNode;
        NodesOf(parentNode).Add(newItemNode);
        if (parentNode != null) parentNode.IsExpanded = true;

        parentFolder.AddItem(item);
        tree_bookmarks.SelectedItem = newItemNode;
    }

    private void button_createBookmark_Click(object sender, RoutedEventArgs e)
    {
        Bookmark newBookmark = new() { Name = "New Bookmark" };
        AddNewBookmarkItem(newBookmark, ContextMenuTreeNode);
    }

    private void button_createFolder_Click(object sender, RoutedEventArgs e)
    {
        BookmarkFolder newFolder = new() { Name = "New Folder" };
        AddNewBookmarkItem(newFolder, ContextMenuTreeNode);
    }

    private void button_delete_Click(object sender, RoutedEventArgs e)
    {
        if (ContextMenuTreeNode == null) return;
        BookmarkNode node = ContextMenuTreeNode;
        BookmarkItem item = node.Tag as BookmarkItem;

        // Extra confirmation required when deleting a folder with content
        if (
            item is BookmarkFolder folder
            && folder.Items.Count > 0
            && MessageBox.Show($"Are you sure you want to delete the folder?\nAll contained bookmarks will be deleted.", "Delete Folder?", MessageBoxButtons.YesNo)
            != DialogResult.Yes
        ) return;

        // Find Parent of Bookmark Item from the treeview
        BookmarkNode nodeParent = node.ParentNode;
        BookmarkFolder parentFolder = CurrentSelectedCollection;
        if (nodeParent != null) parentFolder = nodeParent.Tag as BookmarkFolder;

        parentFolder.Items.Remove(item);
        RemoveNode(node, NodesOf(nodeParent));
        ContextMenuTreeNode = null;
        SelectedTreeNode = null;
        SelectedItem = null;
        button_tool_delete.IsVisible = false;
    }

    private void button_createCopy_Click(object sender, RoutedEventArgs e)
    {
        if (ContextMenuTreeNode == null) return;
        BookmarkItem itemToCopy = ContextMenuTreeNode.Tag as BookmarkItem;
        BookmarkCopyDialog bcd = new(itemToCopy, this);
        if (bcd.ShowDialogSync(this) != DialogResult.OK) return;
        var copyResult = bcd.CopyDialogResult;
        CopyItem(itemToCopy, copyResult);
    }

    /// <summary>The part of <c>button_createCopy_Click</c> that follows the dialog.</summary>
    private void CopyItem(BookmarkItem itemToCopy, BookmarkCopyDialog.BookmarkCopyDialogResult copyResult)
    {
        // Copy Item
        int newSelectedIndex = -1;
        BookmarkPath itemPath = itemToCopy.CreateBookmarkPath();
        BookmarkFolder collectionToCopyTo = copyResult.SelectedCollection;

        // Check if collection already exists
        int indexOfExisting = copyResult.GoalListBox.Items.IndexOf(itemPath.Root.Name);
        if (copyResult.CreateNewCollection && indexOfExisting == -1) // Case where collection doesnt exist but should be created
        {
            collectionToCopyTo = new BookmarkFolder()
            {
                Name = itemPath.Root.Name,
                Description = itemPath.Root.Description,
            };
            copyResult.GoalListBox.Items.Add(collectionToCopyTo.Name);
            copyResult.GoalCollections.Add(collectionToCopyTo);
            newSelectedIndex = copyResult.GoalListBox.Items.Count - 1;
        }
        else if (copyResult.CreateNewCollection && indexOfExisting != -1) // Case where collection already exists and should be created
        {
            collectionToCopyTo = copyResult.GoalCollections[indexOfExisting];
            newSelectedIndex = indexOfExisting;
        }
        else // Case where an existing collection is being used
        {
            // PORT-NOTE: the original crashed here when "add to existing" was confirmed without selecting a collection
            if (copyResult.SelectedCollection == null) return;
            newSelectedIndex = copyResult.GoalListBox.Items.IndexOf(copyResult.SelectedCollection.Name);
        }
        collectionToCopyTo.AddItemWithPath(itemPath, copyResult.IncludePath, false);

        // Select newly copied item
        LastCollectionUsed = new()
        {
            Box = copyResult.GoalListBox,
            SelectedIndex = newSelectedIndex
        };
    }

    private void button_addGlobal_Click(object sender, RoutedEventArgs e)
    {
        BookmarkFolder newCollection = new BookmarkFolder();
        newCollection.Name = "New Collection";
        AddCollection(newCollection, listbox_globalCollections, BookmarkManager.GlobalCollections);
    }

    private void button_projectAdd_Click(object sender, RoutedEventArgs e)
    {
        BookmarkFolder newCollection = new BookmarkFolder();
        newCollection.Name = "New Collection";
        AddCollection(newCollection, listbox_projectCollections, BookmarkManager.ProjectCollections);
    }

    private void button_globalRemove_Click(object sender, RoutedEventArgs e)
    {
        if (listbox_globalCollections.SelectedIndex == -1) return;
        if (MessageBox.Show("Are you sure you want to delete this collection and all Bookmarks inside?",
            "Delete Collection", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int index = listbox_globalCollections.SelectedIndex;
        BookmarkManager.GlobalCollections.RemoveAt(index);
        listbox_globalCollections.Items.RemoveAt(index);
        LastCollectionUsed = new()
        {
            Box = LastCollectionUsed.Box,
            SelectedIndex = -1
        };
    }

    private void button_projectRemove_Click(object sender, RoutedEventArgs e)
    {
        if (listbox_projectCollections.SelectedIndex == -1) return;
        if (MessageBox.Show("Are you sure you want to delete this collection and all Bookmarks inside?",
            "Delete Collection", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int index = listbox_projectCollections.SelectedIndex;
        BookmarkManager.ProjectCollections.RemoveAt(index);
        listbox_projectCollections.Items.RemoveAt(index);
        LastCollectionUsed = new()
        {
            Box = LastCollectionUsed.Box,
            SelectedIndex = -1
        };
    }

    #endregion
}
