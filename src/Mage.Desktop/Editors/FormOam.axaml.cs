using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using mage.Actions;
using mage.Actions.OamEditor;
using mage.Bookmarks;
using mage.Controls;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Bitmap = mage.Drawing.Bitmap;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace mage;

/// <summary>OAM editor: edits the frames / parts of a sprite OAM, with graphics + palette view, animation preview, import / export.</summary>
public partial class FormOam : Window
{
    // fields
    private GFX gfxObject;
    private Palette palette;
    private OAM oam;
    private Bitmap gfxImage;
    private VramObj vram;

    private List<GenericUndoRedo> UndoRedos = new();
    private GenericUndoRedo UndoRedo => UndoRedos[SelectedFrameIndex];
    private Status Status;
    private List<GenericEditorAction> GroupedActions;

    private bool loading;
    private bool loadingPart;

    private FormMain main;
    private ByteStream romStream;

    private DispatcherTimer animationTimer;

    // Drawables (rectangles drawn on top of the canvases)
    private class Drawable
    {
        private readonly Control owner;
        private Rectangle rectangle = Rectangle.Empty;
        private bool visible = true;
        public Drawable(Control owner, Rectangle rectangle, IPen pen, int indent = 0)
        {
            this.owner = owner;
            this.rectangle = rectangle;
            DrawPens = new List<IPen> { pen };
            Indent = indent;
        }
        public Rectangle Rectangle { get => rectangle; set { if (rectangle == value) return; rectangle = value; owner?.InvalidateVisual(); } }
        public bool Visible { get => visible; set { if (visible == value) return; visible = value; owner?.InvalidateVisual(); } }
        public List<IPen> DrawPens { get; }
        public int Indent { get; }
        public int X => Rectangle.X;
        public int Y => Rectangle.Y;
    }

    private static IPen MakePen(byte r, byte g, byte b, double width = 1, DashStyle dash = null)
        => new Pen(new SolidColorBrush(Avalonia.Media.Color.FromRgb(r, g, b)).ToImmutable(), width, dash);

    IPen partOutline = MakePen(0, 255, 255);
    IPen partOutlineHovered = MakePen(255, 165, 0);
    IPen partOutlineSelected = MakePen(255, 0, 0, 2);
    IPen CursorPen = MakePen(255, 0, 0);
    IPen SelectionPenWhite = MakePen(255, 255, 255, 1, new DashStyle(new double[] { 2, 3 }, 0));
    IPen SelectionPenBlack = MakePen(0, 0, 0, 1, new DashStyle(new double[] { 2, 3 }, 2));
    IPen OriginPen = MakePen(255, 255, 255);
    List<Drawable> partOutlines = new List<Drawable>();
    List<Drawable> oamDrawables = new List<Drawable>();
    Drawable MultiPartSelection;
    Drawable gfxSelection;
    Drawable gfxCursor;
    Drawable PaletteCursor;
    Drawable PaletteSelection;

    // Data for saving
    int originalOamOffset;
    int originalNumOfFrames;

    // Context menu related
    Point ContextMenuOpenedAt = Point.Empty;

    // Moving related
    Point? PartsStartLocation = null;
    Point? MouseStartLocation = null;
    // Set once the mouse has actually moved after pressing on a part, so a plain click doesn't move (or snap) it
    bool PartsDragStarted = false;

    // pointer tracking over the OAM view (replaces Cursor.Position / PointToClient of the original)
    private Point? lastOamPointerPixel = null;

    /// <summary>Test hooks: replace the native file dialogs (return a path or null).</summary>
    public Func<string> OpenFileOverride { get; set; }
    public Func<string> SaveFileOverride { get; set; }

    // zoom (shift: 100% = 0, 200% = 1, ...)
    private int gfxZoomShift = 0;
    private int oamZoomShift = 0;

    // properties
    private bool PlayingAnimation
    {
        get => playingAnimation;
        set
        {
            playingAnimation = value;
            image_playAnimation.Source = Icons.Get(playingAnimation ? "control_pause_blue" : "toolbar_test");

            // Disable/enable controls
            groupBox_part.IsEnabled = !playingAnimation;
            comboBox_Frame.IsEnabled = !playingAnimation;
            label_OAMFrame.IsEnabled = !playingAnimation;
            textBox_duration.IsEnabled = !playingAnimation;
            label_frameDuration.IsEnabled = !playingAnimation;
            button_addFrame.IsEnabled = !playingAnimation;
            button_removeFrame.IsEnabled = !playingAnimation;
            button_frameDown.IsEnabled = !playingAnimation;
            button_frameUp.IsEnabled = !playingAnimation;
            button_duplicate.IsEnabled = !playingAnimation;
            UpdateClipboardButtons();

            // Stop timer if needed
            if (playingAnimation) return;
            if (animationTimer == null) return;
            animationTimer.Stop();
        }
    }
    private bool playingAnimation = false;

    private bool ViewOrigin
    {
        get => viewOrigin;
        set
        {
            viewOrigin = value;
            button_viewOrigin.IsChecked = value;
            Program.Config.OamEditorViewOrigin = value;

            tileDisplay_oam.InvalidateVisual();
        }
    }
    private bool viewOrigin = true;

    private bool ViewPartOutline
    {
        get => viewPartOutline;
        set
        {
            viewPartOutline = value;
            button_viewOutline.IsChecked = value;
            Program.Config.OamEditorViewPartOutlines = value;

            foreach (Drawable d in partOutlines) d.Visible = value;
            tileDisplay_oam.InvalidateVisual();
        }
    }
    private bool viewPartOutline = false;

    private bool SnapParts
    {
        get => snapParts;
        set
        {
            snapParts = value;
            button_snap.IsChecked = value;
            Program.Config.OamEditorSnapParts = value;
        }
    }
    private bool snapParts;

    private bool ViewPalette
    {
        get => viewPalette;
        set
        {
            viewPalette = value;
            Program.Config.OamEditorViewPalette = value;
            button_viewPalette.IsChecked = value;
            panel_palette.IsVisible = value;
        }
    }
    private bool viewPalette = true;

    private bool ViewVram
    {
        get => viewVram;
        set
        {
            viewVram = value;
            Program.Config.OamEditorViewVram = value;
            button_viewVram.IsChecked = value;

            DrawImage();
        }
    }
    private bool viewVram = false;

    private bool LoadCommonGraphics
    {
        get => loadCommonGraphics;
        set
        {
            bool old = loadCommonGraphics == value;
            loadCommonGraphics = value;
            Program.Config.OamEditorLoadCommonGraphics = value;
            button_loadCommonGraphics.IsChecked = value;

            if (!loading)
            {
                DrawNewGFX();
                LoadPalette(0);
            }

            if (old) return;
            SelectedPaletteRow = Math.Clamp(SelectedPaletteRow + (value == true ? 8 : -8), 0, 15);

        }
    }
    private bool loadCommonGraphics = true;

    private int HoveredPartIndex
    {
        get => HoveredPartIndices.Count == 1 ? HoveredPartIndices[0] : -1;
        set
        {
            if (value < 0)
            {
                HoveredPartIndices = new();
                return;
            }
            HoveredPartIndices = new() { value };
        }
    }
    private List<int> HoveredPartIndices
    {
        get => hoveredPartIndices;
        set
        {
            hoveredPartIndices = value;
            if (oam != null) SetPartOutlines(SelectedFrame);
        }
    }
    private List<int> hoveredPartIndices = new();
    private bool HoveredParts => HoveredPartIndices?.Count > 0;

    private int SelectedPartIndex
    {
        get => SelectedPartIndices.Count == 1 ? SelectedPartIndices[0] : -1;
        set
        {
            if (value < 0)
            {
                SelectedPartIndices = new();
                return;
            }
            SelectedPartIndices = new() { value };
        }
    }
    private List<int> SelectedPartIndices
    {
        get => selectedPartIndices;
        set
        {
            selectedPartIndices = value;
            SelectedPartIndicesChanged();
        }
    }
    private List<int> selectedPartIndices = new();
    private bool SelectedParts => SelectedPartIndices?.Count > 0;
    private void AddSelectedPart(int val)
    {
        if (SelectedPartIndices is null) return;
        SelectedPartIndices.Add(val);
        SelectedPartIndicesChanged();
    }
    private void SelectedPartIndicesChanged()
    {
        comboBox_part.SelectedIndex = SelectedPartIndices.Count == 1 ? SelectedPartIndices[0] : -1; // Set part selection combobox depending on amount of selected parts
        if (oam != null) SetPartOutlines(SelectedFrame);

        button_removePart.IsEnabled = SelectedPartIndices.Count > 0;
        panel_partEditing.IsEnabled = SelectedPartIndices.Count > 0;
        UpdateClipboardButtons();
        HandleSelectedPartChanged(SelectedPartIndices);
    }

    private Point? MultiSelectPivot { get; set; } = null;
    private Point? OldMultiSelectPosition { get; set; } = null;

    private int SelectedPaletteRow
    {
        get => selectedPaletteRow;
        set
        {
            selectedPaletteRow = value;
            if (value == -1)
            {
                PaletteSelection.Visible = false;
                return;
            }

            PaletteSelection.Visible = true;
            PaletteSelection.Rectangle = new Rectangle(0, value * 17, 16 * 16 + 17, 17);
            if (!loading)
            {
                DrawImage();
            }
        }
    }
    private int selectedPaletteRow = 8;

    private int SelectedFrameIndex => comboBox_Frame.SelectedIndex;
    private OAM.Frame SelectedFrame => oam.Frames[comboBox_Frame.SelectedIndex];

    private DispatcherTimer KeyMovementDebounceTimer;
    private bool KeyDebounceWindowActive => KeyMovementDebounceTimer.IsEnabled;

    // constructor
    /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
    public FormOam() { InitializeComponent(); }

    // Offsets are null if no default could be found, in which case the user has to enter them
    public FormOam(FormMain main, int? gfxOffset, int? palOffset, int? oamOffset, bool compressed = true) : this()
    {
        this.main = main;
        this.romStream = ROM.Stream;

        // Creating Drawables (they need to exist before the settings are applied)
        MultiPartSelection = new Drawable(tileDisplay_oam, Rectangle.Empty, SelectionPenWhite) { Visible = false };
        MultiPartSelection.DrawPens.Add(SelectionPenBlack);
        gfxSelection = new Drawable(gfxView_gfx, Rectangle.Empty, SelectionPenWhite, 1) { Visible = false };
        gfxSelection.DrawPens.Add(SelectionPenBlack);
        gfxCursor = new Drawable(gfxView_gfx, Rectangle.Empty, CursorPen, 1) { Visible = false };

        //Palette Drawables
        PaletteCursor = new Drawable(paletteView, Rectangle.Empty, CursorPen, 1) { Visible = true };
        PaletteSelection = new Drawable(paletteView, Rectangle.Empty, SelectionPenWhite, 1) { Visible = true };
        PaletteSelection.DrawPens.Add(SelectionPenBlack);

        // canvas events (the TileDisplay events of the original)
        tileDisplay_oam.Overlay += OamOverlay;
        gfxView_gfx.Overlay += (s, e) => DrawDrawables(e, new[] { gfxSelection, gfxCursor });
        paletteView.Overlay += (s, e) => DrawDrawables(e, new[] { PaletteCursor, PaletteSelection });

        gfxView_gfx.PixelPointerMoved += gfxView_gfx_MouseMove;
        gfxView_gfx.PixelPointerPressed += gfxView_gfx_TileMouseDown;
        gfxView_gfx.PixelPointerWheelChanged += gfxView_gfx_Scrolled;
        paletteView.PixelPointerPressed += paletteView_TileMouseDown;
        paletteView.PixelPointerMoved += paletteView_TileMouseMove;
        tileDisplay_oam.PixelPointerPressed += oamView_oam_TileMouseDown;
        tileDisplay_oam.PixelPointerReleased += oamView_oam_TileMouseUp;
        tileDisplay_oam.PixelPointerMoved += oamView_oam_TileMouseMove;
        tileDisplay_oam.PixelPointerExited += (s, e) => lastOamPointerPixel = null;
        tileDisplay_oam.PixelPointerWheelChanged += oamView_oam_Scrolled;
        tileDisplay_oam.KeyDown += KeyPressed;
        tileDisplay_oam.ContextRequested += tileDisplay_oam_ContextRequested;
        Closing += FormOam_FormClosing;
        Opened += (s, e) => CenterOamView();

        // Load Settings
        ViewOrigin = Program.Config.OamEditorViewOrigin;
        ViewPartOutline = Program.Config.OamEditorViewPartOutlines;
        ViewPalette = Program.Config.OamEditorViewPalette;
        SnapParts = Program.Config.OamEditorSnapParts;
        UpdateGfxZoom(Program.Config.OamEditorGfxZoom);
        UpdateOamZoom(Program.Config.OamEditorOamZoom);

        loading = true;

        textBox_imageOffset.Text = gfxOffset.HasValue ? Hex.ToString(gfxOffset.Value) : "";
        textBox_palOffset.Text = palOffset.HasValue ? Hex.ToString(palOffset.Value) : "";
        textBox_oamOffset.Text = oamOffset.HasValue ? Hex.ToString(oamOffset.Value) : "";
        checkBox_compressed.IsChecked = compressed;

        //Event based
        textBox_duration.ValueChanged += textBox_duration_TextChanged;
        textBox_tile.ValueChanged += controlElements_changeMade;
        textBox_x.ValueChanged += controlElements_changeMade;
        textBox_y.ValueChanged += controlElements_changeMade;

        animationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        animationTimer.Tick += AnimationTimer_Tick;

        //Arrow key movement debounce timer
        KeyMovementDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        KeyMovementDebounceTimer.Tick += KeyMovementDebounceTimer_Tick;

        LoadCommonGraphics = true; // We don't want to draw/reload graphics during initalization so this must come after `loading = true`

        Status = StatusAdapter.Create(label_Status, button_save);

        loading = false;

        // Load the defaults without showing errors. Anything that can't be loaded is cleared,
        // so the editor opens empty and the user can enter their own values
        if (!DrawNewGFX(false)) textBox_imageOffset.Text = "";
        if (!LoadPalette(0, false)) textBox_palOffset.Text = "";
        if (!SetOAM(false)) textBox_oamOffset.Text = "";
        PopulateUndoRedoForFrames();
        UpdateOamControlsEnabled();
    }

    #region drawing helpers
    private void DrawDrawables(PixelCanvasOverlayEventArgs e, IEnumerable<Drawable> drawables)
    {
        foreach (Drawable d in drawables)
        {
            if (!d.Visible) continue;

            // Scale the rectangle to the zoom level (like TileDisplay.ScaleDrawable)
            Rectangle r = d.Rectangle;
            double s = e.Scale;
            Avalonia.Rect rect = new Avalonia.Rect(r.X * s, r.Y * s, Math.Max(0, r.Width * s - d.Indent), Math.Max(0, r.Height * s - d.Indent));
            foreach (IPen p in d.DrawPens)
            {
                // GDI+ outlines are centered on the pixel grid, mimic by drawing half a pixel inside
                Avalonia.Rect shown = rect.Deflate(0);
                if (d.Indent > 0) shown = new Avalonia.Rect(rect.X + 0.5, rect.Y + 0.5, Math.Max(0, rect.Width), Math.Max(0, rect.Height));
                e.Context.DrawRectangle(null, p, shown);
            }
        }
    }

    private void OamOverlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        if (ViewOrigin)
        {
            double s = e.Scale;
            e.Context.DrawLine(OriginPen, new Avalonia.Point(0, OAM.FrameOriginY * s), new Avalonia.Point(OAM.XPosRange * s, OAM.FrameOriginY * s));
            e.Context.DrawLine(OriginPen, new Avalonia.Point(OAM.FrameOriginX * s, 0), new Avalonia.Point(OAM.FrameOriginX * s, OAM.YPosRange * s));
        }
        DrawDrawables(e, oamDrawables);
        DrawDrawables(e, new[] { MultiPartSelection });
    }

    private void ChangePen(Drawable drawable, IPen pen)
    {
        drawable.DrawPens.Clear();
        drawable.DrawPens.Add(pen);
    }
    #endregion

    #region general
    private void Save()
    {
        if (oam == null)
        {
            MessageBox.Show("No OAM data to save.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Get the original frame pointers to find the old frame data
        List<int> originalFramePointers = new List<int>();
        for (int i = 0; i < originalNumOfFrames; i++)
        {
            originalFramePointers.Add(ROM.Stream.ReadPtr(originalOamOffset + 8 * i));
        }

        /// STEP 0: Mark unused frame lists as freespace
        for (int i = oam.NumFrames; i < originalNumOfFrames; i++)
        {
            int unusedFramePtr = originalFramePointers[i];
            if (ROM.Stream.GetPointers(unusedFramePtr).Count <= 1)
            {
                int unusedNumOfParts = ROM.Stream.Read16(unusedFramePtr);
                int unusedLength = 2 + unusedNumOfParts * 6;
                ROM.Stream.MarkFreeSpace(unusedFramePtr, unusedLength, 0);
            }
            // else: frame is still owned by different OAM
        }
        if (oam.NumFrames < originalNumOfFrames) originalNumOfFrames = oam.NumFrames;

        ByteStream BuildFrameData(OAM.Frame frame)
        {
            ByteStream frameData = new ByteStream();
            frameData.Write16((ushort)frame.numParts);
            foreach (OAM.Part part in frame.parts)
            {
                ushort[] partData = part.GetAttributes();
                frameData.Write16(partData[0]); // Attr0
                frameData.Write16(partData[1]); // Attr1
                frameData.Write16(partData[2]); // Attr2
            }
            return frameData;
        }

        /// STEP 1: SAVE FRAME DATA
        // Overlapping/old frame data
        List<int> newFramePointers = new List<int>();
        for (int i = 0; i < originalNumOfFrames; i++)
        {
            OAM.Frame frame = oam.Frames[i];
            int offset = originalFramePointers[i];
            int originalNumOfParts = ROM.Stream.Read16(offset);

            //Calculate length of old data
            int oldLength = 2 + originalNumOfParts * 6; // 2 for numParts, 6 for each part (3x16 bits)

            // Build frame data up
            ByteStream frameData = BuildFrameData(frame);

            int newOffset;
            if (ROM.Stream.GetPointers(offset).Count <= 1)
            {
                newOffset = offset;
                ROM.Stream.Write2(frameData, oldLength, ref newOffset, false);
            }
            else
            {
                newOffset = ROM.Stream.WriteNewData(frameData);
            }

            newFramePointers.Add(newOffset);
        }

        // New frame data
        for (int i = originalNumOfFrames; i < oam.NumFrames; i++)
        {
            OAM.Frame frame = oam.Frames[i];
            ByteStream frameData = BuildFrameData(frame);
            int writtenTo = ROM.Stream.WriteNewData(frameData);

            newFramePointers.Add(writtenTo);
        }

        /// STEP 3: SAVE FRAME POINTERS / FRAME LIST
        int oldPointerLength = originalNumOfFrames * 8 + 8;
        ByteStream framePointerData = new ByteStream();
        for (int i = 0; i < oam.NumFrames; i++)
        {
            framePointerData.WritePtr(newFramePointers[i]);
            framePointerData.Write32(oam.Frames[i].duration);
        }
        framePointerData.Write32(0);
        framePointerData.Write32(0); // 8 empty bytes to end the frame list
        int writeOffset = originalOamOffset;
        ROM.Stream.Write2(framePointerData, oldPointerLength, ref writeOffset, true);

        // Display message with the new offset
        if (writeOffset != originalOamOffset)
        {
            if (
                MessageBox.Show(
                    "OAM data needs to be repointed.\n\nDo you want to save the new location as a Bookmark?",
                    "Repointing required", MessageBoxButtons.YesNo, MessageBoxIcon.Information
                )
                != DialogResult.Yes
                || !BookmarkManager.RepointedDataCreateBookmark(originalOamOffset, writeOffset)
            )
            {
                MessageBox.Show($"OAM data was repointed to: {Hex.ToString(writeOffset)}", "Repointed OAM",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            Version.RepointedOAM(originalOamOffset, writeOffset);
            textBox_oamOffset.Text = Hex.ToString(writeOffset);
            SetOAM();
        }

        Status.Save();
    }

    private bool CheckUnsaved()
    {
        DialogResult result = MessageBox.Show("Do you want to save changes to the OAM?",
            "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    private void KeyboardMoved(Key key)
    {
        StartModifyingActionGroup();

        if (key == Key.Left) MoveSelectedParts(-1, 0);
        if (key == Key.Right) MoveSelectedParts(1, 0);
        if (key == Key.Up) MoveSelectedParts(0, -1);
        if (key == Key.Down) MoveSelectedParts(0, 1);

        KeyMovementDebounceTimer.Stop();
        KeyMovementDebounceTimer.Start();
    }

    private void KeyMovementDebounceTimer_Tick(object sender, EventArgs e)
    {
        KeyMovementDebounceTimer.Stop();
        FinishModifyingActionGroup();
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (oam == null) return;
        KeyModifiers mods = e.KeyModifiers;
        switch (e.Key)
        {
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
                KeyboardMoved(e.Key);
                e.Handled = true;
                break;

            case Key.X:
                e.Handled = true;
                if (mods == HotKeys.Primary)
                {
                    Cut();
                    break;
                }
                goto case Key.H;

            case Key.H:
                e.Handled = true;
                if (SelectedPartIndex == -1) break;
                checkBox_xFlip.IsChecked = !(checkBox_xFlip.IsChecked == true);
                break;

            case Key.C:
                if (mods != HotKeys.Primary) break;
                e.Handled = true;
                Copy();
                break;

            case Key.V:
                e.Handled = true;
                if (mods == HotKeys.Primary)
                {
                    Paste(true);
                    break;
                }
                goto case Key.Y;

            case Key.Y:
                e.Handled = true;
                if (SelectedPartIndex == -1) break;
                checkBox_yFlip.IsChecked = !(checkBox_yFlip.IsChecked == true);
                break;

            case Key.P:
                e.Handled = true;
                ViewPartOutline = !ViewPartOutline;
                break;

            case Key.O:
                e.Handled = true;
                ViewOrigin = !ViewOrigin;
                break;

            case Key.Z:
                e.Handled = true;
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

            case Key.Delete:
            case Key.Back:
                e.Handled = true;
                DeletePart();
                break;

            default:
                break;
        }
    }

    private void button_save_Click(object sender, RoutedEventArgs e) => Save();

    private void FormOam_FormClosing(object sender, WindowClosingEventArgs e)
    {
        PlayingAnimation = false;
        animationTimer?.Stop();
        KeyMovementDebounceTimer?.Stop();
        if (Status == null || !Status.UnsavedChanges) return;
        if (!CheckUnsaved()) e.Cancel = true;
    }
    #endregion

    #region ZOOM
    int maxZoom = 4;

    private void button_gfxZoomIn_Click(object sender, RoutedEventArgs e) => UpdateGfxZoom(gfxZoomShift + 1);
    private void button_gfxZoomOut_Click(object sender, RoutedEventArgs e) => UpdateGfxZoom(gfxZoomShift - 1);

    private void button_oamZoomIn_Click(object sender, RoutedEventArgs e) => UpdateOamZoom(oamZoomShift + 1);
    private void button_oamZoomOut_Click(object sender, RoutedEventArgs e) => UpdateOamZoom(oamZoomShift - 1);

    #endregion

    #region GFX
    /// <summary>
    /// Loads the graphics at the entered offset. Returns false if they could not be loaded.
    /// </summary>
    private bool DrawNewGFX(bool showErrors = true)
    {
        int offset;
        try
        {
            offset = Hex.ToInt(textBox_imageOffset.Text);
        }
        catch (Exception ex)
        {
            if (showErrors)
            {
                MessageBox.Show("The offset entered was not valid.\n\n" + ex.GetType().ToString() + '\n'
                        + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }
        int width = 32;

        GFX newGfx;
        if (checkBox_compressed.IsChecked == true)
        {
            try
            {
                int len = romStream.Read32(offset) >> 8;
                if (romStream.Read8(offset) != 0x10 || len == 0)
                {
                    throw new FormatException();
                }
                newGfx = new GFX(romStream, offset, width);
                if (newGfx.origLen == 0)
                {
                    throw new FormatException();
                }
            }
            catch
            {
                if (showErrors)
                {
                    MessageBox.Show("There are no compressed graphics at the given offset.",
                        "Compressed graphics error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return false;
            }
        }
        else
        {
            int height = 16;
            try
            {
                newGfx = new GFX(romStream, offset, width, height);
            }
            catch
            {
                if (showErrors)
                {
                    MessageBox.Show("The graphics could not be loaded from the given offset.",
                        "Graphics error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return false;
            }
        }
        gfxObject = newGfx;

        CreateVram(button_loadCommonGraphics.IsChecked == true);
        DrawFrame(comboBox_Frame.SelectedIndex);
        DrawImage();
        UpdateGfxZoom(gfxZoomShift);
        return true;
    }

    private void DrawImage()
    {
        if (gfxObject == null || vram == null) return;

        if (!ViewVram && LoadCommonGraphics) gfxImage = gfxObject.Draw4bpp(vram.palette, SelectedPaletteRow, true);
        else if (!ViewVram && !LoadCommonGraphics) gfxImage = gfxObject.Draw4bpp(vram.palette, SelectedPaletteRow, true);
        else if (ViewVram && !LoadCommonGraphics) gfxImage = gfxObject.Draw4bpp(vram.palette, SelectedPaletteRow, true); // A weird edge-case where this condition would render a blank Vram Viewer
        else gfxImage = vram.VramGFX.Draw15bpp(vram.palette, SelectedPaletteRow, true);
        gfxView_gfx.Image = gfxImage;
    }

    private void UpdateGfxZoom(int zoom)
    {
        zoom = Math.Clamp(zoom, 0, 4);
        gfxZoomShift = zoom;
        gfxView_gfx.Zoom = 1 << zoom;
        Program.Config.OamEditorGfxZoom = zoom;
        button_gfxZoomIn.IsEnabled = zoom < maxZoom;
        button_gfxZoomOut.IsEnabled = zoom > 0;
        label_gfxZoom.Text = $"{1 << zoom}00%";
    }

    private void button_viewPalette_Click(object sender, RoutedEventArgs e) => ViewPalette = button_viewPalette.IsChecked == true;
    private void button_viewVram_Click(object sender, RoutedEventArgs e) => ViewVram = button_viewVram.IsChecked == true;
    private void button_loadCommonGraphics_Click(object sender, RoutedEventArgs e) => LoadCommonGraphics = button_loadCommonGraphics.IsChecked == true;


    private void checkBox_compressed_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (!loading)
        {
            LoadPalette(0);
            DrawNewGFX();
        }
    }

    private int GfxTileOffset()
    {
        int offset = ViewVram ? 0 : 16;
        if (!ViewVram)
        {
            if (LoadCommonGraphics) offset = 16;
            else offset = 0;
        }
        return offset;
    }

    private void gfxView_gfx_MouseMove(object sender, PixelPointerEventArgs e)
    {
        const int tileSize = 8;
        Point tileIndex = new Point(e.X / tileSize, e.Y / tileSize);
        Point tilePixel = new Point(tileIndex.X * tileSize, tileIndex.Y * tileSize);
        int offset = GfxTileOffset();
        int tileNum = tileIndex.X + (tileIndex.Y + offset) * 32;
        statusLabel_coor.Text = Hex.ToString(tileNum);

        if (oam == null || SelectedPartIndex == -1)
        {
            gfxCursor.Visible = false;
            return;
        }
        OAM.Part selectedPart = SelectedFrame.parts[SelectedPartIndex];

        // Set Cursor
        gfxCursor.Visible = true;
        gfxCursor.Rectangle = new Rectangle(
            tilePixel.X,
            tilePixel.Y,
            selectedPart.Dimensions.Width,
            selectedPart.Dimensions.Height
        );
    }

    private void gfxView_gfx_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if ((e.Modifiers & KeyModifiers.Control) == KeyModifiers.Control)
        {
            if (e.Delta.Y > 0) UpdateGfxZoom(gfxZoomShift + 1);
            if (e.Delta.Y < 0) UpdateGfxZoom(gfxZoomShift - 1);
            e.Handled = true;
        }
    }

    private void gfxView_gfx_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        const int tileSize = 8;
        int offset = GfxTileOffset();
        int tileNum = e.X / tileSize + (e.Y / tileSize + offset) * 32;

        if (SelectedPartIndex == -1) return;
        textBox_tile.Text = Hex.ToString(tileNum);
    }
    #endregion

    #region PAL
    private void DrawPalette()
    {
        CreateVram(button_loadCommonGraphics.IsChecked == true);
        if (vram == null) return;

        paletteView.Image = vram.palette.Draw(16, 0, 16, 0);
        DrawFrame(comboBox_Frame.SelectedIndex);
    }

    /// <summary>
    /// Loads the palette at the entered offset. Returns false if it could not be loaded.
    /// </summary>
    private bool LoadPalette(int diff, bool showErrors = true)
    {
        try
        {
            int offset = Hex.ToInt(textBox_palOffset.Text);
            if (diff != 0)
            {
                offset += diff;
                textBox_palOffset.Text = Hex.ToString(offset);
            }

            // The amount of rows depends on the graphics. Without any loaded, the palette still loads and is picked up once they are
            int count = checkBox_compressed.IsChecked != true || gfxObject == null ? 8 : (gfxObject.height / 2);

            palette = new Palette(romStream, offset, count);
            CreateVram(button_loadCommonGraphics.IsChecked == true);
            DrawImage();
            DrawPalette();
            return true;
        }
        catch (Exception ex)
        {
            if (showErrors)
            {
                MessageBox.Show("The offset entered was not valid.\n\n" + ex.GetType().ToString() + '\n'
                        + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }
    }

    private void button_increasePalette_Click(object sender, RoutedEventArgs e) => LoadPalette(32);
    private void button_decreasePalette_Click(object sender, RoutedEventArgs e) => LoadPalette(-32);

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

    private void paletteView_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        const int tileSize = 17;
        int tilePixelY = e.Y / tileSize * tileSize;
        if (PaletteCursor.Y == tilePixelY) return;
        PaletteCursor.Visible = true;
        PaletteCursor.Rectangle = new Rectangle(0, Math.Min(tilePixelY, 17 * 15), 16 * 16 + 17, 17);

    }

    private void paletteView_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        const int tileSize = 17;
        PaletteCursor.Visible = false;
        // PORT-NOTE: the original could select the non existing row 16 when clicking the grid line below the last row
        SelectedPaletteRow = Math.Clamp(e.Y / tileSize, 0, 15);
    }

    #endregion

    #region OAM
    private void UpdateOamZoom(int zoom)
    {
        zoom = Math.Clamp(zoom, 0, 4);
        if (zoom == oamZoomShift) return;

        oamZoomShift = zoom;
        tileDisplay_oam.Zoom = 1 << zoom;
        Program.Config.OamEditorOamZoom = zoom;
        button_oamZoomIn.IsEnabled = zoom < maxZoom;
        button_oamZoomOut.IsEnabled = zoom > 0;
        label_oamZoom.Text = $"{1 << zoom}00%";

        //Update Pen Width
        switch (zoom)
        {
            case 0:
            case 1:
                partOutlineSelected = MakePen(255, 0, 0, 2);
                break;
            case 2:
                partOutlineSelected = MakePen(255, 0, 0, 3);
                break;
            case 3:
            case 4:
                partOutlineSelected = MakePen(255, 0, 0, 4);
                break;
        }
        if (oam != null) SetPartOutlines(SelectedFrame);

        // Center view
        Dispatcher.UIThread.Post(CenterOamView, DispatcherPriority.Loaded);
    }

    private void CenterOamView()
    {
        double x = Math.Max(0, (panel_oam.Extent.Width - panel_oam.Viewport.Width) / 2);
        double y = Math.Max(0, (panel_oam.Extent.Height - panel_oam.Viewport.Height) / 2);
        panel_oam.Offset = new Avalonia.Vector(x, y);
    }

    private void button_go_Click(object sender, RoutedEventArgs e)
    {
        if (Status.UnsavedChanges && !CheckUnsaved())
        {
            return;
        }

        Status.LoadNew();
        DrawNewGFX();
        LoadPalette(0);
        SetOAM();
        PopulateUndoRedoForFrames();
        setUndoRedoButtons();
    }

    /// <summary>
    /// Loads the OAM at the entered offset. Returns false if there is no valid OAM there.
    /// </summary>
    private bool SetOAM(bool showErrors = true)
    {
        PlayingAnimation = false;
        try
        {
            int offset = Hex.ToInt(textBox_oamOffset.Text);
            OAM newOam = new OAM(offset);
            if (newOam.NumFrames <= 0) throw new FormatException();
            oam = newOam;

            originalOamOffset = offset;
            originalNumOfFrames = oam.NumFrames;

            //Populate frame selection
            SetFrameSelectionCombobox();
            comboBox_Frame.SelectedIndex = 0;

            UpdateOamControlsEnabled();
            return true;
        }
        catch
        {
            if (showErrors)
            {
                MessageBox.Show("No valid OAM found.", "Invalid OAM", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            ClearOam();
            return false;
        }
    }

    // Removes the loaded OAM, leaving the editor empty
    private void ClearOam()
    {
        oam = null;

        loading = true;
        comboBox_Frame.Items.Clear();
        comboBox_part.Items.Clear();
        loading = false;

        SelectedPartIndices = new();
        oamDrawables.Clear();
        partOutlines.Clear();
        tileDisplay_oam.Image = null;
        tileDisplay_oam.InvalidateVisual();
        UpdateOamControlsEnabled();
    }

    // Everything that edits the OAM needs one to be loaded
    private void UpdateOamControlsEnabled()
    {
        bool hasOam = oam != null;
        groupBox_oam.IsEnabled = hasOam;
        groupBox_part.IsEnabled = hasOam;
        groupBox_oamDisplay.IsEnabled = hasOam;
    }

    private void CreateVram(bool loadCommonGraphics)
    {
        // Nothing to show until both graphics and palette are loaded
        if (gfxObject == null || palette == null) return;

        vram = new VramObj(gfxObject, palette, loadCommonGraphics);
    }

    private void DrawFrame(int frameNumber)
    {
        if (oam == null || vram == null) return;
        if (frameNumber < 0 || frameNumber >= oam.NumFrames) return;
        Bitmap frame = oam.DrawReal(vram.objTiles, vram.palette, 0, frameNumber);
        tileDisplay_oam.Image = frame;

        // Display Part boxes
        SetPartOutlines(SelectedFrame);
    }

    private void SetPartOutlines(OAM.Frame frame)
    {
        partOutlines.Clear();
        oamDrawables.Clear();

        List<Drawable> hovered = new();
        List<Drawable> selected = new();

        // Register
        for (int i = frame.parts.Count - 1; i >= 0; i--)
        {
            OAM.Part p = frame.parts[i];
            Size s = p.Dimensions;
            Rectangle r = new Rectangle(p.xPos + OAM.FrameOriginX, p.yPos + OAM.FrameOriginY, s.Width, s.Height);

            Drawable outline = new(tileDisplay_oam, r, partOutline)
            {
                Visible = ViewPartOutline,
            };

            if (SelectedPartIndices.Contains(i))
            {
                ChangePen(outline, partOutlineSelected);
                outline.Visible = true;
                selected.Add(outline);
                continue;
            }
            if (HoveredPartIndices.Contains(i))
            {
                ChangePen(outline, partOutlineHovered);
                outline.Visible = true;
                hovered.Add(outline);
                continue;
            }

            partOutlines.Add(outline);
            oamDrawables.Add(outline);
        }

        // Add hovered and selected now for proper Z ordering
        foreach (var d in hovered)
        {
            partOutlines.Add(d);
            oamDrawables.Add(d);
        }
        foreach (var d in selected)
        {
            partOutlines.Add(d);
            oamDrawables.Add(d);
        }

        tileDisplay_oam.InvalidateVisual();
    }

    private void SetTimerInterval(int frame)
    {
        OAM.Frame f = oam.Frames[frame];
        int timeInMs = (int)(16.67f * f.duration);
        animationTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, timeInMs));
    }

    private void SetFrameSelectionCombobox()
    {
        int old = SelectedFrameIndex;

        comboBox_Frame.Items.Clear();
        for (int i = 0; i < oam.NumFrames; i++) comboBox_Frame.Items.Add(i);
        if (old >= 0 && old < comboBox_Frame.Items.Count) comboBox_Frame.SelectedIndex = old;
        else comboBox_Frame.SelectedIndex = oam.NumFrames - 1;
    }

    private void PopulateUndoRedoForFrames()
    {
        UndoRedos.Clear();
        if (oam == null) return;

        for (int i = 0; i < oam.NumFrames; i++)
        {
            UndoRedos.Add(new());
        }
    }

    private void SetPartSelectionCombobox()
    {
        int old = SelectedPartIndex;

        comboBox_part.Items.Clear();
        for (int i = 0; i < oam.Frames[comboBox_Frame.SelectedIndex].parts.Count; i++) comboBox_part.Items.Add(Hex.ToString(i));
        if (old >= 0 && old < comboBox_part.Items.Count) comboBox_part.SelectedIndex = old;
    }

    private void comboBox_Frame_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading) return;
        // the selection is -1 while the item list is rebuilt (the WinForms combo box did not report that)
        if (oam == null || comboBox_Frame.SelectedIndex < 0) return;
        DrawFrame(comboBox_Frame.SelectedIndex);
        loading = true;
        textBox_duration.Text = Hex.ToString(oam.Frames[comboBox_Frame.SelectedIndex].duration);
        loading = false;
        SelectedPartIndex = -1;

        // Enable/disable move buttons
        if (!playingAnimation)
        {
            button_frameDown.IsEnabled = oam.Frames.Count > 1 && SelectedFrameIndex != oam.Frames.Count - 1;
            button_frameUp.IsEnabled = oam.Frames.Count > 1 && SelectedFrameIndex != 0;
        }

        //if (playingAnimation) return;
        SetPartSelectionCombobox();

        if (UndoRedos.Count <= 0) return;
        setUndoRedoButtons();
    }

    private void button_playAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null) return;
        PlayingAnimation = !PlayingAnimation;
        setUndoRedoButtons();
        if (!PlayingAnimation) return;

        SetTimerInterval(comboBox_Frame.SelectedIndex);
        animationTimer.Start();
    }

    /// <summary>Advances the animation preview by one frame (the animation timer tick). Public for tests.</summary>
    public void AnimationTimer_Tick(object sender, EventArgs e)
    {
        if (oam == null) return;
        comboBox_Frame.SelectedIndex = (comboBox_Frame.SelectedIndex + 1) % oam.NumFrames;
        SetTimerInterval(comboBox_Frame.SelectedIndex);
    }

    private void button_viewOrigin_Click(object sender, RoutedEventArgs e) => ViewOrigin = button_viewOrigin.IsChecked == true;

    private void button_viewOutline_Click(object sender, RoutedEventArgs e) => ViewPartOutline = button_viewOutline.IsChecked == true;

    private void button_snap_Click(object sender, RoutedEventArgs e) => SnapParts = button_snap.IsChecked == true;

    #region FRAME EDITING
    private void AddFrame(OAM.Frame frame)
    {
        oam.Frames.Add(frame);
        oam.NumFrames++;
        UndoRedos.Add(new());
        SetFrameSelectionCombobox();
        comboBox_Frame.SelectedIndex = oam.NumFrames - 1;
        Status.ChangeMade();
    }
    private void button_addFrame_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null) return;
        AddFrame(OAM.Frame.Empty);
    }
    private void button_duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null || SelectedFrameIndex < 0) return;
        // Create copy of frame
        OAM.Frame copy = OAM.Frame.Empty;
        copy.duration = SelectedFrame.duration;
        copy.numParts = SelectedFrame.numParts;
        foreach (OAM.Part part in SelectedFrame.parts) copy.parts.Add(part);

        AddFrame(copy);
    }
    private void button_removeFrame_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null || SelectedFrameIndex == -1) return;
        if (oam.NumFrames <= 1)
        {
            MessageBox.Show("Cannot remove the last frame.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        oam.Frames.RemoveAt(SelectedFrameIndex);
        oam.NumFrames--;
        UndoRedos.RemoveAt(SelectedFrameIndex);
        SetFrameSelectionCombobox();
        Status.ChangeMade();
    }

    private void textBox_duration_TextChanged(object sender, EventArgs e)
    {
        if (loading || oam == null || SelectedFrameIndex == -1) return;

        // Validate duration input
        try
        {
            int duration = Hex.ToByte(textBox_duration.Text);
            if (duration <= 0 || duration > 0xFF)
            {
                throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be between 1 and 0xFF.");
            }

            OAM.Frame frame = SelectedFrame;
            frame.duration = duration;
            oam.Frames[SelectedFrameIndex] = frame;
            Status.ChangeMade();
        }
        catch { }
    }

    private void SwapFrames(int oldIndex, int newIndex)
    {
        // Swap frames
        OAM.Frame frameTemp = oam.Frames[oldIndex];
        oam.Frames[oldIndex] = oam.Frames[newIndex];
        oam.Frames[newIndex] = frameTemp;

        // Swap UndoRedos
        var undoNew = UndoRedos[oldIndex];
        var undoOld = UndoRedos[newIndex];
        UndoRedos[oldIndex] = undoOld;
        UndoRedos[newIndex] = undoNew;

        // Update UndoRedo frame indices
        UpdateActionStackFrameIndex(undoNew.UndoStack, newIndex);
        UpdateActionStackFrameIndex(undoNew.RedoStack, newIndex);
        UpdateActionStackFrameIndex(undoOld.UndoStack, oldIndex);
        UpdateActionStackFrameIndex(undoOld.RedoStack, oldIndex);

    }
    private void button_frameUp_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null || SelectedFrameIndex <= 0) return;

        SwapFrames(SelectedFrameIndex, SelectedFrameIndex - 1);

        // Update selection
        comboBox_Frame.SelectedIndex--;
        Status.ChangeMade();
    }
    private void button_frameDown_Click(object sender, RoutedEventArgs e)
    {
        if (oam == null || SelectedFrameIndex >= oam.NumFrames - 1) return;

        SwapFrames(SelectedFrameIndex, SelectedFrameIndex + 1);

        // Update selection
        comboBox_Frame.SelectedIndex++;
        Status.ChangeMade();
    }
    #endregion

    #region PART EDITING
    private int FindPart(OAM.Frame frame, int pixelX, int pixelY)
    {
        Point position = new Point(
            pixelX - OAM.FrameOriginX,
            pixelY - OAM.FrameOriginY
        );

        for (int i = 0; i < frame.parts.Count; i++)
        {
            OAM.Part p = frame.parts[i];
            if (p.Area.Contains(position)) return i;
        }

        return -1;
    }

    private List<int> FindParts(OAM.Frame frame, Rectangle region)
    {
        // Normalize rectangle
        region = new(
            region.X - OAM.FrameOriginX,
            region.Y - OAM.FrameOriginY,
            region.Width,
            region.Height
        );

        List<int> parts = new();
        for (int i = 0; i < frame.parts.Count; i++)
        {
            var p = frame.parts[i];
            if (region.Contains(p.Area)) parts.Add(i);
        }
        return parts;
    }

    private bool CheckPartHovered(OAM.Part part, int pixelX, int pixelY)
    {
        Point position = new Point(
            pixelX - OAM.FrameOriginX,
            pixelY - OAM.FrameOriginY
        );
        return part.Area.Contains(position);
    }

    #region Z-Ordering Parts
    private enum ReorderMode { ToFront, Forward, Backward, ToBack }

    /// <summary>
    /// Computes the new part order after moving the selected parts.
    /// Index 0 is the front. Returns order[newIndex] = oldIndex, or null if nothing would change.
    /// The selected parts keep their relative order, as do the unselected ones.
    /// </summary>
    private int[] ComputeReorder(ReorderMode mode)
    {
        int count = SelectedFrame.parts.Count;
        HashSet<int> selected = new(SelectedPartIndices.Where(i => i >= 0 && i < count));
        if (selected.Count == 0) return null;

        List<int> order = Enumerable.Range(0, count).ToList();
        switch (mode)
        {
            case ReorderMode.ToFront:
                order = order.Where(selected.Contains).Concat(order.Where(i => !selected.Contains(i))).ToList();
                break;
            case ReorderMode.ToBack:
                order = order.Where(i => !selected.Contains(i)).Concat(order.Where(selected.Contains)).ToList();
                break;
            case ReorderMode.Forward:
                // Each selected part swaps with the unselected part in front of it.
                // Parts already at the front (or stacked against it) stay in place.
                for (int i = 1; i < count; i++)
                {
                    if (selected.Contains(order[i]) && !selected.Contains(order[i - 1]))
                        (order[i], order[i - 1]) = (order[i - 1], order[i]);
                }
                break;
            case ReorderMode.Backward:
                for (int i = count - 2; i >= 0; i--)
                {
                    if (selected.Contains(order[i]) && !selected.Contains(order[i + 1]))
                        (order[i], order[i + 1]) = (order[i + 1], order[i]);
                }
                break;
        }

        bool changed = false;
        for (int i = 0; i < count; i++)
        {
            if (order[i] != i) { changed = true; break; }
        }
        return changed ? order.ToArray() : null;
    }

    private void ReorderParts(ReorderMode mode)
    {
        if (oam == null) return;
        int[] order = ComputeReorder(mode);
        if (order is null) return;

        List<OAM.Part> oldParts = new(SelectedFrame.parts);
        HashSet<int> selected = new(SelectedPartIndices);

        OamActionGroup group = new("Reordered Parts");
        List<int> newSelection = new();
        for (int i = 0; i < order.Length; i++)
        {
            if (selected.Contains(order[i])) newSelection.Add(i);
            if (order[i] == i) continue;
            group.AddAction(new ModifyOamPartAction(oam, SelectedFrameIndex, i, oldParts[order[i]], "Reordered Parts"));
        }
        group.Do();
        AddAction(group);

        // Keep the same parts selected at their new positions
        SelectedPartIndices = newSelection;

        DrawFrame(SelectedFrameIndex);
        Status.ChangeMade();
    }

    // Right click on the OAM view (the WinForms ContextMenuStrip assignment + Opening events)
    private void tileDisplay_oam_ContextRequested(object sender, ContextRequestedEventArgs e)
    {
        e.Handled = true;
        if (oam == null || PlayingAnimation) return;
        ContextMenu menu = ShowOamContextMenu();
        menu?.Open(tileDisplay_oam);
    }

    /// <summary>Prepares the context menu for the current selection (the Opening events of the original) and returns it, or null if none should open.</summary>
    private ContextMenu ShowOamContextMenu()
    {
        if (SelectedParts)
        {
            if (!contextMenu_oam_Opening()) return null;
            return contextMenu_oam;
        }
        contextMenu_oamNoSelection_Opening();
        return contextMenu_oamNoSelection;
    }

    private bool contextMenu_oam_Opening()
    {
        if (!SelectedParts)
        {
            return false;
        }

        button_pasteCtx.IsEnabled = ClipboardHasParts();

        // Only enable reordering options that would actually change the part order
        button_toFront.IsEnabled = ComputeReorder(ReorderMode.ToFront) is not null;
        button_toBack.IsEnabled = ComputeReorder(ReorderMode.ToBack) is not null;
        button_layerDown.IsEnabled = ComputeReorder(ReorderMode.Backward) is not null;
        button_layerUp.IsEnabled = ComputeReorder(ReorderMode.Forward) is not null;
        return true;
    }
    private void button_toFront_Click(object sender, RoutedEventArgs e) => ReorderParts(ReorderMode.ToFront);
    private void button_layerUp_Click(object sender, RoutedEventArgs e) => ReorderParts(ReorderMode.Forward);
    private void button_layerDown_Click(object sender, RoutedEventArgs e) => ReorderParts(ReorderMode.Backward);
    private void button_toBack_Click(object sender, RoutedEventArgs e) => ReorderParts(ReorderMode.ToBack);
    #endregion

    #region Adding / Removing
    private void button_addPart_Click(object sender, RoutedEventArgs e) => AddPart(0, 0);
    private void button_addPartHere_Click(object sender, RoutedEventArgs e) => AddPart(ContextMenuOpenedAt.X - OAM.FrameOriginX, ContextMenuOpenedAt.Y - OAM.FrameOriginY);
    private void AddPart(int x, int y)
    {
        if (oam == null) return;
        if (SelectedFrame.parts.Count == 0xFF)
        {
            MessageBox.Show("Cannot add more parts to this frame, maximum reached (0xFF).", "Maximum Parts Reached", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        OAM.Frame newFrame = SelectedFrame;

        OAM.Part p = OAM.Part.Empty;
        p.tileNum = 0x200;
        p.palRow = 0x8;
        p.xPos = x;
        p.yPos = y;

        AddOamPartAction a = new(oam, SelectedFrameIndex, p, 0)
        {
            DoUndoRun = AddedPart
        };
        a.Do();
        AddAction(a);

        DrawFrame(SelectedFrameIndex);
        SelectedPartIndex = 0;
    }
    private void AddedPart()
    {
        SelectedPartIndex = -1;
        SetPartSelectionCombobox();
    }

    private void button_removePart_Click(object sender, RoutedEventArgs e) => DeletePart();
    private void DeletePart(string actionText = null)
    {
        if (oam == null || !SelectedParts) return;

        // Single
        if (SelectedPartIndices.Count == 1 && actionText is null)
        {
            RemoveOamPartAction a = new(oam, SelectedFrameIndex, SelectedPartIndex)
            {
                DoUndoRun = DeletedPart
            };
            a.Do();
            AddAction(a);
            DrawFrame(SelectedFrameIndex);
            return;
        }

        // Multi
        OamActionGroup group = new(actionText)
        {
            DoUndoRun = DeletedPart
        };
        foreach (int index in SelectedPartIndices.OrderByDescending(i => i))
        {
            RemoveOamPartAction a = new(oam, SelectedFrameIndex, index);
            group.AddAction(a);
        }
        group.Do();
        AddAction(group);
        DrawFrame(SelectedFrameIndex);
    }
    private void DeletedPart()
    {
        SelectedPartIndex = -1;
        SetPartSelectionCombobox();
    }
    #endregion

    #region Copy/Paste
    // PORT-NOTE: the original put the parts as JSON into a custom clipboard format (Clipboard.SetDataAsJson). Custom clipboard formats are not
    // portable, so the same JSON is stored as text with this marker in front.
    private const string ClipboardFormat = "MageOamEditor_Parts";
    private const string ClipboardPrefix = ClipboardFormat + ":";

    // OAM.Part uses public fields, which System.Text.Json ignores, so parts are wrapped for the clipboard
    private class ClipboardPart
    {
        public ClipboardPart() { }
        public ClipboardPart(OAM.Part part)
        {
            XPos = part.xPos;
            YPos = part.yPos;
            Shape = part.shape;
            Flip = part.flip;
            Size = part.size;
            TileNum = part.tileNum;
            PalRow = part.palRow;
        }

        public int XPos { get; set; }
        public int YPos { get; set; }
        public int Shape { get; set; }
        public int Flip { get; set; }
        public int Size { get; set; }
        public int TileNum { get; set; }
        public int PalRow { get; set; }

        public OAM.Part Unpack()
        {
            OAM.Part part = OAM.Part.Empty;
            part.xPos = XPos;
            part.yPos = YPos;
            part.shape = Shape;
            part.flip = Flip;
            part.size = Size;
            part.tileNum = TileNum;
            part.palRow = PalRow;
            return part;
        }
    }

    private class ClipboardParts
    {
        public ClipboardParts() { }
        public ClipboardParts(List<OAM.Part> input) => Parts = input.Select(p => new ClipboardPart(p)).ToArray();

        public ClipboardPart[] Parts { get; set; } = [];

        public List<OAM.Part> Unpack() => Parts.Select(p => p.Unpack()).ToList();
    }

    private List<OAM.Part> CopyParts()
    {
        // Ascending index order keeps the Z order of the copied parts
        return SelectedPartIndices.Distinct().OrderBy(i => i).Select(i => SelectedFrame.parts[i]).ToList();
    }

    private void CopyPartsToClipboard(List<OAM.Part> parts)
    {
        try { ClipboardService.SetText(ClipboardPrefix + JsonSerializer.Serialize(new ClipboardParts(parts))); }
        catch (Exception)
        {
            MessageBox.Show("Clipboard is busy. Please try copying again.");
        }
    }

    private bool ClipboardHasParts()
    {
        try
        {
            string text = ClipboardService.GetText();
            return text != null && text.StartsWith(ClipboardPrefix, StringComparison.Ordinal);
        }
        catch { return false; }
    }

    private List<OAM.Part> PartsFromClipboard()
    {
        if (!ClipboardHasParts()) return null;

        try
        {
            string text = ClipboardService.GetText();
            ClipboardParts pastedParts = JsonSerializer.Deserialize<ClipboardParts>(text.Substring(ClipboardPrefix.Length));
            if (pastedParts != null) return pastedParts.Unpack();
        }
        catch (JsonException) { }
        catch (Exception)
        {
            MessageBox.Show("Clipboard is busy. Please try pasting again.");
        }

        return null;
    }

    private static Rectangle GetPartsArea(List<OAM.Part> parts)
    {
        Rectangle area = parts[0].Area;
        foreach (OAM.Part p in parts) area = Rectangle.Union(area, p.Area);
        return area;
    }

    // Returns the top left of the pasted parts' area, in frame coordinates
    // `centerAt` is a position in the OAM view (as given by the pixel position of the pointer events), which takes priority over the mouse
    private Point FindIdealPasteLocation(bool pressedButton, Size size, Point? centerAt = null)
    {
        if (centerAt is not null)
        {
            return new Point(
                centerAt.Value.X - OAM.FrameOriginX - size.Width / 2,
                centerAt.Value.Y - OAM.FrameOriginY - size.Height / 2
            );
        }

        // Center on the mouse if it is hovering over the view
        if (!pressedButton && lastOamPointerPixel is not null && tileDisplay_oam.IsPointerOver)
        {
            return new Point(
                lastOamPointerPixel.Value.X - OAM.FrameOriginX - size.Width / 2,
                lastOamPointerPixel.Value.Y - OAM.FrameOriginY - size.Height / 2
            );
        }

        // Otherwise center in the visible part of the view
        int xCenter = (int)(panel_oam.Offset.X + panel_oam.Viewport.Width / 2) >> oamZoomShift;
        int yCenter = (int)(panel_oam.Offset.Y + panel_oam.Viewport.Height / 2) >> oamZoomShift;
        return new Point(
            xCenter - OAM.FrameOriginX - size.Width / 2,
            yCenter - OAM.FrameOriginY - size.Height / 2
        );
    }

    // Moves the parts by the offset, as far as the position ranges of OAM allow
    private static List<OAM.Part> OffsetParts(List<OAM.Part> parts, Point offset)
    {
        int xMin = parts.Min(p => p.xPos), xMax = parts.Max(p => p.xPos);
        int yMin = parts.Min(p => p.yPos), yMax = parts.Max(p => p.yPos);
        int dx = Math.Clamp(offset.X, -OAM.FrameOriginX - xMin, OAM.FrameOriginX - 1 - xMax);
        int dy = Math.Clamp(offset.Y, -OAM.FrameOriginY - yMin, OAM.FrameOriginY - 1 - yMax);

        List<OAM.Part> moved = new(parts.Count);
        foreach (OAM.Part p in parts)
        {
            OAM.Part part = p;
            part.xPos += dx;
            part.yPos += dy;
            moved.Add(part);
        }
        return moved;
    }

    private void Copy()
    {
        if (oam is null || PlayingAnimation || !SelectedParts) return;
        CopyPartsToClipboard(CopyParts());
    }

    private void Cut()
    {
        if (oam is null || PlayingAnimation || !SelectedParts) return;
        CopyPartsToClipboard(CopyParts());
        FinishModifyingActionGroup();
        DeletePart("Cut Parts");
    }

    private void Paste(bool throughShortcut = false, Point? at = null)
    {
        if (oam is null || PlayingAnimation) return;

        List<OAM.Part> pasteParts = PartsFromClipboard();
        if (pasteParts is null || pasteParts.Count == 0) return;

        if (SelectedFrame.parts.Count + pasteParts.Count > 0xFF)
        {
            MessageBox.Show("Cannot paste, this would exceed the maximum amount of parts in a frame (0xFF).", "Maximum Parts Reached", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Rectangle area = GetPartsArea(pasteParts);
        Point pastePoint = FindIdealPasteLocation(!throughShortcut, area.Size, at);
        pasteParts = OffsetParts(pasteParts, new Point(pastePoint.X - area.X, pastePoint.Y - area.Y));

        FinishModifyingActionGroup();

        // Insert at the front, keeping the copied Z order
        OamActionGroup group = new("Paste Parts") { DoUndoRun = AddedPart };
        for (int i = 0; i < pasteParts.Count; i++)
            group.AddAction(new AddOamPartAction(oam, SelectedFrameIndex, pasteParts[i], i));
        group.Do();
        AddAction(group);

        DrawFrame(SelectedFrameIndex);
        SelectedPartIndices = Enumerable.Range(0, pasteParts.Count).ToList();
    }

    private void UpdateClipboardButtons()
    {
        button_cut.IsEnabled = SelectedParts && !PlayingAnimation;
        button_copy.IsEnabled = SelectedParts && !PlayingAnimation;
        button_paste.IsEnabled = !PlayingAnimation;
    }

    private void button_cut_Click(object sender, RoutedEventArgs e) => Cut();

    private void button_copy_Click(object sender, RoutedEventArgs e) => Copy();

    private void button_paste_Click(object sender, RoutedEventArgs e) => Paste();

    // Context menu paste, places the parts where the menu was opened
    private void button_pasteHere_Click(object sender, RoutedEventArgs e) => Paste(at: ContextMenuOpenedAt);

    private void contextMenu_oamNoSelection_Opening()
    {
        button_pasteHere.IsEnabled = ClipboardHasParts();
    }
    #endregion

    private void ResetPartData()
    {
        textBox_tile.Text = string.Empty;
        comboBox_palette.SelectedIndex = -1;
        textBox_x.Text = string.Empty;
        textBox_y.Text = string.Empty;
        checkBox_xFlip.IsChecked = false;
        checkBox_yFlip.IsChecked = false;
        comboBox_size.SelectedIndex = -1;
    }

    private Rectangle GetMultiPartArea()
    {
        Rectangle? area = null;
        foreach (int index in SelectedPartIndices)
        {
            OAM.Part p = SelectedFrame.parts[index];
            if (area is null) area = p.Area;
            area = Rectangle.Union(area.Value, p.Area);
        }
        if (area is null) return Rectangle.Empty;
        return area.Value;
    }

    private List<Rectangle> UnselectedPartsAreas()
    {
        List<Rectangle> result = new();
        for (int i = 0; i < SelectedFrame.numParts; i++)
        {
            if (SelectedPartIndices.Contains(i)) continue;
            result.Add(SelectedFrame.parts[i].Area);
        }
        return result;
    }

    private Rectangle SnapRectangle(Rectangle current, IEnumerable<Rectangle> otherRectangles, int snapThreshold = 2, int proximityRadius = 5)
    {
        if (otherRectangles == null)
        {
            return current;
        }

        int? bestDeltaX = null;
        int? bestDeltaY = null;

        int currentCenterX = current.X + (current.Width / 2);
        int currentCenterY = current.Y + (current.Height / 2);

        int radiusSquared = proximityRadius * proximityRadius;

        foreach (var other in otherRectangles)
        {
            // 1. Proximity Check: Calculate squared edge-to-edge distance between the two boxes
            if (GetSquaredDistance(current, other) > radiusSquared)
            {
                continue; // Too far away — ignore this rectangle
            }

            int otherCenterX = other.X + (other.Width / 2);
            int otherCenterY = other.Y + (other.Height / 2);

            // 2. Evaluate X-axis alignment options
            int[] xOffsets = {
                other.Left - current.Left,       // Outer Left to Left
                other.Right - current.Right,     // Outer Right to Right
                other.Right - current.Left,      // Abut: Left to Right
                other.Left - current.Right,      // Abut: Right to Left
                otherCenterX - currentCenterX    // Center to Center
            };

            foreach (int dx in xOffsets)
            {
                if (Math.Abs(dx) <= snapThreshold)
                {
                    if (!bestDeltaX.HasValue || Math.Abs(dx) < Math.Abs(bestDeltaX.Value))
                    {
                        bestDeltaX = dx;
                    }
                }
            }

            // 3. Evaluate Y-axis alignment options
            int[] yOffsets = {
                other.Top - current.Top,         // Outer Top to Top
                other.Bottom - current.Bottom,   // Outer Bottom to Bottom
                other.Bottom - current.Top,      // Abut: Top to Bottom
                other.Top - current.Bottom,      // Abut: Bottom to Top
                otherCenterY - currentCenterY    // Center to Center
            };

            foreach (int dy in yOffsets)
            {
                if (Math.Abs(dy) <= snapThreshold)
                {
                    if (!bestDeltaY.HasValue || Math.Abs(dy) < Math.Abs(bestDeltaY.Value))
                    {
                        bestDeltaY = dy;
                    }
                }
            }
        }

        int snappedX = current.X + (bestDeltaX ?? 0);
        int snappedY = current.Y + (bestDeltaY ?? 0);

        return new Rectangle(snappedX, snappedY, current.Width, current.Height);
    }

    private int GetSquaredDistance(Rectangle a, Rectangle b)
    {
        int dx = Math.Max(0, Math.Max(b.Left - a.Right, a.Left - b.Right));
        int dy = Math.Max(0, Math.Max(b.Top - a.Bottom, a.Top - b.Bottom));

        return (dx * dx) + (dy * dy);
    }

    private int FindCommonPalette()
    {
        if (SelectedPartIndices.Count < 1) return -1;
        int common = SelectedFrame.parts[SelectedPartIndices[0]].palRow;
        foreach (int index in SelectedPartIndices)
            if (SelectedFrame.parts[index].palRow != common) return -1;
        return common;
    }

    private void DisplayPartData(OAM.Part p)
    {
        textBox_tile.Text = Hex.ToString(p.tileNum);
        comboBox_palette.SelectedIndex = p.palRow;
        int xVal = p.xPos;
        if (xVal < 0) xVal += 512;
        textBox_x.Text = Hex.ToString(xVal);
        int yVal = p.yPos;
        if (yVal < 0) yVal += 256;
        textBox_y.Text = Hex.ToString(yVal);
        checkBox_xFlip.IsChecked = p.Xflip;
        checkBox_yFlip.IsChecked = p.Yflip;
        comboBox_size.SelectedIndex = p.shape * 4 + p.size;
    }

    private void DisplayMultiplePartData()
    {
        textBox_tile.Text = string.Empty;
        comboBox_palette.SelectedIndex = FindCommonPalette();
        Point pos = GetMultiPartArea().Location;
        if (pos.X < 0) pos.X += 512;
        if (pos.Y < 0) pos.Y += 256;
        textBox_x.Text = Hex.ToString(pos.X);
        textBox_y.Text = Hex.ToString(pos.Y);
        checkBox_xFlip.IsChecked = false;
        checkBox_yFlip.IsChecked = false;
        comboBox_size.SelectedIndex = -1;
    }

    private void HighlightPartInGfx(OAM.Part part)
    {
        // Display Part on GFX View
        const int tileSize = 8;
        int subtract = ViewVram ? 0 : 16;
        Point gfxPosition = new(part.tileNum % 32 * tileSize, (part.tileNum / 32 - subtract) * tileSize);
        gfxSelection.Rectangle = new Rectangle(gfxPosition, part.Dimensions);
        gfxSelection.Visible = true;
    }

    private void HandleSelectedPartChanged(List<int> partIndices)
    {
        if (partIndices.Count <= 0)
        {
            loadingPart = false;
            ResetPartData();
            gfxSelection.Visible = false;
            gfxCursor.Visible = false;
            return;
        }

        // Setting input enabled
        bool multiPart = partIndices.Count > 1;
        textBox_tile.IsEnabled =
        checkBox_xFlip.IsEnabled =
        checkBox_yFlip.IsEnabled =
        comboBox_size.IsEnabled =
            !multiPart;

        loadingPart = true;
        if (!multiPart)
        {
            OAM.Part part = SelectedFrame.parts[partIndices[0]];
            HighlightPartInGfx(part);

            DisplayPartData(part);
        }
        else DisplayMultiplePartData();

        loadingPart = false;
    }

    private void comboBox_part_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (comboBox_part.SelectedIndex == -1) return;
        SelectedPartIndex = comboBox_part.SelectedIndex;
    }


    #region Part Data Modification
    private void AddActionToGroup(GenericEditorAction a)
    {
        if (GroupedActions is null)
        {
            AddAction(a);
            return;
        }
        GroupedActions.Add(a);
    }

    private Point PointToSignedPosition(Point pos) =>
        new Point(
        pos.X < 256 ? pos.X : pos.X - 512,
        pos.Y < 128 ? pos.Y : pos.Y - 256
    );

    private void ModifySinglePart(int partIndex, Point position, int tileNum, int palRow, bool xFlip, bool yFlip, byte shape, byte size)
    {
        OAM.Part part = SelectedFrame.parts[partIndex];

        // Update Part
        part.tileNum = tileNum;
        part.xPos = position.X;
        part.yPos = position.Y;
        part.palRow = palRow;
        part.flip = (byte)((xFlip ? 0b01 : 0) | (yFlip ? 0b10 : 0));
        part.shape = shape;
        part.size = size;

        ModifyOamPartAction a = new(oam, SelectedFrameIndex, SelectedPartIndex, part);
        a.Do();
        AddActionToGroup(a);

        HighlightPartInGfx(part);
    }

    private void ModifyMultiPart(Point position, int palRow)
    {
        Point oldPos = GetMultiPartArea().Location;
        Point diff = new(position.X - oldPos.X, position.Y - oldPos.Y);

        OamActionGroup multiModifyAction = new();

        foreach (int index in SelectedPartIndices)
        {
            OAM.Part p = SelectedFrame.parts[index];
            p.xPos += diff.X;
            p.yPos += diff.Y;
            if (palRow != -1) p.palRow = palRow;

            ModifyOamPartAction a = new(oam, SelectedFrameIndex, index, p);
            multiModifyAction.AddAction(a);
        }

        multiModifyAction.Do();
        AddActionToGroup(multiModifyAction);
    }

    private void MoveSelectedParts(int diffX, int diffY)
    {
        if (!SelectedParts) return;
        try
        {
            int xPos = Hex.ToInt(textBox_x.Text);
            int yPos = Hex.ToInt(textBox_y.Text);

            // Convert to signed coordinates
            Point normalized = PointToSignedPosition(new(xPos, yPos));
            int newX = Math.Clamp(normalized.X + diffX, -256, 255);
            int newY = Math.Clamp(normalized.Y + diffY, -128, 127);

            // Convert back to unsigned
            int rawX = newX & 0x1FF;
            int rawY = newY & 0xFF;

            textBox_x.Text = Hex.ToString(rawX);
            textBox_y.Text = Hex.ToString(rawY);
        }
        catch { }
    }

    private void controlElements_changeMade_Selection(object sender, SelectionChangedEventArgs e) => controlElements_changeMade(sender, e);
    private void controlElements_changeMade_Checked(object sender, RoutedEventArgs e) => controlElements_changeMade(sender, e);

    private void controlElements_changeMade(object sender, EventArgs e)
    {
        if (loadingPart || !SelectedParts) return;

        //Validate values or throw error
        try
        {
            int temp_xPos = Hex.ToUshort(textBox_x.Text);
            if (temp_xPos < 0 || temp_xPos > 0x1FF) throw new ArgumentOutOfRangeException(nameof(temp_xPos), "X position must be between 0 and 0x1FF.");
            int temp_yPos = Hex.ToByte(textBox_y.Text);

            // Convert to signed int
            Point newPos = PointToSignedPosition(new(temp_xPos, temp_yPos));

            int palRow = comboBox_palette.SelectedIndex;
            bool xFlip = checkBox_xFlip.IsChecked == true;
            bool yFlip = checkBox_yFlip.IsChecked == true;
            byte shape = (byte)(comboBox_size.SelectedIndex / 4);
            byte size = (byte)(comboBox_size.SelectedIndex % 4);

            if (SelectedPartIndices.Count == 1)
            {
                int tileNum = Hex.ToInt(textBox_tile.Text);
                if (tileNum < 0 || tileNum > 0x3FF) throw new ArgumentOutOfRangeException(nameof(tileNum), "Tile number must be between 0 and 0x3FF.");

                ModifySinglePart(SelectedPartIndex, newPos, tileNum, palRow, xFlip, yFlip, shape, size);
            }
            else ModifyMultiPart(newPos, palRow);

            // Finishing change
            DrawFrame(SelectedFrameIndex);
            Status.ChangeMade();
        }
        catch (Exception) { }
    }
    #endregion

    #endregion

    private void oamView_oam_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if ((e.Modifiers & KeyModifiers.Control) == KeyModifiers.Control)
        {
            if (e.Delta.Y > 0) UpdateOamZoom(oamZoomShift + 1);
            if (e.Delta.Y < 0) UpdateOamZoom(oamZoomShift - 1);
            e.Handled = true;
        }
    }

    private void SetOamCursor(int hoveredIndex, bool hoveringSelection)
    {
        if (hoveringSelection) tileDisplay_oam.Cursor = new Cursor(StandardCursorType.SizeAll);
        else if (hoveredIndex == -1) tileDisplay_oam.Cursor = Cursor.Default;
        else tileDisplay_oam.Cursor = new Cursor(StandardCursorType.Hand);
    }

    public static Rectangle GetSelectionRectangle(Point pivot, Point current)
    {
        int left = Math.Min(pivot.X, current.X);
        int top = Math.Min(pivot.Y, current.Y);
        int right = Math.Max(pivot.X, current.X);
        int bottom = Math.Max(pivot.Y, current.Y);

        // +1 ensures the end pixel cell is fully contained
        return new Rectangle(left, top, right - left + 1, bottom - top + 1);
    }

    // Pressed events carry the button that was pressed, move events the buttons that are currently down
    private bool IsMouseButtonPressed(PixelPointerEventArgs e)
    {
        return e.Button == MouseButton.Left || e.Button == MouseButton.Right
            || e.Properties.IsLeftButtonPressed || e.Properties.IsRightButtonPressed;
    }

    private bool HoveringOverSelection(Point point)
    {
        point = new Point(
            point.X - OAM.FrameOriginX,
            point.Y - OAM.FrameOriginY
        );

        foreach (int index in SelectedPartIndices)
        {
            var p = SelectedFrame.parts[index];
            if (p.Area.Contains(point)) return true;
        }
        return false;
    }

    private void StartModifyingActionGroup()
    {
        if (GroupedActions is null || GroupedActions?.Count <= 0) GroupedActions = new();
    }

    private void FinishModifyingActionGroup()
    {
        if (KeyDebounceWindowActive) KeyMovementDebounceTimer.Stop();
        if (GroupedActions is null || GroupedActions.Count < 1)
        {
            GroupedActions = null;
            return;
        }

        if (GroupedActions.Count == 1)
        {
            AddAction(GroupedActions[0]);
            GroupedActions = null;
            return;
        }

        OamActionGroup group = new();
        group.AddAction(GroupedActions[0]);
        group.AddAction(GroupedActions[GroupedActions.Count - 1]);
        AddAction(group);
        GroupedActions = null;
    }

    private void oamView_oam_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (oam == null) return;
        if (!IsMouseButtonPressed(e)) return;
        if (PlayingAnimation) return;
        tileDisplay_oam.Focus();
        Point pixel = new Point(e.X, e.Y);

        // General Part selection code
        int hoveredPart = FindPart(SelectedFrame, pixel.X, pixel.Y);
        bool hoveringOverSelection = HoveringOverSelection(pixel);

        SetOamCursor(hoveredPart, hoveringOverSelection);

        // Deselect old selection if not hovering over anything and start multi-select
        if (hoveredPart == -1)
        {
            SelectedPartIndex = -1;
            MultiSelectPivot = pixel;
        }
        // Select hovered, if it isnt already
        else if (!hoveringOverSelection)
        {
            // Check if new select or or additive select
            if (e.Modifiers == HotKeys.Primary && !SelectedPartIndices.Contains(hoveredPart))
            {
                AddSelectedPart(hoveredPart);
                SetPartOutlines(SelectedFrame);
            }
            else SelectedPartIndex = hoveredPart;
        }

        // Context Menu
        if (e.Button == MouseButton.Right)
        {
            ContextMenuOpenedAt = pixel;
        }


        // SPECIFIC EDITING CODE
        if (!SelectedParts) return;
        MouseStartLocation = pixel;
        PartsStartLocation = GetMultiPartArea().Location;
        PartsDragStarted = false;
    }

    private void oamView_oam_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        if (oam == null) return;
        Point pixel = new Point(e.X, e.Y);
        lastOamPointerPixel = pixel;

        // General Part selection code
        if (PlayingAnimation) return;

        // Multi Select
        if (MultiSelectPivot is not null && IsMouseButtonPressed(e))
        {
            MultiPartSelection.Rectangle = GetSelectionRectangle(MultiSelectPivot.Value, pixel);
            MultiPartSelection.Visible = true;

            if (OldMultiSelectPosition is null || OldMultiSelectPosition.Value != pixel)
            {
                OldMultiSelectPosition = pixel;
                HoveredPartIndices = FindParts(SelectedFrame, MultiPartSelection.Rectangle);
            }
        }

        // Regular Moving
        else
        {
            int hovered = FindPart(SelectedFrame, pixel.X, pixel.Y);

            // Check if hovered part overlaps with selected
            bool hoveringOverSelection = HoveringOverSelection(pixel);

            SetOamCursor(hovered, hoveringOverSelection);

            // Update hovered part
            if (hoveringOverSelection) HoveredPartIndex = -1;
            else if (hovered != HoveredPartIndex && MouseStartLocation is null) HoveredPartIndex = hovered;

        }


        // SPECIFIC EDITING CODE
        if (!SelectedParts) return;
        if (MouseStartLocation is null || PartsStartLocation is null || !e.Properties.IsLeftButtonPressed) return;

        // Don't move or snap anything until the mouse has moved away from where it was pressed
        if (!PartsDragStarted)
        {
            if (pixel == MouseStartLocation.Value) return;
            PartsDragStarted = true;
        }

        // Check if arrow keys were used to move and finish that action group, if its still in debounce window
        if (KeyDebounceWindowActive) FinishModifyingActionGroup();

        // Initiates a new modifying action group, if it doesnt exist yet or has been finished before
        StartModifyingActionGroup();

        Point diff = new Point(
            pixel.X - MouseStartLocation.Value.X,
            pixel.Y - MouseStartLocation.Value.Y
        );
        Point newPartLocation = new Point(
            Math.Clamp(PartsStartLocation.Value.X + diff.X, -256, 255),
            Math.Clamp(PartsStartLocation.Value.Y + diff.Y, -128, 127)
        );

        // Snap to nearest unselected part
        if (e.Modifiers == KeyModifiers.Shift)
        {
            int roundX = newPartLocation.X / 8 * 8;
            int roundY = newPartLocation.Y / 8 * 8;
            newPartLocation = new(roundX, roundY);
        }
        else if (SnapParts && e.Modifiers != KeyModifiers.Alt)
        {
            Rectangle current = GetMultiPartArea();
            current.Location = newPartLocation;
            newPartLocation = SnapRectangle(current, UnselectedPartsAreas()).Location;
        }

        textBox_x.Text = Hex.ToString(newPartLocation.X < 0 ? newPartLocation.X + 512 : newPartLocation.X);
        textBox_y.Text = Hex.ToString(newPartLocation.Y < 0 ? newPartLocation.Y + 256 : newPartLocation.Y);
    }

    private void oamView_oam_TileMouseUp(object sender, PixelPointerEventArgs e)
    {
        // Select multiselect parts
        if (MultiSelectPivot is not null && HoveredPartIndices.Count > 0)
        {
            SelectedPartIndices = HoveredPartIndices;
            HoveredPartIndices = new();
        }

        MultiSelectPivot = null;
        MultiPartSelection.Visible = false;
        MouseStartLocation = null;
        PartsStartLocation = null;
        PartsDragStarted = false;
        FinishModifyingActionGroup();
    }
    #endregion

    #region Export / Import
    private string PickSaveFile(string title, string filter, string defaultName = null)
        => SaveFileOverride != null ? SaveFileOverride() : FileDialogs.SaveFile(this, title, filter, defaultName);

    private string PickOpenFile(string title, string filter)
        => OpenFileOverride != null ? OpenFileOverride() : FileDialogs.OpenFile(this, title, filter);

    private void button_exportAnimation_Click(object sender, RoutedEventArgs e)
    {
        string fileName = PickSaveFile("Export animation", "GIF files (*.gif)|*.gif");
        if (fileName == null) return;
        if (oam == null)
        {
            MessageBox.Show("No OAM loaded", "OAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (vram == null)
        {
            MessageBox.Show("No VRAM loaded", "VRAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Rectangle oamBounds = oam.Bounds;
        oamBounds.X += OAM.FrameOriginX;
        oamBounds.Y += OAM.FrameOriginY;

        using (GifWriter writer = new GifWriter(fileName, 500, 0))
        {
            for (int i = 0; i < oam.NumFrames; i++)
            {
                OAM.Frame frame = oam.Frames[i];

                Bitmap frameImage = oam.DrawReal(vram.objTiles, vram.palette, 0, i);
                frameImage = frameImage.Crop(oamBounds);

                int frameDurationInMs = (int)(16.67f * frame.duration);
                writer.WriteFrame(frameImage, frameDurationInMs);
            }
        }
    }

    private void button_exportOam_Click(object sender, RoutedEventArgs e)
    {
        string fileName = PickSaveFile("Export OAM", "MAGE OAM files (*.mgo)|*.mgo");
        if (fileName == null) return;
        if (oam == null)
        {
            MessageBox.Show("No OAM loaded", "OAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        File.WriteAllText(fileName, OamSerializer.Serialize(oam));
    }

    private void button_exportAssembly_Click(object sender, RoutedEventArgs e)
    {
        string fileName = PickSaveFile("Export assembly", "Assembly files (*.asm)|*.asm");
        if (fileName == null) return;
        if (oam == null)
        {
            MessageBox.Show("No OAM loaded", "OAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        string animationName = Path.GetFileName(fileName);
        animationName = Path.GetFileNameWithoutExtension(animationName);
        File.WriteAllText(fileName, OamSerializer.ToASM(oam, animationName));
    }

    private void FinishImport(OAM oam)
    {
        this.oam = oam;
        Save();
        SetOAM();
        PopulateUndoRedoForFrames();
    }

    void button_importOam_Click(object sender, RoutedEventArgs e)
    {
        string fileName = PickOpenFile("Import OAM", "MAGE OAM files (*.mgo)|*.mgo");
        if (fileName == null) return;
        if (oam == null)
        {
            MessageBox.Show("No OAM loaded. Please load the OAM that you want to replace.", "OAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string json = File.ReadAllText(fileName);
        OAM imported = OamSerializer.Deserialize(json);
        if (imported == null) return;

        FinishImport(imported);
    }

    private void button_importAssembly_Click(object sender, RoutedEventArgs e)
    {
        string fileName = PickOpenFile("Import assembly", "Assembly files (*.asm)|*.asm");
        if (fileName == null) return;
        if (oam == null)
        {
            MessageBox.Show("No OAM loaded. Please load the OAM that you want to replace.", "OAM Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string assembly = File.ReadAllText(fileName);
        OAM imported = OamSerializer.FromASM(assembly);
        if (imported == null) return;

        FinishImport(imported);
    }

    #endregion

    #region Undo / Redo
    public void AddAction(GenericEditorAction a)
    {
        UndoRedo.AddActionWithoutDo(a);
        setUndoRedoButtons();

        Status.ChangeMade();
    }

    private void UpdateActionStackFrameIndex(DropOutStack<GenericEditorAction> stack, int newIndex)
    {
        for (int i = 0; i < stack.Count; i++)
        {
            var action = stack[i];
            if (action is OamActionGroup group)
            {
                group.UpadteIndicesOfActions(newIndex);
                continue;
            }
            if (action is not OamAction a) continue;
            a.FrameIndex = newIndex;
        }
    }

    private void Undo()
    {
        FinishModifyingActionGroup();
        UndoRedo.Undo();
        setUndoRedoButtons();
        Status.ChangeMade();
        DrawFrame(SelectedFrameIndex);
        HandleSelectedPartChanged(SelectedPartIndices);
    }

    private void Redo()
    {
        FinishModifyingActionGroup();
        UndoRedo.Redo();
        setUndoRedoButtons();
        Status.ChangeMade();
        DrawFrame(SelectedFrameIndex);
        HandleSelectedPartChanged(SelectedPartIndices);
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
        if (UndoRedos.Count == 0 || SelectedFrameIndex < 0 || SelectedFrameIndex >= UndoRedos.Count)
        {
            button_undo.IsEnabled = false;
            button_redo.IsEnabled = false;
            return;
        }
        button_undo.IsEnabled = UndoRedo.CanUndo && !playingAnimation;
        button_redo.IsEnabled = UndoRedo.CanRedo && !playingAnimation;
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
}
