using Avalonia.Threading;
using System;
using System.Threading.Tasks;

namespace mage.UI;

/// <summary>Runs a nested dispatcher loop until an async operation is done (used for "sync" variants of async APIs).</summary>
public static class SyncHelper
{
    /// <summary>Blocks the UI thread - while still processing UI events - until <paramref name="task"/> completed.</summary>
    public static T Wait<T>(Task<T> task)
    {
        Wait((Task)task);
        return task.GetAwaiter().GetResult();
    }

    public static void Wait(Task task)
    {
        if (task == null) throw new ArgumentNullException(nameof(task));
        if (!task.IsCompleted)
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                task.GetAwaiter().GetResult();   // background thread: simply block
                return;
            }
            var frame = new DispatcherFrame();
            task.ContinueWith(_ => Dispatcher.UIThread.Post(() => frame.Continue = false, DispatcherPriority.Send),
                TaskScheduler.Default);
            Dispatcher.UIThread.PushFrame(frame);
        }
        task.GetAwaiter().GetResult();   // rethrows exceptions
    }

    /// <summary>Starts <paramref name="operation"/> and waits for it in a nested loop.</summary>
    public static T Run<T>(Func<Task<T>> operation) => Wait(operation());
    public static void Run(Func<Task> operation) => Wait(operation());
}
