using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using mage.UI;
using System;

namespace mage;

/// <summary>Helpers shared by the controls of the main window.</summary>
internal static class MainIcons
{
    public static Image Make(string iconName, double size = 16)
    {
        Bitmap bmp = string.IsNullOrEmpty(iconName) ? null : Icons.TryGet(iconName);
        var image = new Image { Source = bmp, Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
        return image;
    }
}

/// <summary>
/// Menu item with a WinForms-like <see cref="Checked"/> state that is <b>not</b> toggled by the control itself (the original handlers toggle manually and keep the
/// menu / toolbar / checkbox copies of one option in sync). The state is shown as a highlighted icon (or a check mark when there is no icon).
/// </summary>
public class CheckMenuItem : MenuItem
{
    private string iconName;
    private bool isChecked;
    private bool hasCheckMark = true;

    protected override Type StyleKeyOverride => typeof(MenuItem);

    /// <summary>Name of an image of <see cref="mage.UI.Icons"/> shown in the icon column.</summary>
    public string IconName { get => iconName; set { iconName = value; UpdateIcon(); } }

    /// <summary>WinForms <c>ToolStripMenuItem.Checked</c>.</summary>
    public bool Checked { get => isChecked; set { if (isChecked == value) return; isChecked = value; UpdateIcon(); } }

    /// <summary>WinForms <c>Enabled</c>.</summary>
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }

    /// <summary>WinForms <c>Visible</c>.</summary>
    public bool Visible { get => IsVisible; set => IsVisible = value; }

    public CheckMenuItem() { UpdateIcon(); }

    private void UpdateIcon()
    {
        Control content = null;
        if (!string.IsNullOrEmpty(iconName)) content = MainIcons.Make(iconName);
        else if (isChecked && hasCheckMark)
            content = new TextBlock { Text = "✓", FontSize = 13, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        if (content == null && !isChecked) { Icon = null; return; }
        var border = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(isChecked && !string.IsNullOrEmpty(iconName) ? 1 : 0),
            Child = content,
        };
        if (isChecked && !string.IsNullOrEmpty(iconName))
        {
            border.Bind(Border.BackgroundProperty, border.GetResourceObservable("MageSelectionBrush"));
            border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("MageAccentBrush"));
        }
        if (content is Image img) { img.HorizontalAlignment = HorizontalAlignment.Center; img.VerticalAlignment = VerticalAlignment.Center; }
        Icon = border;
    }
}

/// <summary>Menu item with an image from <see cref="mage.UI.Icons"/> plus WinForms-like <c>Enabled</c>/<c>Visible</c>.</summary>
public class IconMenuItem : MenuItem
{
    private string iconName;
    protected override Type StyleKeyOverride => typeof(MenuItem);
    public string IconName
    {
        get => iconName;
        set { iconName = value; Icon = string.IsNullOrEmpty(value) ? null : MainIcons.Make(value); }
    }
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }
    public bool Visible { get => IsVisible; set => IsVisible = value; }
}

/// <summary>Flat toolbar button showing an icon (<c>ToolStripButton</c>).</summary>
public class ToolButton : Button
{
    private string iconName;
    protected override Type StyleKeyOverride => typeof(Button);

    public ToolButton()
    {
        Classes.Add("tool");
        Focusable = false;
    }

    public string IconName
    {
        get => iconName;
        set { iconName = value; Content = MainIcons.Make(value); }
    }

    /// <summary>WinForms <c>ToolTipText</c>.</summary>
    public string ToolTipText { get => ToolTip.GetTip(this) as string; set => ToolTip.SetTip(this, string.IsNullOrEmpty(value) ? null : value); }

    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }
    public bool Visible { get => IsVisible; set => IsVisible = value; }
}

/// <summary>Toggle toolbar button that does not toggle itself: the click handler sets <see cref="Checked"/> like the WinForms original.</summary>
public class ToolToggle : ToggleButton
{
    private string iconName;
    protected override Type StyleKeyOverride => typeof(ToggleButton);

    public ToolToggle()
    {
        Classes.Add("tool");
        Focusable = false;
    }

    protected override void Toggle() { /* the owner toggles (WinForms ToolStripButton without CheckOnClick) */ }

    public string IconName
    {
        get => iconName;
        set { iconName = value; Content = MainIcons.Make(value); }
    }

    public string ToolTipText { get => ToolTip.GetTip(this) as string; set => ToolTip.SetTip(this, string.IsNullOrEmpty(value) ? null : value); }

    public new bool Checked { get => IsChecked == true; set => IsChecked = value; }
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }
    public bool Visible { get => IsVisible; set => IsVisible = value; }
}

/// <summary>Simple replacement for the WinForms <c>GroupBox</c>: header text above a bordered content area (template built in code so every window can use it).</summary>
public class GroupPanel : ContentControl
{
    public static readonly StyledProperty<string> HeaderProperty = AvaloniaProperty.Register<GroupPanel, string>(nameof(Header));
    public string Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    protected override Type StyleKeyOverride => typeof(GroupPanel);
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }

    public GroupPanel()
    {
        Padding = new Thickness(6, 2, 6, 6);
        Template = new Avalonia.Controls.Templates.FuncControlTemplate<GroupPanel>((owner, scope) =>
        {
            var title = new TextBlock { Margin = new Thickness(0, 0, 0, 4), FontWeight = FontWeight.SemiBold, Opacity = 0.85 };
            title.Bind(TextBlock.TextProperty, owner.GetObservable(HeaderProperty));
            DockPanel.SetDock(title, Dock.Top);
            var presenter = new ContentPresenter { Name = "PART_ContentPresenter" };
            presenter.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentProperty));
            presenter.Bind(ContentPresenter.ContentTemplateProperty, owner.GetObservable(ContentTemplateProperty));
            var dock = new DockPanel();
            dock.Children.Add(title);
            dock.Children.Add(presenter);
            var border = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Child = dock };
            border.Bind(Border.PaddingProperty, owner.GetObservable(PaddingProperty));
            border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("MagePrimaryOutlineBrush"));
            return border;
        });
    }
}

/// <summary>CheckBox with the WinForms <c>Checked</c>/<c>Enabled</c> properties (the main window code is ported 1:1).</summary>
public class OptionCheckBox : CheckBox
{
    protected override Type StyleKeyOverride => typeof(CheckBox);
    public new bool Checked { get => IsChecked == true; set => IsChecked = value; }
    public bool Enabled { get => IsEnabled; set => IsEnabled = value; }
}
