using Avalonia.Controls;
using Avalonia.Threading;
using System;

namespace mage.UI;

/// <summary>
/// Binds the toolkit-free Core <see cref="Status"/> ("unsaved changes" tracking) to Avalonia controls: a <see cref="TextBlock"/>
/// that shows the status text and one or more controls (usually the "Apply" <see cref="Button"/>) whose <c>IsEnabled</c> is
/// switched. WinForms: <c>new Status(statusLabel, buttonApply)</c>.
/// <code>
/// status = StatusAdapter.Create(label_status, button_apply);
/// status.ChangeMade();   // label: "Unsaved changes", button enabled
/// </code>
/// Calls from other threads are marshalled to the UI thread.
/// </summary>
public static class StatusAdapter
{
    /// <summary>Creates a Core <see cref="Status"/> that writes into <paramref name="statusText"/> and enables / disables <paramref name="applyControls"/>.</summary>
    /// <param name="statusText">May be null (no text output).</param>
    /// <param name="applyControls">Controls whose <c>IsEnabled</c> follows "has unsaved changes" (may be empty).</param>
    public static Status Create(TextBlock statusText, params Control[] applyControls)
    {
        Action<string> setText = statusText == null ? null : text => OnUi(() => statusText.Text = text);
        Action<bool> setEnabled = applyControls == null || applyControls.Length == 0
            ? null
            : enabled => OnUi(() => { foreach (Control c in applyControls) if (c != null) c.IsEnabled = enabled; });
        return new Status(setText, setEnabled);
    }

    /// <summary>Variant for a status shown in a <see cref="ContentControl"/>/<see cref="Label"/>-like host (e.g. a status bar item).</summary>
    public static Status Create(ContentControl statusHost, params Control[] applyControls)
    {
        Action<string> setText = statusHost == null ? null : text => OnUi(() => statusHost.Content = text);
        Action<bool> setEnabled = applyControls == null || applyControls.Length == 0
            ? null
            : enabled => OnUi(() => { foreach (Control c in applyControls) if (c != null) c.IsEnabled = enabled; });
        return new Status(setText, setEnabled);
    }

    private static void OnUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(action);
    }
}
