using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using mage.Actions;
using mage.Actions.GraphicsEditor;
using mage.Bookmarks;
using mage.Controls;
using mage.Dialogs;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Bitmap = mage.Drawing.Bitmap;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;
using PixelFormat = mage.Drawing.PixelFormat;

namespace mage.Editors.NewEditors;

/// <summary>4bpp graphics editor (port of <c>mage/Editors/NewEditors/FormGraphicsNew.cs</c>).</summary>
public partial class FormGraphicsNew : Window
{
    public static void OpenGraphicsEditor(int gfxOffset, int width, int height, int palOffset)
    {
        new FormGraphicsNew(FormMain.Instance, gfxOffset, width, height, palOffset).Show();
    }

    private enum Tool
    {
        Select,
        Pen,
        Fill,
        Eyedropper,
        Shape,
    }

    private enum Shape
    {
        Rectangle,
        Ellipse,
        Line,
    }

    [Flags]
    private enum FillRestrictions
    {
        Neighbouring = 1,
        Grid = 2
    }

    /// <summary>Rectangle that is drawn on top of the image (replacement for the WinForms <c>Drawable</c>): selection and shape preview.</summary>
    private sealed class Drawable
    {
        private Rectangle rect = Rectangle.Empty;
        private bool visible;
        private readonly Action changed;
        public Drawable(Action changed) { this.changed = changed; }
        public Rectangle Rectangle { get => rect; set { rect = value; changed(); } }
        public Point Location => rect.Location;
        public int X => rect.X;
        public int Y => rect.Y;
        public int Width => rect.Width;
        public int Height => rect.Height;
        public bool Visible { get => visible; set { if (visible == value) return; visible = value; changed(); } }
    }

    private bool init = false;

    // fields
    private FormMain main;
    private GFX loadedGFX;
    private Palette loadedPalette;
    private GenericUndoRedo UndoRedo = new GenericUndoRedo();

    private GenericEditorActionGroup latestActionGroup;

    private Point LastPixel = Point.Empty;
    private Point? SelectionPivot = null;
    private Point? MovingPivot = null;
    private bool MovingSelection = false;
    private bool ReachedMovingThreshold = false;
    private int MovingThreshold
    {
        get
        {
            int zoom = tileDisplay_gfx.ZoomShift;
            if (zoom == 4) return 2;
            if (zoom == 3) return 4;
            if (zoom == 2) return 5;
            if (zoom == 1) return 6;
            return 7;
        }
    }
    private int[,] SelectedPixels = null;

    private Status Status;

    private FillRestrictions FillToolRestrictions = FillRestrictions.Neighbouring;

    private const string ClipboardFormat = "MageGraphicsEditor_Pixels";

    // Drawables
    private Drawable Selection;
    private bool SelectionVisible
    {
        get => Selection.Visible;
        set
        {
            if (Selection.Visible == value) return;
            Selection.Visible = value;

            button_copy.IsEnabled = value;
            button_flipH.IsEnabled = value;
            button_flipV.IsEnabled = value;
            button_rotateCW.IsEnabled = value;
            button_rotateCCW.IsEnabled = value;
            button_cut.IsEnabled = value;
        }
    }

    private Drawable ShapeDrawable;
    private int[,] ShapePixels = null; // Preview buffer of the shape being drawn, located at ShapeDrawable.Location. -1 = untouched pixel
    private int ShapeOutlineColor;
    private int ShapeFillColor;
    private int ShapeOutlineThickness => (int)(numericUpDown_outlineThickness.Value ?? 0);
    private bool ShapeFilled => checkBox_shapeFill.IsChecked == true;
    private const int MaxOutlineThickness = 16;
    private Tool? ActiveStrokeTool; // Tool that received the current mouse down, null if no stroke in progress

    private static readonly Avalonia.Media.IBrush ShapePenBrush = Avalonia.Media.Brushes.Aqua;
    private static readonly Avalonia.Media.IBrush DottedBlackBrush = Avalonia.Media.Brushes.Black;
    private int shapeDashOffset = 0;
    private DispatcherTimer dashAnimationTimer;

    // Last pointer position over the image (image pixels), used to place pasted pixels like the original used Cursor.Position
    private Point? lastPointerPixel = null;

    #region Properties
    private Tool selectedTool;
    private Tool SelectedTool
    {
        get => selectedTool;
        set
        {
            if (selectedTool == value) return;
            selectedTool = value;

            UntoggleAllTools();
            switch (value)
            {
                case Tool.Select:
                    button_toolSelect.IsChecked = true;
                    break;
                case Tool.Pen:
                    button_toolPen.IsChecked = true;
                    break;
                case Tool.Fill:
                    button_toolFill.IsChecked = true;
                    panel_fillSettings.IsVisible = true;
                    break;
                case Tool.Shape:
                    button_toolShape.IsChecked = true;
                    panel_shapeSettings.IsVisible = true;
                    break;
                case Tool.Eyedropper:
                    button_eyeDropper.IsChecked = true;
                    break;
            }

            // Paste selection if still there
            if (SelectedPixels is not null) PasteSelectedPixels();

            // Close any stroke still in progress (e.g. tool switched via hotkey while mouse is held)
            CloseActionGroup();
            FinishToolAction();
        }
    }
    private Shape selectedShape;
    private Shape SelectedShape
    {
        get => selectedShape;
        set
        {
            if (selectedShape == value) return;
            selectedShape = value;

            button_shapeRectangle.IsChecked = value == Shape.Rectangle;
            button_shapeEllipse.IsChecked = value == Shape.Ellipse;
            button_shapeLine.IsChecked = value == Shape.Line;

            // Lines have no inside to fill
            if (checkBox_shapeFill is not null) checkBox_shapeFill.IsEnabled = value != Shape.Line;
        }
    }

    private int colorLeft;
    private int ColorLeft
    {
        get => colorLeft;
        set
        {
            colorLeft = value;
            colorDisplay.ColorLeft = loadedPalette.GetOpaqueColor(0, value);
        }
    }
    private int colorRight;
    private int ColorRight
    {
        get => colorRight;
        set
        {
            colorRight = value;
            colorDisplay.ColorRight = loadedPalette.GetOpaqueColor(0, value);
        }
    }

    private int gridSize = 8;
    private int GridSize
    {
        get => gridSize;
        set
        {
            if (gridSize == value) return;
            gridSize = value;
            tileDisplay_gfx.GridCellHeight = value;
            tileDisplay_gfx.GridCellWidth = value;
        }
    }
    private bool showGrid;
    private bool ShowGrid
    {
        get => showGrid;
        set
        {
            if (showGrid == value) return;
            showGrid = value;
            HandleShowGrid();
        }
    }
    #endregion

    #region Constructor
    public FormGraphicsNew() : this(FormMain.Instance, 0, 32, 32, 0) { }

    public FormGraphicsNew(FormMain main, int gfxOffset, int width, int height, int palOffset)
    {
        InitializeComponent();

        this.main = main;

        // KeyPreview = true
        AddHandler(KeyDownEvent, FormGraphicsNew_KeyDown, RoutingStrategies.Tunnel);
        Closing += FormGraphicsNew_FormClosing;

        Status = StatusAdapter.Create(statusLabel_changes, button_apply);

        init = true;
        textBox_imageOffset.Text = Hex.ToString(gfxOffset);
        textBox_palOffset.Text = Hex.ToString(palOffset);
        if (height == 0)
        {
            checkBox_compressed.IsChecked = true;
            // most callers pass 0 or the default of 32 here, compressed graphics only use it for display
            if (width >= numericUpDown_width.Minimum && width <= numericUpDown_width.Maximum) numericUpDown_width.Value = width;
        }
        else
        {
            numericUpDown_width.Value = width;
            numericUpDown_height.Value = height;
        }
        init = false;

        // Callers know whether their graphics are compressed, so only show what detection thinks here
        // (TextChanged is raised asynchronously in Avalonia; the property change is synchronous, which the `init` guard relies on)
        textBox_imageOffset.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) textBox_imageOffset_TextChanged(); };
        UpdateCompressionDetection(applyToCheckbox: false);

        // Intialize Drawables (selection = marching ants of the canvas, shape preview = overlay)
        Selection = new Drawable(UpdateSelectionDisplay) { Visible = false };
        ShapeDrawable = new Drawable(() => tileDisplay_gfx.InvalidateVisual()) { Visible = false };
        tileDisplay_gfx.Overlay += tileDisplay_gfx_Overlay;
        tileDisplay_gfx.GridSize = 8;
        tileDisplay_gfx.GridColor = Avalonia.Media.Colors.White;

        // Selection Animation (the marching ants of the selection are animated by the canvas; the shape preview by this timer)
        dashAnimationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        dashAnimationTimer.Tick += (_, _) =>
        {
            shapeDashOffset += 1;
            if (ShapeDrawable.Visible) tileDisplay_gfx.InvalidateVisual();
        };
        dashAnimationTimer.Start();
        Closed += (_, _) => dashAnimationTimer.Stop();

        //Populate toolstrip
        tileDisplay_palette.GridSize = 17;
        SelectedTool = Tool.Pen;

        LoadData();

        ColorLeft = 1;
        ColorRight = 0;
        updateZoom(1);
    }
    #endregion

    #region Base Methods
    private void LoadData()
    {
        if (Status.UnsavedChanges && !CheckUnsaved()) return;
        Status.LoadNew();
        UndoRedo = new();
        setUndoRedoButtons();

        if (!LoadPalette(0)) return;
        if (!LoadNewGFX()) return;
        DrawPalette();
        DrawGFX();
    }

    private void Save()
    {
        int prevOffset = loadedGFX.Offset;
        loadedGFX.Write(ROM.Stream, false);

        FormMain.UpdateEditors();
        Status.Save();

        numericUpDown_height.Value = Math.Min(loadedGFX.height, 32);

        DrawGFX();

        if (prevOffset != loadedGFX.Offset)
        {
            init = true;
            textBox_imageOffset.Text = Hex.ToString(loadedGFX.Offset);
            init = false;
            if (
                MessageBox.Show(
                    "The graphics need to be repointed.\n\nDo you want to save the new location as a Bookmark?",
                    "Repointing required", MessageBoxButtons.YesNo, MessageBoxIcon.Information
                )
                == DialogResult.Yes
                && BookmarkManager.RepointedDataCreateBookmark(prevOffset, loadedGFX.Offset)
            ) return;

            string message = "Graphics were repointed to " + Hex.ToString(loadedGFX.Offset);
            MessageBox.Show(message, "Repointed Graphics", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>
    /// Prompts the user if they want to save the current changes or cancel.
    /// </summary>
    /// <returns>False if cancelled. True for other options. Saves if yes is clicked</returns>
    private bool CheckUnsaved()
    {
        DialogResult result = MessageBox.Show("Do you want to save changes to Graphics?",
            "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    private void UpdateSelectionDisplay() => tileDisplay_gfx.SelectionRect = Selection.Visible ? Selection.Rectangle : Rectangle.Empty;

    private void tileDisplay_gfx_Overlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        if (!ShapeDrawable.Visible || ShapeDrawable.Rectangle.IsEmpty) return;
        Rectangle r = ShapeDrawable.Rectangle;
        var rect = new Avalonia.Rect(r.X * e.Scale + 0.5, r.Y * e.Scale + 0.5, Math.Max(1, r.Width * e.Scale - 1), Math.Max(1, r.Height * e.Scale - 1));
        var aqua = new Avalonia.Media.Pen(ShapePenBrush, 1, new Avalonia.Media.DashStyle(new double[] { 2, 3 }, shapeDashOffset));
        var black = new Avalonia.Media.Pen(DottedBlackBrush, 1, new Avalonia.Media.DashStyle(new double[] { 2, 3 }, shapeDashOffset + 2));
        e.Context.DrawRectangle(null, aqua, rect);
        e.Context.DrawRectangle(null, black, rect);
    }

    private Rectangle GetRectangleFromPoints(Point p1, Point p2, bool alignToGrid = false)
    {
        int left = Math.Min(p1.X, p2.X);
        int top = Math.Min(p1.Y, p2.Y);
        int right = Math.Max(p1.X, p2.X) + 1;
        int bottom = Math.Max(p1.Y, p2.Y) + 1;

        if (alignToGrid)
        {
            const int grid = 8;
            left = MathFunctions.FloorTo(left, grid);
            top = MathFunctions.FloorTo(top, grid);
            right = MathFunctions.CeilTo(right, grid);
            bottom = MathFunctions.CeilTo(bottom, grid);
        }

        return new Rectangle(left, top, right - left, bottom - top);
    }

    private bool IsInSelection(Point p)
    {
        // Return true if no selection, since everything is "in" the selection
        if (!SelectionVisible) return true;
        return Selection.Rectangle.Contains(p);
    }

    private void HandleShowGrid()
    {
        if (!ShowGrid)
        {
            tileDisplay_gfx.ShowGrid = false;
            return;
        }

        if (GridSize == 1 && tileDisplay_gfx.ZoomShift <= 1) tileDisplay_gfx.ShowGrid = false;
        else tileDisplay_gfx.ShowGrid = true;
    }
    #endregion

    #region General Events
    private void button_load_Click(object sender, RoutedEventArgs e) => LoadData();

    private void button_apply_Click(object sender, RoutedEventArgs e) => Save();

    private bool IsTextInput() => FocusManager?.GetFocusedElement() is TextBox;

    private void FormGraphicsNew_KeyDown(object sender, KeyEventArgs e)
    {
        // PORT-NOTE: in WinForms the form (KeyPreview) also reacted to letters typed into the offset text boxes; here the shortcuts only apply outside text inputs
        if (IsTextInput()) return;

        KeyModifiers mods = e.KeyModifiers;
        bool ctrl = mods == HotKeys.Primary;
        switch (e.Key)
        {
            case Key.B:
                button_toolPen_Click(this, e);
                break;

            case Key.S:
                if (ctrl)
                {
                    Save();
                    break;
                }
                button_toolShape_Click(this, e);
                break;

            case Key.C:
                if (ctrl)
                {
                    Copy();
                    break;
                }
                button_eyeDropper_Click(this, e);
                break;

            case Key.V:
                if (ctrl)
                {
                    Paste(true);
                    break;
                }
                break;

            case Key.M:
                button_toolSelect_Click(this, e);
                break;

            case Key.F:
                button_toolFill_Click(this, e);
                break;

            case Key.Z:
                if (mods == (HotKeys.Primary | KeyModifiers.Shift))
                {
                    if (!UndoRedo.CanRedo) break;
                    Redo();
                    break;
                }
                else if (ctrl)
                {
                    if (!UndoRedo.CanUndo) break;
                    Undo();
                    break;
                }
                break;

            case Key.X:
                if (!ctrl) break;
                Cut();
                break;

            case Key.Back:
            case Key.Delete:
                Delete();
                break;

            default:
                return;
        }
        e.Handled = true;
    }

    private void FormGraphicsNew_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (!Status.UnsavedChanges || CheckUnsaved()) return;
        e.Cancel = true;
    }
    #endregion

    #region Tools
    // The tool buttons are toggle buttons: put their check marks back in line with the selected tool after a click
    private void button_toolSelect_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Select; SyncToolButtons(); }
    private void button_toolPen_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Pen; SyncToolButtons(); }
    private void button_toolFill_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Fill; SyncToolButtons(); }
    private void button_toolShape_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Shape; SyncToolButtons(); }
    private void button_eyeDropper_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Eyedropper; SyncToolButtons(); }

    private void SyncToolButtons()
    {
        button_toolSelect.IsChecked = SelectedTool == Tool.Select;
        button_toolPen.IsChecked = SelectedTool == Tool.Pen;
        button_toolFill.IsChecked = SelectedTool == Tool.Fill;
        button_toolShape.IsChecked = SelectedTool == Tool.Shape;
        button_eyeDropper.IsChecked = SelectedTool == Tool.Eyedropper;
        panel_fillSettings.IsVisible = SelectedTool == Tool.Fill;
        panel_shapeSettings.IsVisible = SelectedTool == Tool.Shape;
    }

    private void UntoggleAllTools()
    {
        button_toolSelect.IsChecked = false;
        button_toolPen.IsChecked = false;
        button_toolFill.IsChecked = false;
        button_toolShape.IsChecked = false;
        button_eyeDropper.IsChecked = false;

        panel_fillSettings.IsVisible = false;
        panel_shapeSettings.IsVisible = false;
    }

    // Tool Settings
    private void checkBox_neighbouring_CheckedChanged(object sender, RoutedEventArgs e) => SetFillFlags();
    private void checkBox_gridFill_CheckedChanged(object sender, RoutedEventArgs e) => SetFillFlags();

    private void SetFillFlags()
    {
        FillToolRestrictions = 0;
        if (checkBox_neighbouring.IsChecked == true) FillToolRestrictions |= FillRestrictions.Neighbouring;
        if (checkBox_gridFill.IsChecked == true) FillToolRestrictions |= FillRestrictions.Grid;
    }

    private void button_shapeRectangle_Click(object sender, RoutedEventArgs e) { SelectedShape = Shape.Rectangle; SyncShapeButtons(); }
    private void button_shapeEllipse_Click(object sender, RoutedEventArgs e) { SelectedShape = Shape.Ellipse; SyncShapeButtons(); }
    private void button_shapeLine_Click(object sender, RoutedEventArgs e) { SelectedShape = Shape.Line; SyncShapeButtons(); }

    private void SyncShapeButtons()
    {
        button_shapeRectangle.IsChecked = SelectedShape == Shape.Rectangle;
        button_shapeEllipse.IsChecked = SelectedShape == Shape.Ellipse;
        button_shapeLine.IsChecked = SelectedShape == Shape.Line;
    }
    #endregion

    #region Toolbar (other)
    private void button_grid_ButtonClick(object sender, RoutedEventArgs e)
    {
        ShowGrid = !ShowGrid;
        HandleShowGrid();
    }

    private void button_pixelGrid_Click(object sender, RoutedEventArgs e)
    {
        button_tileGrid.IsChecked = false;
        button_pixelGrid.IsChecked = true;
        GridSize = 1;
        tileDisplay_gfx.GridColor = Avalonia.Media.Colors.Gray;
        HandleShowGrid();
    }

    private void button_tileGrid_Click(object sender, RoutedEventArgs e)
    {
        button_pixelGrid.IsChecked = false;
        button_tileGrid.IsChecked = true;
        GridSize = 8;
        tileDisplay_gfx.GridColor = Avalonia.Media.Colors.White;
        HandleShowGrid();
    }
    #endregion

    #region Undo Redo
    public void AddAction(GenericEditorAction a)
    {
        UndoRedo.AddActionWithoutDo(a);
        setUndoRedoButtons();

        Status.ChangeMade();
    }

    private void DiscardSelection()
    {
        if (SelectedPixels is null) return;
        if (latestActionGroup?.ActionCount == 1) latestActionGroup.Undo();
        latestActionGroup = null;
        SelectedPixels = null;
        SelectionVisible = false;
    }

    private void Undo()
    {
        DiscardSelection();
        FinishToolAction();
        UndoRedo.Undo();
        setUndoRedoButtons();
        Status.ChangeMade();
    }

    private void Redo()
    {
        DiscardSelection();
        FinishToolAction();
        UndoRedo.Redo();
        setUndoRedoButtons();
        Status.ChangeMade();
    }

    /// <summary>Fills the drop-down of a split button with the latest actions of a stack (newest first).</summary>
    private void PopulateUndoRedoList(MenuFlyout flyout, DropOutStack<GenericEditorAction> stack, bool undo)
    {
        int count = Math.Min(16, stack.Count);
        int lastIndex = stack.Count - 1;

        flyout.Items.Clear();
        for (int i = 0; i < count; i++)
        {
            MenuItem item = new MenuItem();
            item.Tag = i + 1;
            item.Header = stack[lastIndex - i].ActionText;
            item.Click += undo ? button_undo_DropDownItemClicked : button_redo_DropDownItemClicked;
            flyout.Items.Add(item);
        }
    }

    private void setUndoRedoButtons()
    {
        button_undo.IsEnabled = UndoRedo.CanUndo;
        button_redo.IsEnabled = UndoRedo.CanRedo;
        if (loadedGFX is not null) DrawGFX();
    }

    private void button_undo_ButtonClick(object sender, RoutedEventArgs e) => Undo();

    private void button_redo_ButtonClick(object sender, RoutedEventArgs e) => Redo();

    private void button_undo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_undo.Flyout, UndoRedo.UndoStack, true);

    private void button_redo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_redo.Flyout, UndoRedo.RedoStack, false);

    private void button_undo_DropDownItemClicked(object sender, RoutedEventArgs e)
    {
        int num = (int)((MenuItem)sender).Tag;
        for (int i = 0; i < num; i++) Undo();
    }

    private void button_redo_DropDownItemClicked(object sender, RoutedEventArgs e)
    {
        int num = (int)((MenuItem)sender).Tag;
        for (int i = 0; i < num; i++) Redo();
    }
    #endregion

    #region GFX
    private bool LoadNewGFX()
    {
        int offset;
        try
        {
            offset = Hex.ToInt(textBox_imageOffset.Text);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The offset entered was not valid.\n\n" + ex.GetType().ToString() + '\n'
                        + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        int width = (int)(numericUpDown_width.Value ?? 32);

        if (checkBox_compressed.IsChecked == true)
        {
            GFX compressed = GFX.TryLoadCompressed(ROM.Stream, offset, width);
            if (compressed is null)
            {
                MessageBox.Show("There are no compressed graphics at the given offset.",
                    "Compressed graphics error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            loadedGFX = compressed;
        }
        else
        {
            int height = (int)(numericUpDown_height.Value ?? 32);
            loadedGFX = new GFX(ROM.Stream, offset, width, height);
        }

        button_resize.IsVisible = loadedGFX.Compressed;
        statusLabel_changes.Text = "";
        return true;
    }

    private void button_resize_Click(object sender, RoutedEventArgs e)
    {
        if (loadedGFX is null || !loadedGFX.Compressed) return;

        GraphicsResizeDialog dialog = new(loadedGFX.TileCount, loadedGFX.width);
        if (dialog.ShowDialogSync(this) != DialogResult.OK) return;
        if (dialog.TileCount == loadedGFX.TileCount) return;

        // Finish anything in progress, the selection might not fit into the new size
        if (SelectedPixels is not null) PasteSelectedPixels();
        CloseActionGroup();
        FinishToolAction();
        SelectionVisible = false;

        var resizeAction = new ResizeGraphicsAction(loadedGFX, dialog.TileCount);
        resizeAction.Do();
        AddAction(resizeAction);
        DrawGFX();
    }

    private void DrawGFX()
    {
        Bitmap gfxBitmap = loadedGFX.Draw4bpp(loadedPalette, 0, true);
        if (SelectedPixels is not null) mage.Draw.Draw4bppOntoBitmap(gfxBitmap, Selection.Location, SelectedPixels);
        if (ShapePixels is not null) mage.Draw.Draw4bppOntoBitmap(gfxBitmap, ShapeDrawable.Location, ShapePixels);

        tileDisplay_gfx.Image = gfxBitmap;
        statusLabel_size.Text = gfxBitmap.Width + " x " + gfxBitmap.Height;
    }

    private void DoDrawPixel(Point p, int palIndex)
    {
        if (!IsInSelection(p)) return;
        var drawAction = new EditPixelAction(loadedGFX, p, palIndex);
        drawAction.Do();
        if (latestActionGroup != null) latestActionGroup.AddAction(drawAction);
        DrawGFX();
    }

    private void checkBox_compressed_CheckedChanged(object sender, RoutedEventArgs e)
    {
        numericUpDown_height.IsEnabled = checkBox_compressed.IsChecked != true;
    }

    private void textBox_imageOffset_TextChanged()
    {
        if (init) return;
        UpdateCompressionDetection(applyToCheckbox: true);
    }

    /// <summary>
    /// Checks whether the graphics offset points to valid LZ77 compressed graphics and shows the result in the checkbox tooltip.
    /// Uncompressed data can look compressed by chance, so the checkbox stays editable as an override.
    /// </summary>
    /// <param name="applyToCheckbox">Also tick / untick the checkbox to match the detection</param>
    private void UpdateCompressionDetection(bool applyToCheckbox)
    {
        int offset;
        try { offset = Hex.ToInt(textBox_imageOffset.Text); }
        catch
        {
            ToolTip.SetTip(checkBox_compressed, null);
            return; // Offset still being typed
        }

        bool detected = GFX.TryLoadCompressed(ROM.Stream, offset) is not null;
        ToolTip.SetTip(checkBox_compressed, detected
            ? "Detected as LZ77 compressed graphics"
            : "Not detected as compressed graphics");

        if (applyToCheckbox) checkBox_compressed.IsChecked = detected;
    }

    // Editing functions
    private void PickColor(Point pixelPosition, bool left, bool right)
    {
        int pixel = loadedGFX.GetPixel(pixelPosition);
        if (pixel == -1) return;
        if (left) ColorLeft = pixel;
        if (right) ColorRight = pixel;
    }

    private void HandlePen(Point pixelPosition, bool left, bool right)
    {
        if (left) DoDrawPixel(pixelPosition, ColorLeft);
        if (right) DoDrawPixel(pixelPosition, ColorRight);
    }

    private void CloseActionGroup()
    {
        // Finalise Action Group
        if (latestActionGroup != null && latestActionGroup.ActionCount > 0) AddAction(latestActionGroup);
        latestActionGroup = null;
    }

    private void FinishToolAction()
    {
        // Clear variables
        SelectionPivot = null;
        MovingPivot = null;
        MovingSelection = false;
        ReachedMovingThreshold = false;
        ActiveStrokeTool = null;
        ShapeDrawable.Visible = false;

        // Remove shape preview if one was still showing
        if (ShapePixels is not null)
        {
            ShapePixels = null;
            if (loadedGFX is not null) DrawGFX();
        }
    }

    /// <summary>
    /// Check whether each pixel is within the selected shape and adds it to the preview buffer.
    /// Pixels within <see cref="ShapeOutlineThickness"/> of the shape's edge get the outline color, the rest the fill color.
    /// Pixels the shape does not touch (or that lie outside the current selection) are -1.
    /// If <see cref="ShapeFilled"/> is off, the fill area is -1 as well so the existing pixels stay untouched.
    /// </summary>
    private int[,] BuildShapePixels(Rectangle bounds, int outlineColor, int fillColor)
    {
        int w = bounds.Width;
        int h = bounds.Height;

        // Mask of all pixels inside the shape
        bool[,] shape = new bool[w, h];
        double rx = w / 2.0; // Radii of the ellipse inscribed in the bounds
        double ry = h / 2.0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                switch (SelectedShape)
                {
                    case Shape.Rectangle:
                        shape[x, y] = true;
                        break;
                    case Shape.Ellipse:
                        // Pixel belongs to the ellipse if its center lies inside it
                        double dx = (x + 0.5 - rx) / rx;
                        double dy = (y + 0.5 - ry) / ry;
                        shape[x, y] = dx * dx + dy * dy <= 1.0;
                        break;
                }
            }
        }

        // Erode the shape once per outline pixel; whatever survives is the fill.
        // Eroding with 4-neighbours keeps a thickness of 1 as a thin, 8-connected line.
        bool[,] fill = (bool[,])shape.Clone();
        for (int i = 0; i < ShapeOutlineThickness; i++)
        {
            bool[,] eroded = new bool[w, h];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    eroded[x, y] = fill[x, y] && fill[x - 1, y] && fill[x + 1, y] && fill[x, y - 1] && fill[x, y + 1];
            fill = eroded;
        }

        int[,] pixels = new int[w, h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Point p = new(bounds.X + x, bounds.Y + y);
                if (!shape[x, y] || !IsInSelection(p)) pixels[x, y] = -1;
                else if (!fill[x, y]) pixels[x, y] = outlineColor;
                else pixels[x, y] = ShapeFilled ? fillColor : -1;
            }
        }

        return pixels;
    }

    private int LineThickness => Math.Max(1, ShapeOutlineThickness);

    /// <summary>
    /// Gets the range [lo, hi) a line covers on one axis. With <paramref name="snap"/>, an axis the line extends along
    /// is expanded to full tiles. Ranges narrower than the line thickness are widened around the line so it isn't cut off.
    /// </summary>
    private static (int lo, int hi) GetLineAxisRange(int a, int b, bool snap, int thickness)
    {
        int lo = Math.Min(a, b);
        int hi = Math.Max(a, b) + 1;
        if (snap && a != b) // Straight lines stay on their pixel row / column
        {
            lo = MathFunctions.FloorTo(lo, 8);
            hi = MathFunctions.CeilTo(hi, 8);
        }
        if (hi - lo < thickness)
        {
            lo -= (thickness - (hi - lo)) / 2;
            hi = lo + thickness;
        }
        return (lo, hi);
    }

    private Rectangle GetLineBounds(Point start, Point end, bool snap)
    {
        var (left, right) = GetLineAxisRange(start.X, end.X, snap, LineThickness);
        var (top, bottom) = GetLineAxisRange(start.Y, end.Y, snap, LineThickness);
        return new Rectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Rasterizes a line from the corner of <paramref name="bounds"/> on <paramref name="start"/>'s side to the opposite corner,
    /// with a square brush of <see cref="LineThickness"/>. The brush never leaves the bounds. Untouched pixels are -1.
    /// </summary>
    private int[,] BuildLinePixels(Rectangle bounds, Point start, Point end, int color)
    {
        int brush = LineThickness;
        int[,] pixels = new int[bounds.Width, bounds.Height];
        for (int y = 0; y < bounds.Height; y++)
            for (int x = 0; x < bounds.Width; x++)
                pixels[x, y] = -1;

        // Top left of the brush travels between these, relative to the bounds
        bool right = end.X >= start.X;
        bool down = end.Y >= start.Y;
        Point from = new(right ? 0 : bounds.Width - brush, down ? 0 : bounds.Height - brush);
        Point to = new(right ? bounds.Width - brush : 0, down ? bounds.Height - brush : 0);

        // Bresenham
        int dx = Math.Abs(to.X - from.X);
        int dy = -Math.Abs(to.Y - from.Y);
        int sx = from.X < to.X ? 1 : -1;
        int sy = from.Y < to.Y ? 1 : -1;
        int err = dx + dy;
        Point p = from;
        while (true)
        {
            // Stamp the brush
            for (int by = 0; by < brush; by++)
            {
                for (int bx = 0; bx < brush; bx++)
                {
                    int x = p.X + bx;
                    int y = p.Y + by;
                    if (IsInSelection(new Point(bounds.X + x, bounds.Y + y))) pixels[x, y] = color;
                }
            }

            if (p == to) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; p.X += sx; }
            if (e2 <= dx) { err += dx; p.Y += sy; }
        }

        return pixels;
    }

    /// <summary>
    /// Snaps <paramref name="end"/> so the line from <paramref name="start"/> is horizontal, vertical or at 45°
    /// </summary>
    private static Point SnapLineEnd(Point start, Point end)
    {
        int dx = end.X - start.X;
        int dy = end.Y - start.Y;
        int adx = Math.Abs(dx);
        int ady = Math.Abs(dy);

        // tan(22.5°) ~ 0.414 is the boundary between snapping straight and snapping diagonal
        if (ady * 1000 <= adx * 414) return new(end.X, start.Y);
        if (adx * 1000 <= ady * 414) return new(start.X, end.Y);

        int length = Math.Max(adx, ady);
        return new(start.X + Math.Sign(dx) * length, start.Y + Math.Sign(dy) * length);
    }

    /// <summary>
    /// Grows the shorter side of <paramref name="r"/> to match the longer one.
    /// The side the shape was started from stays fixed, so the square grows toward <paramref name="end"/>.
    /// </summary>
    private static Rectangle MakeSquare(Rectangle r, Point start, Point end)
    {
        int size = Math.Max(r.Width, r.Height);
        int x = end.X >= start.X ? r.Left : r.Right - size;
        int y = end.Y >= start.Y ? r.Top : r.Bottom - size;
        return new Rectangle(x, y, size, size);
    }

    /// <param name="shift">Snaps shapes to the tile grid</param>
    /// <param name="ctrl">Makes rectangles / ellipses square / circular and snaps lines to 45° steps</param>
    private void UpdateShapePreview(Point start, Point end, bool shift, bool ctrl)
    {
        if (SelectedShape == Shape.Line)
        {
            if (ctrl) end = SnapLineEnd(start, end);
            Rectangle bounds = GetLineBounds(start, end, shift);
            // Grid snapping can make a 45° line's bounds uneven, square them again so the angle holds
            bool diagonal = start.X != end.X && start.Y != end.Y;
            if (ctrl && diagonal) bounds = MakeSquare(bounds, start, end);
            ShapeDrawable.Rectangle = bounds;
            ShapePixels = BuildLinePixels(bounds, start, end, ShapeOutlineColor);
        }
        else
        {
            Rectangle bounds = GetRectangleFromPoints(start, end, shift);
            // Squaring after grid alignment keeps both sides multiples of 8
            if (ctrl) bounds = MakeSquare(bounds, start, end);
            ShapeDrawable.Rectangle = bounds;
            ShapePixels = BuildShapePixels(bounds, ShapeOutlineColor, ShapeFillColor);
        }
        DrawGFX();
    }

    private void HandleFill(Point pixelPosition, bool left)
    {
        var FillDictionary = new Dictionary<Point, int>();
        int oldPalIndex = loadedGFX.GetPixel(pixelPosition);
        int newPalIndex = left ? ColorLeft : ColorRight;
        if (oldPalIndex == newPalIndex) return;

        bool neighbouring = FillToolRestrictions.HasFlag(FillRestrictions.Neighbouring);
        RunFloodFill(pixelPosition, FillDictionary, oldPalIndex, newPalIndex, neighbouring);

        if (FillDictionary.Count == 0) return;
        var fillAction = new FillAreaAction(loadedGFX, FillDictionary);
        fillAction.Do();
        AddAction(fillAction);
        DrawGFX();
    }

    private bool IsFillablePixel(Point p, Dictionary<Point, int> alreadyFilled, int oldPalIndex, Point tile, bool neighbouring)
    {
        if (p.X < 0 || p.Y < 0 || p.X >= loadedGFX.width * 8 || p.Y >= loadedGFX.height * 8) return false;
        if (!IsInSelection(p)) return false;
        if (alreadyFilled.ContainsKey(p)) return false;

        int currentIndex = loadedGFX.GetPixel(p);
        if (currentIndex == -1) return false;
        if (neighbouring && currentIndex != oldPalIndex) return false;

        if (FillToolRestrictions.HasFlag(FillRestrictions.Grid) && ShowGrid && GridSize == 8)
            if (p.X / 8 != tile.X || p.Y / 8 != tile.Y) return false;
        return true;
    }

    private void RunFloodFill(Point startPixel, Dictionary<Point, int> alreadyFilled, int oldPalIndex, int newPalIndex, bool neighbouring = true)
    {
        Queue<Point> pixels = new Queue<Point>();
        pixels.Enqueue(startPixel);
        Point tile = new(startPixel.X / 8, startPixel.Y / 8);

        while (pixels.Count > 0)
        {
            Point p = pixels.Dequeue();

            if (!IsFillablePixel(p, alreadyFilled, oldPalIndex, tile, neighbouring)) continue;

            // This is all code for a stupid workaround with global fill
            int oldColor = loadedGFX.GetPixel(p);
            if (loadedGFX.GetPixel(p) == oldPalIndex) alreadyFilled[p] = newPalIndex;
            else alreadyFilled[p] = oldColor;

            pixels.Enqueue(new Point(p.X + 1, p.Y));
            pixels.Enqueue(new Point(p.X - 1, p.Y));
            pixels.Enqueue(new Point(p.X, p.Y + 1));
            pixels.Enqueue(new Point(p.X, p.Y - 1));
        }
    }

    private int[,] EjectPixels(Rectangle region)
    {
        DrawAreaAction clearAreaAction = new(loadedGFX, region, 0); // Fills the region with pal0 (placeholder for transparent color)
        clearAreaAction.Do();
        if (latestActionGroup is not null) latestActionGroup.AddAction(clearAreaAction);
        DrawGFX();
        return clearAreaAction.GetOldData(); // The fill replaces the data in the action with the old pixels
    }

    private DrawAreaAction PastePixels(Point point, int[,] pixels)
    {
        DrawAreaAction pasteAreaAction = new(loadedGFX, point, pixels);
        pasteAreaAction.Do();
        if (latestActionGroup is not null) latestActionGroup.AddAction(pasteAreaAction);
        CloseActionGroup();
        DrawGFX();
        return pasteAreaAction;
    }

    private void PasteSelectedPixels()
    {
        if (SelectedPixels is null) return;
        PastePixels(Selection.Location, (int[,])SelectedPixels.Clone());
        SelectedPixels = null;
        //DrawGFX();
    }

    private static Point TilePixelPosition(Point p) => new Point(p.X / 8 * 8, p.Y / 8 * 8);

    private static bool ShiftOnly(PixelPointerEventArgs e) => e.Modifiers == KeyModifiers.Shift;

    // Editing Events
    private void tileDisplay_gfx_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (loadedGFX is null) return;
        if (!e.IsLeft && !e.IsRight) return;

        bool shift = ShiftOnly(e);
        Point pixel = e.Pixel;
        bool left = e.IsLeft;

        // Eyedropper quick pick
        if (e.Modifiers == KeyModifiers.Alt)
        {
            PickColor(pixel, left, e.IsRight);
            return;
        }

        ActiveStrokeTool = SelectedTool;
        switch (SelectedTool)
        {
            case Tool.Pen:

                // Place Pixels
                latestActionGroup = new GenericEditorActionGroup();
                HandlePen(pixel, left, e.IsRight);
                break;

            case Tool.Select:

                SelectionPivot = shift ? TilePixelPosition(pixel) : pixel;

                // Check if pressing in already existing selection to start a move
                if (SelectionVisible && Selection.Rectangle.Contains(pixel))
                {
                    MovingSelection = true;
                    MovingPivot = Selection.Location;
                }
                // Clicking outside of existing selection or creating new one
                else
                {
                    // Placing moved selection if moved
                    if (SelectedPixels is not null) PasteSelectedPixels();

                    SelectionVisible = !SelectionVisible; // Deselct Selection or start new
                    Rectangle r = shift ? new(TilePixelPosition(pixel), new(8, 8)) : new(pixel, new(1, 1));
                    Selection.Rectangle = r;
                }
                break;

            case Tool.Fill:
                HandleFill(pixel, left);
                break;

            case Tool.Shape:

                SelectionPivot = pixel;
                // Primary color outlines, secondary color fills. Right click swaps them
                ShapeOutlineColor = left ? ColorLeft : ColorRight;
                ShapeFillColor = left ? ColorRight : ColorLeft;
                ShapeDrawable.Visible = true;
                UpdateShapePreview(pixel, pixel, false, false);
                break;
            case Tool.Eyedropper:

                PickColor(pixel, left, e.IsRight);
                break;
        }
    }

    private void tileDisplay_gfx_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        if (loadedGFX is null || tileDisplay_gfx.Image is null) return;
        Point pixel = e.Pixel;
        lastPointerPixel = pixel;

        // Only Update if moved to a new pixel
        Rectangle bounds = new(0, 0, tileDisplay_gfx.Image.Width, tileDisplay_gfx.Image.Height);
        if (pixel == LastPixel || !bounds.Contains(pixel)) return;
        LastPixel = pixel;

        // Update coords label
        string coordX = Hex.ToString(pixel.X);
        string coordY = Hex.ToString(pixel.Y);
        statusLabel_coor.Text = $"({coordX}, {coordY})";

        bool shift = ShiftOnly(e);

        bool left = e.Properties.IsLeftButtonPressed;
        bool right = e.Properties.IsRightButtonPressed;
        if (!left && !right) return;
        if (e.Modifiers == KeyModifiers.Alt) return;

        // Ignore movement that didn't start with a mouse down on the current tool
        if (ActiveStrokeTool != SelectedTool) return;

        switch (SelectedTool)
        {
            case Tool.Pen:
                HandlePen(pixel, left, right);
                break;

            case Tool.Select:
                if (SelectionPivot == null) break;

                // Moving Selection
                if (MovingSelection && MovingPivot is not null)
                {
                    Size movingDiff = new(pixel.X - SelectionPivot.Value.X, pixel.Y - SelectionPivot.Value.Y);
                    bool pastThreshold = (Math.Abs(movingDiff.Width) > MovingThreshold || Math.Abs(movingDiff.Height) > MovingThreshold);

                    if (!ReachedMovingThreshold && pastThreshold && SelectedPixels is null) // This should ideally only trigger once
                    {
                        ReachedMovingThreshold = true;
                        latestActionGroup = new("Move");
                        SelectedPixels = EjectPixels(Selection.Rectangle);
                    }
                    if (ReachedMovingThreshold || SelectedPixels is not null)
                    {
                        ReachedMovingThreshold = true;

                        // Align to grid if shifting
                        Point moved = MovingPivot.Value + movingDiff;
                        Point final = shift ? new(moved.X / 8 * 8, moved.Y / 8 * 8) : moved;

                        Selection.Rectangle = new(final, Selection.Rectangle.Size);
                        DrawGFX(); // Redrawing to show Preview
                    }
                }
                // Selecting
                else
                {
                    SelectionVisible = true;
                    Selection.Rectangle = GetRectangleFromPoints(SelectionPivot.Value, pixel, shift);
                }
                break;

            case Tool.Fill:
                break;

            case Tool.Shape:

                if (SelectionPivot == null) break;
                // Shift and Ctrl can be combined here, so check the flags instead of an exact match
                UpdateShapePreview(SelectionPivot.Value, pixel,
                    e.Shift, e.Ctrl);
                break;
        }
    }

    private void tileDisplay_gfx_TileMouseUp(object sender, PixelPointerEventArgs e)
    {
        if (loadedGFX is null) return;
        // Only finish an action if the mouse down started it with the current tool.
        // Otherwise (alt-click, tool switched mid-drag, stray mouse up) stale state could be committed.
        if (ActiveStrokeTool != SelectedTool)
        {
            FinishToolAction();
            return;
        }

        switch (SelectedTool)
        {
            case Tool.Pen:
                CloseActionGroup();
                break;
            case Tool.Select:
                // Check if we want to deselect if clicked in selection but not moved
                if (!MovingSelection || ReachedMovingThreshold) break;
                if (SelectedPixels is not null) PasteSelectedPixels();

                SelectionVisible = false;
                break;

            case Tool.Fill:
                break;
            case Tool.Shape:
                if (SelectionPivot is null || ShapePixels is null) break;

                // Commit exactly what the preview shows
                int[,] shapePixels = ShapePixels;
                Point shapeLocation = ShapeDrawable.Location;
                ShapePixels = null;

                bool anyPixel = false;
                foreach (int px in shapePixels) if (px >= 0) { anyPixel = true; break; }
                if (!anyPixel)
                {
                    DrawGFX();
                    break;
                }

                var shapeAction = new DrawAreaAction(loadedGFX, shapeLocation, shapePixels, SelectedShape.ToString());
                AddAction(shapeAction);
                shapeAction.Do();
                DrawGFX();
                break;
        }

        FinishToolAction();
    }
    #endregion

    #region Palette
    private bool LoadPalette(int diff)
    {
        try
        {
            int offset = Hex.ToInt(textBox_palOffset.Text);
            if (diff != 0)
            {
                offset += diff;
                init = true;
                textBox_palOffset.Text = Hex.ToString(offset);
                init = false;
            }

            loadedPalette = new Palette(ROM.Stream, offset, 1);
        }
        catch (Exception)
        {
            return false;
        }
        return true;
    }

    private void DrawPalette()
    {
        tileDisplay_palette.Image = loadedPalette.Draw(16, 0, 1, gridColorArgb: 0);
        ColorLeft = ColorLeft;
        ColorRight = ColorRight;
    }

    private void textBox_palOffset_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (init) return;
        if (LoadPalette(0))
        {
            DrawPalette();
            DrawGFX();
        }
    }

    private void TileDisplay_palette_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (loadedPalette is null) return;
        int palIndex = e.X / 17; // TileSize = 17
        if (e.X < 0 || palIndex > 15) return;
        if (e.IsLeft) ColorLeft = palIndex;
        else if (e.IsRight) ColorRight = palIndex;
    }

    private void button_increasePalette_Click(object sender, RoutedEventArgs e)
    {
        LoadPalette(32);
        DrawPalette();
        DrawGFX();
    }

    private void button_decreasePalette_Click(object sender, RoutedEventArgs e)
    {
        LoadPalette(-32);
        DrawPalette();
        DrawGFX();
    }


    private void button_editPal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            int offset = Hex.ToInt(textBox_palOffset.Text);

            FormPaletteNew.OpenPaletteEditor(offset, 1);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The offset entered was not valid.\n\n" + ex.GetType().ToString() + '\n'
                    + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
    #endregion

    #region Zoom
    const int maxZoom = 4;

    private void button_imageZoomIn_Click(object sender, RoutedEventArgs e) => updateZoom(tileDisplay_gfx.ZoomShift + 1);
    private void button_imageZoomOut_Click(object sender, RoutedEventArgs e) => updateZoom(tileDisplay_gfx.ZoomShift - 1);

    private void tileDisplay_gfx_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) updateZoom(tileDisplay_gfx.ZoomShift + 1);
            if (e.Delta.Y < 0) updateZoom(tileDisplay_gfx.ZoomShift - 1);
            e.Handled = true;
        }
    }

    private void updateZoom(int value)
    {
        tileDisplay_gfx.ZoomShift = Math.Clamp(value, 0, maxZoom);
        button_imageZoomIn.IsEnabled = tileDisplay_gfx.ZoomShift < maxZoom;
        button_imageZoomOut.IsEnabled = tileDisplay_gfx.ZoomShift > 0;
        label_imageZoom.Text = $"{1 << tileDisplay_gfx.ZoomShift}00%";

        // Grid logic
        HandleShowGrid();
    }
    #endregion

    #region Import/Export

    private void ImportPalette(PalFileType type)
    {
        string file = FileDialogs.OpenFile(this, "Import palette", FormPaletteNew.GetFileFilter(type));
        if (file != null)
        {
            loadedPalette.Import(file, type);
            loadedPalette.Write(ROM.Stream);
            DrawPalette();
        }
    }

    private void ExportPalette(PalFileType type)
    {
        string file = FileDialogs.SaveFile(this, "Export palette", FormPaletteNew.GetFileFilter(type));
        if (file != null)
        {
            loadedPalette.Export(file, type);
        }
    }

    private void button_importGraphicsRaw_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.OpenFile(this, "Import graphics", "GFX files (*.gfx)|*.gfx|All files (*.*)|*.*");
        if (file != null)
        {
            byte[] data = File.ReadAllBytes(file);

            loadedGFX = new GFX(loadedGFX, data);
            Save();
        }
    }

    private void button_importGraphicsImage_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.OpenFile(this, "Import graphics", "Bitmaps (*.png, *.bmp, *.gif, *.jpeg, *.jpg, *.tif, *.tiff)|*.png;*.bmp;*.gif;*.jpeg;*.jpg;*.tif;*.tiff");
        if (file != null)
        {
            Bitmap inputImg = mage.Draw.BitmapFromFile(file);

            try
            {
                PortImage pi = new PortImage(inputImg);
                pi.GetGfx(loadedPalette, false);
                loadedGFX = new GFX(loadedGFX, pi.gfxData);
                Save();
            }
            catch (FormatException ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void button_importPaletteRaw_Click(object sender, RoutedEventArgs e) => ImportPalette(PalFileType.Raw);

    private void button_importPaletteTLP_Click(object sender, RoutedEventArgs e) => ImportPalette(PalFileType.TLP);

    private void button_importPaletteYYCHR_Click(object sender, RoutedEventArgs e) => ImportPalette(PalFileType.YYCHR);

    private void button_exportGraphicsRaw_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export graphics", "GFX files (*.gfx)|*.gfx|All files (*.*)|*.*");
        if (file != null)
        {
            File.WriteAllBytes(file, loadedGFX.data);
        }
    }

    private void button_exportGraphicsImage_Click(object sender, RoutedEventArgs e)
    {
        string file = FileDialogs.SaveFile(this, "Export graphics", "PNG files (*.png)|*.png");
        if (file != null)
        {
            PixelFormat format = PixelFormat.Undefined;
            if (menuItem_4bitIndexed.IsChecked) { format = PixelFormat.Format4bppIndexed; }
            else if (menuItem_24bitRGB.IsChecked) { format = PixelFormat.Format24bppRgb; }
            else if (menuItem_32bitARGB.IsChecked) { format = PixelFormat.Format32bppArgb; }

            Bitmap output = PortImage.Export(tileDisplay_gfx.Image, format);
            output.Save(file);
        }
    }

    private void menuItem_pixelFormat_Click(object sender, RoutedEventArgs e)
    {
        menuItem_4bitIndexed.IsChecked = false;
        menuItem_24bitRGB.IsChecked = false;
        menuItem_32bitARGB.IsChecked = false;

        MenuItem item = sender as MenuItem;
        item.IsChecked = true;
    }

    private void menuItem_palExport_raw_Click(object sender, RoutedEventArgs e) => ExportPalette(PalFileType.Raw);

    private void menuItem_palExport_tlp_Click(object sender, RoutedEventArgs e) => ExportPalette(PalFileType.TLP);

    private void menuItem_palExport_yychr_Click(object sender, RoutedEventArgs e) => ExportPalette(PalFileType.YYCHR);
    #endregion

    #region Copy/Paste

    public class FlatIntArray
    {
        public FlatIntArray() { }
        public FlatIntArray(int[,] input)
        {
            Rows = input.GetLength(0);
            Cols = input.GetLength(1);
            Values = new int[Rows * Cols];

            int index = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    Values[index++] = input[r, c];
        }

        public int Rows { get; set; }
        public int Cols { get; set; }
        public int[] Values { get; set; }

        public int[,] Unpack()
        {
            int[,] result = new int[Rows, Cols];
            int index = 0;

            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    result[r, c] = Values[index++];

            return result;
        }

        public static explicit operator FlatIntArray(int[,] input) => new FlatIntArray(input);
        public static implicit operator int[,](FlatIntArray input) => input.Unpack();
    }

    private int[,] CopyPixels()
    {
        int[,] pixels = new int[Selection.Width, Selection.Height];
        for (int x = 0; x < Selection.Width; x++)
            for (int y = 0; y < Selection.Height; y++)
            {
                pixels[x, y] = loadedGFX.GetPixel(Selection.Location.X + x, Selection.Location.Y + y);
            }
        return pixels;
    }

    private void CopyArrayToClipboard(int[,] pixels)
    {
        try { EditorClipboard.SetJson(ClipboardFormat, (FlatIntArray)pixels); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is IOException)
        {
            MessageBox.Show("Clipboard is busy. Please try copying again.");
        }
    }

    private int[,] PixelsFromClipboard()
    {
        try
        {
            FlatIntArray pastedArray = EditorClipboard.TryGetJson<FlatIntArray>(ClipboardFormat);
            if (pastedArray is not null && pastedArray.Values is not null && pastedArray.Values.Length == pastedArray.Rows * pastedArray.Cols) return pastedArray;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is IOException)
        {
            MessageBox.Show("Clipboard is busy. Please try pasting again.");
        }

        return null;
    }

    private Point FindIdealPasteLocation(bool pressedButton, int width, int height)
    {
        if (!pressedButton && lastPointerPixel is Point mouse) return new Point(mouse.X - width / 2, mouse.Y - height / 2);

        int zoom = tileDisplay_gfx.Zoom;
        int xOffset = (int)Math.Abs(panel_imageDisplay.Offset.X) / zoom;
        int yOffset = (int)Math.Abs(panel_imageDisplay.Offset.Y) / zoom;

        return new Point(3 + xOffset, 3 + yOffset);
    }

    private void Copy()
    {
        if (!SelectionVisible) return;
        if (SelectedPixels is not null) PasteSelectedPixels();
        int[,] copiedPixels = CopyPixels();
        CopyArrayToClipboard(copiedPixels);
    }

    private void Paste(bool throughShortcut = false)
    {
        int[,] pastePixels = PixelsFromClipboard();
        if (pastePixels is null) return;

        if (SelectedPixels is not null) PasteSelectedPixels();

        Point pastePoint = FindIdealPasteLocation(!throughShortcut, pastePixels.GetLength(0), pastePixels.GetLength(1));

        SelectedTool = Tool.Select;
        SyncToolButtons();
        SelectionVisible = true;
        Selection.Rectangle = new Rectangle(pastePoint.X, pastePoint.Y, pastePixels.GetLength(0), pastePixels.GetLength(1));
        SelectedPixels = pastePixels;
        latestActionGroup = new("Paste");

        DrawGFX();
    }

    private void Cut()
    {
        if (!SelectionVisible) return;
        if (SelectedPixels is not null) PasteSelectedPixels();
        CloseActionGroup();
        latestActionGroup = new("Cut");
        int[,] cutPixels = EjectPixels(Selection.Rectangle);
        CloseActionGroup();
        CopyArrayToClipboard(cutPixels);
    }

    private void Delete()
    {
        if (!SelectionVisible) return;
        if (SelectedPixels is not null)
        {
            DiscardSelection();
            return;
        }
        CloseActionGroup();
        latestActionGroup = new("Delete");
        EjectPixels(Selection.Rectangle);
        CloseActionGroup();
    }

    private void button_copy_Click(object sender, RoutedEventArgs e) => Copy();

    private void button_paste_Click(object sender, RoutedEventArgs e) => Paste();

    private void button_cut_Click(object sender, RoutedEventArgs e) => Cut();
    #endregion

    #region Flipping
    private void FlipH()
    {
        if (!SelectionVisible) return;
        if (SelectedPixels is not null) PasteSelectedPixels();
        FlipGraphicsAction a = new(loadedGFX, Selection.Rectangle, isVertical: false);
        a.Do();
        AddAction(a);
    }

    private void FlipV()
    {
        if (!SelectionVisible) return;
        if (SelectedPixels is not null) PasteSelectedPixels();
        FlipGraphicsAction a = new(loadedGFX, Selection.Rectangle, isVertical: true);
        a.Do();
        AddAction(a);
    }

    private void button_flipH_Click(object sender, RoutedEventArgs e) => FlipH();

    private void button_flipV_Click(object sender, RoutedEventArgs e) => FlipV();
    #endregion

    #region Rotating
    private void Rotate(bool clockwise)
    {
        if (!SelectionVisible) return;

        // Rotating can change the footprint of the selection, so the pixels are lifted the same way as when moving
        if (SelectedPixels is null)
        {
            CloseActionGroup();
            latestActionGroup = new("Rotate " + (clockwise ? "Clockwise" : "Counter Clockwise"));
            SelectedPixels = EjectPixels(Selection.Rectangle);
        }

        SelectedPixels = RotatePixels(SelectedPixels, clockwise);
        Selection.Rectangle = GetRotatedRectangle(Selection.Rectangle);
        DrawGFX(); // Redrawing to show Preview
    }

    private int[,] RotatePixels(int[,] pixels, bool clockwise)
    {
        int width = pixels.GetLength(0);
        int height = pixels.GetLength(1);

        int[,] rotated = new int[height, width];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                if (clockwise) rotated[height - y - 1, x] = pixels[x, y];
                else rotated[y, width - x - 1] = pixels[x, y];
            }

        return rotated;
    }

    private Rectangle GetRotatedRectangle(Rectangle region)
    {
        // Rotate around the center of the selection
        int x = region.X + (region.Width - region.Height) / 2;
        int y = region.Y + (region.Height - region.Width) / 2;

        return new Rectangle(x, y, region.Height, region.Width);
    }

    private void button_rotateCW_Click(object sender, RoutedEventArgs e) => Rotate(clockwise: true);

    private void button_rotateCCW_Click(object sender, RoutedEventArgs e) => Rotate(clockwise: false);
    #endregion
}
