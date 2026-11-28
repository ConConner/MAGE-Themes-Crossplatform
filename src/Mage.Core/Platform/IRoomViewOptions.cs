namespace mage.Platform;

/// <summary>
/// UI hook: the view options of the main window that <c>Draw.DrawRoom</c> reads (in the WinForms version these were
/// properties of <c>FormMain</c>). The desktop <c>FormMain</c> implements this interface.
/// </summary>
public interface IRoomViewOptions
{
    /// <summary>Index of the spriteset (enemy set) that is currently displayed.</summary>
    int EnemySet { get; }
    bool ViewSprites { get; }
    bool OutlineSprites { get; }
    bool OutlineDoors { get; }
    bool OutlineScrolls { get; }
    bool ViewCollision { get; }
    bool ViewBreakable { get; }
    bool ViewValues { get; }
    bool OutlineScreens { get; }
}

/// <summary>
/// UI hook: what <c>Test.Room</c> needs from the main window (FormMain.Room / FormMain.filename in the original).
/// </summary>
public interface IRoomTestHost : IRoomViewOptions
{
    /// <summary>The room that is currently loaded in the editor.</summary>
    Room Room { get; }
    /// <summary>Path of the opened ROM file (FormMain.filename).</summary>
    string filename { get; }
}
