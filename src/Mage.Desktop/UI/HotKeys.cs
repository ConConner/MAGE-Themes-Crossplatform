using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Collections.Generic;

namespace mage.UI;

/// <summary>
/// Keyboard shortcut helpers. <see cref="Primary"/> is Control on Windows/Linux and Command (Meta) on macOS - the original
/// MAGE shortcuts "Ctrl+S" therefore become Cmd+S there automatically.
/// <code>
/// menuItem_save.InputGesture = HotKeys.Parse("Ctrl+S");
/// window.BindHotKey("Ctrl+Shift+Z", () =&gt; Redo());
/// if (HotKeys.IsPrimary(e.KeyModifiers) &amp;&amp; e.Key == Key.C) ...
/// </code>
/// </summary>
public static class HotKeys
{
    /// <summary>Control, or Meta (Command) on macOS.</summary>
    public static KeyModifiers Primary { get; } = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    /// <summary>
    /// On macOS: rewrites every <see cref="MenuItem.InputGesture"/> that uses Control (e.g. <c>InputGesture="Ctrl+X"</c> written in XAML) to
    /// Command, so menu labels match the real shortcuts (which are bound with <see cref="Primary"/>). No-op elsewhere. Called once by App.
    /// </summary>
    public static void InstallPlatformGestureLabels() => InstallPlatformGestureLabels(OperatingSystem.IsMacOS());

    internal static void InstallPlatformGestureLabels(bool mac)
    {
        if (!mac || installed) return;
        installed = true;
        MenuItem.InputGestureProperty.Changed.AddClassHandler<MenuItem>((item, _) => item.InputGesture = ToPlatform(item.InputGesture, mac));
    }

    private static bool installed;

    /// <summary>Control → Meta when <paramref name="mac"/>; other gestures are returned unchanged.</summary>
    internal static KeyGesture ToPlatform(KeyGesture g, bool mac)
    {
        if (!mac || g == null || (g.KeyModifiers & KeyModifiers.Control) == 0) return g;
        return new KeyGesture(g.Key, (g.KeyModifiers & ~KeyModifiers.Control) | KeyModifiers.Meta);
    }

    /// <summary>True if the primary modifier is down (other modifiers are ignored).</summary>
    public static bool IsPrimary(KeyModifiers modifiers) => (modifiers & Primary) != 0;

    /// <summary>Primary + <paramref name="key"/> (+ optional extra modifiers).</summary>
    public static KeyGesture Gesture(Key key, KeyModifiers extra = KeyModifiers.None) => new(key, Primary | extra);

    /// <summary>Gesture without the primary modifier.</summary>
    public static KeyGesture Plain(Key key, KeyModifiers modifiers = KeyModifiers.None) => new(key, modifiers);

    /// <summary>
    /// Parses WinForms style shortcut text: <c>"Ctrl+S"</c>, <c>"Control, Shift, Z"</c>, <c>"Ctrl+Shift+Oemplus"</c>, <c>"F5"</c>,
    /// <c>"Alt+Enter"</c>, <c>"Del"</c>, <c>"Ctrl+D1"</c>. "Ctrl"/"Control" means <see cref="Primary"/>; use "RawCtrl" for the physical
    /// control key. Throws <see cref="FormatException"/> for unknown text; see <see cref="TryParse"/>.
    /// </summary>
    public static KeyGesture Parse(string text)
        => TryParse(text, out KeyGesture g) ? g : throw new FormatException($"Cannot parse hotkey '{text}'");

    public static bool TryParse(string text, out KeyGesture gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        KeyModifiers mods = KeyModifiers.None;
        Key key = Key.None;
        foreach (string raw in text.Split(new[] { '+', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": case "control": case "primary": case "cmd": case "command": mods |= Primary; continue;
                case "rawctrl": mods |= KeyModifiers.Control; continue;
                case "shift": mods |= KeyModifiers.Shift; continue;
                case "alt": case "menu": case "option": mods |= KeyModifiers.Alt; continue;
                case "meta": case "win": case "windows": case "super": mods |= KeyModifiers.Meta; continue;
            }
            if (key != Key.None || !TryParseKey(raw, out key)) return false;
        }
        if (key == Key.None) return false;
        gesture = new KeyGesture(key, mods);
        return true;
    }

    private static readonly Dictionary<string, Key> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["return"] = Key.Enter, ["enter"] = Key.Enter, ["esc"] = Key.Escape, ["escape"] = Key.Escape,
        ["del"] = Key.Delete, ["delete"] = Key.Delete, ["back"] = Key.Back, ["backspace"] = Key.Back,
        ["ins"] = Key.Insert, ["insert"] = Key.Insert, ["prior"] = Key.PageUp, ["pageup"] = Key.PageUp,
        ["next"] = Key.PageDown, ["pagedown"] = Key.PageDown, ["space"] = Key.Space, ["tab"] = Key.Tab,
        ["oemplus"] = Key.OemPlus, ["oemminus"] = Key.OemMinus, ["oemcomma"] = Key.OemComma, ["oemperiod"] = Key.OemPeriod,
        ["add"] = Key.Add, ["subtract"] = Key.Subtract, ["multiply"] = Key.Multiply, ["divide"] = Key.Divide,
        ["plus"] = Key.OemPlus, ["minus"] = Key.OemMinus, ["+"] = Key.OemPlus, ["-"] = Key.OemMinus,
        ["oemtilde"] = Key.OemTilde, ["oem3"] = Key.OemTilde, ["oemopenbrackets"] = Key.OemOpenBrackets,
        ["oemclosebrackets"] = Key.OemCloseBrackets, ["oempipe"] = Key.OemPipe, ["oemquestion"] = Key.OemQuestion,
        ["oemsemicolon"] = Key.OemSemicolon, ["oemquotes"] = Key.OemQuotes,
    };

    private static bool TryParseKey(string name, out Key key)
    {
        if (Aliases.TryGetValue(name, out key)) return true;
        if (name.Length == 2 && (name[0] == 'D' || name[0] == 'd') && char.IsDigit(name[1]))   // WinForms "D1"
            return Enum.TryParse("D" + name[1], out key);
        if (name.Length == 1 && char.IsDigit(name[0]))
            return Enum.TryParse("D" + name, out key);
        return Enum.TryParse(name, true, out key) && key != Key.None;
    }

    /// <summary>Adds a <see cref="KeyBinding"/> for <paramref name="gesture"/> (WinForms style text) to the control.</summary>
    public static void BindHotKey(this Control control, string gesture, Action action)
        => control.BindHotKey(Parse(gesture), action);

    public static void BindHotKey(this Control control, KeyGesture gesture, Action action)
    {
        if (control == null) throw new ArgumentNullException(nameof(control));
        control.KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = new ActionCommand(action) });
    }

    private sealed class ActionCommand : System.Windows.Input.ICommand
    {
        private readonly Action action;
        public ActionCommand(Action action) { this.action = action; }
        public event EventHandler CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object parameter) => true;
        public void Execute(object parameter) => action();
    }
}
