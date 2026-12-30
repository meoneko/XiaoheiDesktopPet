using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal sealed class SettingsInfoBarView : StackPanel, IDisposable
{
    private const double IconSize = 16;
    private const double BannerRadius = 8;

    private readonly SettingsViewModel _model;
    private readonly Border _saveWarningBanner;
    private readonly TextBlock _saveWarningText;
    private readonly Border _antiCheatBanner;

    public SettingsInfoBarView(SettingsViewModel model)
    {
        _model = model;
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);

        (_saveWarningBanner, _saveWarningText) = BuildSaveWarningBanner();
        _antiCheatBanner = BuildAntiCheatBanner();

        Children.Add(_saveWarningBanner);
        Children.Add(_antiCheatBanner);

        UpdateBanners(raiseLiveRegion: false);
        _model.PropertyChanged += OnModelChanged;
    }

    public void Dispose() => _model.PropertyChanged -= OnModelChanged;

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.AntiCheatSafeMode) or nameof(SettingsViewModel.SaveWarning))
        {
            UpdateBanners(raiseLiveRegion: true);
        }
    }

    private void UpdateBanners(bool raiseLiveRegion)
    {
        bool hasSaveWarning = _model.SaveWarning != null;
        _saveWarningText.Text = _model.SaveWarning ?? string.Empty;
        _saveWarningBanner.Visibility = hasSaveWarning ? Visibility.Visible : Visibility.Collapsed;

        bool hasAntiCheat = _model.AntiCheatSafeMode;
        _antiCheatBanner.Visibility = hasAntiCheat ? Visibility.Visible : Visibility.Collapsed;

        bool anyVisible = hasSaveWarning || hasAntiCheat;
        Visibility = anyVisible ? Visibility.Visible : Visibility.Collapsed;

        if (raiseLiveRegion && UIElementAutomationPeer.FromElement(this) is AutomationPeer peer)
        {
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private static (Border Banner, TextBlock Message) BuildSaveWarningBanner()
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning,
            FluentThemeKeys.DangerBrush,
            IconSize,
            new Thickness(0, 1, SettingsWindow.Gap, 0));
        icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        DockPanel.SetDock(icon, Dock.Left);

        var message = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Assertive);

        var layout = new DockPanel();
        layout.Children.Add(icon);
        layout.Children.Add(message);

        var banner = new Border
        {
            Name = "SaveWarningInfoBar",
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(BannerRadius),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap),
            Visibility = Visibility.Collapsed,
            Child = layout
        };
        banner.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.DangerBackgroundBrush);
        banner.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.DangerBrush);
        return (banner, message);
    }

    private Border BuildAntiCheatBanner()
    {
        UIElement icon = VectorIconElement.Create(
            VectorIcons.IconWarning,
            FluentThemeKeys.WarningTextBrush,
            IconSize,
            new Thickness(0, 1, SettingsWindow.Gap, 0));
        icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        DockPanel.SetDock(icon, Dock.Left);

        var disableButton = SettingsControlFactory.BuildButton(
            SettingLabels.QuickDisableSafeMode,
            () => _model.AntiCheatSafeMode = false);
        disableButton.Margin = new Thickness(SettingsWindow.Gap, 0, 0, 0);
        disableButton.Padding = new Thickness(10, 4, 10, 4);
        disableButton.MinWidth = 0;
        disableButton.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(disableButton, Dock.Right);

        var message = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);
        message.Inlines.Add(new Run(SettingLabels.SafeModeBannerTitle) { FontWeight = FontWeights.SemiBold });
        message.Inlines.Add(new Run(SettingLabels.SafeModeBannerBody));

        var layout = new DockPanel();
        layout.Children.Add(icon);
        layout.Children.Add(disableButton);
        layout.Children.Add(message);

        var banner = new Border
        {
            Name = "AntiCheatInfoBar",
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(BannerRadius),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, SettingsWindow.Gap),
            Visibility = Visibility.Collapsed,
            Child = layout
        };
        banner.SetResourceReference(Border.BackgroundProperty, FluentThemeKeys.WarningBackgroundBrush);
        banner.SetResourceReference(Border.BorderBrushProperty, FluentThemeKeys.WarningBorderBrush);
        return banner;
    }
}
