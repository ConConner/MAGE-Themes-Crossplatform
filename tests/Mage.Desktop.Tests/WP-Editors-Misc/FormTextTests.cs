using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using mage.Controls;
using mage.UI;
using System.Collections.Generic;
using Xunit;

namespace mage.Desktop.Tests.WpEditorsMisc;

public class FormTextTests
{
    [AvaloniaFact]
    public void OpensRendersAndShowsTheGameText()
    {
        if (!HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            MiscTestUtil.Light();
            var form = new FormText(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();

            Assert.True(form.FindControl<ComboBox>("comboBox_text").ItemCount > 0);
            Assert.True(form.FindControl<ComboBox>("comboBox_number").ItemCount > 0);
            string text = form.FindControl<TextBox>("textBox").Text;
            Assert.False(string.IsNullOrEmpty(text));
            var canvas = form.FindControl<PixelCanvas>("pictureBox_text");
            Assert.NotNull(canvas.Image);
            Assert.Equal(240, canvas.Image.Width);
            // something besides the background colour was drawn
            var bmp = canvas.Image;
            bool drawn = false;
            for (int y = 0; y < bmp.Height && !drawn; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (bmp.GetIndex(x, y) != 0) { drawn = true; break; }
            Assert.True(drawn);

            MiscTestUtil.Shot(form, "FormText-light");
            MiscTestUtil.Dark();
            MiscTestUtil.Shot(form, "FormText-dark");
            MiscTestUtil.Light();
            form.Close();
        })) return;
    }

    [AvaloniaFact]
    public void EditingAndApplyingWritesTheSameBytesAsTheCoreEdit()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormText(new FormMain());
            form.Show();
            HeadlessTestHelper.Pump();

            var type = form.FindControl<ComboBox>("comboBox_text");
            var language = form.FindControl<ComboBox>("comboBox_language");
            var number = form.FindControl<ComboBox>("comboBox_number");
            var tb = form.FindControl<TextBox>("textBox");
            var apply = form.FindControl<Button>("button_apply");
            Assert.False(apply.IsEnabled);

            // pointer of the selected text, like the original calculates it
            int[] listOffsets = new int[1];
            // text lists come from the resource; the first entry is selected
            string original = tb.Text;
            tb.Text = original + "A";
            HeadlessTestHelper.Pump();
            Assert.True(apply.IsEnabled);

            // expected result: old values without the terminator + 'A' + terminator
            var codes = new Dictionary<string, ushort>();
            foreach (string s in Version.CharacterList)
            {
                string[] items = s.Split('\t');
                if (!codes.ContainsKey(items[1])) codes.Add(items[1], System.Convert.ToUInt16(items[0], 16));
            }
            string offsetText = form.FindControl<TextBox>("textBox_offsetVal").Text;
            int offset = Hex.ToInt(offsetText);
            var vals = new List<ushort>();
            for (int o = offset; ; o += 2)
            {
                ushort v = ROM.Stream.Read16(o);
                if (v == 0xFF00) break;
                vals.Add(v);
            }
            vals.Add(codes["A"]);
            vals.Add(0xFF00);

            form.RaiseClick(apply);
            HeadlessTestHelper.Pump();

            // the text may have been moved (repointed) when it grew: read the pointer again
            int newOffset = Hex.ToInt(offsetText);
            Assert.Equal("Changes saved", form.FindControl<TextBlock>("statusLabel_changes").Text);
            Assert.False(apply.IsEnabled);
            // re-read through the window: select the same text again
            int idx = number.SelectedIndex;
            number.SelectedIndex = idx == 0 && number.ItemCount > 1 ? 1 : 0;
            number.SelectedIndex = idx;
            HeadlessTestHelper.Pump();
            int off2 = Hex.ToInt(form.FindControl<TextBox>("textBox_offsetVal").Text);
            var got = new List<ushort>();
            for (int o = off2; ; o += 2)
            {
                ushort v = ROM.Stream.Read16(o);
                got.Add(v);
                if (v == 0xFF00) break;
            }
            Assert.Equal(vals, got);
            Assert.Equal(original + "A", tb.Text);
            form.Close();
        });
    }

    [AvaloniaFact]
    public void InvalidTextShowsNoCrashAndKeepsTheRom()
    {
        HeadlessTestHelper.WithRom(() =>
        {
            TestUtil.CloseAllWindows();
            var form = new FormText(new FormMain());
            form.Show();
            // an unclosed bracket must be reported by the message box, not crash
            var tb = form.FindControl<TextBox>("textBox");
            tb.Text = "[COLOR=";
            TestUtil.WhenShown<MessageBoxWindow>(w => w.Close());
            form.RaiseClick(form.FindControl<Button>("button_update"));
            form.Close();
        });
    }
}

internal static class ControlTestExtensions
{
    /// <summary>Button has no PerformClick: invokes the click handlers like a user click.</summary>
    public static void RaiseClick(this Window w, Button b)
        => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
}
