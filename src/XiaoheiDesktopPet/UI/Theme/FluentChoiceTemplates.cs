using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;

namespace XiaoheiDesktopPet.UI.Theme;

internal static class FluentChoiceTemplates
{
    private const double SkinCardRadius = 10;
    private const double IllustrationCardRadius = 8;
    private const double SegmentRadius = 4;
    private const double CheckBadgeSize = 18;
    private const double CheckIconSize = 10;
    private const string CheckPathData = "M2,6 L5,9 L10,2.5";

    public static Style CreateChoiceCardRadioStyle(Style focusVisual, bool isSkinCard)
    {
        double radius = isSkinCard ? SkinCardRadius : IllustrationCardRadius;
        Thickness padding = isSkinCard ? new Thickness(10, 12, 10, 10) : new Thickness(12);
        string defaultBgKey = isSkinCard ? FluentThemeKeys.CardBackgroundBrush : FluentThemeKeys.CardSubtleBrush;

        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(defaultBgKey)));
        style.Setters.Add(new Setter(
            Control.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.5)));
        style.Setters.Add(new Setter(Control.PaddingProperty, padding));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Stretch));

        var chrome = new FrameworkElementFactory(typeof(Border), "CardChrome");
        chrome.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        chrome.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        chrome.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        chrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        chrome.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var grid = new FrameworkElementFactory(typeof(Grid));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
        presenter.SetValue(
            FrameworkElement.HorizontalAlignmentProperty,
            new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        presenter.SetValue(
            FrameworkElement.VerticalAlignmentProperty,
            new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        grid.AppendChild(presenter);

        if (isSkinCard)
        {
            grid.AppendChild(CreateCheckBadge());
        }

        chrome.AppendChild(grid);
        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = chrome };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
            "CardChrome"));
        hover.Setters.Add(new Setter(
            Border.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBorderStrongBrush),
            "CardChrome"));
        template.Triggers.Add(hover);

        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.AccentSoftBrush),
            "CardChrome"));
        selected.Setters.Add(new Setter(
            Border.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.AccentBrush),
            "CardChrome"));
        if (isSkinCard)
        {
            selected.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckBadge"));
        }
        template.Triggers.Add(selected);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateSegmentedRadioStyle(Style focusVisual)
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextSecondaryBrush)));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Medium));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 5, 12, 5)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));

        var chrome = new FrameworkElementFactory(typeof(Border), "SegChrome");
        chrome.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        chrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(SegmentRadius));
        chrome.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        chrome.AppendChild(presenter);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = chrome };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
            "SegChrome"));
        template.Triggers.Add(hover);

        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBackgroundBrush),
            "SegChrome"));
        selected.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        template.Triggers.Add(selected);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static FrameworkElementFactory CreateCheckBadge()
    {
        var badge = new FrameworkElementFactory(typeof(Border), "CheckBadge");
        badge.SetValue(FrameworkElement.WidthProperty, CheckBadgeSize);
        badge.SetValue(FrameworkElement.HeightProperty, CheckBadgeSize);
        badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(CheckBadgeSize / 2));
        badge.SetValue(Border.BackgroundProperty, new DynamicResourceExtension(FluentThemeKeys.AccentBrush));
        badge.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
        badge.SetValue(FrameworkElement.MarginProperty, new Thickness(0, -4, -2, 0));
        badge.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

        var check = new FrameworkElementFactory(typeof(Path));
        check.SetValue(FrameworkElement.WidthProperty, CheckIconSize);
        check.SetValue(FrameworkElement.HeightProperty, CheckIconSize);
        check.SetValue(Path.DataProperty, Geometry.Parse(CheckPathData));
        check.SetValue(Shape.StrokeProperty, new DynamicResourceExtension(FluentThemeKeys.OnAccentBrush));
        check.SetValue(Shape.StrokeThicknessProperty, 1.8);
        check.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        check.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        check.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        check.SetValue(Shape.StretchProperty, Stretch.Uniform);
        check.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        check.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        badge.AppendChild(check);
        return badge;
    }
}
