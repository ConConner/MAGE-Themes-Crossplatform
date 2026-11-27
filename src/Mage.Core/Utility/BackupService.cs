using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Timers;
using System.Threading.Tasks;

namespace mage.Utility;

public class BackupService
{
    private readonly Timer _timer;

    /// <summary>UI hook: raised on a thread-pool thread when the auto-backup timer elapses and a ROM is open.
    /// The desktop subscribes once and calls FormMain.CreateBackup() (marshal to the UI thread if needed).</summary>
    public static event Action BackupRequested;

    public BackupService(double intervalMs)
    {
        _timer = new Timer(intervalMs);
        _timer.Elapsed += DoBackup;
        _timer.AutoReset = true;
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    private void DoBackup(object? sender, ElapsedEventArgs e)
    {
        if (ROM.Stream == null) return;
        // UI hook: the desktop creates the backup (FormMain.CreateBackup). Raised on a thread pool thread.
        BackupRequested?.Invoke();
    }

    public static BackupService FromMinutes(int minutes) => new BackupService(minutes * 60 * 1000);
}
