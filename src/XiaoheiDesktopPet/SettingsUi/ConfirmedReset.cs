using System.Windows.Automation;
using System.Windows.Controls;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

// A button whose action cannot be undone, so it asks first, in place.
internal sealed class ConfirmedReset : StackPanel
{
    private readonly Button _reset;
    private readonly Button _keep;
    private readonly Border _confirmation;

    public ConfirmedReset(string name, string question, string confirmName, string confirmationName, Action reset)
    {
        _reset = BuildButton(name, () => ShowConfirmation(true));
        _keep = BuildButton("Không", () => ShowConfirmation(false));
        _keep.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.PrimaryButtonStyle);
        Button confirm = BuildButton(
            confirmName,
            () =>
            {
                reset();
                ShowConfirmation(false);
            });
        confirm.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.DangerButtonStyle);
        AutomationProperties.SetHelpText(_keep, question);

        var answers = new StackPanel { Orientation = Orientation.Horizontal };
        answers.Children.Add(_keep);
        answers.Children.Add(confirm);

        var text = new TextBlock
        {
            Text = question,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        var confirmBody = new StackPanel();
        confirmBody.Children.Add(text);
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
        AutomationProperties.SetName(_confirmation, confirmationName);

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

    private static Button BuildButton(string text, Action onClick)
    {
        Button button = SettingsControlFactory.BuildButton(text, onClick);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 0, SettingsWindow.Gap, 0);
        return button;
    }
}
