using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace XiaoheiDesktopPet.UI;

public sealed class CompanionSectionView : StackPanel
{
    private const double PortBoxWidth = 80;

    private readonly CompanionViewModel _model;
    private readonly TextBlock _error = SettingsWindow.BuildNote(string.Empty);
    private readonly TextBlock _status;

    public CompanionSectionView(CompanionViewModel model)
    {
        _model = model;
        _status = BuildBound(nameof(CompanionViewModel.StatusText));
        _error.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Assertive);
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);

        Children.Add(SettingsWindow.BuildCheckBox(
            SettingLabels.CompanionSwitch, model, nameof(CompanionViewModel.IsEnabled)));
        Children.Add(BuildPortRow());
        Children.Add(_error);
        Children.Add(_status);
        Children.Add(BuildBound(nameof(CompanionViewModel.SessionCountText)));
        Children.Add(SettingsWindow.BuildNote(SettingLabels.CompanionNote));
        Children.Add(SettingsWindow.BuildCheckBox(
            SettingLabels.CompanionFinishedChime, model, nameof(CompanionViewModel.PlaysFinishedChime)));
        Children.Add(SettingsWindow.BuildNote(SettingLabels.CompanionChimeNote));

        _model.PropertyChanged += OnModelChanged;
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
        row.Children.Add(SettingsWindow.BuildButton(SettingLabels.CompanionApplyPort, _model.ApplyPort));
        return row;
    }

    private TextBlock BuildBound(string property)
    {
        TextBlock text = SettingsWindow.BuildNote(string.Empty);
        text.SetBinding(TextBlock.TextProperty, new Binding(property) { Source = _model, Mode = BindingMode.OneWay });
        return text;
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
            Raise(_status);
        }
    }

    private static void Raise(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element)
        .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}
