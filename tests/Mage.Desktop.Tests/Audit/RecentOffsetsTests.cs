using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using mage.Bookmarks;
using mage.Desktop.Tests.WPMain;
using mage.Editors;
using mage.Editors.NewEditors;
using mage.UI;
using System;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.Audit;

/// <summary>The offset boxes of the editors (original: <c>FlatTextBox.ValueBox = true</c>) have the recent offsets menu and remember the offsets that were typed into them.</summary>
public class RecentOffsetsTests
{
    // every text box that has ValueBox = true in the Designer files of the original editors (FormGraphics / FormPalette / FormTileTable legacy editors excluded)
    private static readonly (string menu, Type type, string[] boxes)[] Expected =
    {
        ("menuItem_animationEditor", typeof(FormAnimation), new[] { "textBox_gfxPalOffset" }),
        ("menuItem_headerEditor", typeof(FormHeader), new[] { "textBox_BG0pointer", "textBox_BG1pointer", "textBox_BG2pointer", "textBox_BG3pointer", "textBox_CLPpointer", "textBox_defaultPointer", "textBox_secondPointer", "textBox_firstPointer" }),
        ("menuItem_oamViewer", typeof(FormOam), new[] { "textBox_imageOffset", "textBox_palOffset", "textBox_oamOffset" }),
        ("menuItem_spriteEditor", typeof(FormSprite), new[] { "textBox_gfxOffsetVal", "textBox_palOffsetVal" }),
        ("menuItem_tilesetEditor", typeof(FormTileset), new[] { "textBox_rleGfx", "textBox_palette", "textBox_lz77gfx", "textBox_tileTable" }),
        ("menuItem_graphicsEditor", typeof(FormGraphicsNew), new[] { "textBox_palOffset", "textBox_imageOffset" }),
        ("menuItem_paletteEditor", typeof(FormPaletteNew), new[] { "textBox_offset" }),
        ("menuItem_tileTableEditor", typeof(FormTileTableNew), new[] { "textBox_pal", "textBox_gfx", "textBox_ttb" }),
    };

    [AvaloniaFact]
    public void OffsetBoxesOfTheEditorsHaveTheRecentOffsetsMenu()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            foreach (var (menu, type, boxes) in Expected)
            {
                AuditUtil.CloseOthers(main);
                main.Click(menu);
                Window w = WindowManager.OpenWindows.First(x => x.GetType() == type);
                foreach (string name in boxes)
                {
                    var box = w.Find<TextBox>(name);
                    Assert.True(RecentOffsetsMenu.GetValueBox(box), $"{type.Name}.{name} has no recent offsets menu");
                    Assert.NotNull(box.ContextMenu);
                }
            }
            // the Samus editor (vibecoded) too
            bool old = Program.VibecodedFeatures;
            try
            {
                Program.VibecodedFeatures = true;
                AuditUtil.CloseOthers(main);
                main.Click("menuItem_samusEditor");
                var samus = AuditUtil.Opened<FormSamus>();
                foreach (string name in new[] { "textBox_animOffset", "textBox_palOffset", "textBox_topOffset", "textBox_bottomOffset", "textBox_oamOffset" })
                    Assert.True(RecentOffsetsMenu.GetValueBox(samus.Find<TextBox>(name)), name);
            }
            finally { Program.VibecodedFeatures = old; }
        });
    }

    [AvaloniaFact]
    public void RightClickOpensTheMenuAndLeavingTheBoxRemembersTheOffset()
    {
        var savedRecent = Program.Config.RecentOffsets.ToList();   // process wide state: put it back for the other tests
        try { AuditUtil.WithMain((main, ui) =>
        {
            main.Click("menuItem_tilesetEditor");
            var ts = AuditUtil.Opened<FormTileset>();
            var box = ts.Find<TextBox>("textBox_rleGfx");
            var other = ts.Find<TextBox>("textBox_palette");

            // remember: type an offset, leave the box
            Program.Config.RecentOffsets.Clear();
            box.Focus();
            HeadlessTestHelper.Pump();
            box.Text = "5E2974";
            HeadlessTestHelper.Pump();
            other.Focus();
            HeadlessTestHelper.Pump();
            Assert.Contains(Program.Config.RecentOffsets, kvp => kvp.Value == 0x5E2974);

            // right click -> menu with the remembered offset and "Choose Bookmark..."
            ts.Press(box, 4, 4, MouseButton.Right);
            ts.Release(box, 4, 4, MouseButton.Right);
            Assert.True(box.ContextMenu.IsOpen);
            var items = box.ContextMenu.Items.OfType<MenuItem>().ToList();
            Assert.Contains(items, i => i.Header as string == "5E2974");
            var choose = items.Single(i => i.Header as string == "Choose Bookmark...");
            AuditUtil.Shot(ts, "RecentOffsets-menu");

            // pick the recent offset -> written into the box
            box.Text = "0";
            HeadlessTestHelper.Pump();
            items.First(i => i.Header as string == "5E2974").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            HeadlessTestHelper.Pump();
            Assert.Equal("5E2974", box.Text);
            box.ContextMenu.Close();

            // "Choose Bookmark..." opens the bookmark chooser (the chosen-bookmark path is covered by FormBookmarksTests)
            bool shown = false;
            AuditUtil.WhenModalShown(typeof(FormBookmarks), w => { shown = true; AuditUtil.Shot(w, "RecentOffsets-chooser"); w.Close(); });
            choose.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.True(shown);
        }); }
        finally { Program.Config.RecentOffsets.Clear(); Program.Config.RecentOffsets.AddRange(savedRecent); }
    }
}
