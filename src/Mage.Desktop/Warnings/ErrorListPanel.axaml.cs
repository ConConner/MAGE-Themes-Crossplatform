using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using DColor = System.Drawing.Color;

namespace mage.Warnings;

/// <summary>
/// Port of <c>mage/Warnings/ErrorListPanel.cs</c>: collapsible list of the rule warnings of the current room (position, rule, description).
/// Activating a row (double click / Enter) raises <see cref="ErrorActivated"/> (FormMain highlights the block in the room view).
/// The original owner-drawn ListView became a <see cref="ListBox"/>; the colour properties are optional overrides (empty = theme).
/// </summary>
public partial class ErrorListPanel : UserControl
{
    private const int HeaderHeight = 24;

    private RuleError[] _items = Array.Empty<RuleError>();
    private bool _collapsed;
    private double _expandedHeight = 160;
    private bool _suppressActivate;
    private RuleValidator _source;
    private Bitmap _icon;

    public event Action<RuleError> ErrorActivated;

    /// <summary>Raised when the user picks a fix from a warning's context menu.</summary>
    public event Action<RuleError, FixStrategy> FixRequested;

    private readonly ContextMenu _fixMenu = new();

    /// <summary>One row of the list.</summary>
    public sealed class Row
    {
        public IImage Icon { get; init; }
        public string Position { get; init; }
        public string Rule { get; init; }
        public string Message { get; init; }
        public RuleError Error { get; init; }
    }

    public ErrorListPanel()
    {
        InitializeComponent();
        header.PointerPressed += (_, _) => Collapsed = !Collapsed;
        list.DoubleTapped += (_, _) => ActivateSelected();
        list.KeyDown += (_, e) => { if (e.Key == Key.Enter) ActivateSelected(); };
        // right click (which also selects the row), the context menu key and Shift+F10 open the fix menu of the selected row
        _fixMenu.Opening += (_, e) => { if (!BuildFixMenu()) e.Cancel = true; };
        list.ContextMenu = _fixMenu;
        SetupGrip();
        UpdateTitle();
        UpdateColors();
    }

    #region Theme (optional overrides; DColor.Empty = take the colour of the current theme)

    public DColor HeaderBackColor { get => _headerBack; set { _headerBack = value; UpdateColors(); } }
    public DColor HeaderForeColor { get => _headerFore; set { _headerFore = value; UpdateColors(); } }
    public DColor ListBackColor { get => _listBack; set { _listBack = value; UpdateColors(); } }
    public DColor RowForeColor { get => _rowFore; set { _rowFore = value; UpdateColors(); } }
    public DColor AlternateRowBackColor { get; set; }
    public DColor HoverRowBackColor { get; set; }
    public DColor SelectedRowBackColor { get; set; }
    public DColor SelectedRowForeColor { get; set; }
    public DColor GridLineColor { get; set; }
    public DColor OutlineColor { get => _outline; set { _outline = value; UpdateColors(); } }
    private DColor _headerBack, _headerFore, _listBack, _rowFore, _outline;

    /// <summary>Glyph shown in the first column (set by the main window: <c>Properties.Resources.error</c>).</summary>
    public mage.Drawing.Image WarningIcon
    {
        get => _warningIcon;
        set
        {
            _warningIcon = value;
            _icon?.Dispose();
            _icon = value is mage.Drawing.Bitmap b ? b.ToAvalonia() : value == null ? null : new mage.Drawing.Bitmap(value).ToAvalonia();
            Rebuild();
        }
    }
    private mage.Drawing.Image _warningIcon;

    private void UpdateColors()
    {
        if (!_headerBack.IsEmpty) header.Background = _headerBack.ToBrush();
        if (!_headerFore.IsEmpty) label_title.Foreground = _headerFore.ToBrush();
        if (!_listBack.IsEmpty) list.Background = _listBack.ToBrush();
        if (!_rowFore.IsEmpty) list.Foreground = _rowFore.ToBrush();
        if (!_outline.IsEmpty) border_outer.BorderBrush = _outline.ToBrush();
    }

    /// <summary>Maps a project <c>ColorTheme</c> onto the panel (original: called by ThemeSwitcher; the Avalonia theme does this automatically now).</summary>
    public void ApplyProjectTheme(mage.Theming.ColorTheme theme) { }

    #endregion

    #region Data

    /// <summary>Hook to <c>RuleValidator.ErrorsChanged</c>.</summary>
    public void SetSource(RuleValidator validator)
    {
        if (_source != null) _source.ErrorsChanged -= OnErrorsChanged;
        _source = validator;
        validator.ErrorsChanged -= OnErrorsChanged;
        validator.ErrorsChanged += OnErrorsChanged;
        OnErrorsChanged(validator);
    }

    private void OnErrorsChanged(RuleValidator validator)
    {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(() => OnErrorsChanged(validator)); return; }
        SetErrors(validator.Errors);
    }

    public void SetErrors(IEnumerable<RuleError> errors)
    {
        _items = errors
            .OrderBy(e => e.Y)
            .ThenBy(e => e.X)
            .ToArray();
        Rebuild();
    }

    /// <summary>The warnings currently shown (for tests).</summary>
    public IReadOnlyList<RuleError> Items => _items;

    private void Rebuild()
    {
        _suppressActivate = true;
        try
        {
            list.ItemsSource = _items.Select(err => new Row
            {
                Icon = _icon,
                Position = err.PositionText,
                Rule = err.Rule?.Name ?? string.Empty,
                Message = err.Message,
                Error = err,
            }).ToList();
        }
        finally { _suppressActivate = false; }
        UpdateTitle();
    }

    private void ActivateSelected()
    {
        if (_suppressActivate) return;
        if (list.SelectedItem is not Row row) return;

        _suppressActivate = true;
        try { ErrorActivated?.Invoke(row.Error); }
        finally { _suppressActivate = false; }
    }

    /// <summary>Activates the row of the given item index (as a double click does; for tests).</summary>
    public void Activate(int index)
    {
        list.SelectedIndex = index;
        ActivateSelected();
    }

    #endregion

    #region Fixes

    /// <summary>Fills the fix menu for the selected row; false if no row is selected.</summary>
    private bool BuildFixMenu()
    {
        if (list.SelectedItem is not Row row) return false;
        RuleError error = row.Error;

        var items = new List<Control>
        {
            new MenuItem { Header = "Fixes", FontWeight = FontWeight.Bold, IsHitTestVisible = false, Focusable = false },
            new Separator(),
        };
        if (error.Fixes.Count == 0)
        {
            items.Add(new MenuItem { Header = "No fixes available", IsEnabled = false });
        }
        else
        {
            foreach (FixStrategy fix in error.Fixes)
            {
                var item = new MenuItem { Header = fix.Description, Tag = fix };
                item.Click += (_, _) => FixRequested?.Invoke(error, fix);
                items.Add(item);
            }
        }
        _fixMenu.ItemsSource = items;
        return true;
    }

    /// <summary>Selects the row of the given index and opens its fix menu (as a right click does; for tests).</summary>
    public ContextMenu OpenFixMenu(int index)
    {
        list.SelectedIndex = index;
        BuildFixMenu();     // (Opening is only raised for a context request, not for Open())
        _fixMenu.Open(list);
        return _fixMenu;
    }

    #endregion

    #region Collapse

    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value) return;
            if (value && !double.IsNaN(Height) && Height > HeaderHeight + 6) _expandedHeight = Height;
            _collapsed = value;
            list.IsVisible = !value;
            columnHeader.IsVisible = !value;
            grip.IsVisible = !value;
            Height = value ? HeaderHeight + 2 : _expandedHeight;
            UpdateTitle();
        }
    }

    private void UpdateTitle() =>
        label_title.Text = $"{(_collapsed ? "▶" : "▼")}  {_items.Length} Warning{(_items.Length == 1 ? "" : "s")}";

    /// <summary>Dragging the thin strip above the header resizes the panel (original: a Splitter in the host form).</summary>
    private void SetupGrip()
    {
        double startY = 0, startHeight = 0;
        bool dragging = false;
        grip.PointerPressed += (_, e) =>
        {
            if (_collapsed) return;
            dragging = true;
            startY = e.GetPosition(Parent as Visual).Y;
            startHeight = Height;
            e.Pointer.Capture(grip);
        };
        grip.PointerMoved += (_, e) =>
        {
            if (!dragging) return;
            double dy = startY - e.GetPosition(Parent as Visual).Y;
            Height = Math.Clamp(startHeight + dy, 60, 600);
            _expandedHeight = Height;
        };
        grip.PointerReleased += (_, e) => { dragging = false; e.Pointer.Capture(null); };
    }

    #endregion
}
