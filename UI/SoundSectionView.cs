using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.UI;

public sealed class SoundSectionView : StackPanel
{
    private const double VolumeTextWidth = 40;
    private const int ArrowKeyStep = 5;
    private const int PageKeyStep = 10;

    public SoundSectionView(SettingsViewModel model)
    {
        Children.Add(BuildHeading(SettingLabels.SoundTheme));
        Children.Add(SettingsWindow.BuildChoices(model.SoundThemes));
        foreach (SoundChannelSetting channel in model.Channels)
        {
            AddChannel(channel);
        }

        AddAlertTest(model);
    }

    private void AddChannel(SoundChannelSetting channel)
    {
        Children.Add(BuildHeading(channel.VolumeLabel));
        Children.Add(BuildVolume(channel));
        Children.Add(SettingsWindow.BuildCheckBox(channel.MuteLabel, channel, nameof(SoundChannelSetting.Muted)));
    }

    private static DockPanel BuildVolume(SoundChannelSetting channel)
    {
        var value = new TextBlock { MinWidth = VolumeTextWidth, TextAlignment = TextAlignment.Right };
        value.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(SoundChannelSetting.VolumeText)) { Source = channel, Mode = BindingMode.OneWay });
        DockPanel.SetDock(value, Dock.Right);

        var slider = new Slider
        {
            Maximum = SoundLevel.MaxVolume,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = ArrowKeyStep,
            LargeChange = PageKeyStep
        };
        AutomationProperties.SetName(slider, channel.VolumeLabel);
        slider.SetBinding(
            RangeBase.ValueProperty,
            new Binding(nameof(SoundChannelSetting.Volume)) { Source = channel, Mode = BindingMode.TwoWay });

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, SettingsWindow.Gap) };
        row.Children.Add(value);
        row.Children.Add(slider);
        return row;
    }

    private void AddAlertTest(SettingsViewModel model)
    {
        Button test = SettingsWindow.BuildButton(SettingLabels.TestAlert, model.TestAlert);
        AutomationProperties.SetName(test, SettingLabels.TestAlertName);
        test.HorizontalAlignment = HorizontalAlignment.Left;
        test.Margin = new Thickness(0, 0, 0, SettingsWindow.Gap);
        test.SetBinding(
            UIElement.IsEnabledProperty,
            new Binding(nameof(SettingsViewModel.CanTestAlert)) { Source = model, Mode = BindingMode.OneWay });

        var reason = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
        };
        AutomationProperties.SetLiveSetting(reason, AutomationLiveSetting.Polite);
        reason.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(SettingsViewModel.AlertTestBlocker)) { Source = model, Mode = BindingMode.OneWay });
        reason.SetBinding(
            VisibilityProperty,
            new Binding(nameof(SettingsViewModel.IsAlertTestBlocked))
            {
                Source = model,
                Mode = BindingMode.OneWay,
                Converter = new BooleanToVisibilityConverter()
            });

        Children.Add(test);
        Children.Add(reason);
        AnnounceReason(model, reason);
    }

    // A live region is only read out when the change is raised, and a disabled button cannot be focused to ask.
    private static void AnnounceReason(SettingsViewModel model, TextBlock reason)
    {
        string? announced = model.AlertTestBlocker;
        model.PropertyChanged += (_, e) =>
        {
            if ((e.PropertyName == nameof(SettingsViewModel.AlertTestBlocker)) && (model.AlertTestBlocker != announced))
            {
                announced = model.AlertTestBlocker;
                UIElementAutomationPeer.CreatePeerForElement(reason)
                    .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
        };
    }

    private static TextBlock BuildHeading(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap / 2)
    };
}
