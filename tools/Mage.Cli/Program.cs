using mage;
using mage.Drawing;
using mage.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace mage.Cli;

/// <summary>
/// Small console front end for Mage.Core, meant for verifying the port (esp. rendering) without a UI.
///   mage-cli info &lt;rom&gt;
///   mage-cli render-room &lt;rom&gt; &lt;area&gt; &lt;room&gt; &lt;out.png&gt; [options]
/// The ROM is only read; nothing is written next to it.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] is "-h" or "--help" or "help") { PrintUsage(); return args.Length == 0 ? 1 : 0; }
            return args[0] switch
            {
                "info" => Info(args.Skip(1).ToArray()),
                "render-room" => RenderRoom(args.Skip(1).ToArray()),
                _ => Fail($"Unknown command '{args[0]}'."),
            };
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("error: " + e.GetType().Name + ": " + e.Message);
            if (Environment.GetEnvironmentVariable("MAGE_CLI_TRACE") == "1") Console.Error.WriteLine(e);
            return 2;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine(@"mage-cli - command line helper for MAGE X Themes (Mage.Core)

  mage-cli info <rom>
      Print game code, version, areas and room counts.

  mage-cli render-room <rom> <area> <room> <out.png> [options]
      Render a room like the main window does. Area / room numbers are decimal or 0x-hex.
      Default: BG0-BG3 + sprites visible, all overlays (outlines, clipdata) off.

      --layers <list>     visible background layers, comma separated numbers or 'none' (default 0,1,2,3)
      --no-bg0 .. --no-bg3  hide a single layer
      --no-sprites        do not draw sprites
      --enemy-set <n>     sprite set / enemy list shown (0-2, default 0)
      --outline-sprites   outline sprites
      --doors             outline doors
      --scrolls           outline scrolls
      --screens           outline screens
      --clip              draw clipdata collision overlay (alias --clip-collision)
      --clip-breakable    draw breakable clipdata overlay
      --clip-values       draw clipdata values overlay
      --overlays          enable all of the overlays above
      --zoom <n>          integer nearest-neighbour scale factor (default 1)");
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine("error: " + message);
        PrintUsage();
        return 1;
    }

    private static int ParseNumber(string s)
    {
        s = s.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return Convert.ToInt32(s[2..], 16);
        return int.Parse(s);
    }

    /// <summary>Opens a ROM exactly like FormMain.OpenROM (without the UI parts).</summary>
    internal static void OpenRom(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        if (!ROM.CheckROM(file, out string result)) throw new InvalidDataException(result);
        ROM.Initialize(file);
        Version.LoadProject(path);
        ROM.ResetEditedLists(); // FormMain.InitializePart1 does this after opening
    }

    private static int Info(string[] args)
    {
        if (args.Length != 1) return Fail("info needs exactly one argument: <rom>");
        OpenRom(args[0]);

        Console.WriteLine($"File:        {args[0]}");
        Console.WriteLine($"Game code:   {Version.GameCode} ({(Version.IsMF ? "Metroid Fusion" : "Metroid Zero Mission")})");
        Console.WriteLine($"ROM size:    {ROM.Stream.Length} bytes");
        Console.WriteLine($"Tilesets:    {Version.NumOfTilesets}   Spritesets: {Version.NumOfSpritesets}   Minimaps: {Version.NumOfMinimaps}");
        Console.WriteLine("Areas:");
        for (int i = 0; i < Version.AreaNames.Length; i++)
            Console.WriteLine($"  {i}: {Version.AreaNames[i]} ({Version.RoomsPerArea[i]} rooms)");
        return 0;
    }

    private sealed class ViewOptions : IRoomViewOptions
    {
        public int EnemySet { get; set; }
        public bool ViewSprites { get; set; } = true;
        public bool OutlineSprites { get; set; }
        public bool OutlineDoors { get; set; }
        public bool OutlineScrolls { get; set; }
        public bool ViewCollision { get; set; }
        public bool ViewBreakable { get; set; }
        public bool ViewValues { get; set; }
        public bool OutlineScreens { get; set; }
    }

    private static int RenderRoom(string[] args)
    {
        var positional = new List<string>();
        bool[] layers = { true, true, true, true };
        var opt = new ViewOptions();
        int zoom = 1;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            switch (a)
            {
                case "--layers":
                    {
                        if (++i >= args.Length) return Fail("--layers needs a value");
                        layers = new bool[4];
                        if (args[i] != "none")
                            foreach (string part in args[i].Split(',', StringSplitOptions.RemoveEmptyEntries))
                            {
                                int n = ParseNumber(part.Replace("bg", ""));
                                if (n < 0 || n > 3) return Fail("layer numbers are 0-3");
                                layers[n] = true;
                            }
                        break;
                    }
                case "--no-bg0": layers[0] = false; break;
                case "--no-bg1": layers[1] = false; break;
                case "--no-bg2": layers[2] = false; break;
                case "--no-bg3": layers[3] = false; break;
                case "--no-sprites": opt.ViewSprites = false; break;
                case "--enemy-set":
                    if (++i >= args.Length) return Fail("--enemy-set needs a value");
                    opt.EnemySet = ParseNumber(args[i]);
                    break;
                case "--outline-sprites": opt.OutlineSprites = true; break;
                case "--doors": opt.OutlineDoors = true; break;
                case "--scrolls": opt.OutlineScrolls = true; break;
                case "--screens": opt.OutlineScreens = true; break;
                case "--clip":
                case "--clip-collision": opt.ViewCollision = true; break;
                case "--clip-breakable": opt.ViewBreakable = true; break;
                case "--clip-values": opt.ViewValues = true; break;
                case "--overlays":
                    opt.OutlineSprites = opt.OutlineDoors = opt.OutlineScrolls = opt.OutlineScreens = true;
                    opt.ViewCollision = opt.ViewBreakable = opt.ViewValues = true;
                    break;
                case "--zoom":
                    if (++i >= args.Length) return Fail("--zoom needs a value");
                    zoom = Math.Max(1, ParseNumber(args[i]));
                    break;
                default:
                    if (a.StartsWith("--")) return Fail($"unknown option {a}");
                    positional.Add(a);
                    break;
            }
        }
        if (positional.Count != 4) return Fail("render-room needs: <rom> <area> <room> <out.png>");

        OpenRom(positional[0]);
        int area = ParseNumber(positional[1]);
        int roomNum = ParseNumber(positional[2]);
        string outPath = positional[3];

        if (area < 0 || area >= Version.RoomsPerArea.Length) return Fail($"area must be 0-{Version.RoomsPerArea.Length - 1}");
        if (roomNum < 0 || roomNum >= Version.RoomsPerArea[area]) return Fail($"room must be 0-{Version.RoomsPerArea[area] - 1} for area {area}");

        Room room = new Room(area, roomNum);
        bool[] exists = room.backgrounds.GetExists();
        room.backgrounds.View = new[] { layers[0] && exists[0], layers[1] && exists[1], layers[2] && exists[2], layers[3] && exists[3] };
        if (opt.EnemySet < 0 || opt.EnemySet > 2 || room.spritesets[opt.EnemySet] == null) opt.EnemySet = 0;
        if (room.enemyList.Count == 0) { opt.ViewSprites = false; opt.OutlineSprites = false; }

        Bitmap image = new Bitmap(room.Width * 16, room.Height * 16, PixelFormat.Format16bppRgb555);
        Draw.DrawRoom(room, image, opt);

        if (zoom > 1) image = new Bitmap(image, image.Width * zoom, image.Height * zoom);

        string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        image.Save(outPath, ImageFormat.Png);

        Console.WriteLine($"Rendered area {area} ({Version.AreaNames[area]}) room {roomNum}: {room.Width}x{room.Height} blocks, " +
            $"layers [{string.Join(",", Enumerable.Range(0, 4).Where(n => room.backgrounds.View[n]))}] -> {outPath} ({image.Width}x{image.Height})");
        return 0;
    }
}
