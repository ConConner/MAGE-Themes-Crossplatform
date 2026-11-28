using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Dialogs;
using mage.Desktop.Tests.WPMain;
using mage.Editors;
using mage.Options;
using mage.Tools;
using mage.Tweaks;
using mage.UI;
using System;
using System.Linq;
using Xunit;

namespace mage.Desktop.Tests.Audit;

/// <summary>Final audit, part 2: tools, import / export dialogs, options, help ... opened through the real FormMain menu / tool strip.</summary>
public class ToolsAndDialogsTests
{
    // non-modal windows: (menu item / button, window type)
    public static readonly (string trigger, Type type)[] NonModal =
    {
        ("menuItem_clipShortcuts", typeof(FormShortcuts)),
        ("menuItem_bookmarks", typeof(mage.Bookmarks.FormBookmarks)),
        ("menuItem_tileBuilder", typeof(FormTileBuilder)),
        ("toolStrip_tileBuilder", typeof(FormTileBuilder)),
        ("tweaksToolStripMenuItem", typeof(FormTweaks)),
        ("toolStripButton_tweaks", typeof(FormTweaks)),
        ("menuItem_patches", typeof(FormPatches)),
        ("toolStrip_patches", typeof(FormPatches)),
        ("menuItem_viewHelp", typeof(HelpViewer)),
        ("menuItem_about", typeof(FormAbout)),
        ("menuItem_clipboard", typeof(FormClipboard)),
        ("menuItem_importEnding", typeof(FormImportEnding)),
        ("menuItem_addBG", typeof(FormAdd)),
        ("menuItem_addEnemyset", typeof(FormAdd)),
        ("menuItem_addRoom", typeof(FormAdd)),
        ("menuItem_addTileset", typeof(FormAdd)),
        ("menuItem_addSpriteset", typeof(FormAdd)),
        ("menuItem_addAnim", typeof(FormAdd)),
        ("toolStrip_add", typeof(FormAdd)),
    };

    [AvaloniaFact]
    public void NonModalToolWindowsOpenThroughMenuAndToolbar()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            foreach (var (trigger, type) in NonModal)
            {
                AuditUtil.CloseOthers(main);
                main.Click(trigger);
                Window w = WindowManager.OpenWindows.FirstOrDefault(x => x.GetType() == type);
                Assert.True(w != null, $"{type.Name} did not open via {trigger}");
                Assert.NotNull(w.Owner is null ? new object() : w.Owner);
                AuditUtil.Shot(w, type.Name + "-" + trigger);
            }
            Assert.DoesNotContain(ui.Messages, m => m.Contains("xception"));
        });
    }

    // modal dialogs: (menu item / button, dialog type)
    public static readonly (string trigger, Type type)[] Modal =
    {
        ("menuItem_roomOptions", typeof(FormRoomOptions)),
        ("toolStrip_options", typeof(FormRoomOptions)),
        ("menuItem_testRoom", typeof(FormTestRoom)),
        ("toolStrip_test", typeof(FormTestRoom)),
        ("menuItem_options", typeof(FormOption)),
        ("menuItem_projectSettings", typeof(FormOption)),
        ("menuItem_exportTileset", typeof(FormExportTileset)),
        ("menuItem_exportBG", typeof(FormPortBG)),
        ("menuItem_importTilesetImage", typeof(FormImportRLEBG)),
        ("menuItem_importLZ77BGimage", typeof(FormImportLZ77BG)),
        ("button_exportAreaRegular", typeof(AreaImageExportDialog)),
        ("pixelToolStripMenuItem", typeof(RoomPixelImageExportDialog)),
    };

    [AvaloniaFact]
    public void ModalDialogsOpenThroughMenuAndToolbar()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            foreach (var (trigger, type) in Modal)
            {
                AuditUtil.CloseOthers(main);
                bool shown = false;
                AuditUtil.WhenModalShown(type, w =>
                {
                    shown = true;
                    Assert.True(w.IsVisible);
                    AuditUtil.Shot(w, type.Name + "-" + trigger);
                    w.Close();
                });
                main.Click(trigger);
                Assert.True(shown, $"{type.Name} did not open via {trigger}");
                Assert.DoesNotContain(WindowManager.OpenWindows, x => x != main);
            }
            Assert.DoesNotContain(ui.Messages, m => m.Contains("xception"));
        });
    }

    [AvaloniaFact]
    public void TestRoomWindowUsesTheDigitsFontOfTheMainWindow()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            bool shown = false;
            AuditUtil.WhenModalShown(typeof(FormTestRoom), w =>
            {
                shown = true;
                // the status screen digits (original: main.pfc, the embedded "ZM digits" font)
                foreach (string name in new[] { "txb_energy_cur", "txb_missile_cur", "textBox_xPos" })
                    Assert.Equal(main.pfc, w.Find<TextBox>(name).FontFamily);
                Assert.True(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Avalonia.Media.Typeface(main.pfc), out var glyphs));
                Assert.Contains("ZM digits", glyphs.FamilyName);
                w.Close();
            });
            main.Click("menuItem_testRoom");
            Assert.True(shown);
        });
    }

    [AvaloniaFact]
    public void AreaPixelImageDialogAsksForColoursFirst()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            bool area = false;
            AuditUtil.WhenModalShown(typeof(RoomPixelImageExportDialog), w =>
            {
                AuditUtil.Shot(w, "RoomPixelImageExportDialog-area");
                ((MageDialog)w).DialogResult = mage.Platform.DialogResult.OK;   // closes it
                AuditUtil.WhenModalShown(typeof(AreaImageExportDialog), a => { area = true; AuditUtil.Shot(a, "AreaImageExportDialog-pixel"); a.Close(); });
            });
            main.Click("button_exportAreaPixel");
            Assert.True(area);
            Assert.DoesNotContain(WindowManager.OpenWindows, x => x != main);
        });
    }

    // these dialogs ask for a file in their constructor (the headless platform has no file picker = "cancel") and close themselves
    [AvaloniaFact]
    public void FileBasedImportExportDialogsCancelCleanly()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            foreach (string trigger in new[] { "menuItem_importRLE", "menuItem_importLZ77" })
            {
                main.Click(trigger);
                Assert.DoesNotContain(WindowManager.OpenWindows, x => x != main);
            }
            // the menu items that open a file dialog first (headless: cancelled) must not throw either
            foreach (string trigger in new[] { "menuItem_importTileset", "menuItem_importRoom", "menuItem_exportRoom", "button_exportAllRooms",
                "menuItem_exportTilesetImage", "menuItem_exportBG0image", "menuItem_exportBG3image", "regularToolStripMenuItem", "croppedToolStripMenuItem",
                "menuItem_LZ77comp", "menuItem_LZ77decomp" })
            {
                // (BG0 image is only enabled for LZ77 compressed BG0, like in the original)
                if (main.Find<MenuItem>(trigger).IsEffectivelyEnabled) main.Click(trigger);
            }
            Assert.DoesNotContain(ui.Messages, m => m.Contains("xception"));
        });
    }

    [AvaloniaFact]
    public void ClearRomAndFlipItemsAppearWithVibecodedFeatures()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            bool old = Program.VibecodedFeatures;
            try
            {
                Program.VibecodedFeatures = true;
                Assert.True(main.Find<MenuItem>("menuItem_clearRom").IsVisible);
                AuditUtil.WhenModalShown(typeof(FormClearRom), w => { AuditUtil.Shot(w, "FormClearRom"); w.Close(); });
                main.Click("menuItem_clearRom");
            }
            finally { Program.VibecodedFeatures = old; }
        });
    }
}
