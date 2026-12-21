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
