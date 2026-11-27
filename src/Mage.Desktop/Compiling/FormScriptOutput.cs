// STUB (WP-Integration): replaced by WP-Options – keep the public members listed below, they are used by: FormMain.cs, Utility/Test.cs + FormMain.cs (now Core: ScriptOutputHook -> mage.UI.CoreHooks)
using System;
using System.Collections.Generic;
using Avalonia.Controls;
using mage.UI;

namespace mage.Compiling;

/// <summary>
/// STUB (modal dialog (MageDialog)) for <c>mage/Compiling/FormScriptOutput.cs</c>, owned by <b>WP-Options</b>. Only the members used from outside the class exist; bodies do nothing.
/// See docs/UI-API.md.
/// </summary>
[Stub("WP-Options")]
public class FormScriptOutput : MageDialog
{
    public FormScriptOutput(string scriptPath, string tempRomPath)
    {
        StubInfo.Apply(this);
    }

    public string NewOutputPath { get; private set; }   // original: string?
}
