using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal static class SettingsControlFactory
{
    internal const double Gap = 8;
    private const double PageMargin = 24;
    private const double ButtonWidth = 96;
    private const double ButtonPadding = 4;
    private const double WarningIconSize = 20;
    private const double WarningCardRadius = 8;
    private const double UnavailableOpacity = 0.5;

    internal static TextBlock BuildNote(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, Gap)
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
        return block;
    }

    internal static StackPanel BuildChoices(IReadOnlyList<SettingChoice> choices)
    {
        var panel = new StackPanel();
        FillChoices(panel, choices);
        return panel;
    }

    // Radio buttons sharing a panel form one group.
    internal static void FillChoices(Panel panel, IReadOnlyList<SettingChoice> choices)
    {
        KeyboardNavigation.SetDirectionalNavigation(panel, KeyboardNavigationMode.Cycle);
        panel.Children.Clear();
        foreach (SettingChoice choice in choices)
        {
            var button = new RadioButton();
            Label(button, choice.Label);
            button.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
            panel.Children.Add(button);
        }
    }

    internal static RadioButton BuildUnavailableChoice(string text)
    {
        var button = new RadioButton { IsEnabled = false, Opacity = UnavailableOpacity };
        Label(button, text);
        return button;
    }

    // A TextBlock, because a plain string would swallow the underscore in a pack name as an access key.
    private static void Label(ContentControl control, string text)
    {
        control.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        control.Margin = new Thickness(0, 0, PageMargin, Gap);
        control.VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, text);
    }

    internal static CheckBox BuildCheckBox(string text, object source, string property)
    {
        var box = new CheckBox();
        Label(box, text);
        box.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(property) { Source = source, Mode = BindingMode.TwoWay });
        return box;
    }

    internal static DockPanel BuildToggleRow(
        string title,
        string? subtitle,
        object source,
        string property,
        string? screenReaderName = null)
    {
        string accessibleName = screenReaderName ?? title;
        var toggle = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        };
        AutomationProperties.SetName(toggle, accessibleName);
        toggle.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(property) { Source = source, Mode = BindingMode.TwoWay });
        DockPanel.SetDock(toggle, Dock.Right);

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(titleBlock);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subtitleBlock = new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };
            subtitleBlock.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
            info.Children.Add(subtitleBlock);
        }

        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        row.Children.Add(toggle);
        row.Children.Add(info);
        return row;
    }

    internal static Button BuildButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = ButtonWidth,
            Padding = new Thickness(Gap, ButtonPadding, Gap, ButtonPadding)
        };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => onClick();
        return button;
    }

    internal static FrameworkElement BuildWarning(string text)
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning,
            FluentThemeKeys.WarningTextBrush,
            WarningIconSize,
            new Thickness(0, 0, Gap, 0));
        DockPanel.SetDock(icon, Dock.Left);

        var message = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);

        var panel = new DockPanel();
        panel.Children.Add(icon);
        panel.Children.Add(message);

        var card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(WarningCardRadius),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, Gap),
            Child = panel
        };
        card.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WarningBackgroundBrush);
        card.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.WarningBorderBrush);
        return card;
    }
}
