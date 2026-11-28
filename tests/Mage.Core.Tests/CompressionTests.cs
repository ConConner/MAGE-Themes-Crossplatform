using System;
using Xunit;

namespace mage.Core.Tests;

public class CompressionTests
{
    private static byte[] MakeData(int seed, int length, int mode)
    {
        var rnd = new Random(seed);
        byte[] data = new byte[length];
        switch (mode)
        {
            case 0: rnd.NextBytes(data); break;                                   // incompressible
            case 1: break;                                                         // all zeros
            case 2:                                                                // runs
                for (int i = 0; i < length;)
                {
                    byte v = (byte)rnd.Next(4);
                    int run = rnd.Next(1, 40);
                    for (int j = 0; j < run && i < length; j++) data[i++] = v;
                }
                break;
            default:                                                               // repeating pattern with noise
                for (int i = 0; i < length; i++) data[i] = (byte)((i % 17) * 3 + (rnd.Next(20) == 0 ? rnd.Next(256) : 0));
                break;
        }
        return data;
    }

    [Theory]
    [InlineData(1, 0x40, 0)]
    [InlineData(2, 0x400, 1)]
    [InlineData(3, 0x800, 2)]
    [InlineData(4, 0x1000, 3)]
    [InlineData(5, 0x3F2, 2)]
    [InlineData(6, 0x2000, 0)]
    public void LZ77_RoundTrip(int seed, int length, int mode)
    {
        byte[] original = MakeData(seed, length, mode);

        ByteStream compressed = new ByteStream();
        Compress.CompLZ77(new ByteStream((byte[])original.Clone()), length, compressed);

        ByteStream input = new ByteStream(compressed.Data);
        ByteStream output = new ByteStream();
        Compress.DecompLZ77(input, output);

        Assert.Equal(length, output.Length);
        Assert.Equal(original, output.Data.AsSpan(0, length).ToArray());
    }

    [Theory]
    [InlineData(1, 0x40, 1)]
    [InlineData(2, 0x400, 2)]
    [InlineData(3, 0x800, 3)]
    [InlineData(4, 0x1000, 0)]
    [InlineData(5, 15 * 16 * 2 * 10, 2)]
    public void RLE_RoundTrip(int seed, int length, int mode)
    {
        byte[] original = MakeData(seed, length, mode);

        ByteStream compressed = new ByteStream();
        Compress.CompRLE(new ByteStream((byte[])original.Clone()), length, compressed);

        ByteStream input = new ByteStream(compressed.Data);
        ByteStream output = new ByteStream();
        Compress.DecompRLE(input, output);

        Assert.Equal(length, output.Length);
        Assert.Equal(original, output.Data.AsSpan(0, length).ToArray());
    }
}
