using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using System.IO;
using Xunit;

namespace mage.Desktop.Tests;

public class SmokeTests
{
    [AvaloniaFact]
    public void AppStartsAndRendersAFrame()
    {
        var w = new Window { Width = 200, Height = 100, Content = new TextBlock { Text = "hello" } };
        string path = HeadlessTestHelper.Screenshot(w, "smoke.png");
        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 100);
    }

    [AvaloniaFact]
    public void NestedFrameProcessesPostedJobs()
    {
        bool done = false;
        var frame = new DispatcherFrame();
        Dispatcher.UIThread.Post(() => { done = true; frame.Continue = false; });
        Dispatcher.UIThread.PushFrame(frame);
        Assert.True(done);
    }
}
