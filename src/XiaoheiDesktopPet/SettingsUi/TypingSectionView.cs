using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class TypingSectionView : StackPanel
{
    private const string StoredNote =
        "Chỉ lưu số lần gõ theo từng ngày và tổng cộng. Không lưu phím đã gõ, thời điểm gõ hay tên ứng dụng.";
    private const string ReactionOffNote =
        $"Khi tắt \"{SettingLabels.KeyboardReaction}\", ứng dụng không theo dõi bàn phím nên không đếm.";
    private const string ResetQuestion = "Số hôm nay và tổng cộng đều về 0 và không lấy lại được. Đặt lại?";

    private readonly Button _reset;
    private readonly Button _keep;
    private readonly Border _confirmation;

    public TypingSectionView(TypingViewModel model)
    {
        if (model.SaveWarning is string warning)
        {
            Children.Add(SettingsControlFactory.BuildWarning(warning));
        }

        Children.Add(BuildStatGrid(model));
        Children.Add(SettingsControlFactory.BuildNote(StoredNote));
        Children.Add(SettingsControlFactory.BuildNote(ReactionOffNote));

        _reset = BuildButton("Đặt lại số đếm", () => ShowConfirmation(true));
        _keep = BuildButton("Không", () => ShowConfirmation(false));
        _keep.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.PrimaryButtonStyle);
        Button confirm = BuildButton(
            "Đặt lại về 0",
            () =>
            {
                model.Reset();
                ShowConfirmation(false);
            });
        confirm.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.DangerButtonStyle);
        AutomationProperties.SetHelpText(_keep, ResetQuestion);

        var answers = new StackPanel { Orientation = Orientation.Horizontal };
        answers.Children.Add(_keep);
        answers.Children.Add(confirm);

        var question = new TextBlock
        {
            Text = ResetQuestion,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        };
        question.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var confirmBody = new StackPanel();
        confirmBody.Children.Add(question);
        confirmBody.Children.Add(answers);

        _confirmation = new Border
        {
            Visibility = Visibility.Collapsed,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 4, 0, 0),
            Child = confirmBody
        };
        _confirmation.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DangerBackgroundBrush);
        _confirmation.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.DangerBrush);
        AutomationProperties.SetName(_confirmation, "Xác nhận đặt lại");

        Children.Add(_reset);
        Children.Add(_confirmation);
    }

    private static Grid BuildStatGrid(TypingViewModel model)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Border todayTile = BuildStatTile("Hôm nay", model, nameof(TypingViewModel.TodayText));
        Grid.SetColumn(todayTile, 0);
        grid.Children.Add(todayTile);

        Border totalTile = BuildStatTile("Tổng cộng", model, nameof(TypingViewModel.TotalText));
        Grid.SetColumn(totalTile, 2);
        grid.Children.Add(totalTile);

        return grid;
    }

    private static Border BuildStatTile(string name, TypingViewModel model, string property)
    {
        var value = new TextBlock
        {
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        value.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);
        value.SetBinding(TextBlock.TextProperty, new Binding(property) { Source = model, Mode = BindingMode.OneWay });

        var tile = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 10),
            Child = value
        };
        tile.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.CardSubtleBrush);
        tile.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.CardBorderBrush);
        AutomationProperties.SetName(tile, name);
        return tile;
    }

    // The safe answer gets the focus, so Enter keeps the counts.
    private void ShowConfirmation(bool isAsking)
    {
        _reset.Visibility = isAsking ? Visibility.Collapsed : Visibility.Visible;
        _confirmation.Visibility = isAsking ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout();
        (isAsking ? _keep : _reset).Focus();
    }

    private static Button BuildButton(string text, Action onClick)
    {
        Button button = SettingsControlFactory.BuildButton(text, onClick);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 0, SettingsWindow.Gap, 0);
        return button;
    }
}
