using mage.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Core.Tests;

[Collection("Rom")]
public class RomTests
{
    [RomFact]
    public void OpensZeroMissionRom()
    {
        using var rom = new RomFixture();

        Assert.Equal("BMXE", Version.GameCode);
        Assert.False(Version.IsMF);
        Assert.Equal(7, Version.AreaNames.Length);
        Assert.Equal("Brinstar", Version.AreaNames[0]);
        Assert.Equal(7, Version.RoomsPerArea.Length);
        Assert.Equal(8 * 1024 * 1024, ROM.Stream.Length);
        Assert.NotEmpty(Version.Clipdata);
        Assert.NotEmpty(Version.CharacterList);
    }

    [RomFact]
    public void CheckRomRejectsGarbage()
    {
        using var rom = new RomFixture();
        Assert.False(ROM.CheckROM(new byte[0x1000], out string message));
        Assert.Equal("File is not a valid ROM.", message);
        Assert.False(ROM.CheckROM(new byte[40 * 1024 * 1024], out message));
        Assert.Contains("32 MB", message);
    }

    [RomFact]
    public void ParsesHeadersOfAllRooms()
    {
        using var rom = new RomFixture();

        int rooms = 0;
        var unusedSpritesets = new List<string>();
        for (byte area = 0; area < Version.RoomsPerArea.Length; area++)
        {
            for (byte room = 0; room < Version.RoomsPerArea[area]; room++)
            {
                Header h = new Header(ROM.Stream, area, room);
                Assert.True(h.tileset < Version.NumOfTilesets, $"tileset of {area}/{room}");
                if (h.spriteset0 >= Version.NumOfSpritesets) unusedSpritesets.Add($"{area}/{room}:{h.spriteset0:X}");
                rooms++;
            }
        }
        Assert.Equal(42 + 42 + 57 + 33 + 20 + 22 + 115, rooms);
        // the unused trailing rooms of Chozodia (6/99..6/114) are placeholders with spriteset 0xFF
        Assert.True(unusedSpritesets.Count <= 16 && unusedSpritesets.All(x => x.StartsWith("6/")), string.Join(", ", unusedSpritesets));
    }

    [RomFact]
    public void LoadsBackgroundsOfSeveralAreas()
    {
        using var rom = new RomFixture();

        foreach (var (area, room) in new[] { (0, 0), (0, 5), (1, 3), (2, 10), (3, 4), (4, 2), (5, 7), (6, 20) })
        {
            BG clip = ROM.LoadBG((byte)area, (byte)room, Layer.Clip);
            Assert.True(clip.Exists);
            Assert.True(clip.width > 0 && clip.height > 0, $"{area}/{room} clip size");
            Assert.Equal(clip.width, clip.blocks.GetLength(0));
            Assert.Equal(clip.height, clip.blocks.GetLength(1));

            BG bg1 = ROM.LoadBG((byte)area, (byte)room, Layer.BG1);
            if (bg1.Exists) { Assert.Equal(clip.width, bg1.width); Assert.Equal(clip.height, bg1.height); }
        }
    }

    [RomFact]
    public void BackgroundCompressionRoundTripsRealData()
    {
        using var rom = new RomFixture();

        for (byte room = 0; room < 20; room++)
        {
            foreach (Layer layer in new[] { Layer.BG1, Layer.BG2, Layer.Clip })
            {
                BG bg = ROM.LoadBG(0, room, layer);
                if (!bg.Exists || !bg.IsRLE) continue;

                ByteStream exported = new ByteStream();
                bg.WriteRLE(exported, false, true);

                ByteStream input = new ByteStream(exported.Data);
                byte w = input.Read8();
                byte h = input.Read8();
                Assert.Equal(bg.width, w);
                Assert.Equal(bg.height, h);
                ByteStream decompressed = new ByteStream();
                Compress.DecompRLE(input, decompressed);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        Assert.Equal(bg.blocks[x, y], (ushort)(decompressed.Data[(y * w + x) * 2] | (decompressed.Data[(y * w + x) * 2 + 1] << 8)));
            }
        }
    }

    [RomFact]
    public void SavedBackgroundEditSurvivesReopen()
    {
        using var rom = new RomFixture();
        string output = rom.Dir.File("edited.gba");

        // edit one block of the clipdata and BG1 of area 0 room 0 and write the ROM
        BG clip = ROM.LoadBG(0, 0, Layer.Clip);
        BG bg1 = ROM.LoadBG(0, 0, Layer.BG1);
        Assert.True(clip.Exists);
        ushort oldClip = clip.blocks[3, 4];
        ushort newClip = (ushort)(oldClip == 0x0001 ? 0x0002 : 0x0001);
        clip.blocks[3, 4] = newClip;
        clip.Edited = true;
        ROM.SaveBG(clip);
        ushort oldBg1 = 0, newBg1 = 0;
        if (bg1.Exists && bg1.IsRLE)
        {
            oldBg1 = bg1.blocks[5, 6];
            newBg1 = (ushort)(oldBg1 ^ 0x0004);
            bg1.blocks[5, 6] = newBg1;
            bg1.Edited = true;
            ROM.SaveBG(bg1);
        }
        Assert.True(ROM.IsEdited());
        ROM.SaveROM(output, true);
        Assert.False(ROM.IsEdited());
        Assert.True(File.Exists(output));

        // reopen the written ROM
        RomFixture.Open(output);
        BG clip2 = ROM.LoadBG(0, 0, Layer.Clip);
        Assert.Equal(clip.width, clip2.width);
        Assert.Equal(clip.height, clip2.height);
        Assert.Equal(newClip, clip2.blocks[3, 4]);
        // untouched neighbour is unchanged
        Assert.Equal(clip.blocks[4, 4], clip2.blocks[4, 4]);
        if (newBg1 != oldBg1) Assert.Equal(newBg1, ROM.LoadBG(0, 0, Layer.BG1).blocks[5, 6]);

        // other rooms were not damaged
        Header h = new Header(ROM.Stream, 0, 1);
        Assert.True(h.tileset < Version.NumOfTilesets);
        Assert.True(ROM.LoadBG(0, 1, Layer.Clip).Exists);
    }

    [RomFact]
    public void SavingWithoutEditsKeepsRomIdentical()
    {
        using var rom = new RomFixture();
        string output = rom.Dir.File("same.gba");
        ROM.SaveROM(output, false);
        Assert.Equal(File.ReadAllBytes(rom.RomFile), File.ReadAllBytes(output));
    }

    [RomFact]
    public void ProjectFileRoundTrip()
    {
        using var rom = new RomFixture();

        Version.UpdateProject();
        Assert.True(Version.SaveProject(rom.RomFile));
        string proj = Path.ChangeExtension(rom.RomFile, ".proj");
        Assert.True(File.Exists(proj));
        string text = File.ReadAllText(proj);
        Assert.Contains("GameCode=BMXE", text);

        Version.LoadProject(rom.RomFile);
        Assert.Equal(Version.ProjectState.Exists, Version.project);
    }

    // ---- tests that need bitmaps (Room builds its VRAM image) ----

    [RomDrawingFact]
    public void LoadsRoomsOfAllAreas()
    {
        using var rom = new RomFixture();

        for (byte area = 0; area < Version.RoomsPerArea.Length; area++)
        {
            for (byte r = 0; r < Math.Min((byte)6, Version.RoomsPerArea[area]); r++)
            {
                Room room = new Room(area, r);
                Assert.True(room.Width > 0 && room.Height > 0);
                Assert.NotNull(room.vram.Image);
                Assert.NotNull(room.doorList);
            }
        }
    }

    [RomDrawingFact]
    public void SavedRoomEditSurvivesReopen()
    {
        using var rom = new RomFixture();
        string output = rom.Dir.File("room-edited.gba");

        Room room = new Room(0, 0);
        Block b = room.backgrounds.GetBlock(4, 4);
        ushort newClip = (ushort)(b.CLP == 0x0001 ? 0x0002 : 0x0001);
        b.CLP = newClip;
        room.backgrounds.SetBlock(b, 4, 4);
        room.Clip.Edited = true;
        room.SaveObjects();
        ROM.SaveROM(output, true);

        RomFixture.Open(output);
        Room reloaded = new Room(0, 0);
        Assert.Equal(room.Width, reloaded.Width);
        Assert.Equal(room.Height, reloaded.Height);
        Assert.Equal(newClip, reloaded.backgrounds.GetBlock(4, 4).CLP);
    }

    [RomDrawingFact]
    public void DrawRoomProducesNonBlackImage()
    {
        using var rom = new RomFixture();
        Room room = new Room(0, 0);
        room.backgrounds.View = room.backgrounds.GetExists();

        var image = new mage.Drawing.Bitmap(room.Width * 16, room.Height * 16, mage.Drawing.PixelFormat.Format16bppRgb555);
        Draw.DrawRoom(room, image, new AllOff());

        bool anyColour = false;
        for (int y = 0; y < image.Height && !anyColour; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).ToArgb() != unchecked((int)0xFF000000)) { anyColour = true; break; }
        Assert.True(anyColour);
    }

    [RomDrawingFact]
    public void ClipValuesOfAirAreHiddenWhenEnabled()
    {
        using var rom = new RomFixture();
        bool saved = AppState.Config.HideAirClipValues;
        try
        {
            Room room = new Room(0, 0);
            ushort[,] blocks = room.Clip.blocks;
            (int x, int y) air = (-1, -1), solid = (-1, -1);
            for (int y = 0; y < room.Height; y++)
                for (int x = 0; x < room.Width; x++)
                {
                    if (blocks[x, y] == 0 && air.x < 0) air = (x, y);
                    if (blocks[x, y] != 0 && solid.x < 0) solid = (x, y);
                }
            Assert.True(air.x >= 0 && solid.x >= 0);

            System.Drawing.Color Draw(bool hide, (int x, int y) block)
            {
                AppState.Config.HideAirClipValues = hide;
                var image = new mage.Drawing.Bitmap(room.Width * 16, room.Height * 16, mage.Drawing.PixelFormat.Format32bppArgb);
                using (var g = mage.Drawing.Graphics.FromImage(image))
                {
                    g.Clear(System.Drawing.Color.Magenta);
                    room.backgrounds.clipTypes.DrawValues(g, new System.Drawing.Rectangle(0, 0, image.Width, image.Height));
                }
                return image.GetPixel(block.x * 16 + 1, block.y * 16 + 1);
            }

            Assert.Equal(System.Drawing.Color.Magenta.ToArgb(), Draw(true, air).ToArgb());
            Assert.NotEqual(System.Drawing.Color.Magenta.ToArgb(), Draw(false, air).ToArgb());
            Assert.NotEqual(System.Drawing.Color.Magenta.ToArgb(), Draw(true, solid).ToArgb());
        }
        finally { AppState.Config.HideAirClipValues = saved; }
    }

    private sealed class AllOff : mage.Platform.IRoomViewOptions
    {
        public int EnemySet => 0;
        public bool ViewSprites => true;
        public bool OutlineSprites => false;
        public bool OutlineDoors => false;
        public bool OutlineScrolls => false;
        public bool ViewCollision => false;
        public bool ViewBreakable => false;
        public bool ViewValues => false;
        public bool OutlineScreens => false;
    }
}
