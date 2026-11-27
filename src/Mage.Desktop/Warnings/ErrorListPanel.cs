// STUB (WP-Integration): replaced by WP-Main – keep the public members listed below, they are used by: FormMain.Designer.cs, FormMain.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Controls;
using mage.UI;

namespace mage.Warnings;

/// <summary>
/// STUB (UserControl) for <c>mage/Warnings/ErrorListPanel.cs</c>, owned by <b>WP-Main</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Main")]
public class ErrorListPanel : UserControl
{
    public ErrorListPanel()
    {
        StubInfo.Apply(this);
    }

    public void SetSource(RuleValidator validator) { /* STUB */ }

    public event Action<ClipdataError> ErrorActivated { add { } remove { } }

    public bool Collapsed { get; set; }

    public mage.Drawing.Image WarningIcon { get; set; }   // original: System.Drawing.Image?

    public Color AlternateRowBackColor { get; set; }

    public Color GridLineColor { get; set; }

    public Color HeaderBackColor { get; set; }

    public Color HeaderForeColor { get; set; }

    public Color HoverRowBackColor { get; set; }

    public Color ListBackColor { get; set; }

    public Color OutlineColor { get; set; }

    public Color RowForeColor { get; set; }

    public Color SelectedRowBackColor { get; set; }

    public Color SelectedRowForeColor { get; set; }
}
