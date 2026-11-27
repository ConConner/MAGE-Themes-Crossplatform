// STUB (WP-Integration): replaced by WP-Tools – keep the public members listed below, they are used by: FormMain.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Tools/FormClearRom.cs</c>, owned by <b>WP-Tools</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Tools")]
public class FormClearRom : MageDialog
{
    public FormClearRom()
    {
        StubInfo.Apply(this);
    }

    public bool CreateBackup { get; private set; }

    public RomClearer.Asset Selection { get; private set; }
}
