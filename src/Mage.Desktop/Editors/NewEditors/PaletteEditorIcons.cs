using Avalonia.Media.Imaging;
using System;
using System.IO;

namespace mage.Editors.NewEditors;

/// <summary>Two toolbar images of FormPaletteNew that live only in its .resx (not in Assets/Icons).</summary>
internal static class PaletteEditorIcons
{
    private const string TransformPng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAYAAAAf8/9hAAAABGdBTUEAALGPC/xhBQAAAAlwSFlzAAALDAAACwwBP0AiyAAAAoVJREFUOE+l0t9LU2Ecx3HJi/pDuuwiAu+66Q+oi+giQylsgjLJoB8rZ9gQpy4NHGHOTWJzVs75ox3F1OUJc2JuU8866Zxn29nmxMwMojQt944JLUhvoosPz8Pz4/V9vvDkAXn/kwML/5rcpElY5XdMnjSNnjTG/jTGvjR17hS1PSnud6eoeZaguivBoYAZAQe9vKSPBQb5zACZXSekzRCsghcamLJyxxE7CGQr2pEYJMg0flIE2c3MwOYIyHYYbQBLKXTWcqvjECD73OdsMsEGy2zwhXXYUkGZAtHFx/FBVoYH+Gq8S7FRPghk++z+nsG3A+oubG/t8XP1E9uzIXaEEVT5PWo0yqrRRFmzhCAIJ+x2+5EcYHClcKgwGgcpCutKhvXIB1KpFLGpeZTwEmo8zpzbg296FlEUkzab7WQOqHmawPwaukbBOwxL3j1U/woJNUE8HkeWZSRJIhwOE4lEcLvdMZPJVJAD9I4E1R3w8DG42mHeu0bEl0CJKAT8AcQHffhvOvCLk/vQ0NCQbLPZWnOA7kkMzW2o1oH1HiwvL5NMJvfHNyMTfLsYgutzzDhGCAQCKIqCx+P586NuWKNcKISS82C6AoJ1DtE1Q2juHVJQYsE8T7Q9yET/GH6/H6fTGdPpdEIOqGxTMLdAsx6ar0Ln5V3E1vB+74uLi0jzEm9904RCof0WrFZrqLKy8lQO0D6KUGZe4lKdTGFtiJJGiY6eSV6Ni7S0dTHm9RIMBqltMNPtHsBisayVl5efyQGHxW63H6+qqtIaDIaC3t7epCAIPyoqKq5pNJpzRUVFZ7NnDlz6O3q9/mh9ff2xpqamdoPB4NVqtadLS0vzi4uL87P7vwCXfg3SgVRp8AAAAABJRU5ErkJggg==";
    private const string GridPng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAYAAAAf8/9hAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAABISURBVDhPrY7RCgAgDAL3/z9dFL2Ug6VTEHYvN2M0EivnoAuCx/zFIFDYt4AtCLIPFYNAYd8CtiDIPlQMAoV9C9heAjVb0M0EVMpVx0hEkwkAAAAASUVORK5CYII=";

    private static Bitmap transform, grid;

    public static Bitmap Transform => transform ??= Load(TransformPng);
    public static Bitmap Grid => grid ??= Load(GridPng);

    private static Bitmap Load(string base64) => new Bitmap(new MemoryStream(Convert.FromBase64String(base64)));
}
