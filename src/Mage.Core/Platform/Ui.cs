using System;

namespace mage.Platform;

// ---------------------------------------------------------------------------------------
// API CONTRACT (architect). Core code must never reference a UI toolkit. Whenever core code
// needs the user (message boxes, marshalling to the UI thread) it goes through Ui.Services,
// which the desktop application installs at start-up.
// ---------------------------------------------------------------------------------------

public enum MessageBoxButtons { OK, OKCancel, AbortRetryIgnore, YesNoCancel, YesNo, RetryCancel }

/// <summary>Same member names as WinForms so ported code compiles unchanged.</summary>
public enum MessageBoxIcon
{
    None = 0,
    Error = 16, Hand = 16, Stop = 16,
    Question = 32,
    Warning = 48, Exclamation = 48,
    Information = 64, Asterisk = 64,
}

public enum MessageBoxDefaultButton { Button1, Button2, Button3 }

/// <summary>Same member names as WinForms.</summary>
public enum DialogResult { None, OK, Cancel, Abort, Retry, Ignore, Yes, No }

/// <summary>Implemented by the UI layer (Mage.Desktop) and installed via <see cref="Ui.Services"/>.</summary>
public interface IUiServices
{
    /// <summary>Show a modal message box and block until the user closes it. Must be callable from the UI thread
    /// (the desktop implementation uses a nested dispatcher loop). Returns DialogResult.OK / Yes / No / Cancel ...;
    /// closing the window with the title bar button returns Cancel (or No for YesNo, OK for OK).</summary>
    DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton);

    /// <summary>Run <paramref name="action"/> on the UI thread (asynchronously, fire and forget).</summary>
    void Post(Action action);
}

public static class Ui
{
    /// <summary>Installed by the UI at start-up. Defaults to a console implementation (useful for tests/CLI).</summary>
    public static IUiServices Services { get; set; } = new ConsoleUiServices();

    private sealed class ConsoleUiServices : IUiServices
    {
        public DialogResult ShowMessage(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            Console.Error.WriteLine($"[{icon}] {caption}: {text}");
            return buttons switch
            {
                MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel => DialogResult.Yes,
                MessageBoxButtons.RetryCancel => DialogResult.Cancel,
                MessageBoxButtons.AbortRetryIgnore => DialogResult.Abort,
                _ => DialogResult.OK,
            };
        }
        public void Post(Action action) => action();
    }
}

/// <summary>Drop-in replacement for System.Windows.Forms.MessageBox used by core code (and usable by the UI).</summary>
public static class MessageBox
{
    public static DialogResult Show(string text) => Show(text, "", MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Show(string text, string caption) => Show(text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons) => Show(text, caption, buttons, MessageBoxIcon.None);
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        => Show(text, caption, buttons, icon, MessageBoxDefaultButton.Button1);
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        => Ui.Services.ShowMessage(text ?? "", caption ?? "", buttons, icon, defaultButton);
}
