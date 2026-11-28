using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Dialogs;
using mage.Editors;
using mage.Editors.NewEditors;
using mage.Tools;
using mage.UI;
using mage.Desktop.Tests.WPMain;
using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace mage.Desktop.Tests.Audit;

/// <summary>Final audit, part 1: every editor / tool window is opened through the real menu item and / or toolbar button of the real FormMain.</summary>
public class MenuOpensWindowTests
{
    private readonly ITestOutputHelper o;
    public MenuOpensWindowTests(ITestOutputHelper o) { this.o = o; }

    // (menu item, toolbar button or null, window type, needs ROM graphics on screen)
    public static readonly (string menu, string tool, Type type, bool graphics)[] Editors =
    {
        ("menuItem_headerEditor", "toolStrip_header", typeof(FormHeader), false),
        ("menuItem_tilesetEditor", "toolStrip_tileset", typeof(FormTileset), false),
        ("menuItem_graphicsEditor", "toolStrip_graphics", typeof(FormGraphicsNew), true),
        ("menuItem_paletteEditor", "toolStrip_palette", typeof(FormPaletteNew), true),
        ("menuItem_tileTableEditor", "toolStrip_tileTable", typeof(FormTileTableNew), true),
        ("menuItem_animationEditor", "toolStrip_animation", typeof(FormAnimation), true),
        ("menuItem_oamViewer", "toolStrip_oamEditor", typeof(FormOam), true),
        ("menuItem_spriteEditor", "toolStrip_sprite", typeof(FormSprite), true),
        ("menuItem_spritesetEditor", "toolStrip_spriteset", typeof(FormSpriteset), true),
        ("menuItem_minimapEditor", "toolStrip_minimap", typeof(FormMinimapNew), true),
        ("menuItem_connectionEditor", "toolStrip_connection", typeof(FormConnection), false),
        ("menuItem_textEditor", "toolStrip_text", typeof(FormText), true),
        ("menuItem_demoEditor", "toolStrip_demoEditor", typeof(FormDemo), false),
        ("menuItem_physicsEditor", "toolStrip_physics", typeof(FormPhysics), false),
        ("menuItem_weaponEditor", "toolStrip_weapon", typeof(FormWeapon), false),
        ("menuItem_creditsEditor", "toolStrip_credits", typeof(FormCredits), false),
    };

    [AvaloniaFact]
    public void EveryEditorOpensThroughItsMenuItemAndToolbarButton()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            foreach (var (menu, tool, type, graphics) in Editors)
            {
                foreach (string trigger in new[] { menu, tool })
                {
                    AuditUtil.CloseOthers(main);
                    main.Click(trigger);
                    Window w = WindowManager.OpenWindows.FirstOrDefault(x => x.GetType() == type);
                    Assert.True(w != null, $"{type.Name} did not open via {trigger}");
                    Assert.True(w.IsVisible);
                    if (graphics) Assert.True(AuditUtil.ShowsGraphics(w), $"{type.Name} shows no ROM graphics");
                    if (trigger == menu) AuditUtil.Shot(w, type.Name);

                    // second click activates the existing window instead of opening another one (FindOpenForm)
                    main.Click(trigger);
                    Assert.Single(WindowManager.OpenWindows, x => x.GetType() == type);
                    w.Close();
                    HeadlessTestHelper.Pump();
                }
            }
            Assert.Empty(ui.Messages);
        });
    }

    [AvaloniaFact]
    public void SamusEditorOpensWhenVibecodedFeaturesAreOn()
    {
        AuditUtil.WithMain((main, ui) =>
        {
            bool old = Program.VibecodedFeatures;
            try
            {
                Program.VibecodedFeatures = true;
                Assert.True(main.Find<MenuItem>("menuItem_samusEditor").IsVisible);
                main.Click("menuItem_samusEditor");
                Window w = AuditUtil.Opened<FormSamus>();
                Assert.NotNull(w);
                Assert.True(AuditUtil.ShowsGraphics(w));
                AuditUtil.Shot(w, "FormSamus");
                w.Close();
                Program.VibecodedFeatures = false;
                Assert.False(main.Find<MenuItem>("menuItem_samusEditor").IsVisible);
            }
            finally { Program.VibecodedFeatures = old; }
        });
    }
}
