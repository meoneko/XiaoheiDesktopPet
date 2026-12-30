using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Characters;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal sealed class AppearancePageView : StackPanel
{
    private const int SkinGridColumns = 3;
    private const double CardSpacing = 8;
    private const double CountTextWidth = 44;

    private readonly SettingsViewModel _model;
    // Arrow keys move by position, so the skins need aligned columns.
    private readonly UniformGrid _skinChoices = new() { Columns = SkinGridColumns };

    public AppearancePageView(SettingsViewModel model)
    {
        _model = model;
        MaxWidth = SettingsWindow.PageMaxWidth;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(this, $"Trang: {SettingLabels.CategoryAppearance}");

        Children.Add(new TextBlock
        {
            Text = SettingLabels.CategoryAppearance,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        });

        RefillSkins();
        Children.Add(BuildSkinCard());
        Children.Add(BuildMiniCountCard());
    }

    public void RefillSkins()
    {
        RadioButton? focused = _skinChoices.Children.OfType<RadioButton>().FirstOrDefault(b => b.IsKeyboardFocused);
        KeyboardNavigation.SetDirectionalNavigation(_skinChoices, KeyboardNavigationMode.Cycle);
        _skinChoices.Children.Clear();

        foreach (SettingChoice choice in _model.Skins)
        {
            _skinChoices.Children.Add(BuildSkinButton(choice));
        }

        if (focused == null)
        {
            return;
        }

        string name = AutomationProperties.GetName(focused);
        RadioButton[] buttons = _skinChoices.Children.OfType<RadioButton>().ToArray();
        RadioButton? next = buttons.FirstOrDefault(b => AutomationProperties.GetName(b) == name)
            ?? buttons.FirstOrDefault(b => b.IsChecked == true);
        next?.Focus();
    }

    private GroupBox BuildSkinCard()
    {
        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(
            "Chọn bộ lông có sẵn hoặc Character Pack tự tạo. Áp dụng ngay lên mèo."));
        body.Children.Add(_skinChoices);

        return new GroupBox
        {
            Header = SettingLabels.Skin,
            Content = body
        };
    }

    private RadioButton BuildSkinButton(SettingChoice choice)
    {
        PetSkin? skin = _model.FindSkinByName(choice.Label);
        BitmapSource? thumbnail = skin != null ? _model.ResolveSkinThumbnail(skin.Id) : null;
        UIElement preview = SkinPreviewRenderer.CreatePreview(skin, thumbnail);

        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center
        };
        stack.Children.Add(preview);
        stack.Children.Add(new TextBlock
        {
            Text = choice.Label,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(0, 8, 0, 0)
        });

        var button = new RadioButton
        {
            Content = stack,
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, CardSpacing, CardSpacing)
        };
        button.SetResourceReference(StyleProperty, FluentThemeKeys.SkinCardRadioStyle);
        AutomationProperties.SetName(button, choice.Label);
        button.SetBinding(
            ToggleButton.IsCheckedProperty,
            new Binding(nameof(SettingChoice.IsChosen)) { Source = choice, Mode = BindingMode.TwoWay });
        return button;
    }

    private GroupBox BuildMiniCountCard()
    {
        var subtitle = SettingsControlFactory.BuildNote("Số bé nhỏ chạy theo và xếp tháp cùng mèo chính.");
        subtitle.Margin = new Thickness(0);

        var readout = new TextBlock
        {
            MinWidth = CountTextWidth,
            TextAlignment = TextAlignment.Right,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        Typography.SetNumeralAlignment(readout, FontNumeralAlignment.Tabular);
        readout.SetBinding(TextBlock.TextProperty, new Binding(nameof(SettingsViewModel.MiniCountText)) { Source = _model });
        DockPanel.SetDock(readout, Dock.Right);

        var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        headerRow.Children.Add(readout);
        headerRow.Children.Add(subtitle);

        var slider = new Slider
        {
            Minimum = PetSettings.MinMiniCount,
            Maximum = PetSettings.MaxMiniCount,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            LargeChange = 1,
            TickPlacement = TickPlacement.BottomRight
        };
        AutomationProperties.SetName(slider, SettingLabels.MiniCount);
        slider.SetBinding(
            RangeBase.ValueProperty,
            new Binding(nameof(SettingsViewModel.MiniCount)) { Source = _model, Mode = BindingMode.TwoWay });

        var body = new StackPanel();
        body.Children.Add(headerRow);
        body.Children.Add(slider);

        return new GroupBox
        {
            Header = SettingLabels.MiniCount,
            Content = body
        };
    }
}
