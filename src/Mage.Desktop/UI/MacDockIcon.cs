using Avalonia.Platform;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace mage.UI;

/// <summary>
/// macOS only: sets the Dock icon (<c>[NSApp setApplicationIconImage:]</c>). Inside the .app bundle its's MAGE.icns is used anyway, but when
/// MAGE runs as a plain executable (<c>dotnet run</c>, the <c>osx-*.zip</c> folder) the Dock would show a generic "exec" icon. Avalonia's
/// <c>Window.Icon</c> does not change the Dock icon.
/// </summary>
internal static class MacDockIcon
{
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

            ObjC.WithPool(() =>
            {
                var pin = GCHandle.Alloc(png, GCHandleType.Pinned);
                try
                {
                    // NSData copies the bytes
                    IntPtr data = ObjC.Send(ObjC.Class("NSData"), ObjC.Sel("dataWithBytes:length:"), pin.AddrOfPinnedObject(), (nuint)png.Length);
                    IntPtr image = ObjC.Send(ObjC.Send(ObjC.Class("NSImage"), ObjC.Sel("alloc")), ObjC.Sel("initWithData:"), data);
                    if (image == IntPtr.Zero) return false;
                    IntPtr app = ObjC.Send(ObjC.Class("NSApplication"), ObjC.Sel("sharedApplication"));
                    ObjC.Send(app, ObjC.Sel("setApplicationIconImage:"), image);
                    ObjC.Send(image, ObjC.Sel("release"));
                    return true;
                }
                finally { pin.Free(); }
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("Dock icon: " + ex);
        }
    }
}
