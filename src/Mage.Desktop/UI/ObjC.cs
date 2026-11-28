using System;
using System.Runtime.InteropServices;

namespace mage.UI;

/// <summary>Minimal Objective-C runtime bridge for the few AppKit calls Avalonia does not offer (macOS only).</summary>
internal static class ObjC
{
    private const string Lib = "/usr/lib/libobjc.A.dylib";

    [DllImport(Lib)] private static extern IntPtr objc_getClass(string name);
    [DllImport(Lib)] private static extern IntPtr sel_registerName(string name);

    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr arg1, nuint arg2);
    /// <summary>For setters taking a BOOL (one byte).</summary>
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendBool(IntPtr receiver, IntPtr selector, byte value);
    /// <summary>For methods returning a BOOL.</summary>
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern byte SendReturnBool(IntPtr receiver, IntPtr selector);
    /// <summary>For methods returning an NSInteger (e.g. runModal).</summary>
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nint SendReturnNInt(IntPtr receiver, IntPtr selector);

    public static IntPtr Class(string name) => objc_getClass(name);
    public static IntPtr Sel(string name) => sel_registerName(name);

    /// <summary>An autoreleased NSString.</summary>
    public static IntPtr NSString(string s)
    {
        IntPtr utf8 = Marshal.StringToCoTaskMemUTF8(s);
        try { return Send(Class("NSString"), Sel("stringWithUTF8String:"), utf8); }
        finally { Marshal.FreeCoTaskMem(utf8); }
    }

    public static string ToManagedString(IntPtr nsString)
        => nsString == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(Send(nsString, Sel("UTF8String")));

    /// <summary>An autoreleased NSArray of the given objects.</summary>
    public static IntPtr NSArray(params IntPtr[] objects)
    {
        var pin = GCHandle.Alloc(objects, GCHandleType.Pinned);
        try { return Send(Class("NSArray"), Sel("arrayWithObjects:count:"), pin.AddrOfPinnedObject(), (nuint)objects.Length); }
        finally { pin.Free(); }
    }

    /// <summary>Runs <paramref name="body"/> inside an NSAutoreleasePool.</summary>
    public static T WithPool<T>(Func<T> body)
    {
        IntPtr pool = Send(Send(Class("NSAutoreleasePool"), Sel("alloc")), Sel("init"));
        try { return body(); }
        finally { Send(pool, Sel("drain")); }
    }
}
