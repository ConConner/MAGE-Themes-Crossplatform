using System;

namespace mage.UI;

/// <summary>
/// macOS only: picks an application with the native NSOpenPanel. Avalonia's file picker cannot return an .app bundle: a bundle is a
/// directory, Avalonia turns the picked path into a folder item and OpenFilePickerAsync keeps only files (the selection was silently
/// dropped), and its "*.app" filter greys the bundles out.
/// </summary>
internal static class MacAppPicker
{
    /// <summary>Shows the panel modally (must run on the UI = main thread). Returns the chosen path (".app" bundle or executable) or null.</summary>
    public static string PickApplication(string title, string startDirectory = "/Applications")
    {
        if (!OperatingSystem.IsMacOS()) return null;
        return ObjC.WithPool(() =>
        {
            IntPtr panel = CreatePanel(title, startDirectory);
            const nint NSModalResponseOK = 1;
            if (ObjC.SendReturnNInt(panel, ObjC.Sel("runModal")) != NSModalResponseOK) return null;
            IntPtr url = ObjC.Send(ObjC.Send(panel, ObjC.Sel("URLs")), ObjC.Sel("firstObject"));
            if (url == IntPtr.Zero) return null;
            return mage.Test.NormalizeEmulatorPath(ObjC.ToManagedString(ObjC.Send(url, ObjC.Sel("path"))));
        });
    }

    /// <summary>A configured (not shown) open panel: files only, application bundles and Unix executables, starting in /Applications.</summary>
    internal static IntPtr CreatePanel(string title, string startDirectory)
    {
        IntPtr panel = ObjC.Send(ObjC.Class("NSOpenPanel"), ObjC.Sel("openPanel"));
        ObjC.SendBool(panel, ObjC.Sel("setCanChooseFiles:"), 1);
        ObjC.SendBool(panel, ObjC.Sel("setCanChooseDirectories:"), 0);
        ObjC.SendBool(panel, ObjC.Sel("setAllowsMultipleSelection:"), 0);
        ObjC.SendBool(panel, ObjC.Sel("setTreatsFilePackagesAsDirectories:"), 0);   // an .app is one selectable item
        // "app" = application bundles; plain command line emulators (mgba) are Unix executables
        ObjC.Send(panel, ObjC.Sel("setAllowedFileTypes:"), ObjC.NSArray(ObjC.NSString("app"), ObjC.NSString("public.unix-executable")));
        if (!string.IsNullOrEmpty(title))
        {
            ObjC.Send(panel, ObjC.Sel("setTitle:"), ObjC.NSString(title));
            ObjC.Send(panel, ObjC.Sel("setMessage:"), ObjC.NSString(title));
        }
        if (!string.IsNullOrEmpty(startDirectory))
        {
            IntPtr dirUrl = ObjC.Send(ObjC.Class("NSURL"), ObjC.Sel("fileURLWithPath:"), ObjC.NSString(startDirectory));
            ObjC.Send(panel, ObjC.Sel("setDirectoryURL:"), dirUrl);
        }
        return panel;
    }
}
