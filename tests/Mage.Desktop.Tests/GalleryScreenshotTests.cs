using Avalonia.Headless.XUnit;
using mage.UI;
using Xunit;

namespace mage.Desktop.Tests;

public class GalleryScreenshotTests
{
    [AvaloniaFact]
    public void ControlGalleryScreenshot()
    {
        var w = new ControlGallery { Width = 1280, Height = 1500 };
        string path = HeadlessTestHelper.Screenshot(w, "control-gallery.png");
        Assert.True(System.IO.File.Exists(path));
        w.Close();
    }
}
