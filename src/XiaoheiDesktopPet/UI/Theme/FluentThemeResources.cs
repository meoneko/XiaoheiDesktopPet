using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace XiaoheiDesktopPet.UI.Theme;

public static class FluentThemeResources
{
    public static void ApplyCurrent(ResourceDictionary resources)
    {
        Apply(resources, FluentThemePalette.ResolveCurrent());
    }

    public static void Apply(ResourceDictionary resources, FluentThemePalette palette)
    {
        SetBrush(resources, FluentThemeKeys.WindowBackgroundBrush, palette.WindowBackground);
        SetBrush(resources, FluentThemeKeys.SidebarBackgroundBrush, palette.SidebarBackground);
        SetBrush(resources, FluentThemeKeys.CardBackgroundBrush, palette.CardBackground);
        SetBrush(resources, FluentThemeKeys.CardSubtleBrush, palette.CardSubtle);
        SetBrush(resources, FluentThemeKeys.CardHoverBrush, palette.CardHover);
        SetBrush(resources, FluentThemeKeys.CardBorderBrush, palette.CardBorder);
        SetBrush(resources, FluentThemeKeys.CardBorderStrongBrush, palette.CardBorderStrong);
        SetBrush(resources, FluentThemeKeys.DividerBrush, palette.Divider);
        SetBrush(resources, FluentThemeKeys.TextPrimaryBrush, palette.TextPrimary);
        SetBrush(resources, FluentThemeKeys.TextSecondaryBrush, palette.TextSecondary);
        SetBrush(resources, FluentThemeKeys.AccentBrush, palette.Accent);
        SetBrush(resources, FluentThemeKeys.AccentHoverBrush, palette.AccentHover);
        SetBrush(resources, FluentThemeKeys.AccentSoftBrush, palette.AccentSoft);
        SetBrush(resources, FluentThemeKeys.OnAccentBrush, palette.OnAccent);
        SetBrush(resources, FluentThemeKeys.InputBackgroundBrush, palette.InputBackground);
        SetBrush(resources, FluentThemeKeys.InputBorderBrush, palette.InputBorder);
        SetBrush(resources, FluentThemeKeys.ToggleOffBackgroundBrush, palette.ToggleOffBackground);
        SetBrush(resources, FluentThemeKeys.ToggleOffBorderBrush, palette.ToggleOffBorder);
        SetBrush(resources, FluentThemeKeys.ToggleOffThumbBrush, palette.ToggleOffThumb);
        SetBrush(resources, FluentThemeKeys.SuccessBrush, palette.Success);
        SetBrush(resources, FluentThemeKeys.SuccessBackgroundBrush, palette.SuccessBackground);
        SetBrush(resources, FluentThemeKeys.WarningBackgroundBrush, palette.WarningBackground);
        SetBrush(resources, FluentThemeKeys.WarningBorderBrush, palette.WarningBorder);
        SetBrush(resources, FluentThemeKeys.WarningTextBrush, palette.WarningText);
        SetBrush(resources, FluentThemeKeys.DangerBrush, palette.Danger);
        SetBrush(resources, FluentThemeKeys.DangerBackgroundBrush, palette.DangerBackground);
        SetBrush(resources, FluentThemeKeys.FocusRingBrush, palette.FocusRing);

        resources[FluentThemeKeys.IsReducedMotion] = palette.ReducedMotion;

        if (!resources.Contains(typeof(GroupBox)))
        {
            Style focusVisual = FluentControlTemplates.CreateFocusVisualStyle();
            resources[FluentThemeKeys.FocusVisualStyle] = focusVisual;
            resources[typeof(GroupBox)] = FluentControlTemplates.CreateGroupBoxStyle();
            resources[typeof(CheckBox)] = FluentControlTemplates.CreateToggleSwitchStyle(focusVisual);
            resources[typeof(Expander)] = FluentControlTemplates.CreateExpanderStyle(focusVisual);
            resources[typeof(Button)] = FluentControlTemplates.CreateButtonStyle(
                focusVisual,
                FluentThemeKeys.CardSubtleBrush,
                FluentThemeKeys.CardHoverBrush,
                FluentThemeKeys.TextPrimaryBrush,
                FluentThemeKeys.CardBorderStrongBrush);
            resources[FluentThemeKeys.PrimaryButtonStyle] = FluentControlTemplates.CreateButtonStyle(
                focusVisual,
                FluentThemeKeys.AccentBrush,
                FluentThemeKeys.AccentHoverBrush,
                FluentThemeKeys.OnAccentBrush,
                FluentThemeKeys.AccentBrush);
            resources[FluentThemeKeys.DangerButtonStyle] = FluentControlTemplates.CreateButtonStyle(
                focusVisual,
                FluentThemeKeys.DangerBrush,
                FluentThemeKeys.DangerBrush,
                FluentThemeKeys.OnAccentBrush,
                FluentThemeKeys.DangerBrush);
            resources[FluentThemeKeys.SidebarNavItemStyle] = FluentControlTemplates.CreateSidebarNavItemStyle(focusVisual);
            resources[FluentThemeKeys.SelectableCardRadioStyle] =
                FluentControlTemplates.CreateSelectableCardRadioStyle(focusVisual);
            resources[FluentThemeKeys.MuteToggleButtonStyle] = FluentControlTemplates.CreateMuteToggleButtonStyle(focusVisual);
            resources[FluentThemeKeys.SkinCardRadioStyle] = FluentChoiceTemplates.CreateChoiceCardRadioStyle(focusVisual, true);
            resources[FluentThemeKeys.IllustrationCardRadioStyle] = FluentChoiceTemplates.CreateChoiceCardRadioStyle(
                focusVisual,
                false);
            resources[FluentThemeKeys.SegmentedRadioStyle] = FluentChoiceTemplates.CreateSegmentedRadioStyle(focusVisual);
            resources[typeof(TextBox)] = FluentControlTemplates.CreateTextBoxStyle(focusVisual);
            resources[typeof(ListBox)] = FluentControlTemplates.CreateListBoxStyle(focusVisual);
            resources[typeof(RadioButton)] = FluentControlTemplates.CreateRadioButtonStyle(focusVisual);
            resources[typeof(ScrollBar)] = FluentControlTemplates.CreateScrollBarStyle();
        }
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
