using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using mage.Actions;
using mage.Actions.OamEditor;
using mage.Actions.SamusEditor;
using mage.Controls;
using mage.Drawing;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using mage.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using Bitmap = mage.Drawing.Bitmap;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace mage;

/// <summary>
/// Editor for Samus' animations: the body OAM of every frame, the graphics of the top and bottom half
/// and the frame timing. Based on the FormOam, which shares the OAM editing.
/// (Port of <c>mage/Editors/FormSamus.cs</c>.)
/// </summary>
public partial class FormSamus : Window
{
    private enum Tool
    {
        Select,
        Pencil
    }

    // PORT-NOTE: the WinForms `Drawable` / `Pen` classes (rectangles painted by TileDisplay) are replaced by these two small
    // helpers, painted in the `Overlay` event of the PixelCanvas (regions, part outlines, origin). Cursor / selection rectangles
    // use the PixelCanvas CursorRect / SelectionRect (selection = marching ants instead of the static dashes of the original).
    private sealed class PenSpec
    {
        public Avalonia.Media.Color Color;
        public double Width = 1;
        public bool Inset;
        public PenSpec(Avalonia.Media.Color color, double width = 1, bool inset = false) { Color = color; Width = width; Inset = inset; }
    }

    private sealed class Outline
    {
        public Rectangle Rectangle;
        public List<PenSpec> Pens = new();
        public bool Visible = true;
        public int Indent;
        public Outline(Rectangle rectangle, PenSpec pen, int indent = 0) { Rectangle = rectangle; Pens.Add(pen); Indent = indent; }
    }

    /// <summary>Cursor / selection rectangle shown by a PixelCanvas (replacement of a visible-flag Drawable).</summary>
    private sealed class Marker
    {
        private readonly PixelCanvas canvas;
        private readonly bool selection;
        private Rectangle rectangle = Rectangle.Empty;
        private bool visible;
        public Marker(PixelCanvas canvas, bool selection, bool visible) { this.canvas = canvas; this.selection = selection; this.visible = visible; }
        public Rectangle Rectangle { get => rectangle; set { rectangle = value; Apply(); } }
        public bool Visible { get => visible; set { visible = value; Apply(); } }
        private void Apply()
        {
            Rectangle r = visible ? rectangle : Rectangle.Empty;
            if (selection) canvas.SelectionRect = r; else canvas.CursorRect = r;
        }
    }

    // fields
    private SamusAnimation anim;
    private OAM oam => anim?.Oam;
    private Palette palette = new Palette(16);
    private byte[] vram = new byte[0x8000];
    private SamusTileSource?[] vramSources = new SamusTileSource?[SamusAnimation.VramRows * SamusAnimation.VramRowTiles];
    private Bitmap gfxImage;

    private List<GenericUndoRedo> UndoRedos = new();
    private GenericUndoRedo UndoRedo => UndoRedos[SelectedFrameIndex];
    private Status Status;
    private List<GenericEditorAction> GroupedActions;

    private bool loading;
    private bool loadingPart;
    private bool loadingFrameData;

    private FormMain main;
    private ByteStream romStream;

    private DispatcherTimer animationTimer;

    // Palette data that the edit button opens
    private int paletteEditOffset;
    private int paletteEditRows;

    // Pointer counts of data in the ROM, cleared whenever the ROM changes
    private Dictionary<int, int> pointerCounts = new();

    // Animation selection that was loaded, used to revert the selection if loading gets canceled
    private int loadedGroupIndex = -1;
    private int loadedAnimationIndex = -1;

    // Zoom (shift values like the WinForms TileDisplay.Zoom: 0 = 100% ... 4 = 1600%)
    private int gfxZoom = 0;
    private int oamZoom = 0;

    // Drawables
    PenSpec partOutline = new PenSpec(Avalonia.Media.Colors.Aqua, 1);
    PenSpec partOutlineHovered = new PenSpec(Avalonia.Media.Colors.Orange, 1, inset: true);
    PenSpec partOutlineSelected = new PenSpec(Avalonia.Media.Colors.Red, 1);
    PenSpec TopRegionPen = new PenSpec(Avalonia.Media.Colors.Lime, 1);
    PenSpec BottomRegionPen = new PenSpec(Avalonia.Media.Colors.Magenta, 1);
    List<Outline> partOutlines = new List<Outline>();
    Marker MultiPartSelection;
    Marker gfxSelection;
    Marker gfxCursor;
    Marker PaletteCursor;
    Marker PaletteSelection;
    Outline[] gfxRegions;

    // Context menu related
    Point ContextMenuOpenedAt = Point.Empty;

    // Moving related
    Point? PartsStartLocation = null;
    Point? MouseStartLocation = null;

    // Drawing related
    private SamusDrawAction currentStroke;
    private Point? lastDrawPoint;

    // Last pixel of the OAM view the mouse was over (replaces Cursor.Position of the original paste location search)
    private Point? lastOamMousePixel = null;

    // properties
    private bool PlayingAnimation
    {
        get => playingAnimation;
        set
        {
            playingAnimation = value;
            image_play.Source = Icons.Get(playingAnimation ? "control_pause_blue" : "toolbar_test");

            // Disable/enable controls
            groupBox_part.IsEnabled = !playingAnimation;
            groupBox_frameData.IsEnabled = !playingAnimation;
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
            Program.Config.SamusEditorViewOrigin = value;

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
            Program.Config.SamusEditorViewPartOutlines = value;

            foreach (Outline d in partOutlines) d.Visible = value;
            tileDisplay_oam.InvalidateVisual();
        }
    }
    private bool viewPartOutline = false;

    private bool ViewRegions
    {
        get => viewRegions;
        set
        {
            viewRegions = value;
            button_viewRegions.IsChecked = value;
            Program.Config.SamusEditorViewRegions = value;

            UpdateRegionDrawables();
        }
    }
    private bool viewRegions = true;

    private bool SnapParts
    {
        get => snapParts;
        set
        {
            snapParts = value;
            button_snap.IsChecked = value;
            Program.Config.SamusEditorSnapParts = value;
        }
    }
    private bool snapParts;

    private Tool CurrentTool
    {
        get => currentTool;
        set
        {
            FinishStroke();
            currentTool = value;
            button_toolSelect.IsChecked = value == Tool.Select;
            button_toolPencil.IsChecked = value == Tool.Pencil;

            HoveredPartIndex = -1;
            gfxCursor.Visible = false;
            Cursor = value == Tool.Pencil ? CrossCursor : null;
        }
    }
    private Tool currentTool = Tool.Select;

    private static readonly Cursor CrossCursor = new Cursor(StandardCursorType.Cross);
    private static readonly Cursor HandCursor = new Cursor(StandardCursorType.Hand);
    private static readonly Cursor SizeAllCursor = new Cursor(StandardCursorType.SizeAll);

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
            if (oam != null && SelectedFrameIndex >= 0) SetPartOutlines(SelectedFrame);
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
        if (oam != null && SelectedFrameIndex >= 0) SetPartOutlines(SelectedFrame);

        button_removePart.IsEnabled = SelectedPartIndices.Count > 0;
        panel_partEditing.IsEnabled = SelectedPartIndices.Count > 0;
        UpdateClipboardButtons();
        HandleSelectedPartChanged(SelectedPartIndices);
    }

    private Point? MultiSelectPivot { get; set; } = null;
    private Point? OldMultiSelectPosition { get; set; } = null;

    /// <summary>
    /// The palette row the graphics are displayed with
    /// </summary>
    private int SelectedPaletteRow
    {
        get => selectedPaletteRow;
        set
        {
            selectedPaletteRow = Math.Clamp(value, 0, PaletteRows - 1);
            UpdatePaletteSelection();
            if (!loading) DrawImage();
        }
    }
    private int selectedPaletteRow = 0;

    /// <summary>
    /// The palette index the pencil draws with
    /// </summary>
    private int SelectedColor
    {
        get => selectedColor;
        set
        {
            selectedColor = Math.Clamp(value, 0, 15);
            UpdatePaletteSelection();
        }
    }
    private int selectedColor = 1;

    // Samus' palette is the first two rows of the sprite palette
    private const int PaletteRows = 2;
    private const int PaletteCellSize = 17;

    private int SelectedFrameIndex => comboBox_Frame.SelectedIndex;
    private OAM.Frame SelectedFrame => oam.Frames[comboBox_Frame.SelectedIndex];
    private SamusFrame SelectedSamusFrame => anim.Frames[comboBox_Frame.SelectedIndex];

    private DispatcherTimer KeyMovementDebounceTimer;
    private bool KeyDebounceWindowActive => KeyMovementDebounceTimer.IsEnabled;

    // constructor
    // parameterless constructor: needed by the Avalonia runtime XAML loader / previewer
    public FormSamus()
    {
        InitializeComponent();
    }

    public FormSamus(FormMain main) : this()
    {
        Icon = Icons.AppIcon;

        this.main = main;
        this.romStream = ROM.Stream;

        loading = true;

        // Dark display background of the WinForms views (their Tag was "unthemed")
        var displayBackground = Avalonia.Media.Color.FromRgb(32, 32, 32);
        gfxView_gfx.BackgroundColor = displayBackground;
        tileDisplay_oam.BackgroundColor = displayBackground;
        paletteView.BackgroundColor = displayBackground;

        //Creating Drawables
        MultiPartSelection = new Marker(tileDisplay_oam, true, false);
        gfxRegions = new Outline[4];
        for (int i = 0; i < gfxRegions.Length; i++)
        {
            gfxRegions[i] = new Outline(Rectangle.Empty, i < 2 ? TopRegionPen : BottomRegionPen, 1) { Visible = false };
        }
        gfxSelection = new Marker(gfxView_gfx, true, false);
        gfxCursor = new Marker(gfxView_gfx, false, false);

        //Palette Drawables
        PaletteCursor = new Marker(paletteView, false, false);
        PaletteSelection = new Marker(paletteView, true, true);

        gfxView_gfx.Overlay += gfxView_gfx_Overlay;
        tileDisplay_oam.Overlay += tileDisplay_oam_Overlay;

        // Canvas events (WinForms TileDisplay events)
        gfxView_gfx.PixelPointerPressed += gfxView_gfx_TileMouseDown;
        gfxView_gfx.PixelPointerMoved += gfxView_gfx_MouseMove;
        gfxView_gfx.PixelPointerReleased += gfxView_gfx_TileMouseUp;
        gfxView_gfx.PixelPointerWheelChanged += gfxView_gfx_Scrolled;
        paletteView.PixelPointerPressed += paletteView_TileMouseDown;
        paletteView.PixelPointerMoved += paletteView_TileMouseMove;
        paletteView.PixelPointerExited += (s, e) => PaletteCursor.Visible = false;
        tileDisplay_oam.PixelPointerPressed += oamView_oam_TileMouseDown;
        tileDisplay_oam.PixelPointerMoved += oamView_oam_TileMouseMove;
        tileDisplay_oam.PixelPointerReleased += oamView_oam_TileMouseUp;
        tileDisplay_oam.PixelPointerExited += (s, e) => lastOamMousePixel = null;
        tileDisplay_oam.PixelPointerWheelChanged += oamView_oam_Scrolled;
        tileDisplay_oam.KeyDown += KeyPressed;

        // Load Settings
        ViewOrigin = Program.Config.SamusEditorViewOrigin;
        ViewPartOutline = Program.Config.SamusEditorViewPartOutlines;
        ViewRegions = Program.Config.SamusEditorViewRegions;
        SnapParts = Program.Config.SamusEditorSnapParts;
        UpdateGfxZoom(Program.Config.SamusEditorGfxZoom);
        UpdateOamZoom(Program.Config.SamusEditorOamZoom);
        CurrentTool = Tool.Select;

        //Event based
        // PORT-NOTE: TextChanged is raised asynchronously in Avalonia (after the loading flags were reset), the text properties are observed instead
        ObserveText(textBox_duration, textBox_duration_TextChanged);
        ObserveText(textBox_tile, controlElements_changeMade);
        ObserveText(textBox_x, controlElements_changeMade);
        ObserveText(textBox_y, controlElements_changeMade);
        comboBox_size.SelectionChanged += (s, e) => controlElements_changeMade(s, e);
        comboBox_palette.SelectionChanged += (s, e) => controlElements_changeMade(s, e);
        checkBox_xFlip.IsCheckedChanged += (s, e) => controlElements_changeMade(s, e);
        checkBox_yFlip.IsCheckedChanged += (s, e) => controlElements_changeMade(s, e);
        numericUpDown_topRow0.ValueChanged += numericUpDown_tiles_ValueChanged;
        numericUpDown_topRow1.ValueChanged += numericUpDown_tiles_ValueChanged;
        numericUpDown_bottomRow0.ValueChanged += numericUpDown_tiles_ValueChanged;
        numericUpDown_bottomRow1.ValueChanged += numericUpDown_tiles_ValueChanged;
        textBox_animOffset.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; button_go_Click(textBox_animOffset, e); } };
        textBox_palOffset.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; button_loadPalette_Click(textBox_palOffset, e); } };
        textBox_topOffset.KeyDown += frameDataOffset_KeyDown;
        textBox_bottomOffset.KeyDown += frameDataOffset_KeyDown;
        textBox_oamOffset.KeyDown += frameDataOffset_KeyDown;
        textBox_topOffset.LostFocus += (s, e) => UpdateFrameDataPanel();
        textBox_bottomOffset.LostFocus += (s, e) => UpdateFrameDataPanel();
        textBox_oamOffset.LostFocus += (s, e) => UpdateFrameDataPanel();
        Activated += (s, e) => { if (!loading && anim != null) ReloadPalette(true); };
        Opened += (s, e) => CenterOamView();
        Closing += FormSamus_FormClosing;
        Closed += (s, e) => { animationTimer?.Stop(); KeyMovementDebounceTimer?.Stop(); };

        animationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        animationTimer.Tick += AnimationTimer_Tick;

        //Arrow key movement debounce timer
        KeyMovementDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        KeyMovementDebounceTimer.Tick += KeyMovementDebounceTimer_Tick;

        // Tooltips
        ToolTip.SetTip(comboBox_group, "Animations are grouped by the pose they are used for");
        ToolTip.SetTip(textBox_animOffset, "Offset of the animation's frame list. Any Samus animation can be loaded by entering its offset");
        ToolTip.SetTip(textBox_palOffset, "Loads two palette rows from this offset");
        ToolTip.SetTip(textBox_topOffset, "Graphics of the top half of Samus. Enter the offset of different graphics and press Enter to use them for this frame");
        ToolTip.SetTip(textBox_bottomOffset, "Graphics of the bottom half of Samus. Enter the offset of different graphics and press Enter to use them for this frame");
        ToolTip.SetTip(textBox_oamOffset, "Body OAM of this frame. Enter the offset of different OAM and press Enter to use it for this frame");
        ToolTip.SetTip(numericUpDown_topRow0, "Tiles in the first row of the top graphics (VRAM tiles 0x00-0x13)");
        ToolTip.SetTip(numericUpDown_topRow1, "Tiles in the second row of the top graphics (VRAM tiles 0x20-0x33)");
        ToolTip.SetTip(numericUpDown_bottomRow0, "Tiles in the first row of the bottom graphics (VRAM tiles 0x14-0x1F)");
        ToolTip.SetTip(numericUpDown_bottomRow1, "Tiles in the second row of the bottom graphics (VRAM tiles 0x34-0x3F)");
        string uniqueTip = "Data used by multiple frames or animations changes for all of them. This gives the current frame its own copy";
        ToolTip.SetTip(button_topUnique, uniqueTip);
        ToolTip.SetTip(button_bottomUnique, uniqueTip);
        ToolTip.SetTip(button_oamUnique, uniqueTip);
        ToolTip.SetTip(button_addFrame, "Adds a frame that uses the same graphics and OAM as the current frame");
        ToolTip.SetTip(button_duplicate, "Adds a frame with its own copy of the current frame's graphics and OAM");

        Status = StatusAdapter.Create(label_Status, button_save);

        // Animation and palette lists
        SamusAnimationList.Load();
        foreach (var preset in SamusAnimationList.Palettes) comboBox_palettePreset.Items.Add(preset);
        foreach (var group in SamusAnimationList.Groups) comboBox_group.Items.Add(group);

        loading = false;

        if (comboBox_palettePreset.Items.Count > 0) comboBox_palettePreset.SelectedIndex = 0;
        if (comboBox_group.Items.Count > 0) comboBox_group.SelectedIndex = 0;
        else UpdateEnabledControls();
    }

    private static void ObserveText(TextBox textBox, EventHandler handler)
    {
        textBox.PropertyChanged += (s, e) => { if (e.Property == TextBox.TextProperty) handler(s, EventArgs.Empty); };
    }

    #region general
    private void ChangePen(Outline drawable, PenSpec pen)
    {
        drawable.Pens.Clear();
        drawable.Pens.Add(pen);
    }

    private void Save()
    {
        if (anim == null)
        {
            MessageBox.Show("No animation to save.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        FinishStroke();
        FinishModifyingActionGroup();

        int oldOffset = anim.Offset;
        try
        {
            anim.Save(romStream);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The animation could not be saved.\n\n" + ex.GetType().ToString() + '\n' + ex.Message,
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        pointerCounts.Clear();

        textBox_animOffset.Text = Hex.ToString(anim.Offset);
        if (anim.Offset != oldOffset)
        {
            MessageBox.Show($"The animation's frame list was moved to {Hex.ToString(anim.Offset)}.\nAll pointers to it were updated.",
                "Animation moved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        Status.Save();
        DrawFrame(SelectedFrameIndex);
    }

    private bool CheckUnsaved()
    {
        DialogResult result = MessageBox.Show("Do you want to save changes to the animation?",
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
        FinishModifyingActionGroup();
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (anim == null) return;
        bool handled = true;
        bool ctrl = e.KeyModifiers == HotKeys.Primary;

        switch (e.Key)
        {
            case Key.Left:
            case Key.Right:
            case Key.Up:
            case Key.Down:
                KeyboardMoved(e.Key);
                break;

            case Key.X:
                if (ctrl)
                {
                    Cut();
                    break;
                }
                goto case Key.H;

            case Key.H:
                if (SelectedPartIndex == -1) break;
                checkBox_xFlip.IsChecked = !(checkBox_xFlip.IsChecked == true);
                break;

            case Key.C:
                if (!ctrl) break;
                Copy();
                break;

            case Key.V:
                if (ctrl)
                {
                    Paste(true);
                    break;
                }
                goto case Key.Y;

            case Key.Y:
                if (SelectedPartIndex == -1) break;
                checkBox_yFlip.IsChecked = !(checkBox_yFlip.IsChecked == true);
                break;

            case Key.P:
                ViewPartOutline = !ViewPartOutline;
                break;

            case Key.O:
                ViewOrigin = !ViewOrigin;
                break;

            case Key.B:
                if (!PlayingAnimation) CurrentTool = Tool.Pencil;
                break;

            case Key.M:
            case Key.Escape:
                CurrentTool = Tool.Select;
                break;

            case Key.Z:
                if (e.KeyModifiers == (HotKeys.Primary | KeyModifiers.Shift))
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

            case Key.Delete:
            case Key.Back:
                DeletePart();
                break;

            default:
                handled = false;
                break;
        }
        if (handled) e.Handled = true;
    }

    private void button_save_Click(object sender, RoutedEventArgs e) => Save();

    private void FormSamus_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (!Status.UnsavedChanges) return;
        if (!CheckUnsaved()) e.Cancel = true;
    }

    private void UpdateEnabledControls()
    {
        bool loaded = anim != null;
        groupBox_oam.IsEnabled = loaded;
        groupBox_frameData.IsEnabled = loaded && !PlayingAnimation;
        groupBox_part.IsEnabled = loaded && !PlayingAnimation;
        button_export.IsEnabled = loaded;
        button_import.IsEnabled = loaded;
    }

    private int GetPointerCount(int offset)
    {
        if (offset < 0) return 0;
        if (!pointerCounts.TryGetValue(offset, out int count))
        {
            count = romStream.GetPointers(offset).Count;
            pointerCounts[offset] = count;
        }
        return count;
    }
    #endregion

    #region ANIMATION
    private void comboBox_group_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || comboBox_group.SelectedIndex < 0) return;

        if (Status.UnsavedChanges && !CheckUnsaved())
        {
            RevertAnimationSelection();
            return;
        }

        var group = (SamusAnimationList.Group)comboBox_group.SelectedItem;

        // Use the palette of the suit the group is for
        int separator = group.Name.IndexOf(':');
        if (separator > 0)
        {
            string suit = group.Name.Substring(0, separator);
            int preset = SamusAnimationList.Palettes.FindIndex(p => p.Name == suit);
            if (preset >= 0 && preset != comboBox_palettePreset.SelectedIndex) comboBox_palettePreset.SelectedIndex = preset;
        }

        loading = true;
        comboBox_animation.Items.Clear();
        foreach (var animation in group.Animations) comboBox_animation.Items.Add(animation);
        loading = false;

        if (comboBox_animation.Items.Count > 0) comboBox_animation.SelectedIndex = 0;
    }

    private void comboBox_animation_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || comboBox_animation.SelectedIndex < 0) return;

        if (Status.UnsavedChanges && !CheckUnsaved())
        {
            RevertAnimationSelection();
            return;
        }

        var animation = (SamusAnimationList.Animation)comboBox_animation.SelectedItem;
        int offset = romStream.ReadPtr(animation.PointerOffset);
        textBox_animOffset.Text = Hex.ToString(offset);
        LoadAnimation(offset);
    }

    private void RevertAnimationSelection()
    {
        loading = true;
        if (loadedGroupIndex >= 0 && comboBox_group.SelectedIndex != loadedGroupIndex)
        {
            comboBox_group.SelectedIndex = loadedGroupIndex;
            comboBox_animation.Items.Clear();
            foreach (var a in ((SamusAnimationList.Group)comboBox_group.SelectedItem).Animations) comboBox_animation.Items.Add(a);
        }
        comboBox_animation.SelectedIndex = loadedAnimationIndex;
        loading = false;
    }

    private void button_go_Click(object sender, RoutedEventArgs e)
    {
        if (Status.UnsavedChanges && !CheckUnsaved()) return;

        int offset;
        try { offset = Hex.ToInt(textBox_animOffset.Text); }
        catch
        {
            MessageBox.Show("The offset entered was not valid.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Select the animation in the lists, if it is a known one
        loading = true;
        comboBox_animation.SelectedIndex = -1;
        for (int g = 0; g < SamusAnimationList.Groups.Count; g++)
        {
            int a = SamusAnimationList.Groups[g].Animations.FindIndex(x => romStream.ReadPtr(x.PointerOffset) == offset);
            if (a < 0) continue;

            if (comboBox_group.SelectedIndex != g)
            {
                comboBox_group.SelectedIndex = g;
                comboBox_animation.Items.Clear();
                foreach (var animation in SamusAnimationList.Groups[g].Animations) comboBox_animation.Items.Add(animation);
            }
            comboBox_animation.SelectedIndex = a;
            break;
        }
        loading = false;

        LoadAnimation(offset);
    }

    private bool LoadAnimation(int offset)
    {
        SamusAnimation loaded;
        try
        {
            loaded = new SamusAnimation(offset);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No valid Samus animation found at {Hex.ToString(offset)}.\n\n{ex.Message}", "Invalid Animation",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            RevertAnimationSelection();
            return false;
        }

        PlayingAnimation = false;
        FinishStroke();
        GroupedActions = null;

        anim = loaded;
        loadedGroupIndex = comboBox_group.SelectedIndex;
        loadedAnimationIndex = comboBox_animation.SelectedIndex;
        Status.LoadNew();

        PopulateUndoRedoForFrames();
        loading = true;
        SetFrameSelectionCombobox();
        loading = false;
        comboBox_Frame.SelectedIndex = -1;
        comboBox_Frame.SelectedIndex = 0;
        UpdateEnabledControls();
        CenterOamView();
        return true;
    }
    #endregion

    #region ZOOM
    int maxZoom = 4;

    private void button_gfxZoomIn_Click(object sender, RoutedEventArgs e) => UpdateGfxZoom(gfxZoom + 1);
    private void button_gfxZoomOut_Click(object sender, RoutedEventArgs e) => UpdateGfxZoom(gfxZoom - 1);

    private void button_oamZoomIn_Click(object sender, RoutedEventArgs e) => UpdateOamZoom(oamZoom + 1);
    private void button_oamZoomOut_Click(object sender, RoutedEventArgs e) => UpdateOamZoom(oamZoom - 1);

    #endregion

    #region GFX
    private void DrawImage()
    {
        if (anim == null) return;

        byte[] samusTiles = new byte[SamusAnimation.VramRows * SamusAnimation.VramRowTiles * SamusGfx.TileLength];
        Array.Copy(vram, samusTiles, samusTiles.Length);
        gfxImage = new GFX(samusTiles, SamusAnimation.VramRowTiles).Draw4bpp(palette, SelectedPaletteRow, true);
        gfxView_gfx.Image = gfxImage;
    }

    private void UpdateGfxZoom(int zoom)
    {
        zoom = Math.Clamp(zoom, 0, 4);
        gfxZoom = zoom;
        gfxView_gfx.Zoom = 1 << zoom;
        Program.Config.SamusEditorGfxZoom = zoom;
        button_gfxZoomIn.IsEnabled = zoom < maxZoom;
        button_gfxZoomOut.IsEnabled = zoom > 0;
        label_gfxZoom.Text = $"{1 << zoom}00%";
    }

    private void button_viewRegions_Click(object sender, RoutedEventArgs e) => ViewRegions = button_viewRegions.IsChecked == true;

    private void UpdateRegionDrawables()
    {
        if (gfxRegions == null) return;
        if (anim == null || SelectedFrameIndex < 0)
        {
            foreach (Outline d in gfxRegions) d.Visible = false;
            gfxView_gfx?.InvalidateVisual();
            return;
        }

        SamusFrame frame = SelectedSamusFrame;
        SetRegion(gfxRegions[0], frame.Top, 0, SamusAnimation.TopVramTile);
        SetRegion(gfxRegions[1], frame.Top, 1, SamusAnimation.TopVramTile);
        SetRegion(gfxRegions[2], frame.Bottom, 0, SamusAnimation.BottomVramTile);
        SetRegion(gfxRegions[3], frame.Bottom, 1, SamusAnimation.BottomVramTile);
        gfxView_gfx.InvalidateVisual();
    }

    private void SetRegion(Outline region, SamusGfx gfx, int row, int startTile)
    {
        int tiles = Math.Min(gfx.RowTiles[row], SamusAnimation.VramRowTiles - startTile);
        region.Visible = ViewRegions && tiles > 0;
        region.Rectangle = new Rectangle(startTile * 8, row * 8, tiles * 8, 8);
    }

    // Draws the graphics regions (green = top half, magenta = bottom half) above the VRAM view
    private void gfxView_gfx_Overlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        if (gfxRegions == null) return;
        foreach (Outline d in gfxRegions) DrawOutline(e.Context, d, e.Scale);
    }

    private void gfxView_gfx_MouseMove(object sender, PixelPointerEventArgs e)
    {
        if (anim == null) return;

        Point pixel = e.Pixel;
        Point tileIndex = new Point(pixel.X / 8, pixel.Y / 8);
        int tileNum = tileIndex.X + tileIndex.Y * SamusAnimation.VramRowTiles;
        statusLabel_coor.Text = Hex.ToString(tileNum);
        statusLabel_tileInfo.Text = DescribeTile(tileNum);

        if (CurrentTool == Tool.Pencil)
        {
            gfxCursor.Visible = true;
            gfxCursor.Rectangle = new Rectangle(pixel, new Size(1, 1));
            if (currentStroke != null && e.Properties.IsLeftButtonPressed) DrawLine(pixel, VramPixelOf);
            return;
        }

        if (SelectedPartIndex == -1)
        {
            gfxCursor.Visible = false;
            return;
        }
        OAM.Part selectedPart = SelectedFrame.parts[SelectedPartIndex];

        // Set Cursor
        gfxCursor.Visible = true;
        gfxCursor.Rectangle = new Rectangle(
            tileIndex.X * 8,
            tileIndex.Y * 8,
            selectedPart.Dimensions.Width,
            selectedPart.Dimensions.Height
        );
    }

    private string DescribeTile(int tileNum)
    {
        if (tileNum < 0 || tileNum >= vramSources.Length) return string.Empty;
        SamusTileSource? source = vramSources[tileNum];
        if (source == null) return "Unused";

        string half = source.Value.Gfx == SelectedSamusFrame.Top ? "Top" : "Bottom";
        return $"{half} graphics, row {source.Value.Row + 1}, tile {source.Value.Tile + 1}";
    }

    private void gfxView_gfx_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) UpdateGfxZoom(gfxZoom + 1);
            if (e.Delta.Y < 0) UpdateGfxZoom(gfxZoom - 1);
            e.Handled = true;
        }
    }

    private void gfxView_gfx_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        if (anim == null || PlayingAnimation) return;
        if (!e.IsLeft && !e.IsRight) return;

        if (CurrentTool == Tool.Pencil)
        {
            if (e.IsRight) PickColor(e.Pixel, VramPixelOf);
            if (e.IsLeft) StartStroke(e.Pixel, VramPixelOf);
            return;
        }

        int tileNum = e.X / 8 + e.Y / 8 * SamusAnimation.VramRowTiles;

        if (SelectedPartIndex == -1) return;
        textBox_tile.Text = Hex.ToString(tileNum);
    }

    private void gfxView_gfx_TileMouseUp(object sender, PixelPointerEventArgs e) => FinishStroke();
    #endregion

    #region DRAWING
    private void button_toolSelect_Click(object sender, RoutedEventArgs e) => CurrentTool = Tool.Select;
    private void button_toolPencil_Click(object sender, RoutedEventArgs e) => CurrentTool = Tool.Pencil;

    // The graphics view shows the VRAM directly
    private Point? VramPixelOf(Point pixel) => pixel;

    /// <summary>
    /// Finds the VRAM pixel shown at a position of the OAM view. This is the pixel of the frontmost part
    /// that is not transparent there, or the frontmost part if all of them are transparent.
    /// </summary>
    private Point? OamPixelOf(Point pixel)
    {
        if (anim == null) return null;
        Point position = new Point(pixel.X - OAM.FrameOriginX, pixel.Y - OAM.FrameOriginY);

        Point? frontmost = null;
        foreach (OAM.Part part in SelectedFrame.parts)
        {
            if (!part.Area.Contains(position)) continue;

            Size size = part.Dimensions;
            int x = position.X - part.xPos;
            int y = position.Y - part.yPos;
            if (part.Xflip) x = size.Width - 1 - x;
            if (part.Yflip) y = size.Height - 1 - y;

            int tile = (part.tileNum + (y / 8) * 32 + x / 8) & 0x3FF;
            Point vramPixel = new Point(tile % 32 * 8 + x % 8, tile / 32 * 8 + y % 8);

            frontmost ??= vramPixel;
            if (GetVramPixel(vramPixel) > 0) return vramPixel;
        }
        return frontmost;
    }

    private int GetVramPixel(Point vramPixel)
    {
        int tile = vramPixel.Y / 8 * 32 + vramPixel.X / 8;
        int index = tile * SamusGfx.TileLength + (vramPixel.Y % 8) * 4 + (vramPixel.X % 8) / 2;
        if (index < 0 || index >= vram.Length) return -1;
        byte b = vram[index];
        return (vramPixel.X & 1) == 0 ? b & 0xF : b >> 4;
    }

    private bool PlotPixel(Point? vramPixel)
    {
        if (vramPixel == null || currentStroke == null) return false;
        Point p = vramPixel.Value;
        if (p.X < 0 || p.Y < 0) return false;

        int tile = p.Y / 8 * 32 + p.X / 8;
        if (tile >= vramSources.Length) return false;
        SamusTileSource? source = vramSources[tile];
        if (source == null) return false;

        return currentStroke.SetPixel(source.Value.Gfx, source.Value.Row, source.Value.Tile * 8 + p.X % 8, p.Y % 8, SelectedColor);
    }

    private void StartStroke(Point pixel, Func<Point, Point?> toVram)
    {
        FinishModifyingActionGroup();
        currentStroke = new SamusDrawAction();
        lastDrawPoint = pixel;
        if (PlotPixel(toVram(pixel))) DrawFrame(SelectedFrameIndex);
    }

    // Draws every pixel between the last and the current mouse position, so fast strokes have no gaps
    private void DrawLine(Point pixel, Func<Point, Point?> toVram)
    {
        if (currentStroke == null || lastDrawPoint == null) return;

        Point start = lastDrawPoint.Value;
        lastDrawPoint = pixel;

        int dx = Math.Abs(pixel.X - start.X), sx = start.X < pixel.X ? 1 : -1;
        int dy = -Math.Abs(pixel.Y - start.Y), sy = start.Y < pixel.Y ? 1 : -1;
        int err = dx + dy;
        int x = start.X, y = start.Y;
        bool changed = false;
        while (true)
        {
            changed |= PlotPixel(toVram(new Point(x, y)));
            if (x == pixel.X && y == pixel.Y) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x += sx; }
            if (e2 <= dx) { err += dx; y += sy; }
        }

        if (changed) DrawFrame(SelectedFrameIndex);
    }

    private void FinishStroke()
    {
        if (currentStroke == null) return;
        SamusDrawAction stroke = currentStroke;
        currentStroke = null;
        lastDrawPoint = null;
        if (stroke.Count > 0) AddAction(stroke);
    }

    private void PickColor(Point pixel, Func<Point, Point?> toVram)
    {
        Point? vramPixel = toVram(pixel);
        if (vramPixel == null) return;
        int color = GetVramPixel(vramPixel.Value);
        if (color >= 0) SelectedColor = color;
    }
    #endregion

    #region PAL
    private void DrawPalette()
    {
        paletteView.Image = palette.Draw(16, 0, PaletteRows);
        UpdatePaletteSelection();
    }

    private void UpdatePaletteSelection()
    {
        if (PaletteSelection == null) return;
        PaletteSelection.Rectangle = new Rectangle(SelectedColor * PaletteCellSize, SelectedPaletteRow * PaletteCellSize, PaletteCellSize + 1, PaletteCellSize + 1);
    }

    /// <param name="silent">Skips the error message, for reloading when the editor gets focused</param>
    private void LoadPalette(List<SamusAnimationList.PaletteRows> rows, bool silent = false)
    {
        try
        {
            Palette newPalette = new Palette(16);
            foreach (var part in rows)
            {
                Palette p = new Palette(romStream, part.Offset, part.Rows);
                newPalette.Copy(p, 0, part.DstRow, part.Rows);
            }
            palette = newPalette;
            paletteEditOffset = rows[0].Offset;
            paletteEditRows = rows[0].Rows;
            textBox_palOffset.Text = Hex.ToString(paletteEditOffset);
        }
        catch (Exception ex)
        {
            if (silent) return;
            MessageBox.Show("The palette could not be loaded.\n\n" + ex.GetType().ToString() + '\n'
                    + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        DrawPalette();
        if (anim != null) DrawFrame(SelectedFrameIndex);
    }

    private void ReloadPalette(bool silent)
    {
        if (comboBox_palettePreset.SelectedItem is SamusAnimationList.PalettePreset preset) LoadPalette(preset.Rows, silent);
        else LoadPalette(new() { new(paletteEditOffset, 0, paletteEditRows) }, silent);
    }

    private void comboBox_palettePreset_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || comboBox_palettePreset.SelectedItem is not SamusAnimationList.PalettePreset preset) return;
        LoadPalette(preset.Rows);
    }

    private void button_loadPalette_Click(object sender, RoutedEventArgs e)
    {
        int offset;
        try { offset = Hex.ToInt(textBox_palOffset.Text); }
        catch
        {
            MessageBox.Show("The offset entered was not valid.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        loading = true;
        comboBox_palettePreset.SelectedIndex = -1;
        loading = false;
        LoadPalette(new() { new(offset, 0, PaletteRows) });
    }

    private void button_editPal_Click(object sender, RoutedEventArgs e)
    {
        FormPaletteNew.OpenPaletteEditor(paletteEditOffset, paletteEditRows);
    }

    private void paletteView_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        int col = e.X / PaletteCellSize;
        int row = e.Y / PaletteCellSize;
        if (e.X < 0 || e.Y < 0 || col > 15 || row >= PaletteRows)
        {
            PaletteCursor.Visible = false;
            return;
        }
        PaletteCursor.Visible = true;
        PaletteCursor.Rectangle = new Rectangle(col * PaletteCellSize, row * PaletteCellSize, PaletteCellSize + 1, PaletteCellSize + 1);
    }

    private void paletteView_TileMouseDown(object sender, PixelPointerEventArgs e)
    {
        int col = e.X / PaletteCellSize;
        int row = e.Y / PaletteCellSize;
        if (e.X < 0 || e.Y < 0 || col > 15 || row >= PaletteRows) return;

        PaletteCursor.Visible = false;
        selectedColor = col;
        SelectedPaletteRow = row;
    }

    #endregion

    #region OAM
    private void UpdateOamZoom(int zoom)
    {
        zoom = Math.Clamp(zoom, 0, 4);
        if (zoom == oamZoom) return;

        oamZoom = zoom;
        tileDisplay_oam.Zoom = 1 << zoom;
        Program.Config.SamusEditorOamZoom = zoom;
        button_oamZoomIn.IsEnabled = zoom < maxZoom;
        button_oamZoomOut.IsEnabled = zoom > 0;
        label_oamZoom.Text = $"{1 << zoom}00%";

        //Update Pen Width
        switch (zoom)
        {
            case 0:
            case 1:
                partOutlineHovered.Width = 1;
                partOutlineSelected.Width = 2;
                break;
            case 2:
                partOutlineHovered.Width = 1;
                partOutlineSelected.Width = 3;
                break;
            case 3:
            case 4:
                partOutlineHovered.Width = 1;
                partOutlineSelected.Width = 4;
                break;
        }

        CenterOamView();
    }

    // Samus' position is at her feet, so the view is centered a bit above the origin
    private void CenterOamView()
    {
        // the scroll extent exists only after the layout pass for the new zoom
        Dispatcher.UIThread.Post(() =>
        {
            double viewWidth = panel_oam.Viewport.Width > 0 ? panel_oam.Viewport.Width : panel_oam.Bounds.Width;
            double viewHeight = panel_oam.Viewport.Height > 0 ? panel_oam.Viewport.Height : panel_oam.Bounds.Height;
            double x = (OAM.FrameOriginX << oamZoom) - viewWidth / 2;
            double y = ((OAM.FrameOriginY - 20) << oamZoom) - viewHeight / 2;
            panel_oam.Offset = new Vector(Math.Max(0, x), Math.Max(0, y));
        }, DispatcherPriority.Loaded);
    }

    private void DrawFrame(int frameNumber)
    {
        if (anim == null || frameNumber < 0 || frameNumber >= anim.NumFrames) return;

        anim.SyncPartCounts();
        vram = anim.BuildVram(frameNumber, out vramSources);
        Bitmap frame = anim.Oam.DrawReal(vram, palette, 0, frameNumber);
        tileDisplay_oam.Image = frame;
        DrawImage();

        // Display Part boxes
        SetPartOutlines(SelectedFrame);
        UpdateRegionDrawables();
        UpdateFrameDataPanel();
    }

    private void SetPartOutlines(OAM.Frame frame)
    {
        partOutlines.Clear();

        List<Outline> hovered = new();
        List<Outline> selected = new();

        // Register
        for (int i = frame.parts.Count - 1; i >= 0; i--)
        {
            OAM.Part p = frame.parts[i];
            Size s = p.Dimensions;
            Rectangle r = new Rectangle(p.xPos + OAM.FrameOriginX, p.yPos + OAM.FrameOriginY, s.Width, s.Height);

            Outline outline = new(r, partOutline)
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
        }

        // Add hovered and selected now for proper Z ordering
        foreach (var d in hovered) partOutlines.Add(d);
        foreach (var d in selected) partOutlines.Add(d);

        tileDisplay_oam.InvalidateVisual();
    }

    // Draws the origin lines and the part outlines above the OAM view (TileDisplay.OnPaint of the original)
    private void tileDisplay_oam_Overlay(object sender, PixelCanvasOverlayEventArgs e)
    {
        double z = e.Scale;
        if (ViewOrigin)
        {
            var pen = new Avalonia.Media.Pen(Avalonia.Media.Brushes.White, 1);
            double y = OAM.FrameOriginY * z + 0.5;
            double x = OAM.FrameOriginX * z + 0.5;
            e.Context.DrawLine(pen, new Avalonia.Point(0, y), new Avalonia.Point(OAM.XPosRange * z, y));
            e.Context.DrawLine(pen, new Avalonia.Point(x, 0), new Avalonia.Point(x, OAM.YPosRange * z));
        }

        foreach (Outline d in partOutlines) DrawOutline(e.Context, d, z);
    }

    private static void DrawOutline(Avalonia.Media.DrawingContext context, Outline d, double z)
    {
        if (!d.Visible || d.Rectangle.IsEmpty) return;
        foreach (PenSpec spec in d.Pens)
        {
            var pen = new Avalonia.Media.Pen(new Avalonia.Media.Immutable.ImmutableSolidColorBrush(spec.Color), spec.Width);
            double w = d.Rectangle.Width * z - d.Indent;
            double h = d.Rectangle.Height * z - d.Indent;
            double x = d.Rectangle.X * z;
            double y = d.Rectangle.Y * z;
            Avalonia.Rect r = spec.Inset
                ? new Avalonia.Rect(x + spec.Width / 2, y + spec.Width / 2, Math.Max(0, w - spec.Width), Math.Max(0, h - spec.Width))
                : new Avalonia.Rect(x + 0.5, y + 0.5, w, h);
            context.DrawRectangle(null, pen, r);
        }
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
        if (loading || anim == null || SelectedFrameIndex < 0) return;
        FinishStroke();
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

        SetPartSelectionCombobox();

        if (UndoRedos.Count <= 0) return;
        setUndoRedoButtons();
    }

    private void button_playAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        FinishStroke();
        PlayingAnimation = !PlayingAnimation;
        setUndoRedoButtons();
        if (!PlayingAnimation) return;

        SetTimerInterval(comboBox_Frame.SelectedIndex);
        animationTimer.Start();
    }

    private void AnimationTimer_Tick(object sender, EventArgs e)
    {
        comboBox_Frame.SelectedIndex = (comboBox_Frame.SelectedIndex + 1) % oam.NumFrames;
        SetTimerInterval(comboBox_Frame.SelectedIndex);
    }

    private void button_viewOrigin_Click(object sender, RoutedEventArgs e) => ViewOrigin = button_viewOrigin.IsChecked == true;

    private void button_viewOutline_Click(object sender, RoutedEventArgs e) => ViewPartOutline = button_viewOutline.IsChecked == true;

    private void button_snap_Click(object sender, RoutedEventArgs e) => SnapParts = button_snap.IsChecked == true;

    #region FRAME DATA
    private void UpdateFrameDataPanel()
    {
        if (anim == null || SelectedFrameIndex < 0) return;
        SamusFrame frame = SelectedSamusFrame;

        loadingFrameData = true;
        if (!textBox_topOffset.IsFocused) textBox_topOffset.Text = OffsetText(frame.Top.Offset);
        if (!textBox_bottomOffset.IsFocused) textBox_bottomOffset.Text = OffsetText(frame.Bottom.Offset);
        if (!textBox_oamOffset.IsFocused) textBox_oamOffset.Text = OffsetText(frame.Oam.Offset);
        SetTileCount(numericUpDown_topRow0, frame.Top.RowTiles[0]);
        SetTileCount(numericUpDown_topRow1, frame.Top.RowTiles[1]);
        SetTileCount(numericUpDown_bottomRow0, frame.Bottom.RowTiles[0]);
        SetTileCount(numericUpDown_bottomRow1, frame.Bottom.RowTiles[1]);
        label_topShared.Text = SharedText(frame.Top.Offset);
        label_bottomShared.Text = SharedText(frame.Bottom.Offset);
        label_oamShared.Text = frame.Oam.Offset < 0 ? "Not saved yet" : $"{SharedText(frame.Oam.Offset)}, {frame.Oam.Parts.Count} parts";
        loadingFrameData = false;
    }

    private static string OffsetText(int offset) => offset < 0 ? "New" : Hex.ToString(offset);

    private string SharedText(int offset)
    {
        int count = GetPointerCount(offset);
        return count <= 1 ? "Unique" : $"Used {count}x";
    }

    private static void SetTileCount(NumericUpDown numericUpDown, int tiles)
    {
        numericUpDown.Maximum = Math.Max(numericUpDown.Maximum, tiles);
        numericUpDown.Value = tiles;
    }

    private void numericUpDown_tiles_ValueChanged(object sender, NumericUpDownValueChangedEventArgs e)
    {
        if (loadingFrameData || anim == null || SelectedFrameIndex < 0) return;

        SamusFrame frame = SelectedSamusFrame;
        (SamusGfx gfx, int row) = sender switch
        {
            _ when sender == numericUpDown_topRow0 => (frame.Top, 0),
            _ when sender == numericUpDown_topRow1 => (frame.Top, 1),
            _ when sender == numericUpDown_bottomRow0 => (frame.Bottom, 0),
            _ => (frame.Bottom, 1),
        };

        int tiles = (int)(((NumericUpDown)sender).Value ?? 0);
        if (tiles == gfx.RowTiles[row]) return;

        FinishStroke();
        FinishModifyingActionGroup();
        SamusGfxRowAction action = new(gfx, row, tiles, SamusGfx.ResizeRowData(gfx.Rows[row], tiles));
        action.Do();
        AddAction(action);
        DrawFrame(SelectedFrameIndex);
    }

    private void frameDataOffset_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || anim == null || SelectedFrameIndex < 0) return;
        e.Handled = true;

        SamusFrame frame = SelectedSamusFrame;
        int offset;
        try { offset = Hex.ToInt(((TextBox)sender).Text); }
        catch
        {
            MessageBox.Show("The offset entered was not valid.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (sender == textBox_oamOffset)
        {
            if (offset == frame.Oam.Offset) return;
            SamusOamData oamData = FindLoadedOam(offset);
            if (oamData == null)
            {
                if (offset < 0 || offset + 2 > romStream.Length || offset + 2 + (romStream.Read16(offset) & 0xFF) * 6 > romStream.Length)
                {
                    MessageBox.Show("There is no valid OAM at the given offset.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                oamData = SamusOamData.Read(romStream, offset);
            }
            ChangeFrameData(frame.Top, frame.Bottom, oamData, "Changed OAM");
            return;
        }

        bool top = sender == textBox_topOffset;
        SamusGfx current = top ? frame.Top : frame.Bottom;
        if (offset == current.Offset) return;

        SamusGfx gfx = FindLoadedGfx(offset);
        if (gfx == null)
        {
            int max = top ? SamusAnimation.MaxTopTiles : SamusAnimation.MaxBottomTiles;
            if (!SamusGfx.IsValid(romStream, offset) || romStream.Read8(offset) > max || romStream.Read8(offset + 1) > max)
            {
                MessageBox.Show($"There are no valid Samus graphics at the given offset.\nGraphics for the {(top ? "top" : "bottom")} half can have up to {max} tiles per row.",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            gfx = new SamusGfx(romStream, offset);
        }

        if (top) ChangeFrameData(gfx, frame.Bottom, frame.Oam, "Changed Top Graphics");
        else ChangeFrameData(frame.Top, gfx, frame.Oam, "Changed Bottom Graphics");
    }

    // Data already used by the animation is reused, so changes to it stay in sync
    private SamusGfx FindLoadedGfx(int offset) => offset < 0 ? null : anim.Frames.SelectMany(f => new[] { f.Top, f.Bottom }).FirstOrDefault(g => g.Offset == offset);
    private SamusOamData FindLoadedOam(int offset) => offset < 0 ? null : anim.Frames.Select(f => f.Oam).FirstOrDefault(o => o.Offset == offset);

    private void ChangeFrameData(SamusGfx top, SamusGfx bottom, SamusOamData oamData, string actionText)
    {
        FinishStroke();
        FinishModifyingActionGroup();

        SamusFrameDataAction action = new(anim, SelectedFrameIndex, top, bottom, oamData, actionText)
        {
            DoUndoRun = FrameDataChanged
        };
        action.Do();
        AddAction(action);
        DrawFrame(SelectedFrameIndex);
    }

    private void FrameDataChanged()
    {
        SelectedPartIndex = -1;
        SetPartSelectionCombobox();
    }

    private void button_topUnique_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        SamusFrame frame = SelectedSamusFrame;
        ChangeFrameData(frame.Top.Clone(), frame.Bottom, frame.Oam, "Made Top Graphics Unique");
    }

    private void button_bottomUnique_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        SamusFrame frame = SelectedSamusFrame;
        ChangeFrameData(frame.Top, frame.Bottom.Clone(), frame.Oam, "Made Bottom Graphics Unique");
    }

    private void button_oamUnique_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        SamusFrame frame = SelectedSamusFrame;
        ChangeFrameData(frame.Top, frame.Bottom, frame.Oam.Clone(), "Made OAM Unique");
    }
    #endregion

    #region FRAME EDITING
    private void AddFrame(SamusFrame frame, int duration)
    {
        FinishStroke();
        FinishModifyingActionGroup();

        anim.InsertFrame(anim.NumFrames, frame, duration);
        UndoRedos.Add(new());
        SetFrameSelectionCombobox();
        comboBox_Frame.SelectedIndex = oam.NumFrames - 1;
        Status.ChangeMade();
    }
    private void button_addFrame_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        if (anim.NumFrames >= SamusAnimation.MaxFrames) return;

        // Samus animations often show the same graphics for multiple frames
        SamusFrame current = SelectedSamusFrame;
        AddFrame(new SamusFrame(current.Top, current.Bottom, current.Oam), SelectedFrame.duration);
    }
    private void button_duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null) return;
        if (anim.NumFrames >= SamusAnimation.MaxFrames) return;

        SamusFrame current = SelectedSamusFrame;
        AddFrame(new SamusFrame(current.Top.Clone(), current.Bottom.Clone(), current.Oam.Clone()), SelectedFrame.duration);
    }
    private void button_removeFrame_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null || SelectedFrameIndex == -1) return;
        if (oam.NumFrames <= 1)
        {
            MessageBox.Show("Cannot remove the last frame.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        FinishStroke();
        FinishModifyingActionGroup();

        int index = SelectedFrameIndex;
        anim.RemoveFrame(index);
        UndoRedos.RemoveAt(index);

        // The frames after the removed one moved down
        for (int i = index; i < UndoRedos.Count; i++)
        {
            UpdateActionStackFrameIndex(UndoRedos[i].UndoStack, i);
            UpdateActionStackFrameIndex(UndoRedos[i].RedoStack, i);
        }

        loading = true;
        comboBox_Frame.SelectedIndex = -1;
        loading = false;
        SetFrameSelectionCombobox();
        comboBox_Frame.SelectedIndex = Math.Min(index, oam.NumFrames - 1);
        Status.ChangeMade();
    }

    private void textBox_duration_TextChanged(object sender, EventArgs e)
    {
        if (loading || anim == null || SelectedFrameIndex == -1) return;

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
        anim.SwapFrames(oldIndex, newIndex);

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
        if (anim == null || SelectedFrameIndex <= 0) return;
        FinishStroke();
        FinishModifyingActionGroup();

        SwapFrames(SelectedFrameIndex, SelectedFrameIndex - 1);

        // Update selection
        comboBox_Frame.SelectedIndex--;
        Status.ChangeMade();
    }
    private void button_frameDown_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null || SelectedFrameIndex >= oam.NumFrames - 1) return;
        FinishStroke();
        FinishModifyingActionGroup();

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

    #region Z-Ordering Parts
    private void ReorderPart(int oldIndex, int newIndex)
    {
        if (oldIndex < 0 || oldIndex >= SelectedFrame.parts.Count || newIndex < 0 || newIndex >= SelectedFrame.parts.Count)
            return;

        OAM.Part oldPart = SelectedFrame.parts[newIndex];
        OAM.Part newPart = SelectedFrame.parts[oldIndex];

        OamActionGroup group = new();
        group.AddAction(new ModifyOamPartAction(oam, SelectedFrameIndex, newIndex, newPart, "Reordered Part"));
        group.AddAction(new ModifyOamPartAction(oam, SelectedFrameIndex, oldIndex, oldPart, "Reordered Part"));
        group.Do();
        AddAction(group);

        SelectedPartIndex = newIndex;

        DrawFrame(SelectedFrameIndex);
        Status.ChangeMade();
    }

    // PORT-NOTE: WinForms had two context menus (parts selected / nothing selected) assigned on mouse down. Avalonia attaches one menu
    // to the canvas whose items of both menus are shown depending on the selection when it opens.
    private void contextMenu_oam_Opening(object sender, CancelEventArgs e)
    {
        if (!PrepareContextMenu()) e.Cancel = true;
    }

    /// <summary>Shows the items that fit the selection; false = no menu (no animation / pencil tool).</summary>
    private bool PrepareContextMenu()
    {
        if (anim == null || CurrentTool != Tool.Select) return false;

        bool selected = SelectedParts;
        foreach (Control item in new Control[] { button_cutCtx, button_copyCtx, button_pasteCtx, toolStripSeparator6, button_toFront, button_layerUp, button_layerDown, button_toBack, toolStripSeparator3, button_removePartCtx })
            item.IsVisible = selected;
        button_addPartHere.IsVisible = !selected;
        button_pasteHere.IsVisible = !selected;

        if (!selected)
        {
            button_pasteHere.IsEnabled = ContainsPartsOnClipboard();
            return true;
        }

        button_pasteCtx.IsEnabled = ContainsPartsOnClipboard();

        // Enable/disable context menu items based on selected part
        int parts = SelectedFrame.parts.Count;
        bool multi = SelectedPartIndices.Count > 1;
        button_toFront.IsEnabled = SelectedPartIndex != 0 && !multi;
        button_toBack.IsEnabled = SelectedPartIndex != parts - 1 && !multi;
        button_layerDown.IsEnabled = SelectedPartIndex != parts - 1 && parts > 1 && !multi;
        button_layerUp.IsEnabled = SelectedPartIndex != 0 && parts > 1 && !multi;
        return true;
    }
    private void button_toFront_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPartIndex == -1) return;
        ReorderPart(SelectedPartIndex, 0);
    }
    private void button_layerUp_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPartIndex == -1) return;
        ReorderPart(SelectedPartIndex, SelectedPartIndex - 1);
    }
    private void button_layerDown_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPartIndex == -1) return;
        ReorderPart(SelectedPartIndex, SelectedPartIndex + 1);
    }
    private void button_toBack_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPartIndex == -1) return;
        ReorderPart(SelectedPartIndex, SelectedFrame.parts.Count - 1);
    }
    #endregion

    #region Adding / Removing
    private void button_addPart_Click(object sender, RoutedEventArgs e) => AddPart(0, 0);
    private void button_addPartHere_Click(object sender, RoutedEventArgs e) => AddPart(ContextMenuOpenedAt.X - OAM.FrameOriginX, ContextMenuOpenedAt.Y - OAM.FrameOriginY);
    private void AddPart(int x, int y)
    {
        if (anim == null) return;
        if (SelectedFrame.parts.Count == 0xFF)
        {
            MessageBox.Show("Cannot add more parts to this frame, maximum reached (0xFF).", "Maximum Parts Reached", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        OAM.Part p = OAM.Part.Empty;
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
        if (!SelectedParts) return;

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
    // Same format as the OAM editor, so parts can be copied between both editors
    private const string ClipboardFormat = "MageOamEditor_Parts";
    private static readonly DataFormat<byte[]> PartsClipboardFormat = DataFormat.CreateBytesPlatformFormat(ClipboardFormat);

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

        public ClipboardPart[] Parts { get; set; } = Array.Empty<ClipboardPart>();

        public List<OAM.Part> Unpack() => Parts.Select(p => p.Unpack()).ToList();
    }

    private List<OAM.Part> CopyParts()
    {
        // Ascending index order keeps the Z order of the copied parts
        return SelectedPartIndices.Distinct().OrderBy(i => i).Select(i => SelectedFrame.parts[i]).ToList();
    }

    // PORT-NOTE: WinForms Clipboard.SetDataAsJson(format, data) -> the same JSON as bytes of a custom clipboard format
    private void CopyPartsToClipboard(List<OAM.Part> parts)
    {
        try
        {
            IClipboard clipboard = ClipboardService.GetClipboard(this);
            if (clipboard == null) return;
            byte[] json = System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new ClipboardParts(parts)));
            var item = new DataTransferItem();
            item.Set(PartsClipboardFormat, json);
            var data = new DataTransfer();
            data.Add(item);
            SyncHelper.Wait(clipboard.SetDataAsync(data));
        }
        catch (Exception ex) when (ex is ExternalException || ex is InvalidOperationException)
        {
            MessageBox.Show("Clipboard is busy. Please try copying again.");
        }
    }

    private bool ContainsPartsOnClipboard()
    {
        try
        {
            IClipboard clipboard = ClipboardService.GetClipboard(this);
            if (clipboard == null) return false;
            var formats = SyncHelper.Wait(clipboard.GetDataFormatsAsync());
            return formats.Any(f => f == PartsClipboardFormat);
        }
        catch { return false; }
    }

    private List<OAM.Part> PartsFromClipboard()
    {
        if (!ContainsPartsOnClipboard()) return null;

        try
        {
            IClipboard clipboard = ClipboardService.GetClipboard(this);
            byte[] json = SyncHelper.Wait(clipboard.TryGetValueAsync(PartsClipboardFormat));
            if (json == null) return null;
            ClipboardParts pasted = System.Text.Json.JsonSerializer.Deserialize<ClipboardParts>(System.Text.Encoding.UTF8.GetString(json));
            if (pasted != null) return pasted.Unpack();
        }
        catch (ExternalException)
        {
            MessageBox.Show("Clipboard is busy. Please try pasting again.");
        }
        catch (System.Text.Json.JsonException) { }

        return null;
    }

    private static Rectangle GetPartsArea(List<OAM.Part> parts)
    {
        Rectangle area = parts[0].Area;
        foreach (OAM.Part p in parts) area = Rectangle.Union(area, p.Area);
        return area;
    }

    // Returns the top left of the pasted parts' area, in frame coordinates
    // `centerAt` is a position in the OAM view (the pixel position of the mouse event), which takes priority over the mouse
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
        if (!pressedButton && lastOamMousePixel != null)
        {
            Point mouse = lastOamMousePixel.Value;
            return new Point(
                mouse.X - OAM.FrameOriginX - size.Width / 2,
                mouse.Y - OAM.FrameOriginY - size.Height / 2
            );
        }

        // Otherwise center in the visible part of the view
        double viewWidth = panel_oam.Viewport.Width > 0 ? panel_oam.Viewport.Width : panel_oam.Bounds.Width;
        double viewHeight = panel_oam.Viewport.Height > 0 ? panel_oam.Viewport.Height : panel_oam.Bounds.Height;
        int xCenter = (int)(panel_oam.Offset.X + viewWidth / 2) >> oamZoom;
        int yCenter = (int)(panel_oam.Offset.Y + viewHeight / 2) >> oamZoom;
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
        for (int i = 0; i < SelectedFrame.parts.Count; i++)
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
        Point gfxPosition = new(part.tileNum % 32 * 8, part.tileNum / 32 * 8);
        gfxSelection.Rectangle = new Rectangle(gfxPosition, part.Dimensions);
        gfxSelection.Visible = true;
    }

    private void HandleSelectedPartChanged(List<int> partIndices)
    {
        if (partIndices.Count <= 0 || oam == null || SelectedFrameIndex < 0)
        {
            loadingPart = true;
            ResetPartData();
            loadingPart = false;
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
        catch { }
    }
    #endregion

    #endregion

    private void oamView_oam_Scrolled(object sender, PixelPointerEventArgs e)
    {
        if (e.Ctrl)
        {
            if (e.Delta.Y > 0) UpdateOamZoom(oamZoom + 1);
            if (e.Delta.Y < 0) UpdateOamZoom(oamZoom - 1);
            e.Handled = true;
        }
    }

    private void SetOamCursor(int hoveredIndex, bool hoveringSelection)
    {
        if (CurrentTool == Tool.Pencil) Cursor = CrossCursor;
        else if (hoveringSelection) Cursor = SizeAllCursor;
        else if (hoveredIndex == -1) Cursor = null;
        else Cursor = HandCursor;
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
        if (!e.IsLeft && !e.IsRight) return;
        if (PlayingAnimation) return;
        Point pixel = e.Pixel;

        if (CurrentTool == Tool.Pencil)
        {
            // (the context menu is not opened in this tool, see contextMenu_oam_Opening)
            if (e.IsRight) PickColor(pixel, OamPixelOf);
            if (e.IsLeft) StartStroke(pixel, OamPixelOf);
            return;
        }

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
        if (e.IsRight)
        {
            ContextMenuOpenedAt = pixel;
        }


        // SPECIFIC EDITING CODE
        if (!SelectedParts) return;
        MouseStartLocation = pixel;
        PartsStartLocation = GetMultiPartArea().Location;
    }

    private void oamView_oam_TileMouseMove(object sender, PixelPointerEventArgs e)
    {
        Point pixel = e.Pixel;
        lastOamMousePixel = pixel;

        if (oam == null) return;

        // General Part selection code
        if (PlayingAnimation) return;

        if (CurrentTool == Tool.Pencil)
        {
            Point? vramPixel = OamPixelOf(pixel);
            statusLabel_tileInfo.Text = vramPixel == null ? string.Empty : DescribeTile(vramPixel.Value.Y / 8 * 32 + vramPixel.Value.X / 8);
            if (currentStroke != null && e.Properties.IsLeftButtonPressed) DrawLine(pixel, OamPixelOf);
            return;
        }

        bool buttonPressed = e.Properties.IsLeftButtonPressed || e.Properties.IsRightButtonPressed;

        // Multi Select
        if (MultiSelectPivot is not null && buttonPressed)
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
        FinishStroke();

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
        FinishModifyingActionGroup();

        // PORT-NOTE (infrastructure): PixelCanvas marks the press as handled, so Avalonia never raises ContextRequested for it and the
        // attached ContextMenu does not open on a right click. Open it here (WinForms opened the menu on the mouse up as well).
        if (e.IsRight && !contextMenu_oam.IsOpen && oam != null && !PlayingAnimation)
        {
            // (posted: opened inside the release event the popup would be light-dismissed by that same event)
            Dispatcher.UIThread.Post(() =>
            {
                if (!contextMenu_oam.IsOpen && PrepareContextMenu()) contextMenu_oam.Open(tileDisplay_oam);
            }, DispatcherPriority.Input);
        }
    }
    #endregion

    #region Export / Import
    private void button_exportAnimation_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null)
        {
            MessageBox.Show("No animation loaded", "Animation Required", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string path = FileDialogs.SaveFile(this, "Export Animation", "GIF files (*.gif)|*.gif", "animation.gif");
        if (path == null) return;
        ExportAnimation(path);
    }

    /// <summary>Writes the animation as GIF (the part of the original handler after the file dialog).</summary>
    public void ExportAnimation(string fileName)
    {
        anim.SyncPartCounts();
        Rectangle oamBounds = anim.Oam.Bounds;
        oamBounds.X += OAM.FrameOriginX;
        oamBounds.Y += OAM.FrameOriginY;
        if (oamBounds.Width <= 0 || oamBounds.Height <= 0)
        {
            MessageBox.Show("The animation has no parts to export.", "Empty Animation", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using (GifWriter writer = new GifWriter(fileName, 500, 0))
        {
            for (int i = 0; i < anim.NumFrames; i++)
            {
                OAM.Frame frame = anim.Oam.Frames[i];

                byte[] frameVram = anim.BuildVram(i, out _);
                Bitmap frameImage = anim.Oam.DrawReal(frameVram, palette, 0, i);
                frameImage = frameImage.Crop(oamBounds);

                int frameDurationInMs = (int)(16.67f * frame.duration);
                writer.WriteFrame(frameImage, frameDurationInMs);
            }
        }
    }

    private void button_exportFrameGfx_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null || gfxImage == null) return;

        string path = FileDialogs.SaveFile(this, "Export Frame Graphics", "PNG files (*.png)|*.png", $"samus_{Hex.ToString(anim.Offset)}_frame_{SelectedFrameIndex}.png");
        if (path == null) return;

        // The graphics view is a 4bpp image with the palette row it is displayed with
        gfxImage.Save(path, ImageFormat.Png);
    }

    private void button_importFrameGfx_Click(object sender, RoutedEventArgs e)
    {
        if (anim == null || PlayingAnimation) return;

        string path = FileDialogs.OpenFile(this, "Import Frame Graphics", "Image files (*.png;*.bmp;*.gif)|*.png;*.bmp;*.gif");
        if (path == null) return;
        ImportFrameGfx(path);
    }

    /// <summary>Imports the image as graphics of the frame (the part of the original handler after the file dialog).</summary>
    public void ImportFrameGfx(string fileName)
    {
        int width = SamusAnimation.VramRowTiles * 8;
        int height = SamusAnimation.VramRows * 8;

        int[,] indices;
        try
        {
            using Bitmap image = new Bitmap(fileName);
            if (image.Width != width || image.Height != height)
            {
                MessageBox.Show($"The image has to be {width}x{height} pixels, like the exported frame graphics.",
                    "Invalid Image", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            indices = GetPaletteIndices(image);
        }
        catch (Exception ex)
        {
            MessageBox.Show("The image could not be loaded.\n\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Only tiles that are used by the frame's graphics are imported
        FinishStroke();
        FinishModifyingActionGroup();
        SamusDrawAction import = new SamusDrawAction();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                SamusTileSource? source = vramSources[y / 8 * SamusAnimation.VramRowTiles + x / 8];
                if (source == null) continue;
                import.SetPixel(source.Value.Gfx, source.Value.Row, source.Value.Tile * 8 + x % 8, y % 8, indices[x, y]);
            }
        }

        if (import.Count > 0) AddAction(import);
        DrawFrame(SelectedFrameIndex);
    }

    /// <summary>
    /// Gets the palette index of every pixel. Indexed images keep their indices,
    /// other images use the closest color of the palette row the graphics are displayed with.
    /// </summary>
    private int[,] GetPaletteIndices(Bitmap image)
    {
        int[,] indices = new int[image.Width, image.Height];

        if (image.PixelFormat == PixelFormat.Format4bppIndexed || image.PixelFormat == PixelFormat.Format8bppIndexed)
        {
            bool fourBit = image.PixelFormat == PixelFormat.Format4bppIndexed;
            BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, image.PixelFormat);
            byte[] bytes = new byte[data.Stride * image.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            image.UnlockBits(data);

            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    int value = fourBit
                        ? (bytes[y * data.Stride + x / 2] >> ((x & 1) == 0 ? 4 : 0)) & 0xF
                        : bytes[y * data.Stride + x];
                    indices[x, y] = value % 16;
                }
            }
            return indices;
        }

        Color[] colors = Enumerable.Range(0, 16).Select(c => palette.GetOpaqueColor(SelectedPaletteRow, c)).ToArray();
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color pixel = image.GetPixel(x, y);
                if (pixel.A < 128)
                {
                    indices[x, y] = 0;
                    continue;
                }

                int best = 0, bestDistance = int.MaxValue;
                for (int c = 0; c < 16; c++)
                {
                    int dr = pixel.R - colors[c].R, dg = pixel.G - colors[c].G, db = pixel.B - colors[c].B;
                    int distance = dr * dr + dg * dg + db * db;
                    if (distance < bestDistance)
                    {
                        best = c;
                        bestDistance = distance;
                    }
                }
                indices[x, y] = best;
            }
        }
        return indices;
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
        FinishStroke();
        FinishModifyingActionGroup();
        UndoRedo.Undo();
        setUndoRedoButtons();
        Status.ChangeMade();
        DrawFrame(SelectedFrameIndex);
        HandleSelectedPartChanged(SelectedPartIndices);
    }

    private void Redo()
    {
        FinishStroke();
        FinishModifyingActionGroup();
        UndoRedo.Redo();
        setUndoRedoButtons();
        Status.ChangeMade();
        DrawFrame(SelectedFrameIndex);
        HandleSelectedPartChanged(SelectedPartIndices);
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
        if (UndoRedos.Count == 0 || SelectedFrameIndex < 0)
        {
            button_undo.IsEnabled = button_redo.IsEnabled = false;
            return;
        }
        button_undo.IsEnabled = UndoRedo.CanUndo && !playingAnimation;
        button_redo.IsEnabled = UndoRedo.CanRedo && !playingAnimation;
    }

    private void button_undo_ButtonClick(object sender, RoutedEventArgs e) => Undo();

    private void button_redo_ButtonClick(object sender, RoutedEventArgs e) => Redo();

    private void button_undo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_undo.Flyout, UndoRedo.UndoStack, button_undo_DropDownItemClicked);

    private void button_redo_DropDownOpening(object sender, EventArgs e) => PopulateUndoRedoList((MenuFlyout)button_redo.Flyout, UndoRedo.RedoStack, button_redo_DropDownItemClicked);

    private void button_undo_DropDownItemClicked(int num)
    {
        for (int i = 0; i < num; i++) Undo();
    }

    private void button_redo_DropDownItemClicked(int num)
    {
        for (int i = 0; i < num; i++) Redo();
    }
    #endregion
}
