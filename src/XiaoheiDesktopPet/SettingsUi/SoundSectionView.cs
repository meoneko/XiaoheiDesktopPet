using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

public sealed class SoundSectionView : StackPanel
{
    private const double MuteButtonColumnWidth = 32;
    private const double ChannelLabelColumnWidth = 92;
    private const double VolumeTextWidth = 44;
    private const double ColumnGap = 10;
    private const int ArrowKeyStep = 5;
    private const int PageKeyStep = 10;

    public SoundSectionView(SettingsViewModel model)
    {
        Children.Add(BuildThemeCard(model.SoundThemes));

        var mixerContent = new StackPanel();
        mixerContent.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.ChannelVolumesSubtitle));
        foreach (SoundChannelSetting channel in model.Channels)
        {
            mixerContent.Children.Add(BuildChannelRow(channel));
        }

        AddAlertTest(mixerContent, model);
        Children.Add(new GroupBox
        {
            Header = SettingLabels.ChannelVolumes,
            Content = mixerContent
        });
    }

    private static GroupBox BuildThemeCard(IReadOnlyList<SettingChoice> themes)
    {
        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(SettingLabels.SoundThemeSubtitle));

        var grid = new UniformGrid { Columns = themes.Count };
        KeyboardNavigation.SetDirectionalNavigation(grid, KeyboardNavigationMode.Cycle);
        for (int i = 0; i < themes.Count; i++)
        {
            SettingChoice choice = themes[i];
            var button = new RadioButton
            {
                Margin = new Thickness(0, 0, i < themes.Count - 1 ? SettingsWindow.Gap : 0, 0),
                Content = BuildThemeCardContent(choice.Label)
            };
            button.SetResourceReference(StyleProperty, FluentThemeKeys.SelectableCardRadioStyle);
            AutomationProperties.SetName(button, choice.Label);
            button.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
            grid.Children.Add(button);
        }

        body.Children.Add(grid);
        return new GroupBox
        {
            Header = SettingLabels.SoundTheme,
            Content = body
        };
    }

    private static StackPanel BuildThemeCardContent(string label)
    {
        int parenIndex = label.IndexOf(" (", StringComparison.Ordinal);
        string title = parenIndex > 0 ? label[..parenIndex] : label;
        string? subtitle = parenIndex > 0 && label.EndsWith(')')
            ? label[(parenIndex + 2)..^1]
            : null;

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });

        if (subtitle != null)
        {
            var sub = new TextBlock
            {
                Text = subtitle,
                FontSize = 11.5,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            sub.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextSecondaryBrush);
            panel.Children.Add(sub);
        }

        return panel;
    }

    private static Grid BuildChannelRow(SoundChannelSetting channel)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(MuteButtonColumnWidth) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ChannelLabelColumnWidth) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(VolumeTextWidth) });

        var mute = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = channel.MuteLabel
        };
        mute.SetResourceReference(StyleProperty, FluentThemeKeys.MuteToggleButtonStyle);
        AutomationProperties.SetName(mute, channel.MuteLabel);
        mute.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SoundChannelSetting.Muted)) { Source = channel, Mode = BindingMode.TwoWay });
        Grid.SetColumn(mute, 0);

        var label = new TextBlock
        {
            Text = channel.DisplayName,
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(ColumnGap, 0, 0, 0)
        };
        Grid.SetColumn(label, 1);

        var slider = new Slider
        {
            Maximum = SoundLevel.MaxVolume,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = ArrowKeyStep,
            LargeChange = PageKeyStep,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(ColumnGap, 0, 0, 0)
        };
        AutomationProperties.SetName(slider, channel.VolumeLabel);
        slider.SetBinding(
            RangeBase.ValueProperty,
            new Binding(nameof(SoundChannelSetting.Volume)) { Source = channel, Mode = BindingMode.TwoWay });
        Grid.SetColumn(slider, 2);

        var value = new TextBlock
        {
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        Typography.SetNumeralAlignment(value, FontNumeralAlignment.Tabular);
        value.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(SoundChannelSetting.VolumeText)) { Source = channel, Mode = BindingMode.OneWay });
        Grid.SetColumn(value, 3);

        row.Children.Add(mute);
        row.Children.Add(label);
        row.Children.Add(slider);
        row.Children.Add(value);
        return row;
    }

    private static void AddAlertTest(Panel container, SettingsViewModel model)
    {
        Button test = BuildTestAlertButton(model);
        DockPanel.SetDock(test, Dock.Right);

        var title = new TextBlock
        {
            Text = SettingLabels.AlertTestTitle,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        };

        var reason = new TextBlock
        {
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 12, 0)
        };
        AutomationProperties.SetLiveSetting(reason, AutomationLiveSetting.Polite);
        reason.SetBinding(
            TextBlock.TextProperty,
            new Binding(nameof(SettingsViewModel.AlertTestBlocker))
            {
                Source = model,
                Mode = BindingMode.OneWay,
                TargetNullValue = SettingLabels.AlertTestDescription
            });
        UpdateReasonAppearance(model, reason);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(title);
        info.Children.Add(reason);

        var row = new DockPanel();
        row.Children.Add(test);
        row.Children.Add(info);

        var footer = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 6, 0, 0),
            Padding = new Thickness(0, 12, 0, 0),
            Child = row
        };
        footer.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.DividerBrush);

        container.Children.Add(footer);
        AnnounceReason(model, reason);
    }

    private static Button BuildTestAlertButton(SettingsViewModel model)
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconPlay,
            FluentThemeKeys.TextPrimaryBrush,
            12,
            new Thickness(0, 0, 6, 0));

        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(icon);
        content.Children.Add(new TextBlock
        {
            Text = SettingLabels.TestAlert,
            VerticalAlignment = VerticalAlignment.Center
        });

        var button = new Button
        {
            Content = content,
            MinWidth = 96,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(button, SettingLabels.TestAlertName);
        button.Click += (_, _) => model.TestAlert();
        button.SetBinding(
            UIElement.IsEnabledProperty,
            new Binding(nameof(SettingsViewModel.CanTestAlert)) { Source = model, Mode = BindingMode.OneWay });
        return button;
    }

    // A live region is only read out when the change is raised, and a disabled button cannot be focused to ask.
    private static void AnnounceReason(SettingsViewModel model, TextBlock reason)
    {
        string? announced = model.AlertTestBlocker;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.IsAlertTestBlocked))
            {
                UpdateReasonAppearance(model, reason);
            }

            if ((e.PropertyName == nameof(SettingsViewModel.AlertTestBlocker)) && (model.AlertTestBlocker != announced))
            {
                announced = model.AlertTestBlocker;
                UpdateReasonAppearance(model, reason);
                UIElementAutomationPeer.CreatePeerForElement(reason)
                    .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
        };
    }

    private static void UpdateReasonAppearance(SettingsViewModel model, TextBlock reason)
    {
        string brushKey = model.IsAlertTestBlocked
            ? FluentThemeKeys.DangerBrush
            : FluentThemeKeys.TextSecondaryBrush;
        reason.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
    }
}
