using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using mage.Actions;
using mage.Actions.TileTableEditor;
using mage.Bookmarks;
using mage.Controls;
using mage.Dialogs;
using mage.Drawing;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace mage.Editors
{
    /// <summary>
    /// Tile table editor (tileset tile tables, background tile maps and tile tables at arbitrary offsets).
    /// Port of <c>mage/Editors/NewEditors/FormTileTableNew.cs</c>: tile views are <see cref="PixelCanvas"/>es, the original
    /// <c>Drawable</c> rectangles are the canvas cursor / selection rectangles.
    /// </summary>
    public partial class FormTileTableNew : Window, Editor
    {
        #region Tab Enum
        private enum Tab
        {
            Tileset,
            Background,
            Offset
        }
        #endregion

        /// <summary>Replacement of the WinForms <c>Drawable</c>: a rectangle + visibility shown as cursor (red) or selection (marching ants) of a canvas.</summary>
        private sealed class Marker
        {
            private readonly PixelCanvas canvas;
            private readonly bool isSelection;
            private Rectangle rect = Rectangle.Empty;
            private bool visible;

            public Marker(PixelCanvas canvas, bool isSelection, bool visible)
            {
                this.canvas = canvas;
                this.isSelection = isSelection;
                this.visible = visible;
            }

            public Rectangle Rectangle
            {
                get => rect;
                set { rect = value; Apply(); }
            }
            public bool Visible
            {
                get => visible;
                set { visible = value; Apply(); }
            }
            public int X => rect.X;
            public int Y => rect.Y;
            public int Width => rect.Width;
            public int Height => rect.Height;
            public Point Location => rect.Location;

            public void Apply()
            {
                Rectangle r = visible ? rect : Rectangle.Empty;
                if (isSelection) canvas.SelectionRect = r;
                else canvas.CursorRect = r;
            }
        }

        #region Fields
        private bool init = false;
        private bool ready = false;

        // UI Preferences
        private bool showPalette = false;
        private bool ShowPalette
        {
            get => showPalette;
            set
            {
                if (showPalette == value) return;

                showPalette = value;
                paletteView.IsVisible = showPalette;
                checkBox_showPalette.IsChecked = showPalette;
                Program.Config.TileTableEditorShowPalettePreview = showPalette;
            }
        }
        private bool copyPalette = true;
        private bool CopyPalette
        {
            get => copyPalette;
            set
            {
                if (value == copyPalette) return;
                copyPalette = value;
                checkBox_copyPalette.IsChecked = copyPalette;
                Program.Config.TileTableEditorCopyPalette = copyPalette;
            }
        }

        // Markers for UI
        private Marker PaletteCursor;
        private Marker PaletteSelection;

        private Marker GfxCursor;
        private Marker GfxSelection;
        private Point GfxSelectionPivot;

        private Marker TableCursor;
        private Marker TableSelection;
        private Point TableSelectionPivot;
        private bool TableSelectionVisible
        {
            get => TableSelection.Visible;
            set
            {
                TableSelection.Visible = value;

                // Activate/deactivate buttons
                button_flipH.IsEnabled = value;
                button_flipV.IsEnabled = value;
                button_paletteDecrease.IsEnabled = value;
                button_paletteIncrease.IsEnabled = value;
                button_setPalette.IsEnabled = value;
            }
        }

        private Room openedInRoom;
        private Status Status;
        private GenericUndoRedo UndoRedo;
        private GenericEditorActionGroup latestActionGroup = null;
        private int gfxSourceOffset;
        private int palSourceOffset;

        // Tooltip
        private DispatcherTimer TableTimer;
        private TileTableTooltip TileTip = new TileTableTooltip();
        private bool tableButtonDown;

        // Current loaded TileTable related Data
        private Tab selectedTab
        {
            get
            {
                if (tab_select.SelectedIndex == 0) return Tab.Tileset;
                if (tab_select.SelectedIndex == 1) return Tab.Background;
                return Tab.Offset;
            }
        }
        private ushort[] tileTable;
        private int ttbOffset;
        private int numOfTiles;
        private int origLen;
        private byte[] gfxData;
        Palette palette;

        private ushort[,] selectedTiles;
        private Size selectedTilesSize
        {
            get
            {
                if (selectedTiles == null) return new Size(0, 0);
                return new Size(selectedTiles.GetLength(0), selectedTiles.GetLength(1));
            }
        }

        // Old values
        private int oldSelectedTab;
        // PORT-NOTE: the original initialised this to 0, so selecting tileset 0 in a fresh window ("old == new") never loaded
        // the tile table. -1 makes the first selection always load.
        private int oldSelectedTileset = -1;
        private int oldSelectedArea;
        private int oldSelectedRoom;
        private int oldSelectedBG;
        #endregion

        public FormTileTableNew()
        {
            InitializeComponent();

            //Editor Config
            ShowPalette = Program.Config.TileTableEditorShowPalettePreview;
            CopyPalette = Program.Config.TileTableEditorCopyPalette;

            // Palette View
            PaletteCursor = new Marker(paletteView, false, true);
            PaletteSelection = new Marker(paletteView, true, true);

            // GFX View Setup
            GfxCursor = new Marker(gfxView, false, false);
            GfxSelection = new Marker(gfxView, true, false);
            gfxView.GridSize = 16;
            updateGfxZoom(1);

            // Table View Setup
            TableCursor = new Marker(tableView, false, false);
            TableSelection = new Marker(tableView, true, false);
            tableView.GridSize = 16;
            tableView.GridColor = Avalonia.Media.Colors.Gray;
            updateTableZoom(0);

            // Canvas events (original: TileDisplay events)
            paletteView.PixelPointerMoved += paletteView_TileMouseMove;
            paletteView.PixelPointerPressed += paletteView_TileMouseDown;
            gfxView.PixelPointerPressed += tile_gfxView_TileMouseDown;
            gfxView.PixelPointerMoved += tile_gfxView_TileMouseMove;
            gfxView.PixelPointerReleased += tile_gfxView_TileMouseUp;
            gfxView.PixelPointerWheelChanged += gfxView_Scrolled;
            gfxView.KeyDown += KeyPressed;
            tableView.PixelPointerPressed += tableView_TileMouseDown;
            tableView.PixelPointerMoved += tableView_TileMouseMove;
            tableView.PixelPointerReleased += tableView_TileMouseUp;
            tableView.PixelPointerExited += panel_tableView_MouseLeave;
            tableView.PixelPointerWheelChanged += tableView_Scrolled;
            tableView.KeyDown += KeyPressed;
            panel_tableView.PointerExited += (s, e) => ResetToolTips(false);
            Closing += FormTileTableNew_FormClosing;
            Closed += (s, e) => { TableTimer.Stop(); TileTip.RemoveAll(); };

            // Tooltip
            TableTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            TableTimer.Tick += TableTimer_Tick;

            // Status
            Status = StatusAdapter.Create(statusLabel_changes, button_apply);
            ClearUndoRedo();

            // Controls Setup
            SetupComboboxes();
            comboBox_palette.SelectedIndex = -1;
            paletteView.Cursor = new Cursor(StandardCursorType.Hand);

            ready = true;
        }

        public FormTileTableNew(Room room) : this()
        {
            openedInRoom = room;
            comboBox_tileset.SelectedIndex = room.tileset.number;
        }

        public FormTileTableNew(int tileset) : this()
        {
            openedInRoom = null;
            comboBox_tileset.SelectedIndex = tileset;
        }

        #region Helpers
        /// <summary>
        /// Gets the index for a single tile from the tile x and y position on a metatile canvas.
        /// </summary>
        private int GetIndexFromLocation(int x, int y)
        {
            switch (selectedTab)
            {
                case Tab.Tileset:
                    {
                        int canvasWidth = 16;
                        int xx = x / 2;
                        int yy = y / 2;
                        int tile = (yy * canvasWidth + xx) * 4;
                        int align = (y % 2 * 2) + (x % 2);
                        return (tile + align);
                    }

                case Tab.Background:
                    {
                        int onRightPage = x / 32;
                        int tile = (y + onRightPage * 31) * 32 + x;
                        return tile;
                    }

                case Tab.Offset:
                    {
                        return y * 32 + x;
                    }
            }
            return -1;
        }

        private void SelectTilesFromGFX()
        {
            // Get all selected tiles
            int width = GfxSelection.Width / 8;
            int height = GfxSelection.Height / 8;
            selectedTiles = new ushort[width, height];

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    // Get number for current tile
                    int gfxNum = (GfxSelection.X / 8 + x) + ((GfxSelection.Y / 8 + y) * 32) + (int)numericUpDown_shift.Value & 0x3FF;
                    //Apply current palette
                    if (CopyPalette) gfxNum |= (comboBox_palette.SelectedIndex << 12);
                    selectedTiles[x, y] = (ushort)gfxNum;
                }
        }

        private void SelectTilesFromTable()
        {
            // Get all selected tiles
            int width = TableSelection.Width / 8;
            int height = TableSelection.Height / 8;
            selectedTiles = new ushort[width, height];

            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    int index = GetIndexFromLocation(TableSelection.X / 8 + x, TableSelection.Y / 8 + y);
                    selectedTiles[x, y] = tileTable[index];
                }
        }

        private ushort CreateTile(int index, ushort gfxNum, Byte? pal = null)
        {
            ushort old = tileTable[index];

            return (ushort)(
                (pal != null ? pal << 12 : old & 0xF000) |
                (old & 0xC00) |
                gfxNum
            );
        }

        private void PlaceTiles(Point location)
        {
            if (selectedTiles == null) return;

            int canvasWidth = tableView.Image.Width / 8;
            int canvasHeight = tableView.Image.Height / 8;

            Dictionary<int, ushort> tilesToPlace = new();

            for (int x = 0; x < selectedTilesSize.Width; x++)
                for (int y = 0; y < selectedTilesSize.Height; y++)
                {
                    if (location.X + x >= canvasWidth || location.Y + y >= canvasHeight || location.X + x < 0 || location.Y + y < 0) continue;

                    int index = GetIndexFromLocation(location.X + x, location.Y + y);
                    ushort tile = selectedTiles[x, y];
                    if (!CopyPalette) tile = (ushort)(tile & 0xFFF | tileTable[index] & 0xF000);

                    tilesToPlace.Add(index, tile);
                }

            DrawTileTableTileAction a = new(tileTable, tilesToPlace);
            a.Do();
            ChangeMade();

            if (latestActionGroup is not null) latestActionGroup.AddAction(a);
            else AddActionNoDo(a);
        }

        private void TransformSelection(Func<ushort, ushort> transformation, string actionText)
        {
            if (!TableSelectionVisible) return;

            Rectangle r = new(
                TableSelection.X / 8,
                TableSelection.Y / 8,
                selectedTilesSize.Width,
                selectedTilesSize.Height
            );

            TransformationTileTableAction a = new(transformation, GetIndexFromLocation, tileTable, r, actionText);
            a.Do();
            AddActionNoDo(a);
            ChangeMade();
        }

        private bool PreserveExistingData(int offset)
        {
            offset = ROM.Stream.ReadPtr(offset); // Not sure why but mage does this

            List<int> pointers = ROM.Stream.GetPointers(offset);
            if (pointers.Count <= 1) return false;

            if (MessageBox.Show(
                $"This Tile Table is referenced {pointers.Count} times.\n" +
                $"Do you want to change all references?",
                "Preserve existing data",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            ) != DialogResult.Yes) return true;
            return false;
        }

        private void Save()
        {
            if (oldSelectedTab == (int)Tab.Tileset)
            {
                int ptr = Version.TilesetOffset + oldSelectedTileset * 0x14 + 0xC;
                bool shared = !PreserveExistingData(ptr);

                // tileset
                ByteStream dataToWrite = new ByteStream();
                dataToWrite.Write8(2);
                dataToWrite.Write8((byte)(numOfTiles / 64));

                for (int i = 0; i < numOfTiles; i++)
                {
                    ushort tile = tileTable[i];
                    dataToWrite.Write16(tile);
                }

                ROM.Stream.Write(dataToWrite, origLen * 2 + 2, ptr, shared);
            }
            else if (oldSelectedTab == (int)Tab.Background)
            {
                // background
                int length = tileTable.Length * 2;
                byte[] uncompTemp = new byte[length];
                Buffer.BlockCopy(tileTable, 0, uncompTemp, 0, length);
                ByteStream uncompData = new ByteStream(uncompTemp);

                // compress by LZ77
                ByteStream compData = new ByteStream();
                compData.Write32(comboBox_size.SelectedIndex);
                int newCompLen = Compress.CompLZ77(uncompData, length, compData);

                // get pointer
                int area = oldSelectedArea;
                int room = oldSelectedRoom;
                int bg = oldSelectedBG;
                int ptr = ROM.Stream.ReadPtr(Version.AreaHeaderOffset + area * 4) + (room * 0x3C);
                if (bg == 0)
                {
                    ptr += 8;
                }
                else
                {
                    ptr += 0x18;
                }

                // write data
                bool shared = !PreserveExistingData(ptr);
                ROM.Stream.Write(compData, origLen, ptr, shared);
            }
            else if (oldSelectedTab == (int)Tab.Offset)
            {
                // offset
                int length = tileTable.Length * 2;
                byte[] uncompTemp = new byte[length];
                Buffer.BlockCopy(tileTable, 0, uncompTemp, 0, length);
                ByteStream uncompData = new ByteStream(uncompTemp);

                // compress by LZ77
                ByteStream compData = new ByteStream();
                int newCompLen = Compress.CompLZ77(uncompData, length, compData);

                // write data
                int prevOffset = ttbOffset;
                ROM.Stream.Write2(compData, origLen, ref ttbOffset, true);
                textBox_ttb.Text = Hex.ToString(ttbOffset);

                if (prevOffset != ttbOffset)
                {
                    if (
                        MessageBox.Show(
                            "Tile table needs to be repointed.\n\nDo you want to save the new location as a Bookmark?",
                            "Repointing required", MessageBoxButtons.YesNo, MessageBoxIcon.Information
                        )
                        != DialogResult.Yes
                        || !BookmarkManager.RepointedDataCreateBookmark(prevOffset, ttbOffset)
                    )
                    {
                        string message = "Tile table was repointed to " + Hex.ToString(ttbOffset);
                        MessageBox.Show(message, "Repointed Tile Table", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }

            FormMain.UpdateEditors();
            Status.Save();
        }

        /// <summary>
        /// Prompts the user if they want to save the current changes or cancel.
        /// </summary>
        /// <returns>False if cancelled. True for other options. Saves if yes is clicked</returns>
        private bool CheckUnsaved()
        {
            DialogResult result = MessageBox.Show("Do you want to save changes to Tile Table?",
                "Unsaved Changes", MessageBoxButtons.YesNoCancel);
            if (result == DialogResult.Cancel) return false;
            if (result == DialogResult.Yes) Save();
            return true;
        }

        /// <summary>
        /// Checks if a value changed for the background input and asks if the user wants to save changes
        /// </summary>
        /// <returns>True if the user wants to cancel the switch or values didnt change</returns>
        private bool CheckUnsavedForBackgrounds()
        {
            if (oldSelectedArea == comboBox_area.SelectedIndex && oldSelectedRoom == comboBox_room.SelectedIndex && oldSelectedBG == comboBox_bg.SelectedIndex)
                return true;
            if (Status.UnsavedChanges && !CheckUnsaved())
            {
                comboBox_area.SelectedIndex = oldSelectedArea;
                comboBox_room.SelectedIndex = oldSelectedRoom;
                comboBox_bg.SelectedIndex = oldSelectedBG;
                return true;
            }
            return false;
        }
        #endregion

        #region Drawing and Setup Code
        /// <summary>
        /// Resets all the view stuff
        /// </summary>
        private void Reset()
        {
            Status.LoadNew();

            gfxView.Image = null;
            tableView.Image = null;
            paletteView.Image = null;

            init = true;

            comboBox_palette.SelectedIndex = -1;
            group_palette.IsEnabled = false;
            comboBox_size.SelectedIndex = -1;
            comboBox_size.IsEnabled = false;
            numericUpDown_height.IsEnabled = false;
            statusLabel_tile.Text = "Tile:";

            init = false;
        }

        private void SetupComboboxes()
        {
            int numTilesets = Version.NumOfTilesets;
            for (int i = 0; i < numTilesets; i++)
            {
                comboBox_tileset.Items.Add(Hex.ToString(i));
            }

            for (int i = 0; i < 16; i++)
            {
                comboBox_palette.Items.Add(Hex.ToString(i));
            }

            foreach (string name in Version.AreaNames) comboBox_area.Items.Add(name);
        }

        private void InitializeWithTileset()
        {
            init = true;
            Status.LoadNew();
            ClearUndoRedo();

            // get tileset and vram
            Tileset tileset = new Tileset(ROM.Stream, (byte)comboBox_tileset.SelectedIndex);
            VramBG vram = new VramBG(tileset, false);
            gfxData = new byte[0x8000];
            Array.Copy(vram.BGtiles, gfxData, 0x8000);
            palette = vram.BGpalette;
            gfxSourceOffset = tileset.RLEgfx.Offset;
            palSourceOffset = tileset.palette.Offset;

            // initialize tiletable
            tileTable = new ushort[0x1000];
            ushort[] origTileTable = tileset.tileTable;
            numOfTiles = origTileTable.Length;
            origLen = numOfTiles;

            // Copy original Data and set remaining space as empty tiles
            origTileTable.CopyTo(tileTable, 0);
            for (int i = numOfTiles; i < 0x1000; i++) tileTable[i] = 0x40;

            // Palette
            comboBox_palette.SelectedIndex = 0;
            paletteView.Image = palette.Draw(16, 0, 16, 0x0);
            group_palette.IsEnabled = true;

            // set tileset image
            int height = numOfTiles / 64;
            numericUpDown_height.IsEnabled = true;
            numericUpDown_height.Value = height;
            DrawGFX();
            SetTileTableImage(256, numOfTiles / 4);

            init = false;
        }

        private void InitializeWithBackground()
        {
            init = true;
            ClearUndoRedo();

            int room = comboBox_room.SelectedIndex;
            if (room == -1)
            {
                Reset();
                return;
            }
            int bg = comboBox_bg.SelectedIndex;
            if (bg == -1)
            {
                Reset();
                return;
            }

            // get tile table
            int area = comboBox_area.SelectedIndex;
            int offset = ROM.Stream.ReadPtr(Version.AreaHeaderOffset + area * 4) + (room * 0x3C);
            int addr;
            if (bg == 0)
            {
                byte prop = ROM.Stream.Read8(offset + 1);
                if ((prop & 0x40) == 0)
                {
                    Reset();
                    return;
                }
                addr = ROM.Stream.ReadPtr(offset + 8);
            }
            else
            {
                addr = ROM.Stream.ReadPtr(offset + 0x18);
            }

            int size = ROM.Stream.Read8(addr);
            int length = ROM.Stream.Read32(addr + 4) >> 8;
            ByteStream ttb = new ByteStream(length);
            try
            {
                ROM.Stream.Seek(addr + 4);
                origLen = Compress.DecompLZ77(ROM.Stream, ttb);
            }
            catch
            {
                Reset();
                return;
            }

            tileTable = new ushort[0x800];
            ttb.CopyToArray(0, tileTable, 0, ttb.Length);
            if (size == 0)
            {
                for (int i = 0x400; i < 0x800; i++)
                {
                    tileTable[i] = 0x3FF;
                }
            }

            // get tileset and vram
            byte tsNum = ROM.Stream.Read8(offset);
            Tileset tileset = new Tileset(ROM.Stream, tsNum);
            VramBG vram = new VramBG(tileset, false);
            gfxData = new byte[0x8000];
            Array.Copy(vram.BGtiles, 0x4000, gfxData, 0, 0x8000);
            palette = vram.BGpalette;
            gfxSourceOffset = tileset.LZ77gfx.Offset;
            palSourceOffset = tileset.palette.Offset;

            // Palette
            comboBox_palette.SelectedIndex = 0;
            paletteView.Image = palette.Draw(16, 0, 16, 0x0);
            group_palette.IsEnabled = true;

            // set result image
            comboBox_size.IsEnabled = true;
            comboBox_size.SelectedIndex = size;
            DrawGFX();
            SetBackgroundImage();

            init = false;
        }

        private void InitializeWithOffset()
        {
            try
            {
                ClearUndoRedo();
                init = true;

                ttbOffset = Hex.ToInt(textBox_ttb.Text);
                int gfxOffset = Hex.ToInt(textBox_gfx.Text);
                int palOffset = Hex.ToInt(textBox_pal.Text);

                // gfx
                ByteStream temp = new ByteStream();
                ROM.Stream.Seek(gfxOffset);
                Compress.DecompLZ77(ROM.Stream, temp);
                gfxData = temp.Data;

                // tile table
                temp = new ByteStream();
                ROM.Stream.Seek(ttbOffset);
                origLen = Compress.DecompLZ77(ROM.Stream, temp);
                numOfTiles = temp.Length / 2;
                tileTable = new ushort[numOfTiles];
                temp.CopyToArray(0, tileTable, 0, temp.Length);

                // palette
                palette = new Palette(ROM.Stream, palOffset, 16);
                comboBox_palette.SelectedIndex = 0;
                paletteView.Image = palette.Draw(16, 0, 16, 0x0);

                DrawGFX();
                SetTileTableImage(256, numOfTiles / 4);

                init = false;
                gfxSourceOffset = gfxOffset;
                palSourceOffset = palOffset;
            }
            catch
            {
                Reset();
                return;
            }

            group_palette.IsEnabled = true;
        }

        private void DrawGFX()
        {
            GFX gfx = new GFX(gfxData, 32);
            Bitmap gfxImg = gfx.Draw15bpp(palette, comboBox_palette.SelectedIndex, false);

            gfxView.Image = gfxImg;
        }

        private void SetTileTableImage(int width, int height)
        {
            Bitmap resultImg = new Bitmap(width, height, PixelFormat.Format16bppArgb1555);
            DrawTileTable(resultImg);
            tableView.Image = resultImg;
        }

        private void SetBackgroundImage()
        {
            int size = comboBox_size.SelectedIndex;
            if (size == -1) { return; }

            int width = 256;
            int height = 256;
            numOfTiles = 0x400;
            if (size == 1)
            {
                width = 512;
                numOfTiles = 0x800;
            }
            else if (size == 2)
            {
                height = 512;
                numOfTiles = 0x800;
            }
            SetTileTableImage(width, height);
        }

        private unsafe void DrawTileTable(Bitmap image)
        {
            int w = image.Width;
            int index = 0;
            ushort[,] _palette = palette.ARGBs;

            Rectangle rect = new Rectangle(0, 0, image.Width, image.Height);
            BitmapData imgData = image.LockBits(rect, ImageLockMode.WriteOnly, image.PixelFormat);

            ushort* startPtr = (ushort*)imgData.Scan0;
            ushort* imgPtr = startPtr;

            for (int t = 0; t < numOfTiles; t++)
            {
                int x = 0, y = 0;
                switch (tab_select.SelectedIndex)
                {
                    case 0:
                        x = ((t % 64) / 4) * 16 + (t % 2) * 8;
                        y = (t / 64) * 16 + ((t % 4) / 2) * 8;
                        break;
                    case 1:
                        switch (comboBox_size.SelectedIndex)
                        {
                            case 0:
                            case 2:
                                x = (t % 32) * 8;
                                y = (t / 32) * 8;
                                break;
                            case 1:
                                x = (t / 0x400) * 256 + (t % 32) * 8;
                                y = ((t / 32) % 32) * 8;
                                break;
                        }
                        break;
                    case 2:
                        x = (t % 32) * 8;
                        y = (t / 32) * 8;
                        break;
                }
                imgPtr = startPtr + y * w + x;

                ushort currTile = tileTable[index++];
                int tileNum = currTile & 0x3FF;
                // check for valid tile number
                if (tab_select.SelectedIndex == 2)
                {
                    tileNum -= (int)numericUpDown_shift.Value;
                    if (tileNum < 0) { continue; }
                }
                tileNum *= 0x20;
                if (tileNum >= gfxData.Length) { continue; }
                int pal = currTile >> 12;
                int flip = (currTile >> 10) & 3;

                switch (flip)
                {
                    // no flip
                    case 0:
                        for (int r = 0; r < 8; r++)
                        {
                            for (int pp = 0; pp < 4; pp++)
                            {
                                byte val = gfxData[tileNum++];
                                *imgPtr++ = _palette[pal, val & 0xF];
                                *imgPtr++ = _palette[pal, val >> 4];
                            }
                            // end of row
                            imgPtr += (w - 8);
                        }
                        break;
                    // x flip
                    case 1:
                        imgPtr += 7;
                        for (int r = 0; r < 8; r++)
                        {
                            for (int pp = 0; pp < 4; pp++)
                            {
                                byte val = gfxData[tileNum++];
                                *imgPtr-- = _palette[pal, val & 0xF];
                                *imgPtr-- = _palette[pal, val >> 4];
                            }
                            // end of row
                            imgPtr += (w + 8);
                        }
                        break;
                    // y flip
                    case 2:
                        imgPtr += (w * 7);
                        for (int r = 0; r < 8; r++)
                        {
                            for (int pp = 0; pp < 4; pp++)
                            {
                                byte val = gfxData[tileNum++];
                                *imgPtr++ = _palette[pal, val & 0xF];
                                *imgPtr++ = _palette[pal, val >> 4];
                            }
                            // end of row
                            imgPtr -= (w + 8);
                        }
                        break;
                    // xy flip
                    case 3:
                        imgPtr += (w * 7 + 7);
                        for (int r = 0; r < 8; r++)
                        {
                            for (int pp = 0; pp < 4; pp++)
                            {
                                byte val = gfxData[tileNum++];
                                *imgPtr-- = _palette[pal, val & 0xF];
                                *imgPtr-- = _palette[pal, val >> 4];
                            }
                            // end of row
                            imgPtr -= (w - 8);
                        }
                        break;
                }
            }

            image.UnlockBits(imgData);
        }
        #endregion

        #region Events
        public void UpdateEditor()
        {
            if (!Status.UnsavedChanges)
            {
                switch (tab_select.SelectedIndex)
                {
                    case 0:
                        InitializeWithTileset();
                        break;
                    case 1:
                        InitializeWithBackground();
                        break;
                    case 2:
                        //InitializeWithOffset();
                        break;
                }
            }
        }

        private void button_apply_Click(object sender, RoutedEventArgs e) => Save();

        private void SelectAll()
        {
            if (tableView.Image == null) return;

            TableSelection.Rectangle = new(
                0, 0,
                tableView.Image.Width, tableView.Image.Height
            );
            TableSelectionVisible = true;

            SelectTilesFromTable();
            TableCursor.Rectangle = new Rectangle(0, 0, tableView.Image.Width, tableView.Image.Height);
        }

        private void KeyPressed(object sender, KeyEventArgs e)
        {
            RoutedEventArgs ev = e;
            switch (e.Key)
            {
                case Key.H:
                case Key.X:
                    button_flipH_Click(sender, ev);
                    break;

                case Key.V:
                case Key.Y:
                    button_flipV_Click(sender, ev);
                    break;

                case Key.W:
                case Key.I:
                    button_paletteIncrease_Click(sender, ev);
                    break;

                case Key.S:
                case Key.D:
                    button_paletteDecrease_Click(sender, ev);
                    break;

                case Key.G:
                    button_grid.IsChecked = !(button_grid.IsChecked == true);
                    break;

                case Key.P:
                    button_setPalette_Click(sender, ev);
                    break;

                case Key.Z:
                    if (e.KeyModifiers == (HotKeys.Primary | KeyModifiers.Shift))
                    {
                        if (!UndoRedo.CanRedo) break;
                        Redo();
                        break;
                    }
                    else if (e.KeyModifiers == HotKeys.Primary)
                    {
                        if (!UndoRedo.CanUndo) break;
                        Undo();
                        break;
                    }
                    break;

                case Key.A:
                    if (e.KeyModifiers == HotKeys.Primary) SelectAll();
                    break;

                default:
                    break;
            }
        }

        private void comboBox_palette_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ready) return;
            if (comboBox_palette.SelectedIndex == -1) return;
            // Update UI Selection
            int index = comboBox_palette.SelectedIndex;
            PaletteSelection.Rectangle = new Rectangle(0, index * 17, 16 * 16 + 17, 17);

            if (init) return;
            DrawGFX();
            if (GfxSelection.Visible) SelectTilesFromGFX();
        }

        private void flipSelection(bool isVertical)
        {
            if (!TableSelectionVisible) return;

            int xPos = TableSelection.X / 8;
            int yPos = TableSelection.Y / 8;
            int width = selectedTilesSize.Width;
            int height = selectedTilesSize.Height;

            FlipTileTableAction a = new(tileTable, new(xPos, yPos, width, height), GetIndexFromLocation, isVertical);
            a.Do();
            AddActionNoDo(a);
            ChangeMade();
        }

        private void button_flipH_Click(object sender, RoutedEventArgs e) => flipSelection(false);

        private void button_flipV_Click(object sender, RoutedEventArgs e) => flipSelection(true);

        private void button_paletteIncrease_Click(object sender, RoutedEventArgs e)
            => TransformSelection((ushort tile) =>
            {
                int palette = tile >> 12;
                palette = (palette + 1) % 16;
                tile = (ushort)((tile & 0x0FFF) | (palette << 12));
                return tile;
            }, "Increase Palette");

        private void button_paletteDecrease_Click(object sender, RoutedEventArgs e)
            => TransformSelection((ushort tile) =>
            {
                int palette = tile >> 12;
                palette = (palette + 16 - 1) % 16;
                tile = (ushort)((tile & 0x0FFF) | (palette << 12));
                return tile;
            }, "Decrease Palette");

        private void button_setPalette_Click(object sender, RoutedEventArgs e)
        {
            if (!TableSelectionVisible) return;

            PaletteDialog dialog = new PaletteDialog(palette, 16);
            if (dialog.ShowDialogSync(this) != DialogResult.OK) return;

            int pal = dialog.SelectedIndex;
            TransformSelection((ushort tile) => (ushort)((tile & 0x0FFF) | (pal << 12)), "Set Palette");
        }

        private void button_grid_CheckStateChanged(object sender, RoutedEventArgs e) => tableView.ShowGrid = button_grid.IsChecked == true;

        private void FormTileTableNew_FormClosing(object sender, WindowClosingEventArgs e)
        {
            if (!Status.UnsavedChanges) return;
            if (!CheckUnsaved()) e.Cancel = true;
        }


        private void tab_select_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            // the SelectionChanged event of the combo boxes inside the tab pages bubbles up to the tab control
            if (!ready || e.Source != tab_select) return;
            if (tab_select.SelectedIndex == oldSelectedTab) return;
            if (Status.UnsavedChanges && !CheckUnsaved())
            {
                tab_select.SelectedIndex = oldSelectedTab;
                return;
            }

            oldSelectedTab = tab_select.SelectedIndex;
            Reset();

            numericUpDown_shift.Value = 0;
            if (openedInRoom == null) return;
            if (selectedTab == Tab.Tileset)
            {
                comboBox_tileset.SelectedIndex = openedInRoom.tileset.number;
                InitializeWithTileset();
            }
            if (selectedTab == Tab.Background)
            {
                comboBox_area.SelectedIndex = openedInRoom.AreaID;
                comboBox_room.SelectedIndex = openedInRoom.RoomID;
                comboBox_bg.SelectedIndex = 1;
                InitializeWithBackground();
            }
        }

        private void button_editGfx_Click(object sender, RoutedEventArgs e)
        {
            FormGraphicsNew.OpenGraphicsEditor(gfxSourceOffset, 32, 0, palSourceOffset);
        }

        #region Tileset Tab
        private void comboBox_tileset_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ready) return;
            if (comboBox_tileset.SelectedIndex == oldSelectedTileset) return;
            if (comboBox_tileset.SelectedIndex == -1) return;
            if (Status.UnsavedChanges && !CheckUnsaved())
            {
                comboBox_tileset.SelectedIndex = oldSelectedTileset;
                return;
            }

            oldSelectedTileset = comboBox_tileset.SelectedIndex;

            InitializeWithTileset();
        }

        private void numericUpDown_height_ValueChanged(object sender, NumericUpDownValueChangedEventArgs e)
        {
            if (!ready || init) return;
            numOfTiles = (int)numericUpDown_height.Value * 64;
            SetTileTableImage(256, numOfTiles / 4);
            Status.ChangeMade();
        }
        #endregion

        #region Background Tab
        private void comboBox_area_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ready) return;
            if (comboBox_area.SelectedIndex == -1) return;
            if (CheckUnsavedForBackgrounds()) return;
            oldSelectedArea = comboBox_area.SelectedIndex;

            init = true;

            int area = comboBox_area.SelectedIndex;
            int numOfRooms = Version.RoomsPerArea[area];
            int currNum = comboBox_room.Items.Count;

            if (numOfRooms > currNum)
                for (int i = currNum; i < numOfRooms; i++) comboBox_room.Items.Add(Hex.ToString(i));

            else if (numOfRooms < currNum)
                for (int i = currNum - 1; i >= numOfRooms; i--) comboBox_room.Items.RemoveAt(i);

            comboBox_room.SelectedIndex = 0;
            InitializeWithBackground();
            Status.LoadNew();
        }

        private void RoomOrBackgroundChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ready || init) return;
            if (CheckUnsavedForBackgrounds()) return;
            oldSelectedRoom = comboBox_room.SelectedIndex;
            oldSelectedBG = comboBox_bg.SelectedIndex;

            InitializeWithBackground();
            Status.LoadNew();
        }

        private void comboBox_size_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ready || init) return;
            SetBackgroundImage();
            Status.ChangeMade();
        }
        #endregion

        #region Offset Tab
        private void button_go_Click(object sender, RoutedEventArgs e)
        {
            if (Status.UnsavedChanges && !CheckUnsaved()) return;

            InitializeWithOffset();
            Status.LoadNew();
        }
        #endregion


        #region Palette Display
        private void checkBox_showPalette_CheckedChanged(object sender, RoutedEventArgs e) => ShowPalette = checkBox_showPalette.IsChecked == true;
        private void checkBox_copyPalette_CheckedChanged(object sender, RoutedEventArgs e) => CopyPalette = checkBox_copyPalette.IsChecked == true;

        // MOUSE
        private void paletteView_TileMouseMove(object sender, PixelPointerEventArgs e)
        {
            if (paletteView.Image == null) return;
            int tileY = e.Y / 17 * 17;
            if (PaletteCursor.Y == tileY) return;
            PaletteCursor.Visible = true;
            PaletteCursor.Rectangle = new Rectangle(0, Math.Min(tileY, 17 * 15), 16 * 16 + 17, 17);
        }

        private void paletteView_TileMouseDown(object sender, PixelPointerEventArgs e)
        {
            if (paletteView.Image == null) return;
            PaletteCursor.Visible = false;
            // PORT-NOTE: the original did not clamp, the last grid line (y = 272) selected the non existing index 16 (exception)
            comboBox_palette.SelectedIndex = Math.Clamp(e.Y / 17, 0, 15);
        }
        #endregion

        #region GFX Display
        // ZOOM
        private const int maxZoom = 4;
        private int gfxZoomShift;
        private int tableZoomShift;

        private void button_gfxZoomIn_Click(object sender, RoutedEventArgs e) => updateGfxZoom(gfxZoomShift + 1);

        private void button_gfxZoomOut_Click(object sender, RoutedEventArgs e) => updateGfxZoom(gfxZoomShift - 1);

        private void updateGfxZoom(int value)
        {
            gfxZoomShift = Math.Clamp(value, 0, maxZoom);
            gfxView.Zoom = 1 << gfxZoomShift;
            button_gfxZoomIn.IsEnabled = gfxZoomShift < maxZoom;
            button_gfxZoomOut.IsEnabled = gfxZoomShift > 0;
            label_gfxZoom.Text = $"{1 << gfxZoomShift}00%";
        }

        // MOUSE
        private const int TileSize = 8;

        private static Point TilePixel(PixelPointerEventArgs e, int tileSize) => new Point(e.X / tileSize * tileSize, e.Y / tileSize * tileSize);
        private static Point TileIndex(PixelPointerEventArgs e, int tileSize) => new Point(e.X / tileSize, e.Y / tileSize);

        private void tile_gfxView_TileMouseDown(object sender, PixelPointerEventArgs e)
        {
            if (gfxView.Image == null) return;
            if (!e.InImage) return;

            GfxCursor.Visible = false;
            TableSelectionVisible = false;

            GfxSelection.Visible = true;
            Point p = TilePixel(e, TileSize);
            GfxSelection.Rectangle = new Rectangle(p.X, p.Y, TileSize, TileSize);
            GfxSelectionPivot = GfxSelection.Location;
        }

        private void tile_gfxView_TileMouseMove(object sender, PixelPointerEventArgs e)
        {
            if (gfxView.Image == null) return;
            Point tilePixel = TilePixel(e, TileSize);
            if (tilePixel == GfxCursor.Rectangle.Location) return;
            if (!e.InImage) return;

            GfxCursor.Rectangle = new Rectangle(tilePixel.X, tilePixel.Y, TileSize, TileSize);
            Point tileIndex = TileIndex(e, TileSize);
            statusLabel_tile.Text = $"Tile: {Hex.ToString(tileIndex.Y * 32 + tileIndex.X)}";

            if ((e.Properties.IsLeftButtonPressed || e.Properties.IsRightButtonPressed) && GfxSelection.Visible)
            {
                GfxCursor.Visible = false;

                Size SelectionSize = new Size(
                    Math.Abs(tilePixel.X - GfxSelectionPivot.X) + TileSize,
                    Math.Abs(tilePixel.Y - GfxSelectionPivot.Y) + TileSize
                );
                Point SelectionPosition = new Point(
                    Math.Min(tilePixel.X, GfxSelectionPivot.X),
                    Math.Min(tilePixel.Y, GfxSelectionPivot.Y)
                );
                GfxSelection.Rectangle = new Rectangle(SelectionPosition, SelectionSize);

                return;
            }

            GfxCursor.Visible = true;
        }

        private void tile_gfxView_TileMouseUp(object sender, PixelPointerEventArgs e)
        {
            if (gfxView.Image == null) return;

            GfxCursor.Visible = true;

            SelectTilesFromGFX();
        }

        private void gfxView_Scrolled(object sender, PixelPointerEventArgs e)
        {
            if (e.Ctrl)
            {
                if (e.Delta.Y > 0) updateGfxZoom(gfxZoomShift + 1);
                if (e.Delta.Y < 0) updateGfxZoom(gfxZoomShift - 1);
                e.Handled = true;
            }
        }
        #endregion

        #region Table Display
        //ZOOM
        private void button_tableZoomIn_Click(object sender, RoutedEventArgs e) => updateTableZoom(tableZoomShift + 1);

        private void button_tableZoomOut_Click(object sender, RoutedEventArgs e) => updateTableZoom(tableZoomShift - 1);

        private void updateTableZoom(int value)
        {
            tableZoomShift = Math.Clamp(value, 0, maxZoom);
            tableView.Zoom = 1 << tableZoomShift;
            button_tableZoomIn.IsEnabled = tableZoomShift < maxZoom;
            button_tableZoomOut.IsEnabled = tableZoomShift > 0;
            label_tableZoom.Text = $"{1 << tableZoomShift}00%";
        }

        //MOUSE
        private void tableView_TileMouseDown(object sender, PixelPointerEventArgs e)
        {
            tableButtonDown = true;
            ResetToolTips(false);
            if (tableView.Image == null || !TableCursor.Visible) return;
            if (!e.InImage) return;

            if (e.IsLeft)
            {
                latestActionGroup = new();
                PlaceTiles(TileIndex(e, TileSize));
                return;
            }
            if (e.IsRight)
            {
                TableCursor.Visible = false;
                GfxSelection.Visible = false;

                Point p = TilePixel(e, TileSize);
                TableSelectionVisible = true;
                TableSelection.Rectangle = new Rectangle(p.X, p.Y, TileSize, TileSize);
                TableSelectionPivot = TableSelection.Location;

                return;
            }
        }

        private void tableView_TileMouseMove(object sender, PixelPointerEventArgs e)
        {
            if (tableView.Image == null) return;
            Point tilePixel = TilePixel(e, TileSize);
            if (tilePixel == TableCursor.Rectangle.Location) return;
            if (!e.InImage) return;

            Point tileIndex = TileIndex(e, TileSize);
            ResetToolTips();

            TileTip.TileGFX = tableView.Image;
            TileTip.TileVal = tileTable[GetIndexFromLocation(tileIndex.X, tileIndex.Y)];
            TileTip.Shift = (int)numericUpDown_shift.Value;
            TileTip.PositionOnImage = tilePixel;

            TableCursor.Rectangle = new Rectangle(tilePixel.X, tilePixel.Y, selectedTilesSize.Width * TileSize, selectedTilesSize.Height * TileSize);

            if (e.Properties.IsLeftButtonPressed) PlaceTiles(tileIndex);
            else if (e.Properties.IsRightButtonPressed)
            {
                TableCursor.Visible = false;

                Size SelectionSize = new Size(
                    Math.Abs(tilePixel.X - TableSelectionPivot.X) + TileSize,
                    Math.Abs(tilePixel.Y - TableSelectionPivot.Y) + TileSize
                );
                Point SelectionPosition = new Point(
                    Math.Min(tilePixel.X, TableSelectionPivot.X),
                    Math.Min(tilePixel.Y, TableSelectionPivot.Y)
                );
                TableSelection.Rectangle = new Rectangle(SelectionPosition, SelectionSize);

                return;
            }

            TableCursor.Visible = true;
        }

        private void tableView_TileMouseUp(object sender, PixelPointerEventArgs e)
        {
            tableButtonDown = false;
            if (tableView.Image == null) return;

            TableCursor.Visible = true;

            if (latestActionGroup is not null)
            {
                // PORT-NOTE: the original also pushed groups without any action (click without a tile selection) which made
                // the undo list throw in GenericEditorActionGroup.ActionText.
                if (latestActionGroup.ActionCount > 0) AddActionNoDo(latestActionGroup);
                latestActionGroup = null;
            }

            if (TableSelectionVisible)
            {
                Point p = TilePixel(e, TileSize);
                SelectTilesFromTable();
                TableCursor.Rectangle = new Rectangle(p.X, p.Y, selectedTilesSize.Width * TileSize, selectedTilesSize.Height * TileSize);
            }
        }

        private void tableView_Scrolled(object sender, PixelPointerEventArgs e)
        {
            if (e.Ctrl)
            {
                if (e.Delta.Y > 0) updateTableZoom(tableZoomShift + 1);
                if (e.Delta.Y < 0) updateTableZoom(tableZoomShift - 1);
                e.Handled = true;
            }
        }
        #endregion


        #region ToolTips
        private void ResetToolTips(bool restart = true)
        {
            TableTimer.Stop();
            TileTip.RemoveAll();
            if (restart) TableTimer.Start();
        }

        private void panel_tableView_MouseLeave(object sender, PixelPointerEventArgs e) => ResetToolTips(false);

        private void TableTimer_Tick(object sender, EventArgs e) => ShowTableTooltip();

        /// <summary>Shows the tile info popup for the tile under the mouse (called by the tooltip timer; public for tests).</summary>
        public void ShowTableTooltip()
        {
            TableTimer.Stop();
            if (tableView == null || tableView.Image == null) return;
            if (tableButtonDown) return;
            if (!tableView.IsPointerOver) return;
            if (TileTip.TileGFX == null) return;

            TileTip.Show(tableView);
        }

        /// <summary>The tooltip shown over the tile table (null when hidden) – for tests.</summary>
        public Control TileTooltipContent => TileTip.Content;
        #endregion

        #region Import/Export
        /// <summary>Test hook: replaces the native "open file" dialog of the raw tile table import (null result = cancelled).</summary>
        public Func<string> OpenFileOverride { get; set; }
        /// <summary>Test hook: replaces the native "save file" dialogs of the tile table / image export (null result = cancelled).</summary>
        public Func<string> SaveFileOverride { get; set; }

        private void statusButton_import_Click(object sender, RoutedEventArgs e)
        {
            if (tableView.Image == null) return;

            string file = OpenFileOverride != null ? OpenFileOverride() : FileDialogs.OpenFile(this, "Import tile table", "All files (*.*)|*.*");
            if (file == null) return;

            try
            {
                byte[] temp = System.IO.File.ReadAllBytes(file);
                numOfTiles = temp.Length / 2;
                Array.Resize(ref tileTable, numOfTiles);
                Buffer.BlockCopy(temp, 0, tileTable, 0, temp.Length);
                Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Status.ChangeMade();
            Status.Save();
        }

        private void statusButton_export_Click(object sender, RoutedEventArgs e)
        {
            if (tableView.Image == null) return;

            string file = SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, "Export tile table", "All files (*.*)|*.*");
            if (file == null) return;

            ByteStream output = new ByteStream();
            for (int i = 0; i < numOfTiles; i++) output.Write16(tileTable[i]);

            output.Export(file);
        }

        private void btn_exportImg_Click(object sender, RoutedEventArgs e)
        {
            if (tableView.Image is null)
            {
                MessageBox.Show("Please load a Tile Table first.", "No Tile Table loaded", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string file = SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, "Export tile table image", "PNG files (*.png)|*.png", "tiletable.png");
            if (file == null) return;

            tableView.Image.Save(file);
        }
        #endregion
        #endregion

        #region Undo/Redo
        public void ClearUndoRedo()
        {
            UndoRedo = new();
            setUndoRedoButtons();
        }

        private void ChangeMade()
        {
            DrawTileTable((Bitmap)tableView.Image);
            tableView.Refresh();
            Status.ChangeMade();
        }

        public void AddActionNoDo(GenericEditorAction a)
        {
            UndoRedo.AddActionWithoutDo(a);
            setUndoRedoButtons();
        }

        private void Undo(bool bulk = false)
        {
            UndoRedo.Undo();
            setUndoRedoButtons();

            if (bulk) return;

            ChangeMade();
        }

        private void Redo(bool bulk = false)
        {
            UndoRedo.Redo();
            setUndoRedoButtons();

            if (bulk) return;

            ChangeMade();
        }

        private void PopulateUndoRedoList(MenuFlyout flyout, DropOutStack<GenericEditorAction> stack, bool undo)
        {
            int count = Math.Min(16, stack.Count);
            int lastIndex = stack.Count - 1;

            flyout.Items.Clear();
            for (int i = 0; i < count; i++)
            {
                var item = new MenuItem();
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
        }

        private void button_undo_ButtonClick(object sender, RoutedEventArgs e) => Undo();

        private void button_redo_ButtonClick(object sender, RoutedEventArgs e) => Redo();

        private void button_redo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_redo.Flyout, UndoRedo.RedoStack, false);

        private void button_undo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_undo.Flyout, UndoRedo.UndoStack, true);

        private void button_undo_DropDownItemClicked(object sender, RoutedEventArgs e)
        {
            int num = (int)((MenuItem)sender).Tag;
            for (int i = 0; i < num; i++) Undo(bulk: true);
            ChangeMade();
        }

        private void button_redo_DropDownItemClicked(object sender, RoutedEventArgs e)
        {
            int num = (int)((MenuItem)sender).Tag;
            for (int i = 0; i < num; i++) Redo(bulk: true);
            ChangeMade();
        }
        #endregion
    }
}
