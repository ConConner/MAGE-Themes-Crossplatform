using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mage.UI;

/// <summary>
/// Replacement for <c>Application.OpenForms</c> plus helpers to open editor windows.
/// <code>
/// WindowManager.ShowSingle&lt;FormPalette&gt;(this, () =&gt; new FormPalette());   // second call just activates the first
/// var dlg = WindowManager.Show&lt;FormAbout&gt;(this);
/// foreach (Window w in WindowManager.OpenWindows) ...
/// </code>
/// </summary>
public static class WindowManager
{
    private static readonly List<Window> Open = new();
    private static bool initialized;

    /// <summary>Raised when a window was opened or closed.</summary>
    public static event EventHandler OpenWindowsChanged;

    /// <summary>Hooks the global window opened/closed events (called by <c>App.Initialize</c>; idempotent).</summary>
    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) => Register(w), RoutingStrategies.Direct);
        Window.WindowClosedEvent.AddClassHandler<Window>((w, _) => Unregister(w), RoutingStrategies.Direct);
    }

    private static void Register(Window w)
    {
        if (Open.Contains(w)) return;
        Open.Add(w);
        OpenWindowsChanged?.Invoke(null, EventArgs.Empty);
    }

    private static void Unregister(Window w)
    {
        if (Open.Remove(w)) OpenWindowsChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>All currently open (visible) windows, oldest first.</summary>
    public static IReadOnlyList<Window> OpenWindows
    {
        get
        {
            Initialize();
            var list = new List<Window>(Open);
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
                foreach (Window w in d.Windows)
                    if (!list.Contains(w)) list.Add(w);
            list.RemoveAll(w => !w.IsVisible);
            return list;
        }
    }

    /// <summary>The application's main window (null in headless tests or during start-up).</summary>
    public static Window MainWindow
        => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    /// <summary>The active window, else the main window, else the most recently opened window; null if there is none.</summary>
    public static Window ActiveWindow
    {
        get
        {
            var windows = OpenWindows;
            Window active = windows.LastOrDefault(w => w.IsActive);
            if (active != null) return active;
            Window main = MainWindow;
            if (main != null && main.IsVisible) return main;
            return windows.LastOrDefault();
        }
    }

    /// <summary>Resolves the owner for a dialog: the given window, else <see cref="ActiveWindow"/> (never <paramref name="self"/>).</summary>
    public static Window ResolveOwner(Window owner, Window self = null)
    {
        if (owner != null && !ReferenceEquals(owner, self) && owner.IsVisible) return owner;
        Window active = ActiveWindow;
        return ReferenceEquals(active, self) ? null : active;
    }

    /// <summary>Open windows of type <typeparamref name="T"/>.</summary>
    public static IEnumerable<T> GetOpen<T>() where T : Window => OpenWindows.OfType<T>();

    /// <summary>Creates a new <typeparamref name="T"/> and shows it non-modally, owned by <paramref name="owner"/>.</summary>
    public static T Show<T>(Window owner = null) where T : Window, new()
    {
        var w = new T();
        ShowWindow(w, owner);
        return w;
    }

    /// <summary>
    /// Shows an existing instance of <typeparamref name="T"/> (brought to front, un-minimised) or creates one with
    /// <paramref name="factory"/> (default: <c>new T()</c>) and shows it.
    /// </summary>
    public static T ShowSingle<T>(Window owner = null, Func<T> factory = null) where T : Window
    {
        T existing = GetOpen<T>().FirstOrDefault();
        if (existing != null)
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return existing;
        }
        T w = factory != null ? factory() : Activator.CreateInstance<T>();
        ShowWindow(w, owner);
        return w;
    }

    private static void ShowWindow(Window w, Window owner)
    {
        // Non-modal windows are shown without an owner, like the WinForms original: an owned window always stays above its
        // owner (a child window on macOS). CenterOwner falls back to CenterScreen without an owner.
        w.Show();
    }

    /// <summary>Closes all open windows except <paramref name="except"/> (e.g. the main window).</summary>
    public static void CloseAll(Window except = null)
    {
        foreach (Window w in OpenWindows.Reverse().ToList())
            if (!ReferenceEquals(w, except)) w.Close();
    }
}
