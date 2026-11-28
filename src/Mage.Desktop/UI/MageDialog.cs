using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using mage.Platform;
using System;

namespace mage.UI;

/// <summary>
/// Base class for dialogs ported from WinForms <c>Form.ShowDialog()</c>. Provides <see cref="DialogResult"/>
/// (assigning anything but <c>None</c> closes the dialog), <see cref="AcceptButton"/> (Enter) and
/// <see cref="CancelButton"/> (Escape). Closing with the title bar button sets <c>DialogResult.Cancel</c>.
/// <code>
/// var dlg = new FormFoo();
/// if (dlg.ShowDialogSync(this) == DialogResult.OK) { ... dlg.Value ... }
/// </code>
/// In XAML buttons can close the dialog declaratively: <c>&lt;Button Content="OK" ui:MageDialog.Result="OK"/&gt;</c>
/// (like <c>Button.DialogResult</c> in WinForms).
/// </summary>
public class MageDialog : Window
{
    public static readonly StyledProperty<Button> AcceptButtonProperty =
        AvaloniaProperty.Register<MageDialog, Button>(nameof(AcceptButton));
    public static readonly StyledProperty<Button> CancelButtonProperty =
        AvaloniaProperty.Register<MageDialog, Button>(nameof(CancelButton));

    /// <summary>Attached to a <see cref="Button"/>: clicking it sets the dialog's <see cref="DialogResult"/>.</summary>
    public static readonly AttachedProperty<DialogResult> ResultProperty =
        AvaloniaProperty.RegisterAttached<MageDialog, Button, DialogResult>("Result");

    public static DialogResult GetResult(Button b) => b.GetValue(ResultProperty);
    public static void SetResult(Button b, DialogResult value) => b.SetValue(ResultProperty, value);

    static MageDialog()
    {
        ResultProperty.Changed.AddClassHandler<Button>((b, e) =>
        {
            b.Click -= ResultButtonClick;
            if (e.NewValue is DialogResult r && r != DialogResult.None) b.Click += ResultButtonClick;
        });
    }

    private static void ResultButtonClick(object sender, RoutedEventArgs e)
    {
        var b = (Button)sender;
        MageDialog dlg = b.FindLogicalAncestorOfType<MageDialog>();
        if (dlg != null) dlg.DialogResult = GetResult(b);
    }

    private DialogResult dialogResult = DialogResult.None;
    private bool closingByResult;

    public MageDialog()
    {
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        CanResize = false;
        Icon = Icons.AppIcon;
        AddHandler(KeyDownEvent, OnDialogKeyDown, RoutingStrategies.Bubble);
    }

    protected override Type StyleKeyOverride => typeof(Window);

    /// <summary>
    /// True once the dialog was closed (WinForms <c>Form.IsDisposed</c>). Ported constructors that used to call <c>Close()</c> on
    /// themselves ("nothing to edit" ...) call <see cref="Abort"/>; the caller checks <c>if (!dlg.IsDisposed) dlg.ShowDialogSync(...)</c>.
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Marks the dialog as disposed (call from the constructor instead of <c>Close()</c> when the dialog must not be shown).</summary>
    protected void Abort()
    {
        IsDisposed = true;
        if (IsVisible) Close();
    }

    /// <summary>Result of the dialog. Setting a value other than <c>None</c> closes the window (like WinForms).</summary>
    public DialogResult DialogResult
    {
        get => dialogResult;
        set
        {
            dialogResult = value;
            if (value != DialogResult.None && IsVisible && !closingByResult)
            {
                closingByResult = true;
                try { Close(value); }
                finally { closingByResult = false; }
            }
        }
    }

    /// <summary>Button that is "clicked" when the user presses Enter.</summary>
    public Button AcceptButton
    {
        get => GetValue(AcceptButtonProperty);
        set => SetValue(AcceptButtonProperty, value);
    }

    /// <summary>Button that is "clicked" when the user presses Escape.</summary>
    public Button CancelButton
    {
        get => GetValue(CancelButtonProperty);
        set => SetValue(CancelButtonProperty, value);
    }

    /// <summary>Stores the result without closing (for use inside <c>OnClosing</c>).</summary>
    protected void SetResultWithoutClosing(DialogResult value) => dialogResult = value;

    protected override void OnClosed(EventArgs e)
    {
        IsDisposed = true;
        base.OnClosed(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && dialogResult == DialogResult.None)
            dialogResult = DialogResult.Cancel;
    }

    private void OnDialogKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Key == Key.Enter && AcceptButton != null && AcceptButton.IsEnabled && AcceptButton.IsVisible
            && e.Source is not Button)
        {
            Click(AcceptButton);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && CancelButton != null && CancelButton.IsEnabled && CancelButton.IsVisible)
        {
            Click(CancelButton);
            e.Handled = true;
        }
    }

    /// <summary>Programmatically clicks a button (raises <c>Button.Click</c>).</summary>
    public static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}

