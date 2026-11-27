using mage.Drawing;
using System;
using System.IO;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace mage.Core.Tests;

/// <summary>Shared skip reasons. Tests that need the bitmap implementation of Mage.Drawing use <see cref="DrawingFactAttribute"/>.</summary>
public static class TestSkips
{
    public const string NeedsDrawing = "needs Mage.Drawing implementation";
    public const string NeedsRom = "set MAGE_TEST_ROM_ZM to a Zero Mission (USA) ROM to run this test";

    /// <summary>Env var that points to the Zero Mission (U) test ROM.</summary>
    public const string RomEnvVar = "MAGE_TEST_ROM_ZM";

    private static bool? drawingImplemented;

    /// <summary>True when Mage.Drawing's Bitmap is implemented (probed once). Flip-free: the skip disappears
    /// automatically after the Drawing work package is merged.</summary>
    public static bool DrawingImplemented
    {
        get
        {
            if (drawingImplemented == null)
            {
                try
                {
                    using Bitmap b = new Bitmap(1, 1, PixelFormat.Format16bppRgb555);
                    using Graphics g = Graphics.FromImage(new Bitmap(1, 1));
                    drawingImplemented = true;
                }
                catch (NotImplementedException) { drawingImplemented = false; }
            }
            return drawingImplemented.Value;
        }
    }

    public static string RomPath
    {
        get
        {
            string p = Environment.GetEnvironmentVariable(RomEnvVar);
            return !string.IsNullOrEmpty(p) && File.Exists(p) ? p : null;
        }
    }
}

/// <summary>[Fact] that is skipped while Mage.Drawing still throws NotImplementedException.</summary>
public sealed class DrawingFactAttribute : FactAttribute
{
    public DrawingFactAttribute()
    {
        if (!TestSkips.DrawingImplemented) Skip = TestSkips.NeedsDrawing;
    }
}

/// <summary>[Fact] that is skipped when no test ROM is configured.</summary>
public sealed class RomFactAttribute : FactAttribute
{
    public RomFactAttribute()
    {
        if (TestSkips.RomPath == null) Skip = TestSkips.NeedsRom;
    }
}

/// <summary>[Fact] that needs the test ROM and the Drawing implementation.</summary>
public sealed class RomDrawingFactAttribute : FactAttribute
{
    public RomDrawingFactAttribute()
    {
        if (TestSkips.RomPath == null) Skip = TestSkips.NeedsRom;
        else if (!TestSkips.DrawingImplemented) Skip = TestSkips.NeedsDrawing;
    }
}

/// <summary>A temp directory that is deleted on dispose.</summary>
public sealed class TempDir : IDisposable
{
    public string Path { get; }

    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mage-core-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch { }
    }
}

/// <summary>Copies the read-only test ROM into a temp dir and opens it like FormMain.OpenROM does.</summary>
public sealed class RomFixture : IDisposable
{
    public TempDir Dir { get; } = new();
    public string RomFile { get; }

    public RomFixture()
    {
        string src = TestSkips.RomPath ?? throw new InvalidOperationException(TestSkips.NeedsRom);
        RomFile = Dir.File("zm.gba");
        File.Copy(src, RomFile);
        Open(RomFile);
    }

    public static void Open(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        if (!ROM.CheckROM(file, out string result)) throw new InvalidDataException(result);
        ROM.Initialize(file);
        Version.LoadProject(path);
        ROM.ResetEditedLists();
    }

    public void Dispose() => Dir.Dispose();
}

[CollectionDefinition("Rom")]
public class RomCollection { }
