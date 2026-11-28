using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using mage.Actions;
using mage.Actions.PaletteEditor;
using mage.Controls;
using mage.Dialogs;
using mage.Drawing;
using mage.Platform;
using mage.Theming;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using Bitmap = mage.Drawing.Bitmap;
using Graphics = mage.Drawing.Graphics;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;
using Color = System.Drawing.Color;

namespace mage.Editors.NewEditors;

/// <summary>Palette editor (port of <c>mage/Editors/NewEditors/FormPaletteNew.cs</c>).</summary>
public partial class FormPaletteNew : Window
{
    public static void OpenPaletteEditor(bool tileset, byte value)
    {
        new FormPaletteNew(tileset, value).Show();
    }
    public static void OpenPaletteEditor(int offset, int rows)
    {
        new FormPaletteNew(offset, rows).Show();
    }

    private enum Tool
    {
        Select,
        Pen,
        Eyedropper
    }

    #region Fields
    // State
    private bool init = false;
    private bool ignoreColorSwatchUpdate = false;
    private Palette palette;
    private Status status;
    private GenericUndoRedo UndoRedo = new();
    private GenericEditorActionGroup latestActionGroup = null;
    private Point? SelectionPivot = null;
    private Point? MovingPivot = null;
    private bool ReachedMovingThreshold = false;
    private int MovingThreshold
    {
        get
        {
            int zoom = tileDisplay_pal.ZoomShift;
            if (zoom == 4) return 2;
            if (zoom == 3) return 4;
            if (zoom == 2) return 5;
            if (zoom == 1) return 6;
            return 7;
        }
    }

    private const int CellSize = 16;
    private const string ClipboardFormat = "MagePaletteEditor_Colors";

    // Colors
    private ushort colorPrimary = 0;
    private ushort colorSecondary = ushort.MaxValue;

    // Selection / cursor "drawables" (displayed by the PixelCanvas: marching ants + red outline)
    private Rectangle selectionRectangle = Rectangle.Empty;
    private bool selectionVisible = false;
    private bool SelectionVisible
    {
        get => selectionVisible;
        set
        {
            if (selectionVisible == value) return;
            selectionVisible = value;
            UpdateSelectionDisplay();

            button_copy.IsEnabled = value;
            button_transform.IsEnabled = value;
            button_cut.IsEnabled = value;
        }
    }
    private Rectangle SelectionRectangle
    {
        get => selectionRectangle;
        set
        {
            selectionRectangle = value;
            UpdateSelectionDisplay();
        }
    }
    private Point SelectionLocation => selectionRectangle.Location;
    private void UpdateSelectionDisplay() => tileDisplay_pal.SelectionRect = selectionVisible ? selectionRectangle : Rectangle.Empty;
    private Rectangle SelectionCells => new(selectionRectangle.X / CellSize, selectionRectangle.Y / CellSize, selectionRectangle.Width / CellSize, selectionRectangle.Height / CellSize);

    private bool cursorVisible = false;
    private Rectangle cursorRectangle = Rectangle.Empty;
    private bool CursorVisible
    {
        get => cursorVisible;
        set { cursorVisible = value; UpdateCursorDisplay(); }
    }
    private Rectangle CursorRectangle
    {
        get => cursorRectangle;
        set { cursorRectangle = value; UpdateCursorDisplay(); }
    }
    private void UpdateCursorDisplay() => tileDisplay_pal.CursorRect = cursorVisible ? cursorRectangle : Rectangle.Empty;

    // Selection
    private ushort[,] selectedColors = null;
    private bool movingSelection = false;

    // Transformation Preview
    private ushort[,] transformationPreview = null;
    private bool displayPreview = false;

    // Last pointer position over the palette (image pixels), used to place pasted colours like the original used Cursor.Position
    private Point? lastPointerPixel = null;

    // Tools
    private Tool selectedTool = Tool.Pen;
    private Tool SelectedTool
    {
        get => selectedTool;
        set
        {
            if (selectedTool == value) return;
            selectedTool = value;

            CursorVisible = false;
            UntoggleAllTools();
            switch (value)
            {
                case Tool.Select:
                    button_toolSelect.IsChecked = true;
                    break;
                case Tool.Pen:
                    CursorVisible = true;
                    button_toolPen.IsChecked = true;
                    break;
                case Tool.Eyedropper:
                    CursorVisible = true;
                    button_eyeDropper.IsChecked = true;
                    break;
            }

            // Paste selection if still there
            if (selectedColors is not null) PasteSelectedColors();

            FinishToolAction();
        }
    }
    #endregion

    #region Constructor
    private FormPaletteNew()
    {
        InitializeComponent();

        image_transform.Source = PaletteEditorIcons.Transform;
        image_grid.Source = PaletteEditorIcons.Grid;

        textBox_hex_color.TextChanged += TextBox_hex_color_TextChanged;

        // KeyPreview = true
        AddHandler(KeyDownEvent, FormPaletteNew_KeyDown, RoutingStrategies.Tunnel);
        Closing += FormPaletteNew_FormClosing;

        button_copy.IsEnabled = false;
        button_copy.Click += (_, _) => Copy();
        button_paste.Click += (_, _) => Paste();

        status = StatusAdapter.Create(statusLabel_changes, button_apply);

        updateZoom(1);
        tileDisplay_pal.ShowGrid = true;
        tileDisplay_pal.GridSize = CellSize;
        tileDisplay_pal.CursorColor = Avalonia.Media.Colors.Red;
        CursorVisible = true; // Tool.Pen is the initial tool
    }

    public FormPaletteNew(bool tileset, byte value) : this()
    {
        if (tileset) LoadPaletteFromTileset(value);
        else LoadPaletteFromSprite(value);
    }

    public FormPaletteNew(int offset, int rows) : this()
    {
        textBox_offset.Text = Hex.ToString(offset);
        numericUpDown_rows.Value = rows;

        LoadPalette();
    }
    #endregion

    #region Generic Helpers
    private void LoadPalette()
    {
        if (!CheckUnsaved()) return;

        try
        {
            int offset = Hex.ToInt(textBox_offset.Text);
            int rows = (int)numericUpDown_rows.Value;

            palette = new Palette(ROM.Stream, offset, rows);
            DrawPalette();
            status.LoadNew();
            UndoRedo = new();
            setUndoRedoButtons();
        }
        catch (Exception ex)
        {
            MessageBox.Show("The offset entered was not valid.\n\n" + ex.GetType().ToString() + '\n'
                    + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadPaletteFromTileset(byte tileset)
    {
        int headerOffset = Version.TilesetOffset + tileset * 0x14;
        int BGpaletteOffset = ROM.Stream.ReadPtr(headerOffset + 0x4);

        textBox_offset.Text = Hex.ToString(BGpaletteOffset);
        numericUpDown_rows.Value = 14;
        LoadPalette();
    }

    private void LoadPaletteFromSprite(byte sprite)
    {
        if (sprite < 0x10) { return; }

        // TODO: reuse code
        int addVal = (sprite - 0x10) * 4;

        // get gfx rows
        int numGfxRows;
        if (Version.IsMF)
        {
            int offset = Version.SpriteGfxRowsOffset + addVal;
            numGfxRows = ROM.Stream.Read16(offset) / 0x800;
        }
        else
        {
            int offset = Version.SpriteGfxOffset + addVal;
            int gfxOffset = ROM.Stream.ReadPtr(offset);
            numGfxRows = Math.Max(ROM.Stream.Read16(gfxOffset + 1) / 0x800, 1);
        }

        // get palette
        int palPtr = Version.SpritePaletteOffset + addVal;
        int palOffset = ROM.Stream.ReadPtr(palPtr);
        // code to move ends here

        textBox_offset.Text = Hex.ToString(palOffset);
        numericUpDown_rows.Value = numGfxRows;
        LoadPalette();
    }

    private void Save()
    {
        palette.Write(ROM.Stream);
        status.Save();
        FormMain.UpdateEditors();
    }

    /// <summary>
    /// Prompts the user if they want to save the current changes or cancel.
    /// </summary>
    /// <returns>False if cancelled. True for other options. Saves if yes is clicked</returns>
    private bool CheckUnsaved()
    {
        if (!status.UnsavedChanges) return true;
        DialogResult result = MessageBox.Show("Do you want to save changes to Palette?",
            "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    private Rectangle GetRectangleFromPoints(Point p1, Point p2)
    {
        int left = Math.Min(p1.X, p2.X);
        int top = Math.Min(p1.Y, p2.Y);
        int right = Math.Max(p1.X, p2.X) + 1;
        int bottom = Math.Max(p1.Y, p2.Y) + 1;

        const int grid = 16;
        left = MathFunctions.FloorTo(left, grid);
        top = MathFunctions.FloorTo(top, grid);
        right = MathFunctions.CeilTo(right, grid);
        bottom = MathFunctions.CeilTo(bottom, grid);

        return new Rectangle(left, top, right - left, bottom - top);
    }

    private Color Rgb5ToColor(int r, int g, int b) => PaletteColor.Rgb5ToColor(r, g, b);
    private void ColorToRgb5(Color c, out int r, out int g, out int b) => PaletteColor.ColorToRgb5(c, out r, out g, out b);
    private ushort Rgb5ToArgb(int r, int g, int b, bool transparent = false) => PaletteColor.Rgb5ToArgb(r, g, b, transparent);
    #endregion

    #region Generic Events
    private void button_load_Click(object sender, RoutedEventArgs e) => LoadPalette();

    private void button_minus_Click(object sender, RoutedEventArgs e)
    {
        textBox_offset.Text = Hex.ToString(Hex.ToInt(textBox_offset.Text) - 0x20);
        LoadPalette();
    }

    private void button_plus_Click(object sender, RoutedEventArgs e)
    {
        textBox_offset.Text = Hex.ToString(Hex.ToInt(textBox_offset.Text) + 0x20);
        LoadPalette();
    }

    private void button_apply_Click(object sender, RoutedEventArgs e) => Save();

    private void button_grid_CheckStateChanged(object sender, RoutedEventArgs e)
    {
        if (tileDisplay_pal == null) return;
        tileDisplay_pal.ShowGrid = button_grid.IsChecked == true;
    }

    private void FormPaletteNew_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (CheckUnsaved()) return;
        e.Cancel = true;
    }

    private bool IsTextInput() => TopLevelFocus() is TextBox;
    private object TopLevelFocus() => FocusManager?.GetFocusedElement();

    private void FormPaletteNew_KeyDown(object sender, KeyEventArgs e)
    {
        // PORT-NOTE: in WinForms the form (KeyPreview) also reacted to letters typed into the offset / hex text boxes; here the shortcuts only apply outside text inputs
        if (IsTextInput()) return;

        KeyModifiers mods = e.KeyModifiers;
        bool ctrl = mods == HotKeys.Primary;
        switch (e.Key)
        {
            case Key.B:
                button_toolPen_Click(this, e);
                break;

            case Key.M:
                button_toolSelect_Click(this, e);
                break;

            case Key.T:
                if (!ctrl) break;
                button_gradient_Click(this, e);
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
    #endregion

    #region Tool Events
    private void UntoggleAllTools()
    {
        button_toolSelect.IsChecked = false;
        button_toolPen.IsChecked = false;
        button_eyeDropper.IsChecked = false;
    }

    /// <summary>Toggle buttons flip their state on click: put the check marks back in line with the selected tool.</summary>
    private void SyncToolButtons()
    {
        button_toolSelect.IsChecked = SelectedTool == Tool.Select;
        button_toolPen.IsChecked = SelectedTool == Tool.Pen;
        button_eyeDropper.IsChecked = SelectedTool == Tool.Eyedropper;
    }

    private void button_toolSelect_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Select; SyncToolButtons(); }
    private void button_toolPen_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Pen; SyncToolButtons(); }
    private void button_eyeDropper_Click(object sender, RoutedEventArgs e) { SelectedTool = Tool.Eyedropper; SyncToolButtons(); }
    #endregion

    #region Color Controls
    private void SetSelectedColors()
    {
        int r, g, b;
        ColorToRgb5(colorSwatch.PrimaryColor, out r, out g, out b);
        colorPrimary = Rgb5ToArgb(r, g, b);
        ColorToRgb5(colorSwatch.SecondaryColor, out r, out g, out b);
        colorSecondary = Rgb5ToArgb(r, g, b);
    }

    private void UpdateSelectedColor(int r, int g, int b, bool preventColorPickerUpdate = false, bool preventTextBoxUpdate = false)
    {
        init = true;

        Color current = Rgb5ToColor(r, g, b);

        colorBar_red.SetColor(r, g, b);
        colorBar_green.SetColor(r, g, b);
        colorBar_blue.SetColor(r, g, b);

        numericUpDown_red.Value = r;
        numericUpDown_green.Value = g;
        numericUpDown_blue.Value = b;

        if (!preventTextBoxUpdate) textBox_hex_color.Text = ColorOperations.ToHexString(current);
        if (!preventColorPickerUpdate) colorPicker.SetRgb5(r, g, b);

        ignoreColorSwatchUpdate = true;
        colorSwatch.PrimaryColor = current;
        ignoreColorSwatchUpdate = false;

        // PORT-NOTE: the original never updated these two labels
        label_15bitVal.Text = "0x" + Rgb5ToArgb(r, g, b).ToString("X4");
        label_24bitVal.Text = $"{current.R}, {current.G}, {current.B}";

        // Update actual color selection
        SetSelectedColors();

        init = false;
    }

    private void colorBars_ValueChanged(object sender, EventArgs e)
    {
        if (init) return;
        var bar = sender as ColorBar;
        if (bar is null) return;

        UpdateSelectedColor(bar.Red, bar.Green, bar.Blue);
    }

    private void colorPicker_ColorChanged(object sender, EventArgs e)
    {
        if (init) return;
        int red, green, blue;
        colorPicker.GetRgb5(out red, out green, out blue);
        UpdateSelectedColor(red, green, blue, true);
    }

    private void numericUpDown_rgb_ValueChanged(object sender, NumericUpDownValueChangedEventArgs e)
    {
        if (init) return;
        int r = (int)numericUpDown_red.Value;
        int g = (int)numericUpDown_green.Value;
        int b = (int)numericUpDown_blue.Value;
        UpdateSelectedColor(r, g, b);
    }

    private void TextBox_hex_color_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (init) return;

        //Do a Regex check if value is actually a hex number
        string text = textBox_hex_color.Text ?? "";
        text = Regex.Match(text, @"[0-9a-fA-F]+").Value;
        if (text.Length != 6) return; //if 6 numbers are not given
        Color c = Color.FromArgb(Convert.ToInt32(text.Substring(0, 2), 16), Convert.ToInt32(text.Substring(2, 2), 16), Convert.ToInt32(text.Substring(4, 2), 16)); // ColorTranslator.FromHtml("#" + text)

        int r, g, b;
        ColorToRgb5(c, out r, out g, out b);

        UpdateSelectedColor(r, g, b, false, true);
    }

    private void colorSwatch_ColorsChanged(object sender, EventArgs e)
    {
        if (ignoreColorSwatchUpdate) return;
        int r, g, b;
        ColorToRgb5(colorSwatch.PrimaryColor, out r, out g, out b);
        UpdateSelectedColor(r, g, b);
    }
    #endregion

    #region Palette Display
    private void DrawPalette()
    {
        Bitmap bmp = palette.Draw(16, 0, palette.Rows, noGrid: true);
        if (selectedColors is not null) DrawColorsOntoBitmap(bmp, SelectionLocation, selectedColors);
        if (displayPreview && transformationPreview is not null) DrawColorsOntoBitmap(bmp, SelectionLocation, transformationPreview);

        tileDisplay_pal.Image = bmp;
    }

    private static Color ArgbToColor(ushort val) => PaletteColor.ArgbToColor(val);

    private static void DrawColorsOntoBitmap(Bitmap dest, Point pos, ushort[,] colors)
    {
        int width = colors.GetLength(0);
        int height = colors.GetLength(1);

        using Graphics g = Graphics.FromImage(dest);
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                using (SolidBrush sb = new(ArgbToColor(colors[x, y])))
                    g.FillRectangle(sb, new Rectangle(pos.X + x * CellSize, pos.Y + y * CellSize, CellSize, CellSize));
    }

    private bool IsInSelection(Point p)
    {
        // Return true if no selection, since everything is "in" the selection
        if (!SelectionVisible) return true;
        return selectionRectangle.Contains(p);
    }

    private void PenDraw(ushort color, Point location)
    {
        if (!IsInSelection(new Point(location.X * CellSize, location.Y * CellSize))) return;

        EditPalettePixelAction a = new(palette, location, color);
        a.Do();
        if (latestActionGroup is not null) latestActionGroup.AddAction(a);
        else AddAction(a);
        DrawPalette();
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
        movingSelection = false;
        ReachedMovingThreshold = false;
    }

    private void PickColor(Point location, bool rightClick)
    {
        Color pick = palette.GetOpaqueColor(location.Y, location.X);
        int r, g, b;
        ColorToRgb5(pick, out r, out g, out b);
        if (!rightClick) UpdateSelectedColor(r, g, b);
        else
        {
            colorSwatch.SecondaryColor = pick;
            SetSelectedColors();
        }
    }

    private bool InPalette(PixelPointerEventArgs e)
    {
        Bitmap img = tileDisplay_pal.Image;
        return palette != null && img != null && e.X >= 0 && e.Y >= 0 && e.X < img.Width && e.Y < img.Height;
    }

    private static Point CellOf(PixelPointerEventArgs e) => new(e.X / CellSize, e.Y / CellSize);
    private static Point CellOrigin(PixelPointerEventArgs e) => new(e.X / CellSize * CellSize, e.Y / CellSize * CellSize);

    private void tileDisplay_pal_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (!InPalette(e)) return;

        bool left = e.IsLeft;
        bool right = e.IsRight;
        bool alt = e.Modifiers == KeyModifiers.Alt;

        if (!left && !right) return;

        Point cell = CellOf(e);
        switch (SelectedTool)
        {
            case Tool.Pen:
                if (alt)
                {
                    PickColor(cell, right);
                    break;
                }

                CloseActionGroup();
                latestActionGroup = new();
                ushort color = left ? colorPrimary : colorSecondary;
                PenDraw(color, cell);
                AddRecentColor(color);
                break;

            case Tool.Select:
                SelectionPivot = CellOrigin(e);

                // Check if pressing in already existing selection to start a move
                if (SelectionVisible && selectionRectangle.Contains(e.Pixel))
                {
                    movingSelection = true;
                    MovingPivot = SelectionLocation;
                }
                // Clicking outside of existing selection or creating new one
                else
                {
                    // Placing moved selection if moved
                    if (selectedColors is not null) PasteSelectedColors();

                    SelectionVisible = !SelectionVisible; // Deselect selection or start new
                    Point cellOrigin = new(MathFunctions.FloorTo(e.X, CellSize), MathFunctions.FloorTo(e.Y, CellSize));
                    SelectionRectangle = new Rectangle(cellOrigin, new Size(CellSize, CellSize));
                }
                break;

            case Tool.Eyedropper:
                PickColor(cell, right);
                break;
        }
    }

    private static bool LeftDown(PixelPointerEventArgs e) => e.Properties.IsLeftButtonPressed;
    private static bool RightDown(PixelPointerEventArgs e) => e.Properties.IsRightButtonPressed;

    private void tileDisplay_pal_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        lastPointerPixel = new Point(e.X, e.Y);
        if (!InPalette(e)) return;
        Point cell = CellOf(e);
        // PORT-NOTE: the original compared the tile index with the pixel position of the cursor rectangle (so it hardly ever skipped); comparing cell with cell here
        if (cell.X * CellSize == CursorRectangle.X && cell.Y * CellSize == CursorRectangle.Y) return;
        Point cellOrigin = CellOrigin(e);
        CursorRectangle = new Rectangle(cellOrigin.X, cellOrigin.Y, 16, 16);

        bool left = LeftDown(e);
        bool right = RightDown(e);

        if (!left && !right) return;

        switch (SelectedTool)
        {
            case Tool.Pen:
                CursorVisible = true;
                ushort color = left ? colorPrimary : colorSecondary;
                if (latestActionGroup is null) latestActionGroup = new();
                PenDraw(color, cell);
                break;

            case Tool.Select:
                if (SelectionPivot == null) break;

                // Moving Selection
                if (movingSelection && MovingPivot is not null)
                {
                    Size movingDiff = new(e.X - SelectionPivot.Value.X, e.Y - SelectionPivot.Value.Y);
                    bool pastThreshold = Math.Abs(movingDiff.Width) > MovingThreshold || Math.Abs(movingDiff.Height) > MovingThreshold;

                    if (!ReachedMovingThreshold && pastThreshold && selectedColors is null) // This should ideally only trigger once
                    {
                        ReachedMovingThreshold = true;
                        latestActionGroup = new("Move");
                        selectedColors = EjectColors(selectionRectangle);
                    }
                    if (ReachedMovingThreshold || selectedColors is not null)
                    {
                        ReachedMovingThreshold = true;

                        // Colors are edited in whole cells, so movement always snaps to the color grid
                        Point moved = MovingPivot.Value + movingDiff;
                        Point final = new(MathFunctions.FloorTo(moved.X, CellSize), MathFunctions.FloorTo(moved.Y, CellSize));

                        SelectionRectangle = new Rectangle(final, selectionRectangle.Size);
                        DrawPalette(); // Redrawing to show Preview
                    }
                }
                // Selecting
                else
                {
                    SelectionVisible = true;
                    SelectionRectangle = GetRectangleFromPoints(SelectionPivot.Value, new Point(e.X, e.Y));
                }
                break;
        }
    }

    private void tileDisplay_pal_TileMouseUp(object sender, PixelPointerEventArgs e)
    {
        switch (SelectedTool)
        {
            case Tool.Pen:
                CloseActionGroup();
                break;

            case Tool.Select:
                // Check if we want to deselect if clicked in selection but not moved
                if (!movingSelection || ReachedMovingThreshold) break;
                if (selectedColors is not null) PasteSelectedColors();

                SelectionVisible = false;
                break;
        }

        FinishToolAction();
    }
    #endregion

    #region Recent Colors
    private void AddRecentColor(ushort color)
    {
        Color c = PaletteColor.ArgbToColor(color);
        recentColors.AddColor(c);
    }

    private void recentColors_ColorClicked(object sender, RecentColorClickedEventArgs e)
    {
        if (e.IsLeftClick) colorSwatch.PrimaryColor = e.Color;
        else if (e.IsRightClick) colorSwatch.SecondaryColor = e.Color;
        recentColors.AddColor(e.Color);
    }
    #endregion

    #region Copy/Paste
    public class FlatUshortArray
    {
        public FlatUshortArray() { }
        public FlatUshortArray(ushort[,] input)
        {
            Rows = input.GetLength(0);
            Cols = input.GetLength(1);
            Values = new ushort[Rows * Cols];

            int index = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    Values[index++] = input[r, c];
        }

        public int Rows { get; set; }
        public int Cols { get; set; }
        public ushort[] Values { get; set; }

        public ushort[,] Unpack()
        {
            ushort[,] result = new ushort[Rows, Cols];
            int index = 0;

            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    result[r, c] = Values[index++];

            return result;
        }

        public static explicit operator FlatUshortArray(ushort[,] input) => new FlatUshortArray(input);
        public static implicit operator ushort[,](FlatUshortArray input) => input.Unpack();
    }

    private ushort[,] CopyColors(Rectangle cells)
    {
        ushort[,] colors = new ushort[cells.Width, cells.Height];
        for (int x = 0; x < cells.Width; x++)
            for (int y = 0; y < cells.Height; y++)
                colors[x, y] = palette.GetARGB(cells.Y + y, cells.X + x);
        return colors;
    }

    private ushort[,] EjectColors(Rectangle region, string actionText = "Cut")
    {
        Rectangle cells = new(region.X / CellSize, region.Y / CellSize, region.Width / CellSize, region.Height / CellSize);
        EditPaletteAreaAction clearAction = new(palette, cells, Rgb5ToArgb(0, 0, 0), actionText); // Fills the region with black (placeholder for moved-out colors)
        clearAction.Do();
        if (latestActionGroup is not null) latestActionGroup.AddAction(clearAction);
        else AddAction(clearAction);
        DrawPalette();
        return clearAction.GetOldColors(); // The fill replaces the data in the action with the old colors
    }

    private EditPaletteAreaAction PasteColors(Point cellLocation, ushort[,] colors)
    {
        EditPaletteAreaAction pasteAction = new(palette, cellLocation, colors, "Paste");
        pasteAction.Do();
        if (latestActionGroup is not null) latestActionGroup.AddAction(pasteAction);
        CloseActionGroup();
        DrawPalette();
        return pasteAction;
    }

    private void PasteSelectedColors()
    {
        if (selectedColors is null) return;
        PasteColors(new Point(selectionRectangle.X / CellSize, selectionRectangle.Y / CellSize), (ushort[,])selectedColors.Clone());
        selectedColors = null;
    }

    private void CopyArrayToClipboard(ushort[,] colors)
    {
        try { EditorClipboard.SetJson(ClipboardFormat, (FlatUshortArray)colors); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is System.IO.IOException)
        {
            MessageBox.Show("Clipboard is busy. Please try copying again.");
        }
    }

    private ushort[,] ColorsFromClipboard()
    {
        try
        {
            FlatUshortArray pastedArray = EditorClipboard.TryGetJson<FlatUshortArray>(ClipboardFormat);
            if (pastedArray is not null && pastedArray.Values is not null && pastedArray.Values.Length == pastedArray.Rows * pastedArray.Cols) return pastedArray;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is System.IO.IOException)
        {
            MessageBox.Show("Clipboard is busy. Please try pasting again.");
        }

        return null;
    }

    private Point FindIdealPasteLocation(bool pressedButton, int width, int height)
    {
        int zoom = tileDisplay_pal.Zoom;

        if (!pressedButton && lastPointerPixel is Point mouse)
        {
            int x = mouse.X - width / 2;
            int y = mouse.Y - height / 2;
            return new Point(MathFunctions.FloorTo(x, CellSize), MathFunctions.FloorTo(y, CellSize));
        }

        int xOffset = (int)Math.Abs(panel_palView.Offset.X) / zoom;
        int yOffset = (int)Math.Abs(panel_palView.Offset.Y) / zoom;

        return new Point(MathFunctions.FloorTo(xOffset, CellSize), MathFunctions.FloorTo(yOffset, CellSize));
    }

    private void Copy()
    {
        if (!SelectionVisible) return;
        if (selectedColors is not null) PasteSelectedColors();
        ushort[,] copiedColors = CopyColors(SelectionCells);
        CopyArrayToClipboard(copiedColors);
    }

    private void Paste(bool throughShortcut = false)
    {
        ushort[,] pasteColors = ColorsFromClipboard();
        if (pasteColors is null) return;

        if (selectedColors is not null) PasteSelectedColors();

        int width = pasteColors.GetLength(0) * CellSize;
        int height = pasteColors.GetLength(1) * CellSize;
        Point pastePoint = FindIdealPasteLocation(!throughShortcut, width, height);

        SelectedTool = Tool.Select;
        SyncToolButtons();
        SelectionVisible = true;
        SelectionRectangle = new Rectangle(pastePoint, new Size(width, height));
        selectedColors = pasteColors;
        latestActionGroup = new("Paste");

        DrawPalette();
    }

    private void Cut()
    {
        if (!SelectionVisible) return;
        if (selectedColors is not null) PasteSelectedColors();
        CloseActionGroup();
        ushort[,] cutColors = EjectColors(selectionRectangle, "Cut");
        CopyArrayToClipboard(cutColors);
        DrawPalette();
    }

    private void Delete()
    {
        if (!SelectionVisible) return;
        if (selectedColors is not null)
        {
            DiscardSelection();
            return;
        }
        CloseActionGroup();
        EjectColors(selectionRectangle, "Delete");
        DrawPalette();
    }

    private void button_cut_Click(object sender, RoutedEventArgs e) => Cut();
    #endregion

    #region Color Transformations
    private void dialog_previewChanged(ushort[,] colors, bool showPreview)
    {
        transformationPreview = colors;
        displayPreview = showPreview;
        DrawPalette();
    }

    private void button_gradient_Click(object sender, RoutedEventArgs e)
    {
        if (!SelectionVisible) return;
        if (selectedColors is not null) PasteSelectedColors();

        openTransformationDialog();

        displayPreview = false;
        transformationPreview = null;
        DrawPalette();
    }

    private void openTransformationDialog()
    {
        Rectangle cells = SelectionCells;
        ushort[,] colors = CopyColors(cells);

        PaletteTransformationDialog dialog = new(colors, PaletteColor.ArgbToColor(colorPrimary));
        dialog.PreviewChanged += dialog_previewChanged;
        if (dialog.ShowDialogSync(this) != DialogResult.OK) return;

        latestActionGroup = new(dialog.ActionText);
        PasteColors(cells.Location, dialog.TransformedColors);
    }
    #endregion

    #region Undo Redo
    public void AddAction(GenericEditorAction a)
    {
        UndoRedo.AddActionWithoutDo(a);
        setUndoRedoButtons();

        status.ChangeMade();
    }

    private void DiscardSelection()
    {
        if (selectedColors is null) return;
        if (latestActionGroup?.ActionCount == 1) latestActionGroup.Undo();
        latestActionGroup = null;
        selectedColors = null;
        SelectionVisible = false;
    }

    private void Undo()
    {
        DiscardSelection();
        FinishToolAction();
        UndoRedo.Undo();
        setUndoRedoButtons();
        status.ChangeMade();
    }

    private void Redo()
    {
        DiscardSelection();
        FinishToolAction();
        UndoRedo.Redo();
        setUndoRedoButtons();
        status.ChangeMade();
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
        if (palette is not null) DrawPalette();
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

    #region Zoom
    const int maxZoom = 4;

    private void button_imageZoomIn_Click(object sender, RoutedEventArgs e) => updateZoom(tileDisplay_pal.ZoomShift + 1);
    private void button_imageZoomOut_Click(object sender, RoutedEventArgs e) => updateZoom(tileDisplay_pal.ZoomShift - 1);

    private void tileDisplay_pal_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) updateZoom(tileDisplay_pal.ZoomShift + 1);
            if (e.Delta.Y < 0) updateZoom(tileDisplay_pal.ZoomShift - 1);
            e.Handled = true;
        }
    }

    private void updateZoom(int value)
    {
        tileDisplay_pal.ZoomShift = Math.Clamp(value, 0, maxZoom);
        button_ZoomIn.IsEnabled = tileDisplay_pal.ZoomShift < maxZoom;
        button_ZoomOut.IsEnabled = tileDisplay_pal.ZoomShift > 0;
        label_Zoom.Text = $"{1 << tileDisplay_pal.ZoomShift}00%";
    }

    #endregion

    #region import/export

    private void statusStrip_importRaw_Click(object sender, RoutedEventArgs e) => Import(PalFileType.Raw);

    private void statusStrip_importTLP_Click(object sender, RoutedEventArgs e) => Import(PalFileType.TLP);

    private void statusStrip_importYY_Click(object sender, RoutedEventArgs e) => Import(PalFileType.YYCHR);

    private void statusStrip_exportRaw_Click(object sender, RoutedEventArgs e) => Export(PalFileType.Raw);

    private void statusStrip_exportTLP_Click(object sender, RoutedEventArgs e) => Export(PalFileType.TLP);

    private void statusStrip_exportYY_Click(object sender, RoutedEventArgs e) => Export(PalFileType.YYCHR);

    private void Import(PalFileType type)
    {
        string file = FileDialogs.OpenFile(this, "Import palette", GetFileFilter(type));
        if (file != null)
        {
            palette.Import(file, type);
            palette.Write(ROM.Stream);
            DrawPalette();

            UndoRedo = new();
            setUndoRedoButtons();

            status.Import();
        }
    }

    private void Export(PalFileType type)
    {
        string file = FileDialogs.SaveFile(this, "Export palette", GetFileFilter(type));
        if (file != null)
        {
            palette.Export(file, type);
        }
    }

    public static string GetFileFilter(PalFileType type)
    {
        string allFiles = "All files (*.*)|*.*";
        switch (type)
        {
            case PalFileType.Raw:
                return allFiles;
            case PalFileType.YYCHR:
                return $"YY-CHR palette (*.pal)|*.pal|{allFiles}";
            case PalFileType.TLP:
                return $"Tile Layer Pro palette (*.tpl)|*.tpl|{allFiles}";
        }
        throw new FormatException();
    }

    #endregion
}
