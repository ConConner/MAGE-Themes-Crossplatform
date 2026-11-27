namespace mage.Data;

// PORT-NOTE: originally the nested struct FormMinimapNew.MapTile (Editors/NewEditors/FormMinimapNew.cs). Moved to Core
// because Actions/MapEditor/DrawMapTileAction (non-UI) needs it. The desktop FormMinimapNew must use this type
// instead of declaring its own nested MapTile.
public struct MapTile
{
    public MapTile(ushort value)
    {
        TileID = value & 0x3FF;
        xFlip = ((value >> 10) & 0b1) == 1;
        yFlip = ((value >> 11) & 0b1) == 1;
        Palette = value >> 12;
    }
    public MapTile() { }

    public int TileID { get; set; } = 0;
    public bool xFlip { get; set; } = false;
    public bool yFlip { get; set; } = false;
    public int Palette { get; set; } = 0;

    public int Flip => (xFlip ? 1 : 0) | (yFlip ? 2 : 0);

    public static implicit operator ushort(MapTile t) => (ushort)(t.TileID | (t.xFlip ? 0x400 : 0) | (t.yFlip ? 0x800 : 0) | t.Palette << 12);
    public static implicit operator MapTile(ushort v) => new(v);
}
