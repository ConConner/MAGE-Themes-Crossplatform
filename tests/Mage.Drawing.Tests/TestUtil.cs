using System.Drawing;
using Xunit;

namespace Mage.Drawing.Tests;

internal static class TestUtil
{
    /// <summary>Compare colours by ARGB value (Color.Red != Color.FromArgb(255,255,0,0) for Equals).</summary>
    public static void AssertColor(Color expected, Color actual)
        => Assert.True(expected.ToArgb() == actual.ToArgb(), $"expected {expected.ToArgb():X8} ({expected}) but was {actual.ToArgb():X8} ({actual})");

    /// <summary>A colour that survives a round trip through a 5 bit per channel format unchanged.</summary>
    public static Color C5(int r5, int g5, int b5)
        => Color.FromArgb(255, (r5 << 3) | (r5 >> 2), (g5 << 3) | (g5 >> 2), (b5 << 3) | (b5 >> 2));
}
