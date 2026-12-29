using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

internal sealed class SettingsSidebar : Border
{
    private const double IconSize = 16;
    private const double SidebarPadding = 10;
    private const double IconGap = 10;
    private const string NavGroupName = "SettingsSidebarNav";

    private readonly Dictionary<SettingsCategory, RadioButton> _items = new();

    public event Action<SettingsCategory>? CategorySelected;

    public SettingsCategory SelectedCategory { get; private set; } = SettingsCategory.Appearance;

    public SettingsSidebar()
    {
        SetResourceReference(BackgroundProperty, FluentThemeKeys.SidebarBackgroundBrush);
        SetResourceReference(BorderBrushProperty, FluentThemeKeys.DividerBrush);
        BorderThickness = new Thickness(0, 0, 1, 0);
        Padding = new Thickness(SidebarPadding, 12, SidebarPadding, 12);

        var navList = new StackPanel();
        KeyboardNavigation.SetDirectionalNavigation(navList, KeyboardNavigationMode.Cycle);

        AddCategory(navList, SettingsCategory.Appearance, SettingLabels.CategoryAppearance, VectorIcons.IconPalette);
        AddCategory(
            navList,
            SettingsCategory.DisplayAndInteraction,
            SettingLabels.CategoryDisplayAndInteraction,
            VectorIcons.IconMonitor);
        AddCategory(navList, SettingsCategory.Sound, SettingLabels.CategorySound, VectorIcons.IconSpeaker);
        AddCategory(navList, SettingsCategory.PrivacyAndSafety, SettingLabels.CategoryPrivacyAndSafety, VectorIcons.IconEye);
        AddCategory(navList, SettingsCategory.AiCompanion, SettingLabels.CategoryAiCompanion, VectorIcons.IconSpark);
        AddCategory(navList, SettingsCategory.DataAndSystem, SettingLabels.CategoryDataAndSystem, VectorIcons.IconSettings);

        _items[SettingsCategory.Appearance].IsChecked = true;
        Child = navList;
    }

    public void Select(SettingsCategory category)
    {
        if (_items.TryGetValue(category, out RadioButton? button))
        {
            button.IsChecked = true;
        }
    }

    private void AddCategory(Panel navList, SettingsCategory category, string label, string iconPath)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(VectorIconElement.Create(
            iconPath,
            FluentThemeKeys.TextSecondaryBrush,
            IconSize,
            new Thickness(0, 0, IconGap, 0)));
        row.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center
        });

        var button = new RadioButton
        {
            GroupName = NavGroupName,
            Content = row
        };
        button.SetResourceReference(StyleProperty, FluentThemeKeys.SidebarNavItemStyle);
        AutomationProperties.SetName(button, label);
        button.Checked += (_, _) =>
        {
            SelectedCategory = category;
            CategorySelected?.Invoke(category);
        };

        _items[category] = button;
        navList.Children.Add(button);
    }
}
