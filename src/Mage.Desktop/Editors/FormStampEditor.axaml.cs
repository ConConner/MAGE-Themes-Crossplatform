using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using mage.Controls;
using mage.Dialogs;
using mage.Platform;
using mage.Stamps;
using mage.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace mage.Editors;

/// <summary>
/// Editor for the stamps of a tileset. Works like a small room editor that only edits blocks.
/// The stamp is built on a canvas that grows when blocks get close to its border; the stamp itself is
/// the bounding box of all used blocks on the canvas.
/// Port of <c>mage/Editors/FormStampEditor.cs</c>: the tile displays are <see cref="PixelCanvas"/>es, the cursors and
/// selections their cursor / selection rectangles, and the stamp bounds an overlay.
/// </summary>
public partial class FormStampEditor : Window
{
    // free blocks that are kept around the stamp on the canvas
    private const int CanvasMargin = 8;
    private const int MinCanvasWidth = 24;
    private const int MinCanvasHeight = 16;
    private const int MaxCanvasSize = 255;
    private const int MaxZoom = 3;

    private readonly FormMain main;
    private readonly Status status;
    private bool loading;

    // loaded data
    private byte tilesetID;
    private VramBG vram;
    private StampCollection working;   // copy of the edited collection, null if the tileset has none
    private int stampIndex = -1;
    private Block[,] canvas;

    // editing
    private Block[,] brush;
    private bool brushFromTileset;
    private Point pivot = new(-1, -1);
    private Rectangle selection;
    private Point canvasCursor = new(-1, -1);
    private Point tileCursor = new(-1, -1);
    private bool painting;
    private bool sizeLimitHit;
    private int canvasZoom = 1;
    private int tilesZoom;
    private Rectangle bounds = Rectangle.Empty;

    private readonly Stack<(int index, Stamp stamp)> undoStack = new();
    private readonly Stack<(int index, Stamp stamp)> redoStack = new();

    private static readonly IPen boundsPen = new ImmutablePen(Brushes.Aqua, 1, new ImmutableDashStyle(new double[] { 4, 2 }, 0));

    private bool EditBG0 => checkBox_editBG0.IsChecked == true;
    private bool EditBG1 => checkBox_editBG1.IsChecked == true;
    private bool EditBG2 => checkBox_editBG2.IsChecked == true;
    private bool EditCLP => checkBox_editCLP.IsChecked == true;
    private int EditedBG => EditBG0 ? 0 : EditBG1 ? 1 : EditBG2 ? 2 : -1;
    private ushort Clipdata => (ushort)Math.Max(comboBox_clipdata.SelectedIndex, 0);
    private Stamp CurrentStamp => working != null && stampIndex >= 0 && stampIndex < working.Stamps.Count ? working.Stamps[stampIndex] : null;

    /// <summary>For the XAML previewer only.</summary>
    public FormStampEditor() : this(FormMain.Instance, 0) { }

    public FormStampEditor(FormMain main, byte tilesetID, int stampIndex = -1)
    {
        InitializeComponent();
        this.main = main;

        status = StatusAdapter.Create(statusLabel_changes, button_apply);

        tileView.GridSize = 16;
        canvasView.GridSize = 16;
        canvasView.GridColor = Avalonia.Media.Color.FromArgb(48, 255, 255, 255);
        canvasView.ShowGrid = button_grid.IsChecked == true;
        canvasView.Overlay += canvasView_Overlay;

        tileView.PixelPointerPressed += tileView_TileMouseDown;
        tileView.PixelPointerMoved += tileView_TileMouseMove;
        tileView.PixelPointerReleased += tileView_TileMouseUp;
        tileView.PixelPointerExited += tileView_MouseLeave;
        tileView.PixelPointerWheelChanged += tileView_Scrolled;
        canvasView.PixelPointerPressed += canvasView_TileMouseDown;
        canvasView.PixelPointerMoved += canvasView_TileMouseMove;
        canvasView.PixelPointerReleased += canvasView_TileMouseUp;
        canvasView.PixelPointerExited += canvasView_MouseLeave;
        canvasView.PixelPointerWheelChanged += canvasView_Scrolled;

        // layers
        loading = true;
        checkBox_viewBG0.IsChecked = checkBox_viewBG1.IsChecked = checkBox_viewBG2.IsChecked = true;
        checkBox_viewCLP.IsChecked = checkBox_viewBG3.IsChecked = true;
        checkBox_editBG1.IsChecked = checkBox_editCLP.IsChecked = true;
        foreach (CheckBox cb in new[] { checkBox_editBG0, checkBox_editBG1, checkBox_editBG2 })
        {
            cb.IsCheckedChanged += checkBox_editBG_CheckedChanged;
        }
        checkBox_editCLP.IsCheckedChanged += checkBox_editCLP_CheckedChanged;
        foreach (CheckBox cb in new[] { checkBox_viewBG0, checkBox_viewBG1, checkBox_viewBG2, checkBox_viewCLP, checkBox_viewBG3 })
        {
            cb.IsCheckedChanged += checkBox_view_CheckedChanged;
        }

        // clipdata list, same as the room editor's
        if (main != null) comboBox_clipdata.FontFamily = main.MonoFont(8f);
        comboBox_clipdata.FontSize = 11;
        string[] clipdata = Version.Clipdata;
        for (int i = 0; i < clipdata.Length; i++)
        {
            string line = Hex.ToString(i) + " ";
            string[] sides = clipdata[i].Split(' ', 2);
            if (sides.Length > 1) { line += sides[1]; }
            comboBox_clipdata.Items.Add(line);
        }
        comboBox_clipdata.SelectedIndex = 0;

        for (int i = 0; i < Version.NumOfTilesets; i++) comboBox_tileset.Items.Add(Hex.ToString(i));
        comboBox_tileset.SelectionChanged += comboBox_tileset_SelectedIndexChanged;
        stampList.SelectedIndexChanged += stampList_SelectedIndexChanged;
        loading = false;

        UpdateZoom(canvasZoom);
        UpdateTilesetZoom(0);

        Closing += FormStampEditor_FormClosing;
        AddHandler(KeyDownEvent, FormStampEditor_KeyDown, RoutingStrategies.Tunnel);

        LoadTileset(tilesetID, stampIndex);
    }

    /// <summary>
    /// Switches to another tileset and stamp, used by the room editor's shortcuts
    /// </summary>
    public void Open(byte tilesetID, int stampIndex)
    {
        if (tilesetID != this.tilesetID)
        {
            if (status.UnsavedChanges && !CheckUnsaved()) return;
            LoadTileset(tilesetID, stampIndex);
        }
        else if (stampIndex >= 0 && working != null)
        {
            stampList.SelectedIndex = stampIndex;
        }
    }

    #region loading

    private void LoadTileset(byte id, int selectStamp)
    {
        loading = true;
        tilesetID = id;
        comboBox_tileset.SelectedIndex = Math.Min(id, comboBox_tileset.Items.Count - 1);
        loading = false;

        Tileset tileset = new Tileset(ROM.Stream, id);
        vram = new VramBG(tileset, true);
        tileView.Image = vram.Image;
        tileView.Refresh();

        working = StampManager.Get(id)?.Clone();
        ClearUndo();
        brush = null;
        tileView.SelectionRect = Rectangle.Empty;
        canvasView.SelectionRect = Rectangle.Empty;
        status.LoadNew();

        RefreshList(selectStamp >= 0 ? selectStamp : 0);
        UpdateCollectionControls();
    }

    private void RefreshList(int select)
    {
        if (working == null)
        {
            stampList.SetStamps(Array.Empty<Stamp>(), null);
            return;
        }
        stampList.SetStamps(working.Stamps, vram?.Image, Math.Min(select, working.Stamps.Count - 1));
    }

    private void UpdateCollectionControls()
    {
        bool exists = working != null;
        button_createCollection.IsVisible = !exists;
        stampList.IsEnabled = button_add.IsEnabled = statusButton_export.IsEnabled = exists;
        button_delete.IsEnabled = exists && stampIndex != -1;
        button_clearStamp.IsEnabled = stampIndex != -1;
        stampList.EmptyText = exists ? "No stamps" : "No collection";

        if (!exists) label_stampCount.Text = "No collection for this tileset";
        else label_stampCount.Text = working.Stamps.Count == 1 ? "1 stamp" : $"{working.Stamps.Count} stamps";
    }

    private void LoadStamp(int index)
    {
        stampIndex = index;
        painting = false;
        sizeLimitHit = false;
        pivot = new Point(-1, -1);
        canvasView.SelectionRect = Rectangle.Empty;

        Stamp stamp = CurrentStamp;
        if (stamp == null)
        {
            canvas = null;
            canvasView.IsVisible = false;
            bounds = Rectangle.Empty;
            canvasView.CursorRect = Rectangle.Empty;
            UpdateCollectionControls();
            UpdateSizeLabel();
            return;
        }

        int w = Math.Min(Math.Max(stamp.Width + 2 * CanvasMargin, MinCanvasWidth), MaxCanvasSize);
        int h = Math.Min(Math.Max(stamp.Height + 2 * CanvasMargin, MinCanvasHeight), MaxCanvasSize);
        int offsetX = Math.Min(CanvasMargin, w - stamp.Width);
        int offsetY = Math.Min(CanvasMargin, h - stamp.Height);
        canvas = new Block[w, h];
        for (int y = 0; y < stamp.Height; y++)
        {
            for (int x = 0; x < stamp.Width; x++)
            {
                canvas[offsetX + x, offsetY + y] = stamp.Blocks[x, y];
            }
        }

        canvasView.IsVisible = true;
        RenderCanvas();
        panel_canvas.Offset = new Vector(0, 0);
        UpdateCollectionControls();
        UpdateSizeLabel();
    }

    #endregion

    #region canvas

    private void RenderCanvas()
    {
        if (canvas == null || vram == null) return;

        bool[] viewBG = { checkBox_viewBG0.IsChecked == true, checkBox_viewBG1.IsChecked == true, checkBox_viewBG2.IsChecked == true };
        StampClipView clipView = StampClipView.None;
        if (checkBox_viewCLP.IsChecked == true)
        {
            if (main?.ViewCollision == true) clipView |= StampClipView.Collision;
            if (main?.ViewBreakable == true) clipView |= StampClipView.Breakable;
            if (main?.ViewValues == true) clipView |= StampClipView.Values;
            // the room editor might have every clipdata view disabled, the values are always useful
            if (clipView == StampClipView.None) clipView = StampClipView.Values;
        }
        ushort? bg3 = checkBox_viewBG3.IsChecked == true ? main?.Bg3Color ?? 0 : null;

        canvasView.Image?.Dispose();
        canvasView.Image = StampRenderer.Render(canvas, vram.Image, viewBG, clipView, bg3);
        UpdateBounds();
        canvasView.Refresh();
    }

    private void UpdateBounds()
    {
        if (canvas == null) return;
        bounds = Stamp.GetBounds(canvas);
        canvasView.InvalidateVisual();
    }

    private void canvasView_Overlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        if (bounds.IsEmpty) return;
        Rectangle px = ToPixels(bounds);
        double s = e.Scale;
        e.Context.DrawRectangle(boundsPen, new Rect(px.X * s + 0.5, px.Y * s + 0.5, px.Width * s - 1, px.Height * s - 1));
    }

    private void UpdateSizeLabel()
    {
        Stamp stamp = CurrentStamp;
        statusLabel_size.Text = stamp == null ? "" : stamp.IsEmpty ? "Empty stamp" : $"Size: {stamp.Width} x {stamp.Height}";
        if (sizeLimitHit) statusLabel_size.Text += " (max room size reached)";
    }

    /// <summary>
    /// Writes the canvas back into the stamp after an edit
    /// </summary>
    private void CommitCanvas()
    {
        if (canvas == null || working == null || stampIndex == -1 || vram == null) return;

        Stamp stamp = Stamp.FromCanvas(canvas);
        working.Stamps[stampIndex] = stamp;
        stampList.UpdatePreview(stampIndex, stamp, vram.Image);
        status.ChangeMade();
        UpdateSizeLabel();
        EnsureCanvasMargin();
    }

    /// <summary>
    /// Grows the canvas so there are always <see cref="CanvasMargin"/> free blocks around the stamp
    /// </summary>
    private void EnsureCanvasMargin()
    {
        if (canvas == null) return;
        Rectangle used = Stamp.GetBounds(canvas);
        if (used.IsEmpty) return;

        int w = canvas.GetLength(0);
        int h = canvas.GetLength(1);
        int left = Math.Max(0, CanvasMargin - used.X);
        int top = Math.Max(0, CanvasMargin - used.Y);
        int right = Math.Max(0, used.Right + CanvasMargin - w);
        int bottom = Math.Max(0, used.Bottom + CanvasMargin - h);
        if (left + top + right + bottom == 0) return;

        // never cut off blocks when the canvas reaches its maximum size
        int newW = Math.Min(w + left + right, MaxCanvasSize);
        int newH = Math.Min(h + top + bottom, MaxCanvasSize);
        left = Math.Min(left, newW - w);
        top = Math.Min(top, newH - h);
        if (newW == w && newH == h) return;

        Block[,] grown = new Block[newW, newH];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                grown[x + left, y + top] = canvas[x, y];
            }
        }
        canvas = grown;

        // keep the view where it was
        Vector scroll = panel_canvas.Offset;
        int shift = 4 + canvasZoom;
        RenderCanvas();
        panel_canvas.UpdateLayout();
        panel_canvas.Offset = new Vector(scroll.X + (left << shift), scroll.Y + (top << shift));

        if (canvasView.HasSelection)
        {
            selection.Offset(left, top);
            canvasView.SelectionRect = ToPixels(selection);
        }
        canvasCursor = new Point(-1, -1);
        canvasView.CursorRect = Rectangle.Empty;
    }

    private void PushUndo()
    {
        Stamp stamp = CurrentStamp;
        if (stamp == null) return;
        undoStack.Push((stampIndex, stamp.Clone()));
        redoStack.Clear();
        UpdateUndoButtons();
    }

    private void ClearUndo()
    {
        undoStack.Clear();
        redoStack.Clear();
        UpdateUndoButtons();
    }

    private void UpdateUndoButtons()
    {
        button_undo.IsEnabled = undoStack.Count > 0;
        button_redo.IsEnabled = redoStack.Count > 0;
    }

    private void button_undo_Click(object sender, RoutedEventArgs e) => Undo();
    private void button_redo_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo() => Restore(undoStack, redoStack);
    private void Redo() => Restore(redoStack, undoStack);

    private void Restore(Stack<(int index, Stamp stamp)> from, Stack<(int index, Stamp stamp)> to)
    {
        if (working == null || from.Count == 0 || painting) return;
        (int index, Stamp stamp) = from.Pop();
        UpdateUndoButtons();
        if (index >= working.Stamps.Count) return;

        to.Push((index, working.Stamps[index].Clone()));
        UpdateUndoButtons();
        working.Stamps[index] = stamp;
        if (vram != null) stampList.UpdatePreview(index, stamp, vram.Image);
        status.ChangeMade();

        if (stampList.SelectedIndex == index) LoadStamp(index);
        else stampList.SelectedIndex = index;
    }

    private void PaintAt(Point p)
    {
        if (canvas == null) return;
        Block[,] before = (Block[,])canvas.Clone();
        int w = canvas.GetLength(0);
        int h = canvas.GetLength(1);
        int bg = EditedBG;

        if (brush == null)
        {
            // like the room editor, clipdata can be placed without selecting any blocks
            if (!EditCLP || bg != -1) return;
            canvas[p.X, p.Y].CLP = Clipdata;
        }
        else
        {
            for (int y = 0; y < brush.GetLength(1); y++)
            {
                for (int x = 0; x < brush.GetLength(0); x++)
                {
                    int u = p.X + x;
                    int v = p.Y + y;
                    if (u >= w || v >= h) continue;

                    Block src = brush[x, y];
                    if (bg != -1) canvas[u, v][bg] = src[bg];
                    if (EditCLP) canvas[u, v].CLP = brushFromTileset ? Clipdata : src.CLP;
                }
            }
        }

        // a stamp can't be bigger than a room
        Rectangle used = Stamp.GetBounds(canvas);
        if (!Stamp.IsValidSize(used.Width, used.Height))
        {
            canvas = before;
            sizeLimitHit = true;
            UpdateSizeLabel();
            return;
        }
        RenderCanvas();
    }

    /// <summary>
    /// Clears the edited layers in <paramref name="rect"/>
    /// </summary>
    private void ClearBlocks(Rectangle rect)
    {
        if (canvas == null) return;
        int bg = EditedBG;
        if (bg == -1 && !EditCLP) return;

        PushUndo();
        for (int y = rect.Top; y < rect.Bottom; y++)
        {
            for (int x = rect.Left; x < rect.Right; x++)
            {
                if (bg != -1) canvas[x, y][bg] = 0;
                if (EditCLP) canvas[x, y].CLP = 0;
            }
        }
        RenderCanvas();
        CommitCanvas();
    }

    private static Rectangle ToPixels(Rectangle blocks) => new Rectangle(blocks.X * 16, blocks.Y * 16, blocks.Width * 16, blocks.Height * 16);

    private static Point BlockAt(PixelPointerEventArgs e) => new Point(e.X >> 4, e.Y >> 4);

    private bool IsCanvasBlock(Point p) => canvas != null && p.X >= 0 && p.Y >= 0 && p.X < canvas.GetLength(0) && p.Y < canvas.GetLength(1);

    private void UpdateCanvasCursor()
    {
        if (canvasCursor.X == -1 || canvas == null)
        {
            canvasView.CursorRect = Rectangle.Empty;
            return;
        }
        int w = 1, h = 1;
        if (brush != null && pivot.X == -1)
        {
            w = brush.GetLength(0);
            h = brush.GetLength(1);
        }
        canvasView.CursorRect = ToPixels(new Rectangle(canvasCursor.X, canvasCursor.Y, w, h));
    }

    private static Rectangle SelectionRect(Point a, Point b)
    {
        return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X) + 1, Math.Abs(a.Y - b.Y) + 1);
    }

    private void canvasView_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (canvas == null) return;
        canvasView.Focus();
        Point p = BlockAt(e);
        if (!IsCanvasBlock(p)) return;
        canvasCursor = p;

        if (e.IsLeft && pivot.X == -1)
        {
            bool canPaint = brush != null ? (EditedBG != -1 || EditCLP) : (EditCLP && EditedBG == -1);
            if (!canPaint) return;
            PushUndo();
            painting = true;
            sizeLimitHit = false;
            PaintAt(p);
        }
        else if (e.IsRight && !painting)
        {
            // select blocks of the stamp
            pivot = p;
            selection = new Rectangle(p.X, p.Y, 1, 1);
            tileView.SelectionRect = Rectangle.Empty;
            canvasView.SelectionRect = ToPixels(selection);
            UpdateCanvasCursor();
        }
    }

    private void canvasView_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        if (canvas == null) return;
        Point p = BlockAt(e);
        if (!IsCanvasBlock(p)) return;
        if (p == canvasCursor) return;
        canvasCursor = p;

        if (painting && e.Properties.IsLeftButtonPressed)
        {
            PaintAt(p);
        }
        else if (pivot.X != -1 && e.Properties.IsRightButtonPressed)
        {
            selection = SelectionRect(pivot, p);
            canvasView.SelectionRect = ToPixels(selection);
        }
        UpdateCanvasCursor();
    }

    private void canvasView_TileMouseUp(object sender, PixelPointerEventArgs e)
    {
        if (canvas == null) return;

        if (e.IsLeft && painting)
        {
            painting = false;
            CommitCanvas();
        }
        else if (e.IsRight && pivot.X != -1)
        {
            // copy the selected blocks
            brush = new Block[selection.Width, selection.Height];
            for (int y = 0; y < selection.Height; y++)
            {
                for (int x = 0; x < selection.Width; x++)
                {
                    brush[x, y] = canvas[selection.X + x, selection.Y + y];
                }
            }
            brushFromTileset = false;
            pivot = new Point(-1, -1);
            UpdateCanvasCursor();
        }
    }

    private void canvasView_MouseLeave(object sender, PixelPointerEventArgs e)
    {
        canvasCursor = new Point(-1, -1);
        canvasView.CursorRect = Rectangle.Empty;
    }

    private void canvasView_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (!e.Ctrl) return;
        if (e.Delta.Y > 0) UpdateZoom(canvasZoom + 1);
        if (e.Delta.Y < 0) UpdateZoom(canvasZoom - 1);
        e.Handled = true;
    }

    private void UpdateZoom(int value)
    {
        canvasZoom = Math.Clamp(value, 0, MaxZoom);
        canvasView.ZoomShift = canvasZoom;
        button_zoomIn.IsEnabled = canvasZoom < MaxZoom;
        button_zoomOut.IsEnabled = canvasZoom > 0;
        label_zoom.Text = $"{1 << canvasZoom}00%";
    }

    private void button_zoomIn_Click(object sender, RoutedEventArgs e) => UpdateZoom(canvasZoom + 1);
    private void button_zoomOut_Click(object sender, RoutedEventArgs e) => UpdateZoom(canvasZoom - 1);

    private void button_grid_CheckedChanged(object sender, RoutedEventArgs e)
    {
        canvasView.ShowGrid = button_grid.IsChecked == true;
    }

    private void button_clearStamp_Click(object sender, RoutedEventArgs e)
    {
        if (canvas == null) return;
        ClearBlocks(new Rectangle(0, 0, canvas.GetLength(0), canvas.GetLength(1)));
    }

    #endregion

    #region tileset

    private void tileView_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (!e.IsLeft && !e.IsRight) return;
        Point p = BlockAt(e);
        if (!IsTilesetBlock(p)) return;

        pivot = p;
        tileCursor = p;
        selection = new Rectangle(p.X, p.Y, 1, 1);
        canvasView.SelectionRect = Rectangle.Empty;
        tileView.SelectionRect = ToPixels(selection);
    }

    private void tileView_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        Point p = BlockAt(e);
        if (!IsTilesetBlock(p) || p == tileCursor) return;
        tileCursor = p;

        if ((e.Properties.IsLeftButtonPressed || e.Properties.IsRightButtonPressed) && pivot.X != -1 && tileView.HasSelection)
        {
            selection = SelectionRect(pivot, p);
            tileView.SelectionRect = ToPixels(selection);
        }
        tileView.CursorRect = ToPixels(new Rectangle(p.X, p.Y, 1, 1));
    }

    private void tileView_TileMouseUp(object sender, PixelPointerEventArgs e)
    {
        if ((!e.IsLeft && !e.IsRight) || pivot.X == -1 || !tileView.HasSelection) return;

        brush = new Block[selection.Width, selection.Height];
        for (int y = 0; y < selection.Height; y++)
        {
            for (int x = 0; x < selection.Width; x++)
            {
                ushort tile = (ushort)((selection.Y + y) * 16 + selection.X + x);
                brush[x, y] = new Block { BG0 = tile, BG1 = tile, BG2 = tile, CLP = 0 };
            }
        }
        brushFromTileset = true;
        pivot = new Point(-1, -1);
    }

    private void tileView_MouseLeave(object sender, PixelPointerEventArgs e)
    {
        tileCursor = new Point(-1, -1);
        tileView.CursorRect = Rectangle.Empty;
    }

    private void tileView_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (!e.Ctrl) return;
        if (e.Delta.Y > 0) UpdateTilesetZoom(tilesZoom + 1);
        if (e.Delta.Y < 0) UpdateTilesetZoom(tilesZoom - 1);
        e.Handled = true;
    }

    private void UpdateTilesetZoom(int value)
    {
        tilesZoom = Math.Clamp(value, 0, MaxZoom);
        tileView.ZoomShift = tilesZoom;
        button_tilesZoomIn.IsEnabled = tilesZoom < MaxZoom;
        button_tilesZoomOut.IsEnabled = tilesZoom > 0;
        label_tilesZoom.Text = $"{1 << tilesZoom}00%";
    }

    private void button_tilesZoomIn_Click(object sender, RoutedEventArgs e) => UpdateTilesetZoom(tilesZoom + 1);
    private void button_tilesZoomOut_Click(object sender, RoutedEventArgs e) => UpdateTilesetZoom(tilesZoom - 1);

    private bool IsTilesetBlock(Point p)
    {
        return vram != null && p.X >= 0 && p.Y >= 0 && p.X < 16 && p.Y < vram.Image.Height / 16;
    }

    #endregion

    #region layers

    private void checkBox_editBG_CheckedChanged(object sender, RoutedEventArgs e)
    {
        // only one background is edited at a time, like in the room editor
        CheckBox changed = (CheckBox)sender;
        if (changed.IsChecked != true) return;

        foreach (CheckBox cb in new[] { checkBox_editBG0, checkBox_editBG1, checkBox_editBG2 })
        {
            if (cb != changed) cb.IsChecked = false;
        }
        if (changed == checkBox_editBG0) checkBox_viewBG0.IsChecked = true;
        if (changed == checkBox_editBG1) checkBox_viewBG1.IsChecked = true;
        if (changed == checkBox_editBG2) checkBox_viewBG2.IsChecked = true;
    }

    private void checkBox_editCLP_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (checkBox_editCLP.IsChecked == true) checkBox_viewCLP.IsChecked = true;
    }

    private void checkBox_view_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        RenderCanvas();
    }

    #endregion

    #region collection and stamps

    private void comboBox_tileset_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || comboBox_tileset.SelectedIndex < 0) return;
        byte id = (byte)comboBox_tileset.SelectedIndex;
        if (id == tilesetID) return;

        if (status.UnsavedChanges && !CheckUnsaved())
        {
            loading = true;
            comboBox_tileset.SelectedIndex = tilesetID;
            loading = false;
            return;
        }
        LoadTileset(id, 0);
    }

    private void button_createCollection_Click(object sender, RoutedEventArgs e)
    {
        StampManager.CreateCollection(tilesetID);
        working = StampManager.Get(tilesetID)!.Clone();
        working.Stamps.Add(new Stamp());
        status.ChangeMade();
        RefreshList(0);
        UpdateCollectionControls();
    }

    private void stampList_SelectedIndexChanged(object sender, EventArgs e)
    {
        LoadStamp(stampList.SelectedIndex);
    }

    private void button_add_Click(object sender, RoutedEventArgs e)
    {
        if (working == null) return;
        working.Stamps.Add(new Stamp());
        ClearUndo();
        status.ChangeMade();
        RefreshList(working.Stamps.Count - 1);
        UpdateCollectionControls();
    }

    private void button_delete_Click(object sender, RoutedEventArgs e)
    {
        if (working == null || stampIndex == -1) return;
        if (!CurrentStamp.IsEmpty)
        {
            var result = MessageBox.Show("Delete the selected stamp?", "Delete stamp", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes) return;
        }

        int index = stampIndex;
        working.Stamps.RemoveAt(index);
        ClearUndo();
        status.ChangeMade();
        RefreshList(Math.Min(index, working.Stamps.Count - 1));
        UpdateCollectionControls();
    }

    #endregion

    #region import and export

    private void statusButton_export_DropDownOpening(object sender, EventArgs e)
    {
        button_exportCollection.IsEnabled = working != null && working.Stamps.Any(s => !s.IsEmpty);
        button_exportStamp.IsEnabled = CurrentStamp is { IsEmpty: false };
    }

    private void button_exportCollection_Click(object sender, RoutedEventArgs e)
    {
        if (working == null || !working.Stamps.Any(s => !s.IsEmpty)) return;
        string path = FileDialogs.SaveFile(this, "Export stamp collection", StampFile.CollectionFilter,
            $"Tileset {Hex.ToString(tilesetID)} stamps{StampFile.CollectionExtension}");
        if (path == null) return;

        try
        {
            StampFile.ExportCollection(path, working.Stamps, tilesetID);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void button_exportStamp_Click(object sender, RoutedEventArgs e)
    {
        Stamp stamp = CurrentStamp;
        if (stamp == null || stamp.IsEmpty) return;
        string path = FileDialogs.SaveFile(this, "Export stamp", StampFile.StampFilter,
            $"Tileset {Hex.ToString(tilesetID)} stamp {stampIndex + 1}{StampFile.StampExtension}");
        if (path == null) return;

        try
        {
            StampFile.ExportStamp(path, stamp, tilesetID);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // both entries accept either file type, the file type decides how it is imported
    private void button_importCollection_Click(object sender, RoutedEventArgs e) => ShowImportDialog("Import stamp collection", StampFile.CollectionImportFilter);
    private void button_importStamp_Click(object sender, RoutedEventArgs e) => ShowImportDialog("Import stamps", StampFile.StampImportFilter);

    private void ShowImportDialog(string title, string filter)
    {
        string[] paths = FileDialogs.OpenFiles(this, title, filter);
        if (paths == null || paths.Length == 0) return;
        ImportFiles(paths);
    }

    /// <summary>
    /// Imports stamp and collection files, the file type decides how. Single stamps are added to the collection.
    /// Collections replace the existing stamps unless the user decides to add them instead.
    /// </summary>
    public void ImportFiles(string[] paths)
    {
        (List<Stamp> stamps, bool anyCollection, List<string> errors) = ReadImportFiles(paths);

        if (errors.Count > 0)
        {
            string text = "These files could not be imported:\n\n" + string.Join("\n", errors);
            MessageBox.Show(text, "Import failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        if (stamps.Count == 0)
        {
            if (errors.Count == 0) MessageBox.Show("The selected files don't contain any stamps.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // a collection overwrites the existing stamps by default
        bool replace = anyCollection;
        if (anyCollection && working != null && working.Stamps.Any(s => !s.IsEmpty))
        {
            bool? answer = AskReplaceCollection();
            if (answer == null) return;
            replace = answer.Value;
        }
        AddImportedStamps(stamps, replace);
    }

    private static (List<Stamp> stamps, bool anyCollection, List<string> errors) ReadImportFiles(IEnumerable<string> paths)
    {
        List<Stamp> stamps = new();
        List<string> errors = new();
        bool anyCollection = false;
        foreach (string path in paths)
        {
            try
            {
                if (StampFile.IsCollectionFile(path))
                {
                    stamps.AddRange(StampFile.ImportCollection(path).Where(s => !s.IsEmpty));
                    anyCollection = true;
                }
                else
                {
                    Stamp stamp = StampFile.ImportStamp(path);
                    if (!stamp.IsEmpty) stamps.Add(stamp);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                string reason = ex is System.Text.Json.JsonException ? "The file is not a valid MAGE stamp." : ex.Message;
                errors.Add($"{Path.GetFileName(path)}: {reason}");
            }
        }
        return (stamps, anyCollection, errors);
    }

    /// <summary>
    /// Asks what to do with the existing stamps. Returns true to replace them, false to keep them, null to cancel.
    /// </summary>
    private bool? AskReplaceCollection()
    {
        int count = working.Stamps.Count(s => !s.IsEmpty);
        var dialog = new StampImportDialog($"Tileset {Hex.ToString(tilesetID)} already has a stamp collection", count);
        DialogResult result = dialog.ShowDialogSync(this);
        if (result == DialogResult.Yes) return true;
        if (result == DialogResult.No) return false;
        return null;
    }

    private void AddImportedStamps(List<Stamp> stamps, bool replace)
    {
        if (working == null)
        {
            StampManager.CreateCollection(tilesetID);
            working = StampManager.Get(tilesetID)!.Clone();
        }

        if (replace) working.Stamps.Clear();
        int first = working.Stamps.Count;
        working.Stamps.AddRange(stamps);

        ClearUndo();
        status.ChangeMade();
        RefreshList(first);
        UpdateCollectionControls();
    }

    #endregion

    #region saving

    private void Save()
    {
        if (working == null) return;
        StampManager.Apply(working);
        status.Save();
    }

    private void button_apply_Click(object sender, RoutedEventArgs e) => Save();

    private bool CheckUnsaved()
    {
        var result = MessageBox.Show("Do you want to apply changes to the stamps?", "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    private void FormStampEditor_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (status.UnsavedChanges && !CheckUnsaved()) e.Cancel = true;
    }

    private void FormStampEditor_KeyDown(object sender, KeyEventArgs e)
    {
        if (FocusManager?.GetFocusedElement() is ComboBox or TextBox) return;

        bool ctrl = HotKeys.IsPrimary(e.KeyModifiers);
        if (ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Redo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { Save(); e.Handled = true; }
        else if (e.Key == Key.Delete && canvasView.HasSelection && canvas != null)
        {
            ClearBlocks(selection);
            e.Handled = true;
        }
    }

    #endregion
}
