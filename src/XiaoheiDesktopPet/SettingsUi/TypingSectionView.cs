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

    public TypingSectionView(TypingViewModel model)
    {
        if (model.SaveWarning is string warning)
        {
            Children.Add(SettingsControlFactory.BuildWarning(warning));
        }

        Children.Add(BuildStatGrid(model));
        Children.Add(SettingsControlFactory.BuildNote(StoredNote));
        Children.Add(SettingsControlFactory.BuildNote(ReactionOffNote));

        Children.Add(new ConfirmedReset(
            "Đặt lại số đếm", ResetQuestion, "Đặt lại về 0", "Xác nhận đặt lại", model.Reset));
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
}
