using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace XiaoheiDesktopPet.UI;

public sealed class TypingSectionView : StackPanel
{
    private const string StoredNote =
        "Chỉ lưu số lần gõ theo từng ngày và tổng cộng. Không lưu phím đã gõ, thời điểm gõ hay tên ứng dụng.";
    private const string ReactionOffNote =
        $"Khi tắt \"{SettingLabels.KeyboardReaction}\", ứng dụng không theo dõi bàn phím nên không đếm.";
    private const string ResetQuestion = "Số hôm nay và tổng cộng đều về 0 và không lấy lại được. Đặt lại?";

    private readonly Button _reset;
    private readonly Button _keep;
    private readonly StackPanel _confirmation;

    public TypingSectionView(TypingViewModel model)
    {
        if (model.SaveWarning is string warning)
        {
            Children.Add(SettingsWindow.BuildWarning(warning));
        }

        Children.Add(BuildCount(model, nameof(TypingViewModel.TodayText)));
        Children.Add(BuildCount(model, nameof(TypingViewModel.TotalText)));
        Children.Add(BuildText(StoredNote));
        Children.Add(BuildText(ReactionOffNote));

        _reset = BuildButton("Đặt lại số đếm", () => ShowConfirmation(true));
        _keep = BuildButton("Không", () => ShowConfirmation(false));
        Button confirm = BuildButton(
            "Đặt lại về 0",
            () =>
            {
                model.Reset();
                ShowConfirmation(false);
            });
        AutomationProperties.SetHelpText(_keep, ResetQuestion);

        var answers = new StackPanel { Orientation = Orientation.Horizontal };
        answers.Children.Add(_keep);
        answers.Children.Add(confirm);

        _confirmation = new StackPanel { Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(_confirmation, "Xác nhận đặt lại");
        _confirmation.Children.Add(BuildText(ResetQuestion));
        _confirmation.Children.Add(answers);

        Children.Add(_reset);
        Children.Add(_confirmation);
    }

    // The safe answer gets the focus, so Enter keeps the counts.
    private void ShowConfirmation(bool isAsking)
    {
        _reset.Visibility = isAsking ? Visibility.Collapsed : Visibility.Visible;
        _confirmation.Visibility = isAsking ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout();
        (isAsking ? _keep : _reset).Focus();
    }

    private static TextBlock BuildCount(TypingViewModel model, string property)
    {
        var count = BuildText(string.Empty);
        count.SetBinding(TextBlock.TextProperty, new Binding(property) { Source = model, Mode = BindingMode.OneWay });
        return count;
    }

    private static TextBlock BuildText(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
    };

    private static Button BuildButton(string text, Action onClick)
    {
        Button button = SettingsWindow.BuildButton(text, onClick);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 0, SettingsWindow.Gap, SettingsWindow.Gap);
        return button;
    }
}
