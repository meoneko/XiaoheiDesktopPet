using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace XiaoheiDesktopPet.UI.Theme;

internal static class FluentControlTemplates
{
    private const double CardRadius = 8;
    private const double ControlRadius = 6;
    private const double PillRadius = 10;
    private const double ToggleWidth = 40;
    private const double ToggleHeight = 20;
    private const double ThumbSize = 12;
    private const double ChevronSize = 12;

    private const string ChevronDownPath = "M2,4 L6,8 L10,4";
    private const string ChevronUpPath = "M2,8 L6,4 L10,8";

    public static Style CreateFocusVisualStyle()
    {
        var border = new FrameworkElementFactory(typeof(Rectangle));
        border.SetValue(Shape.StrokeProperty, new DynamicResourceExtension(FluentThemeKeys.FocusRingBrush));
        border.SetValue(Shape.StrokeThicknessProperty, 2.0);
        border.SetValue(Rectangle.RadiusXProperty, 4.0);
        border.SetValue(Rectangle.RadiusYProperty, 4.0);
        border.SetValue(FrameworkElement.MarginProperty, new Thickness(-2));

        var template = new ControlTemplate(typeof(Control)) { VisualTree = border };
        var style = new Style(typeof(Control));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateGroupBoxStyle()
    {
        var style = new Style(typeof(GroupBox));
        style.Setters.Add(new Setter(
            Control.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBackgroundBrush)));
        style.Setters.Add(new Setter(
            Control.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 10, 14, 12)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 12)));

        var root = new FrameworkElementFactory(typeof(Border));
        root.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        root.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        root.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        root.SetValue(Border.CornerRadiusProperty, new CornerRadius(CardRadius));
        root.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var stack = new FrameworkElementFactory(typeof(StackPanel));

        var header = new FrameworkElementFactory(typeof(ContentPresenter));
        header.SetValue(ContentPresenter.ContentSourceProperty, nameof(HeaderedContentControl.Header));
        header.SetValue(TextElement.FontSizeProperty, 13.5);
        header.SetValue(TextElement.FontWeightProperty, FontWeights.SemiBold);
        header.SetValue(TextElement.ForegroundProperty, new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush));
        header.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 10));

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentSourceProperty, nameof(ContentControl.Content));

        stack.AppendChild(header);
        stack.AppendChild(content);
        root.AppendChild(stack);

        style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(GroupBox)) { VisualTree = root }));
        return style;
    }

    public static Style CreateToggleSwitchStyle(Style focusVisual)
    {
        var style = new Style(typeof(CheckBox));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));

        var root = new FrameworkElementFactory(typeof(StackPanel));
        root.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        var track = new FrameworkElementFactory(typeof(Border), "Track");
        track.SetValue(FrameworkElement.WidthProperty, ToggleWidth);
        track.SetValue(FrameworkElement.HeightProperty, ToggleHeight);
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(PillRadius));
        track.SetValue(Border.BorderThicknessProperty, new Thickness(1.5));
        track.SetValue(Border.BackgroundProperty, new DynamicResourceExtension(FluentThemeKeys.ToggleOffBackgroundBrush));
        track.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension(FluentThemeKeys.ToggleOffBorderBrush));
        track.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
        track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var thumb = new FrameworkElementFactory(typeof(Ellipse), "Thumb");
        thumb.SetValue(FrameworkElement.WidthProperty, ThumbSize);
        thumb.SetValue(FrameworkElement.HeightProperty, ThumbSize);
        thumb.SetValue(Shape.FillProperty, new DynamicResourceExtension(FluentThemeKeys.ToggleOffThumbBrush));
        thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 3, 0));
        track.AppendChild(thumb);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);

        root.AppendChild(track);
        root.AppendChild(content);

        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = root };

        var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.AccentBrush),
            "Track"));
        checkedTrigger.Setters.Add(new Setter(
            Border.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.AccentBrush),
            "Track"));
        checkedTrigger.Setters.Add(new Setter(
            Shape.FillProperty,
            new DynamicResourceExtension(FluentThemeKeys.OnAccentBrush),
            "Thumb"));
        checkedTrigger.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "Thumb"));
        template.Triggers.Add(checkedTrigger);

        var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
        template.Triggers.Add(disabledTrigger);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateButtonStyle(
        Style focusVisual,
        string backgroundKey,
        string hoverKey,
        string foregroundKey,
        string borderKey)
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(backgroundKey)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(foregroundKey)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension(borderKey)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 6, 12, 6)));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Medium));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));

        var border = new FrameworkElementFactory(typeof(Border), "Chrome");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(ControlRadius));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hoverKey), "Chrome"));
        template.Triggers.Add(hoverTrigger);

        var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
        template.Triggers.Add(disabledTrigger);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateExpanderStyle(Style focusVisual)
    {
        var style = new Style(typeof(Expander));
        style.Setters.Add(new Setter(
            Control.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBackgroundBrush)));
        style.Setters.Add(new Setter(
            Control.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 12)));

        var outer = new FrameworkElementFactory(typeof(Border));
        outer.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        outer.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        outer.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(CardRadius));

        var stack = new FrameworkElementFactory(typeof(StackPanel));

        var headerBtn = new FrameworkElementFactory(typeof(ToggleButton), "HeaderSite");
        headerBtn.SetValue(FrameworkElement.FocusVisualStyleProperty, focusVisual);
        headerBtn.SetValue(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand);
        headerBtn.SetValue(ToggleButton.IsCheckedProperty, new Binding(nameof(Expander.IsExpanded))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent),
            Mode = BindingMode.TwoWay
        });
        headerBtn.SetValue(Control.TemplateProperty, CreateExpanderHeaderTemplate());

        var content = new FrameworkElementFactory(typeof(ContentPresenter), "ExpandSite");
        content.SetValue(FrameworkElement.MarginProperty, new Thickness(14, 0, 14, 12));
        content.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

        stack.AppendChild(headerBtn);
        stack.AppendChild(content);
        outer.AppendChild(stack);

        var template = new ControlTemplate(typeof(Expander)) { VisualTree = outer };
        var expandedTrigger = new Trigger { Property = Expander.IsExpandedProperty, Value = true };
        expandedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ExpandSite"));
        template.Triggers.Add(expandedTrigger);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static ControlTemplate CreateExpanderHeaderTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "HeaderChrome");
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.SetValue(Border.PaddingProperty, new Thickness(14, 10, 14, 10));

        var dock = new FrameworkElementFactory(typeof(DockPanel));

        var chevron = new FrameworkElementFactory(typeof(Path), "Chevron");
        chevron.SetValue(DockPanel.DockProperty, Dock.Right);
        chevron.SetValue(FrameworkElement.WidthProperty, ChevronSize);
        chevron.SetValue(FrameworkElement.HeightProperty, ChevronSize);
        chevron.SetValue(Path.DataProperty, Geometry.Parse(ChevronDownPath));
        chevron.SetValue(Shape.StrokeProperty, new DynamicResourceExtension(FluentThemeKeys.TextSecondaryBrush));
        chevron.SetValue(Shape.StrokeThicknessProperty, 1.75);
        chevron.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        chevron.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        chevron.SetValue(Shape.StretchProperty, Stretch.Uniform);
        chevron.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        var headerContent = new FrameworkElementFactory(typeof(ContentPresenter));
        headerContent.SetValue(ContentPresenter.ContentSourceProperty, nameof(HeaderedContentControl.Header));
        headerContent.SetValue(ContentPresenter.ContentProperty, new Binding(nameof(Expander.Header))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Expander), 1)
        });
        headerContent.SetValue(TextElement.ForegroundProperty, new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush));
        headerContent.SetValue(TextElement.FontWeightProperty, FontWeights.SemiBold);
        headerContent.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        dock.AppendChild(chevron);
        dock.AppendChild(headerContent);
        border.AppendChild(dock);

        var template = new ControlTemplate(typeof(ToggleButton)) { VisualTree = border };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
            "HeaderChrome"));
        template.Triggers.Add(hover);

        var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        checkedTrigger.Setters.Add(new Setter(Path.DataProperty, Geometry.Parse(ChevronUpPath), "Chevron"));
        template.Triggers.Add(checkedTrigger);

        return template;
    }

    public static Style CreateSidebarNavItemStyle(Style focusVisual)
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Medium));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 8, 10, 8)));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 1, 0, 1)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));

        var border = new FrameworkElementFactory(typeof(Border), "NavChrome");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(ControlRadius));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var grid = new FrameworkElementFactory(typeof(Grid));
        var indicator = new FrameworkElementFactory(typeof(Border), "ActiveIndicator");
        indicator.SetValue(FrameworkElement.WidthProperty, 3.0);
        indicator.SetValue(FrameworkElement.HeightProperty, 16.0);
        indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
        indicator.SetValue(Border.BackgroundProperty, new DynamicResourceExtension(FluentThemeKeys.AccentBrush));
        indicator.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        indicator.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        indicator.SetValue(FrameworkElement.MarginProperty, new Thickness(-10, 0, 0, 0));
        indicator.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

        grid.AppendChild(indicator);
        grid.AppendChild(presenter);
        border.AppendChild(grid);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = border };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
            "NavChrome"));
        template.Triggers.Add(hover);

        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardBackgroundBrush),
            "NavChrome"));
        selected.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ActiveIndicator"));
        selected.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        template.Triggers.Add(selected);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateTextBoxStyle(Style focusVisual)
    {
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(
            Control.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.InputBackgroundBrush)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(
            Control.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.InputBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));
        return style;
    }

    public static Style CreateListBoxStyle(Style focusVisual)
    {
        var style = new Style(typeof(ListBox));
        style.Setters.Add(new Setter(
            Control.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.InputBackgroundBrush)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(
            Control.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.InputBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));
        return style;
    }

    public static Style CreateRadioButtonStyle(Style focusVisual)
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));
        return style;
    }

    public static Style CreateSelectableCardRadioStyle(Style focusVisual)
    {
        var style = new Style(typeof(RadioButton));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(FluentThemeKeys.CardSubtleBrush)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension(FluentThemeKeys.CardBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.5)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 10, 12, 10)));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));

        var border = new FrameworkElementFactory(typeof(Border), "CardChrome");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(CardRadius));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(RadioButton)) { VisualTree = border };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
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
        template.Triggers.Add(selected);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateMuteToggleButtonStyle(Style focusVisual)
    {
        var style = new Style(typeof(CheckBox));
        style.Setters.Add(new Setter(FrameworkElement.WidthProperty, 32.0));
        style.Setters.Add(new Setter(FrameworkElement.HeightProperty, 32.0));
        style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(FluentThemeKeys.CardSubtleBrush)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension(FluentThemeKeys.CardBorderBrush)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(
            Control.ForegroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.TextPrimaryBrush)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, focusVisual));

        var border = new FrameworkElementFactory(typeof(Border), "MuteChrome");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(ControlRadius));

        var icon = new FrameworkElementFactory(typeof(Path), "SpeakerIcon");
        icon.SetValue(FrameworkElement.WidthProperty, 15.0);
        icon.SetValue(FrameworkElement.HeightProperty, 15.0);
        icon.SetValue(Path.DataProperty, Geometry.Parse(VectorIcons.IconSpeaker));
        icon.SetValue(Shape.StrokeProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        icon.SetValue(Shape.StrokeThicknessProperty, 1.8);
        icon.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        icon.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        icon.SetValue(Shape.StrokeLineJoinProperty, PenLineJoin.Round);
        icon.SetValue(Shape.StretchProperty, Stretch.Uniform);
        icon.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(icon);

        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = border };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.CardHoverBrush),
            "MuteChrome"));
        template.Triggers.Add(hover);

        var muted = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        muted.Setters.Add(new Setter(
            Border.BackgroundProperty,
            new DynamicResourceExtension(FluentThemeKeys.DangerBackgroundBrush),
            "MuteChrome"));
        muted.Setters.Add(new Setter(
            Border.BorderBrushProperty,
            new DynamicResourceExtension(FluentThemeKeys.DangerBrush),
            "MuteChrome"));
        muted.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(FluentThemeKeys.DangerBrush)));
        muted.Setters.Add(new Setter(Path.DataProperty, Geometry.Parse(VectorIcons.IconSpeakerMuted), "SpeakerIcon"));
        template.Triggers.Add(muted);

        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    public static Style CreateScrollBarStyle() => FluentScrollBarTemplates.CreateScrollBarStyle();
}
