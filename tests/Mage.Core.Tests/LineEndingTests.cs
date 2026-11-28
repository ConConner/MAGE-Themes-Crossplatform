using mage.Data;
using mage.Utility;
using System.Linq;
using Xunit;

namespace mage.Core.Tests;

/// <summary>Embedded lists and user text files must parse the same with LF (Linux / macOS checkouts), CRLF (Windows) and CR line endings.</summary>
[Collection("Rom")]
public class LineEndingTests
{
    [RomFact]
    public void EmbeddedListsAreSplitIntoCleanLines()
    {
        using var rom = new RomFixture();
        foreach (var list in new[] { Version.Clipdata, Version.ConvertClipdata, Version.CharacterList, Version.PatchList })
        {
            Assert.NotEmpty(list);
            Assert.All(list, line =>
            {
                Assert.DoesNotContain('\r', line);
                Assert.DoesNotContain('\n', line);
            });
        }
    }

    [RomFact]
    public void AssemblyImportIgnoresTheLineEnding()
    {
        using var rom = new RomFixture();
        Assert.True(Version.TryGetPrimarySpriteOAM(0x12, out int offset));
        OAM oam = new OAM(offset);
        string asm = OamSerializer.ToASM(oam).Replace("\r\n", "\n");

        string expected = OamSerializer.Serialize(OamSerializer.FromASM(asm));
        Assert.NotEmpty(expected);
        Assert.Equal(expected, OamSerializer.Serialize(OamSerializer.FromASM(asm.Replace("\n", "\r\n"))));
        Assert.Equal(expected, OamSerializer.Serialize(OamSerializer.FromASM(asm.Replace("\n", "\r"))));
    }
}
