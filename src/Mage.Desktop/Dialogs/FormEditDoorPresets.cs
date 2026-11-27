// STUB (WP-Integration): replaced by WP-Main – keep the public members listed below, they are used by: FormEditDoor.cs
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Dialogs/FormEditDoorPresets.cs</c>, owned by <b>WP-Main</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Main")]
public class FormEditDoorPresets : MageDialog
{
    public FormEditDoorPresets(bool isX)
    {
        StubInfo.Apply(this);
    }

    public byte Result { get; private set; }   // chosen preset value (valid when DialogResult == OK)
}
