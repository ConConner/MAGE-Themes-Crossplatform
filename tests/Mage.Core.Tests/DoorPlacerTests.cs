using mage.Utility;
using Xunit;

namespace mage.Core.Tests;

public class DoorPlacerTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]     // left edge of the first screen
    [InlineData(8, true)]
    [InlineData(9, false)]    // right half of the first screen
    [InlineData(16, false)]
    [InlineData(17, true)]    // next screen
    [InlineData(28, false)]   // right border of a 30 block room
    public void DoorsFaceTheMiddleOfTheirScreen(int x, bool facesRight)
    {
        Assert.Equal(facesRight, DoorPlacer.FacesRight(x, 30));
    }

    [Fact]
    public void RightFacingDoorHasTransitionLeftAndHatchRight()
    {
        Block[,] door = DoorPlacer.Create(1, 0, true, false);
        Assert.Equal(DoorPlacer.Width, door.GetLength(0));
        Assert.Equal(DoorPlacer.Height, door.GetLength(1));
        for (int y = 0; y < DoorPlacer.Height; y++)
        {
            Assert.Equal(0x02 + y * 0x10, door[0, y].BG1);
            Assert.Equal(0x20, door[0, y].CLP);
            Assert.Equal(0x06 + 2 + 1 + y * 0x10, door[1, y].BG1);
            Assert.Equal(0x36, door[1, y].CLP);
        }

        Block[,] left = DoorPlacer.Create(0, 0, false, false);
        Assert.Equal(0x06, left[0, 0].BG1);
        Assert.Equal(0x30, left[0, 0].CLP);
        Assert.Equal(0x01, left[1, 0].BG1);
    }

    [Fact]
    public void FusionHatchesUseTheDoorSlot()
    {
        Assert.Equal(0x36, DoorPlacer.GetHatchClipdata(1, 0, false));
        Assert.Equal(0x36, DoorPlacer.GetHatchClipdata(1, 5, false));    // Zero Mission has no slots
        Assert.Equal(0x38, DoorPlacer.GetHatchClipdata(1, 2, true));
        Assert.Equal(0x3E, DoorPlacer.GetHatchClipdata(4, 2, true));     // red: slots 1-3 at 0x3C
        Assert.Equal(0x4C, DoorPlacer.GetHatchClipdata(4, 3, true));     // red: slots 4-6 at 0x4C
        Assert.Equal("Super missile hatch", DoorPlacer.GetHatchName(3, false));
        Assert.Equal("shortcut_hatch_yellow", DoorPlacer.GetHatchIconName(3, true));
    }
}
