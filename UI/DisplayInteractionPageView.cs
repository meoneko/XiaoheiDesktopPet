using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

internal sealed class DisplayInteractionPageView : StackPanel
{
    private const double CardGap = 10;

    private readonly SettingsViewModel _model;

    public ContentControl StageModeAnchor { get; } = new()
    {
        Visibility = Visibility.Collapsed
    };

    public DisplayInteractionPageView(SettingsViewModel model)
    {
        _model = model;
        MaxWidth = SettingsWindow.PageMaxWidth;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(this, $"Trang: {SettingLabels.CategoryDisplayAndInteraction}");
        AutomationProperties.SetName(StageModeAnchor, "Khu vực chế độ sân khấu");

        Children.Add(new TextBlock
        {
            Text = SettingLabels.CategoryDisplayAndInteraction,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        Children.Add(StageModeAnchor);
        Children.Add(BuildTaskbarCard());
        Children.Add(BuildMenuStyleCard());
        Children.Add(BuildBottomRow());
    }

    private UniformGrid BuildBottomRow()
    {
        GroupBox screenCard = BuildScreenSpanCard();
        screenCard.Margin = new Thickness(0, 0, CardGap / 2, 0);

        GroupBox keyboardCard = BuildKeyboardReactionCard();
        keyboardCard.Margin = new Thickness(CardGap / 2, 0, 0, 0);

        var grid = new UniformGrid { Columns = 2 };
        grid.Children.Add(screenCard);
        grid.Children.Add(keyboardCard);
        return grid;
    }

    private GroupBox BuildTaskbarCard()
    {
        var grid = new UniformGrid { Columns = 2 };
        KeyboardNavigation.SetDirectionalNavigation(grid, KeyboardNavigationMode.Cycle);

        grid.Children.Add(BuildIllustrationCard(
            _model.TaskbarPositions[0],
            DisplayIllustrationRenderer.CreateTaskbarInside(),
            "Ngồi ngay trên thanh Taskbar",
            "Taskbar Pet — gọn gàng, không che nội dung cửa sổ.",
            new Thickness(0, 0, CardGap / 2, 0)));

        grid.Children.Add(BuildIllustrationCard(
            _model.TaskbarPositions[1],
            DisplayIllustrationRenderer.CreateTaskbarAbove(),
            "Đứng mép trên thanh Taskbar",
            "Rõ dáng mèo hơn, đứng ngay phía trên thanh tác vụ.",
            new Thickness(CardGap / 2, 0, 0, 0)));

        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote("Chọn độ cao mèo đứng so với thanh tác vụ Windows."));
        body.Children.Add(grid);

        return new GroupBox
        {
            Header = SettingLabels.TaskbarPosition,
            Content = body
        };
    }

    private GroupBox BuildMenuStyleCard()
    {
        var grid = new UniformGrid { Columns = 2 };
        KeyboardNavigation.SetDirectionalNavigation(grid, KeyboardNavigationMode.Cycle);

        grid.Children.Add(BuildIllustrationCard(
            _model.MenuStyles[0],
            DisplayIllustrationRenderer.CreateNekoGlassCard(),
            SettingLabels.NekoGlassCard,
            "Thẻ phẳng có tab Trò chơi & Đàn mèo rõ ràng.",
            new Thickness(0, 0, CardGap / 2, 0)));

        grid.Children.Add(BuildIllustrationCard(
            _model.MenuStyles[1],
            DisplayIllustrationRenderer.CreateRadialCatWheel(),
            SettingLabels.RadialCatWheel,
            "Vòng cung icon xoay quanh đầu mèo.",
            new Thickness(CardGap / 2, 0, 0, 0)));

        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote("Hiển thị khi bấm chuột phải vào mèo."));
        body.Children.Add(grid);

        return new GroupBox
        {
            Header = SettingLabels.MenuStyle,
            Content = body
        };
    }

    private GroupBox BuildScreenSpanCard()
    {
        var stack = new StackPanel();
        var subtitle = SettingsControlFactory.BuildNote(
            "Chạy xuyên nhiều màn hình hoặc chỉ màn hình chính.");
        subtitle.FontSize = 12;
        subtitle.Margin = new Thickness(0, 0, 0, 8);
        stack.Children.Add(subtitle);

        Border segmented = BuildSegmentedScreenSpan();
        segmented.Margin = new Thickness(0);
        segmented.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(segmented);

        return new GroupBox
        {
            Header = SettingLabels.ScreenSpan,
            Content = stack
        };
    }

    private GroupBox BuildKeyboardReactionCard()
    {
        DockPanel row = SettingsControlFactory.BuildToggleRow(
            SettingLabels.KeyboardReaction,
            "Mèo nhún nhảy theo nhịp gõ và ghi nhận số lần gõ phím.",
            _model,
            nameof(SettingsViewModel.KeyboardReaction));

        return new GroupBox
        {
            Header = SettingLabels.KeyboardReaction,
            Content = row
        };
    }

    private Border BuildSegmentedScreenSpan()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        KeyboardNavigation.SetDirectionalNavigation(panel, KeyboardNavigationMode.Cycle);

        foreach (SettingChoice choice in _model.ScreenSpans)
        {
            var button = new RadioButton
            {
                Content = new TextBlock { Text = choice.Label }
            };
            button.SetResourceReference(StyleProperty, FluentThemeKeys.SegmentedRadioStyle);
            AutomationProperties.SetName(button, choice.Label);
            button.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
            panel.Children.Add(button);
        }

        var container = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            Child = panel
        };
        container.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WindowBackgroundBrush);
        container.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.CardBorderBrush);
        return container;
    }

    private static RadioButton BuildIllustrationCard(
        SettingChoice choice,
        UIElement illustration,
        string title,
        string subtitle,
        Thickness margin)
    {
        var sub = SettingsControlFactory.BuildNote(subtitle);
        sub.FontSize = 11.5;
        sub.Margin = new Thickness(0, 2, 0, 0);

        var stack = new StackPanel();
        stack.Children.Add(illustration);
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        stack.Children.Add(sub);

        var button = new RadioButton
        {
            Content = stack,
            Padding = new Thickness(10, 8, 10, 8),
            Margin = margin
        };
        button.SetResourceReference(StyleProperty, FluentThemeKeys.IllustrationCardRadioStyle);
        AutomationProperties.SetName(button, choice.Label);
        button.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
        return button;
    }
}
