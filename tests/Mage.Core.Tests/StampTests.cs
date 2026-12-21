using mage.Stamps;
using System.Drawing;
using Xunit;

namespace mage.Core.Tests;

public class StampTests
{
    [Fact]
    public void StampIsTheBoundingBoxOfTheUsedCanvasBlocks()
    {
        Block[,] canvas = new Block[10, 8];
        canvas[2, 3] = new Block { BG1 = 5 };
        canvas[4, 6] = new Block { CLP = 0x10 };

        Assert.Equal(new Rectangle(2, 3, 3, 4), Stamp.GetBounds(canvas));
        Stamp stamp = Stamp.FromCanvas(canvas);
        Assert.Equal(3, stamp.Width);
        Assert.Equal(4, stamp.Height);
        Assert.Equal(5, stamp.Blocks[0, 0].BG1);
        Assert.Equal(0x10, stamp.Blocks[2, 3].CLP);

        Assert.True(Stamp.FromCanvas(new Block[4, 4]).IsEmpty);
        Assert.True(Stamp.GetBounds(new Block[4, 4]).IsEmpty);
    }

    [Fact]
    public void StampsCantBeBiggerThanARoom()
    {
        Assert.True(Stamp.IsValidSize(Stamp.MaxSide, Stamp.MaxBlocks / Stamp.MaxSide));
        Assert.False(Stamp.IsValidSize(Stamp.MaxSide + 1, 1));
        Assert.False(Stamp.IsValidSize(0x80, 0x80));
    }

    [Fact]
    public void CollectionsSurviveTheProjectFileRoundTrip()
    {
        const string json = "[{\"tileset\":3,\"stamps\":[{\"w\":2,\"h\":1,\"bg0\":[1,2],\"bg1\":[3,4],\"bg2\":[5,6],\"clp\":[0,16]}]},"
            + "{\"tileset\":4,\"stamps\":[]}]";
        try
        {
            StampManager.Deserialize(json);
            StampCollection c = StampManager.Get(3)!;
            Assert.Single(c.Stamps);
            Stamp s = c.Stamps[0];
            Assert.Equal(2, s.Width);
            Assert.Equal(1, s.Height);
            Assert.Equal(new Block { BG0 = 2, BG1 = 4, BG2 = 6, CLP = 16 }, s.Blocks[1, 0]);
            Assert.True(StampManager.HasAnyStamps);
            Assert.False(StampManager.Edited);

            // collections without stamps aren't written
            Assert.Equal("[{\"tileset\":3,\"stamps\":[{\"w\":2,\"h\":1,\"bg0\":[1,2],\"bg1\":[3,4],\"bg2\":[5,6],\"clp\":[0,16]}]}]",
                StampManager.Serialize());
        }
        finally
        {
            StampManager.Clear();
        }
        Assert.Null(StampManager.Get(3));
        Assert.False(StampManager.HasAnyStamps);
    }
}

public class StampFileTests : System.IDisposable
{
    private readonly string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mage-stamps-" + System.Guid.NewGuid().ToString("N"));

    public StampFileTests() => System.IO.Directory.CreateDirectory(dir);
    public void Dispose() => System.IO.Directory.Delete(dir, true);

    private static Stamp Make(ushort tile, int w, int h)
    {
        Block[,] blocks = new Block[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                blocks[x, y] = new Block { BG0 = tile, BG1 = (ushort)(tile + x), BG2 = (ushort)y, CLP = 0x10 };
        return new Stamp(blocks);
    }

    [Fact]
    public void StampFilesRoundTrip()
    {
        string path = System.IO.Path.Combine(dir, "a" + StampFile.StampExtension);
        Stamp stamp = Make(7, 3, 2);
        StampFile.ExportStamp(path, stamp, 4);
        Assert.False(StampFile.IsCollectionFile(path));
        Stamp read = StampFile.ImportStamp(path);
        Assert.Equal(stamp.Blocks, read.Blocks);
    }

    [Fact]
    public void CollectionFilesKeepTheOrderAndSkipEmptyStamps()
    {
        string path = System.IO.Path.Combine(dir, "c" + StampFile.CollectionExtension);
        StampFile.ExportCollection(path, new[] { Make(1, 1, 1), new Stamp(), Make(2, 2, 3) }, 4);
        Assert.True(StampFile.IsCollectionFile(path));

        // also recognized by the zip signature
        string renamed = System.IO.Path.Combine(dir, "c.bin");
        System.IO.File.Copy(path, renamed);
        Assert.True(StampFile.IsCollectionFile(renamed));

        var stamps = StampFile.ImportCollection(path);
        Assert.Equal(2, stamps.Count);
        Assert.Equal(Make(1, 1, 1).Blocks, stamps[0].Blocks);
        Assert.Equal(Make(2, 2, 3).Blocks, stamps[1].Blocks);
    }

    [Fact]
    public void InvalidFilesAreRejected()
    {
        string json = System.IO.Path.Combine(dir, "x" + StampFile.StampExtension);
        System.IO.File.WriteAllText(json, "{\"format\":\"something else\",\"w\":1,\"h\":1}");
        Assert.Throws<System.IO.InvalidDataException>(() => StampFile.ImportStamp(json));

        System.IO.File.WriteAllText(json, "{\"format\":\"mage-stamp\",\"version\":1,\"w\":2,\"h\":2,\"bg0\":[1],\"bg1\":[1],\"bg2\":[1],\"clp\":[1]}");
        Assert.Throws<System.IO.InvalidDataException>(() => StampFile.ImportStamp(json));

        string zip = System.IO.Path.Combine(dir, "x" + StampFile.CollectionExtension);
        System.IO.File.WriteAllText(zip, "not a zip");
        Assert.Throws<System.IO.InvalidDataException>(() => StampFile.ImportCollection(zip));
    }
}
