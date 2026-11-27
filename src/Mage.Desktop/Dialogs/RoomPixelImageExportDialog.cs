// STUB (WP-Integration): replaced by WP-Main – keep the public members listed below, they are used by: FormMain.cs, Dialogs/AreaImageExportDialog.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Dialogs;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Dialogs/RoomPixelImageExportDialog.cs</c>, owned by <b>WP-Main</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Main")]
public class RoomPixelImageExportDialog : MageDialog
{
    public RoomPixelImageExportDialog()
    {
        StubInfo.Apply(this);
    }

    public PixelImageColors Colors { get; private set; } = new PixelImageColors();   // PixelImageColors lives in Core now
}
