using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using mage.UI;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.WPMain;

/// <summary>Regressions reported from the first macOS run: undo/redo drop downs, toolbar sizes, disabled look, window ownership, icons.</summary>
public class ToolbarAndWindowTests
{
    private static Control PopupContent(PopupFlyoutBase flyout)
    {
        var popup = (Popup)typeof(PopupFlyoutBase).GetProperty("Popup", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(flyout);
        return (Control)popup!.Child;
    }

    private static int RealizedItems(PopupFlyoutBase flyout) => PopupContent(flyout).GetVisualDescendants().OfType<MenuItem>().Count();

    [AvaloniaFact]
    public void FillingMenuFlyoutShowsTheItemsAddedRightBeforeOpening()
    {
        var b = new Button { Content = "x" };
        var w = new Window { Width = 300, Height = 300, Content = b };
        w.Show();
        HeadlessTestHelper.Pump();
        int n = 1;
        var flyout = new FillingMenuFlyout();
        flyout.Filling += (s, _) =>
        {
            var f = (MenuFlyout)s;
            f.Items.Clear();
            for (int i = 0; i < n; i++) f.Items.Add(new MenuItem { Header = "item " + i });
        };
        flyout.ShowAt(b);
        HeadlessTestHelper.Pump();
        Assert.Equal(1, RealizedItems(flyout));
        flyout.Hide();
        n = 3;
        flyout.ShowAt(b);
        HeadlessTestHelper.Pump();
        Assert.Equal(3, RealizedItems(flyout));
        flyout.Hide();
        w.Close();
    }

    [AvaloniaFact]
    public void RoomToolbarUndoDropDownAndButtonSizes()
    {
        if (HeadlessTestHelper.RomPath == null) return;
        string rom = MainTestHelper.CopyRom(out string dir);
        try
        {
            var main = MainTestHelper.OpenMain(rom);
            HeadlessTestHelper.Pump();
            var undo = main.Find<SplitButton>("toolStrip_undo");
            var redo = main.Find<SplitButton>("toolStrip_redo");
            var toggle = main.Find<ToolToggle>("toolStrip_editBGs");
            var zoomOut = main.Find<ToolButton>("button_roomZoomOut");

            // same height as the other tool buttons (Fluent's split button halves are 32x32)
            Assert.Equal(toggle.Bounds.Height, undo.Bounds.Height);
            Assert.True(undo.Bounds.Width < 2 * toggle.Bounds.Width, "split button too wide: " + undo.Bounds.Width);

            // disabled tool buttons are flat (no grey "disabled" fill that looks like a highlight)
            Assert.False(zoomOut.IsEnabled);
            var presenter = zoomOut.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
            Assert.True(presenter.Background is ISolidColorBrush { Color.A: 0 }, "disabled tool button has a fill: " + presenter.Background);
            Assert.False(redo.IsEnabled);
            foreach (var part in redo.GetVisualDescendants().OfType<Button>())
            {
                var pp = part.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
                Assert.True(pp.Background is ISolidColorBrush { Color.A: 0 }, part.Name + " of a disabled split button has a fill: " + pp.Background);
            }

            // make an undoable edit (delete an enemy), then open the undo drop down via its arrow
            main.Find<CheckMenuItem>("menuItem_editObjects").Fire();
            var surface = main.Find<RoomView>("roomView").Surface;
            var enemy = main.Room.enemyList[0];
            main.Move(surface, enemy.xPos * 16 + 8, enemy.yPos * 16 + 8);
            main.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.None, null);
            HeadlessTestHelper.Pump();
            Assert.True(undo.IsEnabled);
            var arrow = undo.GetVisualDescendants().OfType<Control>().First(v => v.Name == "PART_SecondaryButton");
            main.Click(arrow, arrow.Bounds.Width / 2, arrow.Bounds.Height / 2);
            HeadlessTestHelper.Pump();
            Assert.True(undo.Flyout.IsOpen);
            Assert.Equal(1, RealizedItems((PopupFlyoutBase)undo.Flyout));
            HeadlessTestHelper.Screenshot(main, "WP-Main/RoomToolbar-undo-dropdown.png");
            undo.Flyout.Hide();
            TestUtil.CloseAllWindows();
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [AvaloniaFact]
    public void EditorWindowsAreNotOwnedByTheMainWindow()
    {
        // an owned window always floats above its owner (a child window on macOS); WinForms MAGE used form.Show()
        TestUtil.CloseAllWindows();
        var main = new FormMain();
        main.Show();
        HeadlessTestHelper.Pump();
        main.Find<MenuItem>("menuItem_clipboard").Fire();
        HeadlessTestHelper.Pump();
        var clipboard = WindowManager.OpenWindows.OfType<FormClipboard>().Single();
        Assert.Null(clipboard.Owner);
        var w = WindowManager.ShowSingle(main, () => new Window { Width = 100, Height = 100 });
        Assert.Null(w.Owner);
        TestUtil.CloseAllWindows();
    }

    [AvaloniaFact]
    public void EveryWindowHasTheMageIcon()
    {
        var w = new Window { Width = 50, Height = 50 };
        w.Show();
        Assert.NotNull(w.Icon);
        w.Close();
    }
}
