using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

internal sealed class DisplayInteractionPageView : StackPanel
{
    private const double PageMaxWidth = 640;
    private const double CardGap = 10;

    private readonly SettingsViewModel _model;

    public ContentControl StageModeAnchor { get; } = new()
    {
        Visibility = Visibility.Collapsed
    };

    public DisplayInteractionPageView(SettingsViewModel model)
    {
        _model = model;
        MaxWidth = PageMaxWidth;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(this, $"Trang: {SettingLabels.CategoryDisplayAndInteraction}");
        AutomationProperties.SetName(StageModeAnchor, "Khu vực chế độ sân khấu");

        Children.Add(new TextBlock
        {
            Text = SettingLabels.CategoryDisplayAndInteraction,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 14)
        });
        Children.Add(StageModeAnchor);
        Children.Add(BuildTaskbarCard());
        Children.Add(BuildMenuStyleCard());
        Children.Add(BuildScreenAndKeyboardCard());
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
        body.Children.Add(SettingsWindow.BuildNote("Chọn độ cao mèo đứng so với thanh tác vụ Windows."));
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
        body.Children.Add(SettingsWindow.BuildNote("Hiển thị khi bấm chuột phải vào mèo."));
        body.Children.Add(grid);

        return new GroupBox
        {
            Header = SettingLabels.MenuStyle,
            Content = body
        };
    }

    private GroupBox BuildScreenAndKeyboardCard()
    {
        var segmented = BuildSegmentedScreenSpan();
        DockPanel.SetDock(segmented, Dock.Right);

        var screenInfo = BuildRowInfo(
            SettingLabels.ScreenSpan,
            "Cho phép mèo chạy xuyên qua nhiều màn hình hoặc chỉ ở màn hình chính.");
        var screenRow = new DockPanel();
        screenRow.Children.Add(segmented);
        screenRow.Children.Add(screenInfo);

        var divider = new Border
        {
            Height = 1,
            Margin = new Thickness(0, 12, 0, 12)
        };
        divider.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DividerBrush);

        var keyboardToggle = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(keyboardToggle, SettingLabels.KeyboardReaction);
        keyboardToggle.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SettingsViewModel.KeyboardReaction)) { Source = _model, Mode = BindingMode.TwoWay });
        DockPanel.SetDock(keyboardToggle, Dock.Right);

        var keyboardInfo = BuildRowInfo(
            SettingLabels.KeyboardReaction,
            "Mèo nhún nhảy theo nhịp gõ và ghi nhận số lần gõ phím.");
        var keyboardRow = new DockPanel();
        keyboardRow.Children.Add(keyboardToggle);
        keyboardRow.Children.Add(keyboardInfo);

        var body = new StackPanel();
        body.Children.Add(screenRow);
        body.Children.Add(divider);
        body.Children.Add(keyboardRow);

        return new GroupBox
        {
            Header = SettingLabels.ScreenSpan,
            Content = body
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
        var sub = SettingsWindow.BuildNote(subtitle);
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
            Margin = margin
        };
        button.SetResourceReference(StyleProperty, FluentThemeKeys.IllustrationCardRadioStyle);
        AutomationProperties.SetName(button, choice.Label);
        button.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
        return button;
    }

    private static StackPanel BuildRowInfo(string title, string subtitle)
    {
        var sub = SettingsWindow.BuildNote(subtitle);
        sub.FontSize = 12;
        sub.Margin = new Thickness(0, 2, 0, 0);

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        stack.Children.Add(sub);
        return stack;
    }
}
