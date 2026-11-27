// STUB (WP-Integration): replaced by WP-Editors-GfxPal – keep the public members listed below, they are used by: Editors/NewEditors/FormPaletteNew.cs
using System;
using System.Collections.Generic;
using System.Drawing;
using Avalonia.Controls;
using mage.UI;

namespace mage.Dialogs;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Dialogs/PaletteTransformationDialog.cs</c>, owned by <b>WP-Editors-GfxPal</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Editors-GfxPal")]
public class PaletteTransformationDialog : MageDialog
{
    public PaletteTransformationDialog(ushort[,] selectedColors, Color targetTint)
    {
        StubInfo.Apply(this);
    }

    public string ActionText { get; private set; } = "";

    public ushort[,] TransformedColors { get; private set; }

    /// <summary>(transformed colours, committed)</summary>
    public event Action<ushort[,], bool> PreviewChanged { add { } remove { } }
}
