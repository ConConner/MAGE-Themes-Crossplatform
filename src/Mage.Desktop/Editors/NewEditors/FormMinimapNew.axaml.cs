using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Actions;
using mage.Actions.MapEditor;
using mage.Bookmarks;
using mage.Controls;
using mage.Data;
using mage.Drawing;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Bitmap = mage.Drawing.Bitmap;
using Color = System.Drawing.Color;
using Pen = Avalonia.Media.Pen;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace mage.Editors.NewEditors;

/// <summary>Map editor (port of <c>mage/Editors/NewEditors/FormMinimapNew.cs</c>): edit the minimap tiles of an area with a tile picker, undo/redo and room outlines.</summary>
public partial class FormMinimapNew : Window, Editor
{
    // PORT-NOTE: the nested struct MapTile of the original lives in Core now (mage.Data.MapTile).

    /// <summary>Replacement of the WinForms <c>Drawable</c> (cursor / selection rectangle shown by a PixelCanvas, in image pixels).</summary>
    private sealed class Marker
    {
        private readonly PixelCanvas canvas;
        private readonly bool selection;
        private Rectangle rectangle = Rectangle.Empty;
        private bool visible = true;
        public Marker(PixelCanvas canvas, bool selection) { this.canvas = canvas; this.selection = selection; }
        public int X => rectangle.X;
        public int Y => rectangle.Y;
        public int Width => rectangle.Width;
        public int Height => rectangle.Height;
        public Point Location => rectangle.Location;
        public Rectangle Rectangle { get => rectangle; set { rectangle = value; Apply(); } }
        public bool Visible { get => visible; set { visible = value; Apply(); } }
        private void Apply()
        {
            Rectangle r = visible ? rectangle : Rectangle.Empty;
            if (selection) canvas.SelectionRect = r; else canvas.CursorRect = r;
        }
    }

    /// <summary>One room outline of the map view (WinForms: Drawable with two dashed pens).</summary>
    private sealed class RoomOutline
    {
        public Rectangle Rectangle;
        public bool Visible;
        public bool Thick;
    }

    /// <summary>Port of <c>TileDisplay.TileDisplayArgs</c> (position values as the original control reported them).</summary>
    private sealed class TileArgs
    {
        public int TileSize { get; init; }
        /// <summary>Position in control pixels relative to the tile grid origin (WinForms MouseEventArgs.X/Y).</summary>
        public int X { get; init; }
        public int Y { get; init; }
        public MouseButton Button { get; init; }
        public Point PixelPosition { get; init; }
        public Point TileIndexPosition => new Point(PixelPosition.X / TileSize, PixelPosition.Y / TileSize);
        public Point TilePixelPosition => new Point(TileIndexPosition.X * TileSize, TileIndexPosition.Y * TileSize);
    }

    // Shortcuts
    private string[] tileTypeItems => Version.IsMF ?
        new[] { "Unexplored (Visual)", "Normal", "Hidden" } :
        new[] { "Start", "Normal", "Heated", "Hidden", "Heated (hidden)" };
    private string[] mapStateItems => Version.IsMF ?
        new[] { "Explored", "Downloaded" } :
        new[] { "Explored", "Downloaded", "Start" };
    private int numOfPalettes => Version.IsMF ? 3 : 5;
    private int tilesBorderSize => 1;

    #region Properties
    private bool TilesFlippedH
    {
        get => tilesFlippedH;
        set
        {
            if (value == tilesFlippedH) return;
            tilesFlippedH = value;

            button_flipTilesH.IsChecked = value;
            DrawTiles(TilesFlippedH, TilesFlippedV);
            SelectFromTiles();
        }
    }
    private bool tilesFlippedH = false;
    private bool TilesFlippedV
    {
        get => tilesFlippedV;
        set
        {
            if (value == tilesFlippedV) return;
            tilesFlippedV = value;

            button_flipTilesV.IsChecked = value;
            DrawTiles(TilesFlippedH, TilesFlippedV);
            SelectFromTiles();
        }
    }
    private bool tilesFlippedV = false;

    private int SelectedArea
    {
        get => selectedArea;
        set
        {
            if (selectedArea == value) return;
            if (status.UnsavedChanges && !CheckUnsaved())
            {
                comboBox_area.SelectedIndex = selectedArea;
                return;
            }

            selectedArea = value;
            roomListReloadRequired = true;
            if (ViewRoomOutlines) LoadRooms((byte)value);
            LoadMap();
        }
    }
    private int selectedArea = -1;

    private Size selectedTilesSize
    {
        get
        {
            if (selectedTiles == null) return new Size(0, 0);
            return new Size(selectedTiles.GetLength(0), selectedTiles.GetLength(1));
        }
    }
    private MapTile[,] selectedTiles;

    private bool ViewRoomOutlines
    {
        get => viewRoomOutlines;
        set
        {
            viewRoomOutlines = value;
            button_viewRooms.IsChecked = value;
            Program.Config.MapEditorViewRoomOutlines = value;

            LoadRooms((byte)SelectedArea);
            foreach (RoomOutline d in roomOutlines) d.Visible = value;
            tileDisplay_map.InvalidateVisual();
        }
    }
    private bool viewRoomOutlines = false;
    #endregion

    #region Fields
    // pens of the room outlines (screen pixels)
    static readonly Avalonia.Media.IBrush RoomOutlineLight = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Colors.HotPink);
    static readonly Avalonia.Media.IBrush RoomOutlineDark = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Avalonia.Media.Colors.Red);

    private bool init = false;
    private const int maxZoom = 4;


    private Minimap LoadedMap;
    private Palette palette;
    private int numTiles;
    private Status status;
    private GenericUndoRedo UndoRedo = new GenericUndoRedo();
    private GenericEditorActionGroup latestActionGroup = null;

    private FormMain main;
    private ByteStream romStream;

    private bool roomListReloadRequired = true;
    private List<Room> Rooms = new();
    private List<Room> roomJumpList = new();
    private int lastJumpIndex = -1;
    private List<RoomOutline> roomOutlines = new();

    // Drawables for UI
    private Marker TileCursor;
    private Marker TileSelection;
    private Point TileSelectionPivot;

    private Marker MapCursor;
    private Marker MapSelection;
    private Point MapSelectionPivot;
    private bool MapSelectionVisible
    {
        get => MapSelection.Visible;
        set
        {
            MapSelection.Visible = value;

            // Activate/deactivate buttons
            button_flipMapH.IsEnabled = value;
            button_flipMapV.IsEnabled = value;
            comboBox_mapType.IsEnabled = value;
        }
    }
    #endregion


    /// <summary>Parameterless constructor for the XAML runtime loader / previewer only.</summary>
    public FormMinimapNew()
    {
        InitializeComponent();
    }

    public FormMinimapNew(FormMain main) : this()
    {
        this.main = main;
        this.romStream = ROM.Stream;
        status = StatusAdapter.Create(statusLabel_changes, button_apply);

        // zoom (shift), colours and the tile size / grid origin of both displays (tile picker: 10 px cells with a 1 px border, map: 8 px)
        tileDisplay_tiles.Zoom = 1 << tilesZoom;
        tileDisplay_map.Zoom = 1 << mapZoom;
        tileDisplay_tiles.BackgroundColor = Avalonia.Media.Colors.Black;
        tileDisplay_map.GridCellWidth = 8;
        tileDisplay_map.GridCellHeight = 8;
        tileDisplay_map.GridColor = Avalonia.Media.Colors.Gray;

        tileDisplay_tiles.PixelPointerPressed += (s, e) => tileDisplay_tiles_TileMouseDown(s, MakeArgs(e, 10, 1, e.Button));
        tileDisplay_tiles.PixelPointerMoved += (s, e) => tileDisplay_tiles_TileMouseMove(s, MakeArgs(e, 10, 1, HeldButton(e)));
        tileDisplay_tiles.PixelPointerReleased += (s, e) => tileDisplay_tiles_TileMouseUp(s, MakeArgs(e, 10, 1, e.Button));
        tileDisplay_tiles.PixelPointerWheelChanged += tileDisplay_tiles_Scrolled;
        tileDisplay_tiles.KeyDown += FormMinimapNew_KeyDown;

        tileDisplay_map.PixelPointerPressed += (s, e) => tileDisplay_map_TileMouseDown(s, MakeArgs(e, 8, 0, e.Button));
        tileDisplay_map.PixelPointerMoved += (s, e) => tileDisplay_map_TileMouseMove(s, MakeArgs(e, 8, 0, HeldButton(e)));
        tileDisplay_map.PixelPointerReleased += (s, e) => tileDisplay_map_TileMouseUp(s, MakeArgs(e, 8, 0, e.Button));
        tileDisplay_map.PixelPointerWheelChanged += tileDisplay_map_Scrolled;
        tileDisplay_map.KeyDown += FormMinimapNew_KeyDown;
        tileDisplay_map.Overlay += tileDisplay_map_Overlay;
        Closing += FormMinimapNew_FormClosing;

        //Tile Display Setup
        SetupDrawables();
        UpdateMapZoom(1);
        UpdateTilesZoom(1);

        SetValuesBasedOnGame();
        SetPalette();
        PopulateBoxesBasedOnGame();

        ViewRoomOutlines = Program.Config.MapEditorViewRoomOutlines;

        DrawTiles(TilesFlippedH, TilesFlippedV);
        comboBox_tilesType.SelectedIndex = 1;

        button_expandTiles.IsVisible = !ExpandTilesPatchApplied();
    }

    // WinForms zoom values are shifts (1 << zoom)
    private int mapZoom = 1;
    private int tilesZoom = 1;

    private static MouseButton HeldButton(PixelPointerEventArgs e)
        => e.Properties.IsLeftButtonPressed ? MouseButton.Left : e.Properties.IsRightButtonPressed ? MouseButton.Right : MouseButton.None;

    private static TileArgs MakeArgs(PixelPointerEventArgs e, int tileSize, int origin, MouseButton button)
        => new TileArgs
        {
            TileSize = tileSize,
            X = (int)Math.Floor(e.Position.X) - origin,
            Y = (int)Math.Floor(e.Position.Y) - origin,
            Button = button,
            PixelPosition = new Point(e.X, e.Y),
        };

    /// <summary>Width/Height of the (image sized) control in screen pixels - what WinForms reported as the control size.</summary>
    private static int ControlWidth(PixelCanvas c) => c.Image == null ? 0 : c.Image.Width * c.Zoom;
    private static int ControlHeight(PixelCanvas c) => c.Image == null ? 0 : c.Image.Height * c.Zoom;

    public void UpdateEditor()
    {
        int paletteOffset = Version.MinimapPaletteOffset;
        palette = new Palette(romStream, paletteOffset, numOfPalettes);
        palette.SetARGB(1, 0, 0);

        SetValuesBasedOnGame();
        DrawTiles(TilesFlippedH, TilesFlippedV);
        DrawMap();
        roomListReloadRequired = true;
    }

    private void Save()
    {
        ROM.SaveMinimap(LoadedMap.Copy());
        status.Save();
    }

    /// <summary>
    /// Prompts the user if they want to save the current changes or cancel.
    /// </summary>
    /// <returns>False if cancelled. True for other options. Saves if yes is clicked</returns>
    private bool CheckUnsaved()
    {
        DialogResult result = MessageBox.Show("Do you want to save changes to the Map?",
            "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    #region Setup
    private void SetupDrawables()
    {
        MapCursor = new Marker(tileDisplay_map, false) { Visible = false };
        MapSelection = new Marker(tileDisplay_map, true) { Visible = false };

        TileCursor = new Marker(tileDisplay_tiles, false) { Visible = false };
        TileSelection = new Marker(tileDisplay_tiles, true) { Visible = false };
    }

    private bool ExpandTilesPatchApplied()
    {
        if (Version.IsMF) return new Patch(Properties.Resources.MF_U_addMinimapTiles).IsApplied();
        return new Patch(Properties.Resources.ZM_U_addMinimapTiles).IsApplied();
    }

    private void SetValuesBasedOnGame()
    {
        numTiles = 0x200;

        if (ExpandTilesPatchApplied()) return;

        if (Version.IsMF) numTiles = 0x1C0;
        else numTiles = 0x180;
    }

    private void PopulateBoxesBasedOnGame()
    {
        // State
        comboBox_state.ItemsSource = mapStateItems;

        // Tiles Type
        comboBox_tilesType.ItemsSource = tileTypeItems;
        comboBox_tilesType.SelectedIndex = Version.IsMF ? 0 : 1;

        comboBox_mapType.ItemsSource = tileTypeItems;
        comboBox_mapType.SelectedIndex = -1;

        // Areas
        List<string> areas = new List<string>(Version.AreaNames);
        int numberOfMinimaps = Version.NumOfMinimaps;
        int currNum = areas.Count;
        for (int i = currNum; i < numberOfMinimaps; i++)
        {
            areas.Add($"Extra {Hex.ToString(i - currNum + 1)}");
        }
        comboBox_area.ItemsSource = areas;
        comboBox_area.SelectedIndex = main?.Room?.AreaID ?? 0;
    }

    private void SetPalette()
    {
        int palOffset = Version.MinimapPaletteOffset;
        palette = new Palette(romStream, palOffset, numOfPalettes);
    }
    #endregion

    #region Tiles
    private unsafe void DrawTiles(bool xFlip = false, bool yFlip = false)
    {
        // get minimap gfx data
        byte[] data = new byte[numTiles * 32];
        romStream.CopyToArray(Version.MinimapGfxOffset, data, 0, data.Length);

        // create bitmap
        const int tilesWide = 32;
        int height = numTiles / tilesWide;
        Bitmap tileImage = new Bitmap(tilesWide * 10 + 2, height * 10 + 2, mage.Drawing.PixelFormat.Format4bppIndexed);

        int palRow = comboBox_tilesType.SelectedIndex;
        palette.SetBitmapPalette(tileImage, palRow, 1);
        ColorPalette cp = tileImage.Palette;
        cp.Entries[0] = Color.Transparent;
        tileImage.Palette = cp;

        Rectangle rect = new Rectangle(0, 0, tileImage.Width, tileImage.Height);
        BitmapData imgData = tileImage.LockBits(rect, ImageLockMode.WriteOnly, tileImage.PixelFormat);


        // Function to get the pointer to a specific pixel pair on a map tile
        byte* getPointerForPixelPair(int tileX, int tileY, int row, int pixelpair, bool flipH = false, bool flipV = false, int gap = 1)
        {
            //Gap is always *2
            int width = imgData.Stride;
            byte* basePtr = (byte*)imgData.Scan0 + width * (gap * 2) + gap;

            int actualR = flipV ? (7 - row) : row;
            int actualPP = flipH ? (3 - pixelpair) : pixelpair;

            return basePtr + (tileY * width * (8 + 2 * gap)) + (tileX * (4 + gap)) + (actualR * width) + actualPP;
        }


        for (int y = 0; y < height; y++) // For each row of tiles
        {
            for (int x = 0; x < tilesWide; x++) // For each column in the row
            {
                for (int r = 0; r < 8; r++) // For each pixel row in the tile
                {
                    for (int pp = 0; pp < 4; pp++) // For each pair of pixels in the row (4bpp = 2 pixels per byte)
                    {
                        // Data for current tile
                        int index = (y * 32 + x) * 32 + r * 4 + pp;
                        byte val = data[index];

                        byte* pixelPtr = getPointerForPixelPair(x, y, r, pp, xFlip, yFlip, gap: 1);

                        if (xFlip) *pixelPtr = val;
                        else *pixelPtr = (byte)(((val & 0xF) << 4) | (val >> 4));
                    }
                }
            }
        }

        tileImage.UnlockBits(imgData);
        tileDisplay_tiles.Image = tileImage;
    }

    private void ComboBox_tilesType_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        Bitmap img = tileDisplay_tiles.Image;
        if (img == null) return;
        if (comboBox_tilesType.SelectedIndex < 0) return;

        palette.SetBitmapPalette(img, comboBox_tilesType.SelectedIndex, 1);
        ColorPalette cp = img.Palette;
        cp.Entries[0] = Color.Transparent;
        img.Palette = cp;
        tileDisplay_tiles.InvalidateVisual();

        SelectFromTiles();
    }

    private void button_flipTilesH_Click(object sender, RoutedEventArgs e) => TilesFlippedH = !TilesFlippedH;
    private void button_flipTilesV_Click(object sender, RoutedEventArgs e) => TilesFlippedV = !TilesFlippedV;

    private void SelectFromTiles()
    {
        if (!TileSelection.Visible) return;

        int tS = 10;
        int width = TileSelection.Width / tS;
        int height = TileSelection.Height / tS;
        selectedTiles = new MapTile[width, height];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int tileNum = (TileSelection.X / tS + x) + ((TileSelection.Y / tS + y) * 32);
                int palette = comboBox_tilesType.SelectedIndex;
                if (Version.IsMF && palette == 1) { palette = 0; }
                selectedTiles[x, y] = new MapTile()
                {
                    TileID = tileNum,
                    Palette = palette,
                    xFlip = TilesFlippedH,
                    yFlip = TilesFlippedV,
                };
            }
    }

    private void tileDisplay_tiles_TileMouseDown(object sender, TileArgs e)
    {
        if (tileDisplay_tiles.Image == null) return;
        if (e.X < 0 || e.Y < 0 || e.X > ControlWidth(tileDisplay_tiles) || e.Y > ControlHeight(tileDisplay_tiles)) return;
        if (e.TileIndexPosition.X >= 32 || e.TileIndexPosition.Y > numTiles / 32) return;

        TileCursor.Visible = false;
        MapSelectionVisible = false;

        TileSelection.Visible = true;
        TileSelection.Rectangle = new Rectangle(e.TilePixelPosition.X + tilesBorderSize, e.TilePixelPosition.Y + tilesBorderSize, e.TileSize, e.TileSize);
        TileSelectionPivot = TileSelection.Location;
    }

    private void tileDisplay_tiles_TileMouseMove(object sender, TileArgs e)
    {
        if (tileDisplay_tiles.Image == null) return;
        if (e.X < 0 || e.Y < 0 || e.X > ControlWidth(tileDisplay_tiles) || e.Y > ControlHeight(tileDisplay_tiles)) return;
        if (e.TileIndexPosition.X >= 32 || e.TileIndexPosition.Y >= numTiles / 32) return;

        TileCursor.Rectangle = new Rectangle(e.TilePixelPosition.X + tilesBorderSize, e.TilePixelPosition.Y + tilesBorderSize, e.TileSize, e.TileSize);

        int id = e.TileIndexPosition.X + e.TileIndexPosition.Y * 32;
        statusLabel_coor.Text = $"ID: {Hex.ToString(id)}";

        if ((e.Button == MouseButton.Left || e.Button == MouseButton.Right) && TileSelection.Visible)
        {
            TileCursor.Visible = false;

            Size SelectionSize = new Size(
                Math.Abs(e.TilePixelPosition.X + tilesBorderSize - TileSelectionPivot.X) + e.TileSize,
                Math.Abs(e.TilePixelPosition.Y + tilesBorderSize - TileSelectionPivot.Y) + e.TileSize
            );
            Point SelectionPosition = new Point(
                Math.Min(e.TilePixelPosition.X + tilesBorderSize, TileSelectionPivot.X),
                Math.Min(e.TilePixelPosition.Y + tilesBorderSize, TileSelectionPivot.Y)
            );
            TileSelection.Rectangle = new Rectangle(SelectionPosition, SelectionSize);

            return;
        }

        TileCursor.Visible = true;
    }

    private void tileDisplay_tiles_TileMouseUp(object sender, TileArgs e)
    {
        if (tileDisplay_tiles.Image == null) return;

        TileCursor.Visible = true;

        SelectFromTiles();
    }
    #endregion

    #region Undo/Redo
    public void ClearUndoRedo()
    {
        UndoRedo = new();
        setUndoRedoButtons();
    }

    private void ChangeMade()
    {
        LoadedMap.Edited = true;
        DrawMap();
        status.ChangeMade();
    }

    public void AddActionNoDo(GenericEditorAction a)
    {
        UndoRedo.AddActionWithoutDo(a);
        setUndoRedoButtons();
    }

    private void Undo()
    {
        UndoRedo.Undo();
        setUndoRedoButtons();

        ChangeMade();
    }

    private void Redo()
    {
        UndoRedo.Redo();
        setUndoRedoButtons();

        ChangeMade();
    }

    private void PopulateUndoRedoList(MenuFlyout flyout, DropOutStack<GenericEditorAction> stack, Action<int> clicked)
    {
        int count = Math.Min(16, stack.Count);
        int lastIndex = stack.Count - 1;

        flyout.Items.Clear();
        for (int i = 0; i < count; i++)
        {
            int num = i + 1;
            MenuItem item = new MenuItem();
            item.Tag = num;
            item.Header = stack[lastIndex - i].ActionText;
            item.Click += (s, e) => clicked(num);
            flyout.Items.Add(item);
        }
    }

    private void setUndoRedoButtons()
    {
        button_undo.IsEnabled = UndoRedo.CanUndo;
        button_redo.IsEnabled = UndoRedo.CanRedo;
    }

    private void button_undo_ButtonClick(object sender, RoutedEventArgs e) => Undo();

    private void button_redo_ButtonClick(object sender, RoutedEventArgs e) => Redo();

    private void button_redo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_redo.Flyout, UndoRedo.RedoStack, button_redo_DropDownItemClicked);

    private void button_undo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_undo.Flyout, UndoRedo.UndoStack, button_undo_DropDownItemClicked);

    private void button_undo_DropDownItemClicked(int num)
    {
        for (int i = 0; i < num; i++) Undo();
    }

    private void button_redo_DropDownItemClicked(int num)
    {
        for (int i = 0; i < num; i++) Redo();
    }
    #endregion

    #region Map
    private void LoadMap()
    {
        try
        {
            Minimap _temp = ROM.LoadMinimap((byte)SelectedArea);
            LoadedMap = _temp.Copy();
        }
        catch (CorruptDataException)
        {
            var result = MessageBox.Show("Minimap data was corrupt.\n\n"
                    + "Would you like to try replacing it with blank data?", "Error", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
            if (result == DialogResult.Yes)
            {
                int pointer = Version.MinimapDataOffset + SelectedArea * 4;
                int offset = Add.BlankMinimap();
                romStream.WritePtr(pointer, offset);
                LoadedMap = new Minimap(romStream, (byte)SelectedArea);
            }
            else return;
        }

        if (comboBox_state.SelectedIndex == 0) { DrawMap(); }
        else { comboBox_state.SelectedIndex = 0; }

        MapSelectionVisible = false;
        MapCursor.Visible = false;
        selectedTiles = null;

        ClearUndoRedo();
        status.LoadNew();
    }

    private void DrawMap()
    {
        tileDisplay_map.Image = LoadedMap.Draw(romStream, palette, comboBox_state.SelectedIndex);
    }

    private void button_flipMapH_Click(object sender, RoutedEventArgs e)
    {
        if (!MapSelectionVisible) return;

        int xPos = MapSelection.X / 8;
        int yPos = MapSelection.Y / 8;
        int width = selectedTilesSize.Width;
        int height = selectedTilesSize.Height;

        MapTile[,] flippedTiles = new MapTile[width, height];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int realPosX = xPos + x;
                int realPosY = yPos + y;

                MapTile tile = LoadedMap.GetSquare(new(realPosX, realPosY));
                tile.xFlip = !tile.xFlip;
                flippedTiles[width - x - 1, y] = tile;
            }

        selectedTiles = flippedTiles;
        var action = PasteSelectedTiles(new(xPos, yPos), "Flip Horizontal");
        if (action is not null) AddActionNoDo(action);
    }

    private void button_flipMapV_Click(object sender, RoutedEventArgs e)
    {
        if (!MapSelectionVisible) return;

        int xPos = MapSelection.X / 8;
        int yPos = MapSelection.Y / 8;
        int width = selectedTilesSize.Width;
        int height = selectedTilesSize.Height;

        MapTile[,] flippedTiles = new MapTile[width, height];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int realPosX = xPos + x;
                int realPosY = yPos + y;

                MapTile tile = LoadedMap.GetSquare(new(realPosX, realPosY));
                tile.yFlip = !tile.yFlip;
                flippedTiles[x, height - y - 1] = tile;
            }

        selectedTiles = flippedTiles;
        var action = PasteSelectedTiles(new(xPos, yPos), "Flip Vertical");
        if (action is not null) AddActionNoDo(action);
    }

    private void ComboBox_mapType_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!MapSelectionVisible || init) return;
        if (comboBox_mapType.SelectedIndex == -1) return;

        int xPos = MapSelection.X / 8;
        int yPos = MapSelection.Y / 8;
        int width = selectedTilesSize.Width;
        int height = selectedTilesSize.Height;

        MapTile[,] modifiedTiles = new MapTile[width, height];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                int realPosX = xPos + x;
                int realPosY = yPos + y;

                MapTile tile = LoadedMap.GetSquare(new(realPosX, realPosY));
                tile.Palette = comboBox_mapType.SelectedIndex;
                if (Version.IsMF && tile.Palette == 1) tile.Palette = 0;
                modifiedTiles[x, y] = tile;
            }

        selectedTiles = modifiedTiles;
        var action = PasteSelectedTiles(new(xPos, yPos), "Change Type");
        if (action is not null) AddActionNoDo(action);
    }

    private void comboBox_area_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (comboBox_area.SelectedIndex < 0) return;
        SelectedArea = comboBox_area.SelectedIndex;
    }

    private void comboBox_state_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LoadedMap == null || comboBox_state.SelectedIndex < 0) return;
        DrawMap();
    }

    private void button_grid_CheckStateChanged(object sender, RoutedEventArgs e) => tileDisplay_map.ShowGrid = button_grid.IsChecked == true;

    private GenericEditorAction PasteSelectedTiles(Point location, string actionText)
    {
        if (selectedTiles == null) return null;

        int widthTiles = tileDisplay_map.Image.Width / 8;
        int heightTiles = tileDisplay_map.Image.Height / 8;

        Dictionary<Point, MapTile> tilesToPlace = new();

        for (int x = 0; x < selectedTilesSize.Width; x++)
            for (int y = 0; y < selectedTilesSize.Height; y++)
            {
                if (location.X + x >= widthTiles || location.Y + y >= heightTiles || location.X + x < 0 || location.Y + y < 0) continue;

                MapTile tile = selectedTiles[x, y];
                tilesToPlace.Add(new(location.X + x, location.Y + y), tile);
            }

        Sound.PlaySound("map.wav");

        DrawMapTileAction a = new(LoadedMap, tilesToPlace, actionText);
        a.Do();
        ChangeMade();

        return a;
    }

    private void DrawMapTiles(Point location)
    {
        var drawAction = PasteSelectedTiles(location, "Draw");
        if (drawAction is null) return;
        if (latestActionGroup is not null) latestActionGroup.AddAction(drawAction);
        else AddActionNoDo(drawAction);
    }

    private void SelectFromMap()
    {
        if (!MapSelectionVisible) return;

        int width = MapSelection.Width / 8;
        int height = MapSelection.Height / 8;
        selectedTiles = new MapTile[width, height];

        int checkType = -1;
        int checkFlip = -1;
        bool sharedType = true;
        bool sharedFlip = true;

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                Point p = new(MapSelection.X / 8 + x, MapSelection.Y / 8 + y);
                MapTile tile = LoadedMap.GetSquare(p);

                // Compare with the other selected map tiles
                if (checkType == -1) checkType = tile.Palette;
                if (checkFlip == -1) checkFlip = tile.Flip;
                sharedType = checkType == tile.Palette && sharedType;
                sharedFlip = checkFlip == tile.Flip && sharedFlip;

                selectedTiles[x, y] = tile;
            }

        if (sharedType)
        {
            if (Version.IsMF && checkType == 0) checkType = 1;
            init = true;
            comboBox_mapType.SelectedIndex = checkType;
            init = false;
        }
    }

    private void tileDisplay_map_TileMouseDown(object sender, TileArgs e)
    {
        if (tileDisplay_map.Image == null || !MapCursor.Visible) return;
        if (e.X < 0 || e.Y < 0 || e.X > ControlWidth(tileDisplay_map) || e.Y > ControlHeight(tileDisplay_map)) return;

        if (e.Button == MouseButton.Left)
        {
            latestActionGroup = new();
            DrawMapTiles(e.TileIndexPosition);
            tileDisplay_map.InvalidateVisual();
            return;
        }
        if (e.Button == MouseButton.Right)
        {
            MapCursor.Visible = false;
            TileSelection.Visible = false;

            MapSelectionVisible = true;
            MapSelection.Rectangle = new Rectangle(e.TilePixelPosition.X, e.TilePixelPosition.Y, e.TileSize, e.TileSize);
            MapSelectionPivot = MapSelection.Location;

            return;
        }
    }

    private void tileDisplay_map_TileMouseMove(object sender, TileArgs e)
    {
        if (e.TilePixelPosition == MapCursor.Rectangle.Location || tileDisplay_map.Image == null) return;
        if (e.X < 0 || e.Y < 0 || e.X >= ControlWidth(tileDisplay_map) || e.Y >= ControlHeight(tileDisplay_map)) return;

        MapCursor.Rectangle = new Rectangle(e.TilePixelPosition.X, e.TilePixelPosition.Y, selectedTilesSize.Width * e.TileSize, selectedTilesSize.Height * e.TileSize);
        statusLabel_coor.Text = $"({Hex.ToString(e.TileIndexPosition.X)}, {Hex.ToString(e.TileIndexPosition.Y)})";

        if (e.Button == MouseButton.Left) DrawMapTiles(e.TileIndexPosition);
        else if (e.Button == MouseButton.Right)
        {
            MapCursor.Visible = false;

            Size SelectionSize = new Size(
                Math.Abs(e.TilePixelPosition.X - MapSelectionPivot.X) + e.TileSize,
                Math.Abs(e.TilePixelPosition.Y - MapSelectionPivot.Y) + e.TileSize
            );
            Point SelectionPosition = new Point(
                Math.Min(e.TilePixelPosition.X, MapSelectionPivot.X),
                Math.Min(e.TilePixelPosition.Y, MapSelectionPivot.Y)
            );
            MapSelection.Rectangle = new Rectangle(SelectionPosition, SelectionSize);

            return;
        }

        MapCursor.Visible = true;
    }

    private void tileDisplay_map_TileMouseUp(object sender, TileArgs e)
    {
        if (tileDisplay_map.Image == null) return;

        MapCursor.Visible = true;

        if (latestActionGroup is not null)
        {
            AddActionNoDo(latestActionGroup);
            latestActionGroup = null;
        }

        if (MapSelectionVisible)
        {
            comboBox_mapType.SelectedIndex = -1;
            SelectFromMap();
            MapCursor.Rectangle = new Rectangle(e.TilePixelPosition.X, e.TilePixelPosition.Y, selectedTilesSize.Width * e.TileSize, selectedTilesSize.Height * e.TileSize);
        }
    }
    #endregion

    #region Room Display
    private void button_viewRooms_Click(object sender, RoutedEventArgs e) => ViewRoomOutlines = !ViewRoomOutlines;

    private void LoadRooms(byte area)
    {
        if (roomListReloadRequired == false) return;

        Rooms = new();
        if (area < Version.RoomsPerArea.Length)
            for (byte i = 0; i < Version.RoomsPerArea[area]; i++)
            {
                Room r = null;
                try { r = new Room(area, i); }
                catch { }
                Rooms.Add(r);
            }
        SetRoomOutlines();

        roomListReloadRequired = false;
    }

    private void SetRoomOutlines()
    {
        roomOutlines.Clear();

        foreach (Room r in Rooms)
        {
            if (r == null) continue;   // PORT-NOTE: the original would crash on rooms that failed to load
            Point roomPos = new(r.header.mapX * 8, r.header.mapY * 8);
            Size roomSize = new(r.WidthInScreens * 8, r.HeightInScreens * 8);
            Rectangle roomRect = new(roomPos, roomSize);

            bool increasePenWidth = mapZoom >= 2;
            roomOutlines.Add(new RoomOutline { Rectangle = roomRect, Visible = ViewRoomOutlines, Thick = increasePenWidth });
        }

        tileDisplay_map.InvalidateVisual();
    }

    /// <summary>Draws the room outlines (two dashed pens, pink + red) above the map; the original did this through <c>Drawable</c>s.</summary>
    private void tileDisplay_map_Overlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        foreach (RoomOutline o in roomOutlines)
        {
            if (!o.Visible) continue;

            double w = o.Thick ? 2 : 1;
            int indent = o.Thick ? 0 : 1;
            // ScaleDrawable: size = (size << zoom) - indent; the pens are "Inset" aligned
            double x = (o.Rectangle.X << mapZoom) + w / 2;
            double y = (o.Rectangle.Y << mapZoom) + w / 2;
            double rw = (o.Rectangle.Width << mapZoom) - indent - w;
            double rh = (o.Rectangle.Height << mapZoom) - indent - w;
            if (rw <= 0 || rh <= 0) continue;
            var rect = new Avalonia.Rect(x, y, rw, rh);
            e.Context.DrawRectangle(null, new Avalonia.Media.Pen(RoomOutlineLight, w, new Avalonia.Media.DashStyle(new double[] { 2, 2 }, 0)), rect);
            e.Context.DrawRectangle(null, new Avalonia.Media.Pen(RoomOutlineDark, w, new Avalonia.Media.DashStyle(new double[] { 2, 2 }, 1)), rect);
        }
    }

    private void JumpToRoom()
    {
        if (MapCursor == null) return;
        LoadRooms((byte)SelectedArea);

        byte x = (byte)(MapCursor.X / 8);
        byte y = (byte)(MapCursor.Y / 8);

        //Loop throug all rooms and get list of rooms that match
        List<Room> matchingRooms = new();

        foreach (Room r in Rooms)
        {
            if (r == null) continue;
            if (r.Contains(x, y)) matchingRooms.Add(r);
        }

        if (matchingRooms.Count == 1) main.JumpToRoom(matchingRooms[0].AreaID, matchingRooms[0].RoomID);

        if (matchingRooms.Count > 1)
        {
            //Set data up for cycling
            if (!roomJumpList.SequenceEqual(matchingRooms))
            {
                lastJumpIndex = 0;
                roomJumpList = matchingRooms;
            }
            else
            {
                lastJumpIndex++;
                if (lastJumpIndex >= matchingRooms.Count) lastJumpIndex = 0;
                roomJumpList = matchingRooms;
            }
            main.JumpToRoom(matchingRooms[lastJumpIndex].AreaID, matchingRooms[lastJumpIndex].RoomID);
        }

        return;
    }
    #endregion

    #region Zooming
    private void button_mapZoomIn_Click(object sender, RoutedEventArgs e) => UpdateMapZoom(mapZoom + 1);
    private void button_mapZoomOut_Click(object sender, RoutedEventArgs e) => UpdateMapZoom(mapZoom - 1);
    private void UpdateMapZoom(int value)
    {
        mapZoom = Math.Clamp(value, 0, maxZoom);
        tileDisplay_map.Zoom = 1 << mapZoom;
        button_mapZoomIn.IsEnabled = mapZoom < maxZoom;
        button_mapZoomOut.IsEnabled = mapZoom > 0;
        label_mapZoom.Text = $"{1 << mapZoom}00%";

        SetRoomOutlines();
    }

    private void button_tilesZoomIn_Click(object sender, RoutedEventArgs e) => UpdateTilesZoom(tilesZoom + 1);
    private void button_tilesZoomOut_Click(object sender, RoutedEventArgs e) => UpdateTilesZoom(tilesZoom - 1);
    private void UpdateTilesZoom(int value)
    {
        tilesZoom = Math.Clamp(value, 0, maxZoom);
        tileDisplay_tiles.Zoom = 1 << tilesZoom;
        button_tilesZoomIn.IsEnabled = tilesZoom < maxZoom;
        button_tilesZoomOut.IsEnabled = tilesZoom > 0;
        label_tilesZoom.Text = $"{1 << tilesZoom}00%";
    }

    private void tileDisplay_tiles_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) UpdateTilesZoom(tilesZoom + 1);
            if (e.Delta.Y < 0) UpdateTilesZoom(tilesZoom - 1);
            e.Handled = true;
        }
    }
    private void tileDisplay_map_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) UpdateMapZoom(mapZoom + 1);
            if (e.Delta.Y < 0) UpdateMapZoom(mapZoom - 1);
            e.Handled = true;
        }
    }
    #endregion

    #region Import / Export
    private void statusStrip_exportRaw_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.SaveFile(this, "Export raw map data", "All files (*.*)|*.*", "map.bin");
        if (fileName != null)
        {
            ByteStream output = new ByteStream();
            LoadedMap.Write(output, false, true);
            output.Export(fileName);
        }
    }

    private void statusStrip_exportImage_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.SaveFile(this, "Export map image", "PNG files (*.png)|*.png", "map.png");
        if (fileName != null)
        {
            tileDisplay_map.Image.Save(fileName);
        }
    }

    private void statusStrip_importRaw_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.OpenFile(this, "Import raw map data", "All files (*.*)|*.*");
        if (fileName != null)
        {
            byte[] temp = System.IO.File.ReadAllBytes(fileName);
            ByteStream input = new ByteStream(temp);
            LoadedMap.Import(input);
            LoadedMap.Write(romStream, true, false);
            DrawMap();

            status.Import();
        }
    }
    #endregion

    #region Other Events
    private void button_apply_Click(object sender, RoutedEventArgs e) => Save();

    private void FormMinimapNew_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (!status.UnsavedChanges) return;
        if (!CheckUnsaved()) e.Cancel = true;
    }

    private void SelectAll()
    {
        MapSelection.Rectangle = new(
                0, 0,
                tileDisplay_map.Image.Width, tileDisplay_map.Image.Height
            );
        MapSelectionVisible = true;

        SelectFromMap();
        MapCursor.Rectangle = new Rectangle(0, 0, tileDisplay_map.Image.Width, tileDisplay_map.Image.Height);
    }
    private void FormMinimapNew_KeyDown(object sender, KeyEventArgs e)
    {
        KeyModifiers mods = e.KeyModifiers;
        switch (e.Key)
        {
            case Key.H:
            case Key.X:
                if (MapSelectionVisible) button_flipMapH_Click(sender, e);
                else button_flipTilesH_Click(sender, e);
                break;

            case Key.V:
            case Key.Y:
                if (MapSelectionVisible) button_flipMapV_Click(sender, e);
                else button_flipTilesV_Click(sender, e);
                break;

            case Key.G:
                JumpToRoom();
                break;

            default:
                return;

            case Key.Z:
                if (mods == (HotKeys.Primary | KeyModifiers.Shift))
                {
                    if (!UndoRedo.CanRedo) break;
                    Redo();
                    break;
                }
                else if (mods == HotKeys.Primary)
                {
                    if (!UndoRedo.CanUndo) break;
                    Undo();
                    break;
                }
                break;

            case Key.A:
                if (mods == HotKeys.Primary) SelectAll();
                break;
        }
        e.Handled = true;
    }

    private void button_editGfx_Click(object sender, RoutedEventArgs e)
    {
        int height = numTiles / 32;
        FormGraphicsNew.OpenGraphicsEditor(Version.MinimapGfxOffset, 32, height, Version.MinimapPaletteOffset);
    }

    private void button_expandTiles_Click(object sender, RoutedEventArgs e)
    {
        if (ExpandTilesPatchApplied())
        {
            MessageBox.Show("Expanded Map Tiles Patch is already applied. You may not apply it a second time.", "Already applied", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (MessageBox.Show("Map Tiles can only be expanded once per ROM. This modification is permanent and cannot be undone.\n\n" +
                "Do you want to continue?",
                "Expand Minimap Tiles",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question
            ) != DialogResult.Yes) return;


        // Old GFX
        GFX tileGfx = new(ROM.Stream, Version.MinimapGfxOffset, 32, numTiles / 32);
        int prevOffset = tileGfx.Offset;

        // Create expanded GFX
        byte[] newTilesData = new byte[0x4000];
        romStream.CopyToArray(Version.MinimapGfxOffset, newTilesData, 0, numTiles * 32);
        GFX newGfx = new(tileGfx, newTilesData);

        // Repoint
        newGfx.Write(ROM.Stream, false);
        int newOffset = newGfx.Offset;

        // Ask if user wants Bookmark
        if (MessageBox.Show(
            "The map tile graphics need to be repointed.\n\nDo you want to save the new location as a Bookmark?",
            "Repointing required", MessageBoxButtons.YesNo, MessageBoxIcon.Information
        )
        == DialogResult.Yes) BookmarkManager.RepointedDataCreateBookmark(prevOffset, newOffset);

        // Apply add minimap tiles patch
        if (Version.IsMF) new Patch(Properties.Resources.MF_U_addMinimapTiles).Apply();
        else new Patch(Properties.Resources.ZM_U_addMinimapTiles).Apply();
        MessageBox.Show("Successfully expanded Map Tiles", "Expanded Map Tiles", MessageBoxButtons.OK, MessageBoxIcon.Information);

        // Update UI
        button_expandTiles.IsVisible = false;
        UpdateEditor();

        return;
    }

    #endregion
}
