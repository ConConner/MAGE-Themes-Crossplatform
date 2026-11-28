using Avalonia.Threading;

namespace mage.UI
{
    /// <summary>Small helpers private to the tool windows (WP-Tools).</summary>
    internal static class ToolsUi
    {
        /// <summary>
        /// Counterpart of WinForms <c>Refresh()</c> before a long synchronous operation: lets the pending UI jobs
        /// (status text changes) run so they are visible while the UI thread is busy.
        /// </summary>
        public static void FlushUi()
        {
            try { Dispatcher.UIThread.RunJobs(); } catch { /* not on the UI thread / no dispatcher: nothing to flush */ }
        }

        /// <summary>
        /// <c>main.Room = room</c>. The original <c>FormMain.Room</c> has a public setter, but the stub / UI-API declare
        /// <c>{ get; private set; }</c>; reflection works with either (TODO-PORT: plain assignment once WP-Main made the setter public).
        /// </summary>
        public static void SetMainRoom(FormMain main, Room room)
        {
            typeof(FormMain).GetProperty(nameof(FormMain.Room)).SetValue(main, room);
        }
    }
}
