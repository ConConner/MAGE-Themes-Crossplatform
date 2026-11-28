using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using System;

namespace mage.Options;

/// <summary>
/// Avalonia replacement for the WinForms <c>GroupBox</c> used on the option pages: a thin outlined box with a header.
/// Content is arbitrary (usually a StackPanel / Grid).
/// </summary>
public class OptionGroup : HeaderedContentControl
{
    public OptionGroup()
    {
        Padding = new Thickness(8, 4, 8, 8);
        Template = new FuncControlTemplate<OptionGroup>((owner, scope) =>
        {
            var header = new TextBlock { FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
            header.Bind(TextBlock.TextProperty, owner.GetObservable(HeaderProperty));
            header.Bind(Visual.IsVisibleProperty, owner.GetObservable(HeaderProperty, h => h != null));
            var presenter = new ContentPresenter { Name = "PART_ContentPresenter" };
            presenter.Bind(ContentPresenter.ContentProperty, owner.GetObservable(ContentProperty));
            presenter.Bind(ContentPresenter.ContentTemplateProperty, owner.GetObservable(ContentTemplateProperty));
            var panel = new StackPanel { Children = { header, presenter } };
            var border = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Child = panel,
            };
            border.Bind(Border.PaddingProperty, owner.GetObservable(PaddingProperty));
            border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("MageSecondaryOutlineBrush"));
            return border;
        });
    }

    protected override Type StyleKeyOverride => typeof(ContentControl);
}
