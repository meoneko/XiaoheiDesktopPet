using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class CompanionSectionView : StackPanel
{
    private const double PortBoxWidth = 88;
    private const string PortExpanderTitle = "Cấu hình cổng & bảo mật";

    private readonly CompanionViewModel _model;
    private readonly TextBlock _error = SettingsControlFactory.BuildNote(string.Empty);
    private readonly TextBlock _status;
    private readonly Border _statusPill;

    public CompanionSectionView(CompanionViewModel model)
    {
        _model = model;
        _status = BuildStatusText();
        _statusPill = BuildStatusPill(_status);
        _error.Visibility = Visibility.Collapsed;
        _error.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.DangerBrush);
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Assertive);
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);

        Children.Add(SettingsControlFactory.BuildToggleRow(
            SettingLabels.CompanionSwitch,
            null,
            model,
            nameof(CompanionViewModel.IsEnabled)));
        Children.Add(BuildStatusRow());
        Children.Add(BuildDivider());
        Children.Add(SettingsControlFactory.BuildToggleRow(
            SettingLabels.CompanionFinishedChime,
            "Theo âm lượng và tắt tiếng của kênh cảnh báo.",
            model,
            nameof(CompanionViewModel.PlaysFinishedChime)));
        Children.Add(BuildPortExpander());

        UpdateStatusPillColors();
        _model.PropertyChanged += OnModelChanged;
    }

    private TextBlock BuildStatusText()
    {
        var text = new TextBlock
        {
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };
        text.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(CompanionViewModel.StatusText)) { Source = _model, Mode = BindingMode.OneWay });
        return text;
    }

    private static Border BuildStatusPill(TextBlock status) => new()
    {
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(10, 3, 10, 3),
        Margin = new Thickness(0, 0, SettingsWindow.Gap, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = status
    };

    private WrapPanel BuildStatusRow()
    {
        TextBlock sessions = BuildBound(nameof(CompanionViewModel.SessionCountText));
        sessions.Margin = new Thickness(0);
        sessions.VerticalAlignment = VerticalAlignment.Center;

        var row = new WrapPanel
        {
            Margin = new Thickness(0, 2, 0, 4)
        };
        row.Children.Add(_statusPill);
        row.Children.Add(sessions);
        return row;
    }

    private static Border BuildDivider()
    {
        var divider = new Border
        {
            Height = 1,
            Margin = new Thickness(0, 10, 0, 10)
        };
        divider.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DividerBrush);
        return divider;
    }

    private Expander BuildPortExpander()
    {
        var body = new StackPanel();
        body.Children.Add(BuildPortRow());
        body.Children.Add(_error);
        body.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.CompanionChimeNote));
        body.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.CompanionNote));

        var expander = new Expander
        {
            Header = PortExpanderTitle,
            IsExpanded = false,
            Margin = new Thickness(0, 6, 0, 0),
            Content = body
        };
        expander.SetResourceReference(Control.BackgroundProperty, FluentThemeKeys.CardSubtleBrush);
        AutomationProperties.SetName(expander, PortExpanderTitle);
        return expander;
    }

    private StackPanel BuildPortRow()
    {
        var box = new TextBox
        {
            Width = PortBoxWidth,
            Margin = new Thickness(SettingsWindow.Gap, 0, SettingsWindow.Gap, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(box, SettingLabels.CompanionPort);
        box.SetBinding(
            TextBox.TextProperty,
            new Binding(nameof(CompanionViewModel.PortText))
            {
                Source = _model,
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
        // Enter, leaving the box or the button: never while a number is still being typed.
        box.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                _model.ApplyPort();
                e.Handled = true;
            }
        };
        box.LostKeyboardFocus += (_, _) => _model.ApplyPort();

        Button apply = SettingsControlFactory.BuildButton(SettingLabels.CompanionApplyPort, _model.ApplyPort);
        apply.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.PrimaryButtonStyle);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        };
        row.Children.Add(new TextBlock
        {
            Text = SettingLabels.CompanionPort,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(box);
        row.Children.Add(apply);
        return row;
    }

    private TextBlock BuildBound(string property)
    {
        TextBlock text = SettingsControlFactory.BuildNote(string.Empty);
        text.SetBinding(TextBlock.TextProperty, new Binding(property) { Source = _model, Mode = BindingMode.OneWay });
        return text;
    }

    private void UpdateStatusPillColors()
    {
        (string backgroundKey, string foregroundKey) = _model.ServerStatus switch
        {
            CompanionServerStatus.Running => (FluentThemeKeys.SuccessBackgroundBrush, FluentThemeKeys.SuccessBrush),
            CompanionServerStatus.Off => (FluentThemeKeys.CardSubtleBrush, FluentThemeKeys.TextSecondaryBrush),
            _ => (FluentThemeKeys.DangerBackgroundBrush, FluentThemeKeys.DangerBrush)
        };
        _statusPill.SetResourceReference(Border.BackgroundProperty, backgroundKey);
        _status.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CompanionViewModel.PortError))
        {
            _error.Text = _model.PortError ?? string.Empty;
            _error.Visibility = _model.PortError == null ? Visibility.Collapsed : Visibility.Visible;
            Raise(_error);
        }
        else if (e.PropertyName == nameof(CompanionViewModel.StatusText))
        {
            UpdateStatusPillColors();
            Raise(_status);
        }
    }

    private static void Raise(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element)
        .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}
