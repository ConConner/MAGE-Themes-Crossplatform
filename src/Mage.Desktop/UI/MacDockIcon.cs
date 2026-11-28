using Avalonia.Platform;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace mage.UI;

/// <summary>
/// macOS only: sets the Dock icon (<c>[NSApp setApplicationIconImage:]</c>). Inside MAGE.app the bundle's MAGE.icns is used anyway, but when
/// MAGE runs as a plain executable (<c>dotnet run</c>, the <c>osx-*.zip</c> folder) the Dock would show a generic "exec" icon. Avalonia's
/// <c>Window.Icon</c> does not change the Dock icon.
/// </summary>
internal static class MacDockIcon
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg1, nuint arg2);

    /// <summary>Sets the Dock icon from a PNG asset. Must run on the main (UI) thread after Avalonia started. Never throws.</summary>
    public static void Apply(string assetUri = "avares://MAGE/Assets/mage-512.png")
    {
        if (!OperatingSystem.IsMacOS()) return;
        try
        {
            byte[] png;
            using (Stream s = AssetLoader.Open(new Uri(assetUri)))
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                png = ms.ToArray();
            }

            IntPtr pool = Send(Send(objc_getClass("NSAutoreleasePool"), sel_registerName("alloc")), sel_registerName("init"));
            try
            {
                var pin = GCHandle.Alloc(png, GCHandleType.Pinned);
                try
                {
                    // NSData copies the bytes
                    IntPtr data = Send(objc_getClass("NSData"), sel_registerName("dataWithBytes:length:"), pin.AddrOfPinnedObject(), (nuint)png.Length);
                    IntPtr image = Send(Send(objc_getClass("NSImage"), sel_registerName("alloc")), sel_registerName("initWithData:"), data);
                    if (image == IntPtr.Zero) return;
                    IntPtr app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                    Send(app, sel_registerName("setApplicationIconImage:"), image);
                    Send(image, sel_registerName("release"));
                }
                finally { pin.Free(); }
            }
            finally { Send(pool, sel_registerName("drain")); }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Dock icon: " + ex);
        }
    }
}
