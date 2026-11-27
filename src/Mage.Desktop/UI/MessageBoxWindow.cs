using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using mage.Platform;
using System;
using System.Collections.Generic;

namespace mage.UI;

/// <summary>The themed message box window shown by <see cref="AvaloniaUiServices"/> / <see cref="MessageBoxAsync"/>.</summary>
public sealed class MessageBoxWindow : MageDialog
{
    private readonly List<Button> buttons = new();
    private readonly DialogResult escapeResult;

    /// <summary>The buttons (left to right), mainly for tests.</summary>
    public IReadOnlyList<Button> Buttons => buttons;

    public MessageBoxWindow(string text, string caption, MessageBoxButtons buttonSet, MessageBoxIcon icon,
                            MessageBoxDefaultButton defaultButton)
    {
        Title = caption ?? "";
        SizeToContent = SizeToContent.WidthAndHeight;
        MinWidth = 300;
        MaxWidth = 600;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        DialogResult[] results = ResultsFor(buttonSet);
        escapeResult = EscapeResultFor(buttonSet);

        // --- message area -------------------------------------------------------------------
        var message = new SelectableTextBlock
        {
            Text = text ?? "",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = icon == MessageBoxIcon.None ? 520 : 470,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var body = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new Thickness(20, 20, 20, 20) };
        if (icon != MessageBoxIcon.None)
            body.Children.Add(new MessageIcon(icon) { VerticalAlignment = VerticalAlignment.Top });
        body.Children.Add(message);

        // --- buttons ------------------------------------------------------------------------
        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(12, 10, 12, 10),
        };
        int defaultIndex = Math.Min((int)defaultButton, results.Length - 1);
        for (int i = 0; i < results.Length; i++)
        {
            DialogResult r = results[i];
            var b = new Button
            {
                Content = r.ToString(),
                MinWidth = 80,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Name = "button_" + r,
            };
            if (i == defaultIndex) { b.Classes.Add("accent"); AcceptButton = b; }
            b.Click += (_, _) => DialogResult = r;
            buttons.Add(b);
            buttonRow.Children.Add(b);
        }
        // Esc: a Cancel / No / OK button if there is one
        foreach (Button b in buttons)
            if (b.Name == "button_" + escapeResult) { CancelButton = b; break; }

        var footer = new Border { Child = buttonRow };
        footer.Bind(Border.BackgroundProperty, footer.GetResourceObservable(Theming.ThemeKeys.PanelBackgroundBrush));

        var root = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(body);
        Content = root;

        Opened += (_, _) =>
        {
            buttons[defaultIndex].Focus();
        };
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        // closing with the title bar button: Cancel / No / OK depending on the button set
        if (!e.Cancel && DialogResult == DialogResult.Cancel)
            SetResultWithoutClosing(escapeResult);
    }

    private static DialogResult[] ResultsFor(MessageBoxButtons b) => b switch
    {
        MessageBoxButtons.OK => new[] { DialogResult.OK },
        MessageBoxButtons.OKCancel => new[] { DialogResult.OK, DialogResult.Cancel },
        MessageBoxButtons.AbortRetryIgnore => new[] { DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore },
        MessageBoxButtons.YesNoCancel => new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel },
        MessageBoxButtons.YesNo => new[] { DialogResult.Yes, DialogResult.No },
        MessageBoxButtons.RetryCancel => new[] { DialogResult.Retry, DialogResult.Cancel },
        _ => new[] { DialogResult.OK },
    };

    private static DialogResult EscapeResultFor(MessageBoxButtons b) => b switch
    {
        MessageBoxButtons.OK => DialogResult.OK,
        MessageBoxButtons.YesNo => DialogResult.No,
        MessageBoxButtons.AbortRetryIgnore => DialogResult.Abort,
        _ => DialogResult.Cancel,
    };
}

/// <summary>Simple vector drawn message box icons (error / warning / information / question).</summary>
internal sealed class MessageIcon : Control
{
    private readonly MessageBoxIcon kind;

    public MessageIcon(MessageBoxIcon icon)
    {
        kind = icon;
        Width = 36;
        Height = 36;
    }

    public override void Render(DrawingContext ctx)
    {
        var white = Brushes.White;
        switch ((int)kind)
        {
            case 16: // error
            {
                ctx.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xD1, 0x34, 0x38)), null, new Point(18, 18), 17, 17);
                var pen = new Pen(white, 3.4, lineCap: PenLineCap.Round);
                ctx.DrawLine(pen, new Point(12, 12), new Point(24, 24));
                ctx.DrawLine(pen, new Point(24, 12), new Point(12, 24));
                break;
            }
            case 48: // warning
            {
                var tri = new StreamGeometry();
                using (var g = tri.Open())
                {
                    g.BeginFigure(new Point(18, 2), true);
                    g.LineTo(new Point(35, 33));
                    g.LineTo(new Point(1, 33));
                    g.EndFigure(true);
                }
                ctx.DrawGeometry(new SolidColorBrush(Color.FromRgb(0xF5, 0xB7, 0x00)), new Pen(new SolidColorBrush(Color.FromRgb(0xC0, 0x8A, 0x00)), 1, lineJoin: PenLineJoin.Round), tri);
                var dark = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30));
                ctx.DrawRectangle(dark, null, new RoundedRect(new Rect(16.4, 11, 3.2, 12), 1.5));
                ctx.DrawEllipse(dark, null, new Point(18, 27.5), 2, 2);
                break;
            }
            case 64: // information
            {
                ctx.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x1E, 0x7F, 0xDB)), null, new Point(18, 18), 17, 17);
                ctx.DrawEllipse(white, null, new Point(18, 10.5), 2.2, 2.2);
                ctx.DrawRectangle(white, null, new RoundedRect(new Rect(16.2, 15, 3.6, 12), 1.5));
                break;
            }
            case 32: // question
            {
                ctx.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x1E, 0x7F, 0xDB)), null, new Point(18, 18), 17, 17);
                var ft = new FormattedText("?", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), 26, white);
                ctx.DrawText(ft, new Point(18 - ft.Width / 2, 18 - ft.Height / 2));
                break;
            }
        }
    }
}
