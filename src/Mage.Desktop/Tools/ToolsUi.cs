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
    }
}
