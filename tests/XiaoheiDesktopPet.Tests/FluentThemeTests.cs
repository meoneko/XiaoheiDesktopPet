using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using XiaoheiDesktopPet.UI.Theme;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class FluentThemeTests
{
    [Fact]
    public void Light_theme_uses_light_surfaces_and_accessible_accent()
    {
        FluentThemePalette palette = FluentThemePalette.Resolve(
            appsUseLightTheme: true,
            highContrast: false,
            windowsAccent: Color.FromRgb(0x00, 0x67, 0xC0),
            reducedMotion: false);

        Assert.Equal(FluentThemeMode.Light, palette.Mode);
        Assert.Equal(Color.FromRgb(0xF3, 0xF3, 0xF3), palette.WindowBackground);
        Assert.Equal(Color.FromRgb(0x1B, 0x1B, 0x1B), palette.TextPrimary);
        Assert.True(FluentThemePalette.ContrastRatio(palette.Accent, palette.CardBackground) >= 4.5);
        Assert.True(FluentThemePalette.ContrastRatio(palette.OnAccent, palette.Accent) >= 4.5);
        Assert.False(palette.ReducedMotion);
    }

    [Fact]
    public void Dark_theme_uses_dark_surfaces_and_accessible_accent()
    {
        FluentThemePalette palette = FluentThemePalette.Resolve(
            appsUseLightTheme: false,
            highContrast: false,
            windowsAccent: Color.FromRgb(0x60, 0xCD, 0xFF),
            reducedMotion: false);

        Assert.Equal(FluentThemeMode.Dark, palette.Mode);
        Assert.Equal(Color.FromRgb(0x20, 0x20, 0x20), palette.WindowBackground);
        Assert.Equal(Color.FromRgb(0xF5, 0xF5, 0xF5), palette.TextPrimary);
        Assert.True(FluentThemePalette.ContrastRatio(palette.Accent, palette.CardBackground) >= 4.5);
        Assert.True(FluentThemePalette.ContrastRatio(palette.OnAccent, palette.Accent) >= 4.5);
    }

    [Fact]
    public void High_contrast_uses_system_colors_and_overrides_light_or_dark()
    {
        FluentThemePalette palette = FluentThemePalette.Resolve(
            appsUseLightTheme: true,
            highContrast: true,
            windowsAccent: Color.FromRgb(0x00, 0x67, 0xC0),
            reducedMotion: true);

        Assert.Equal(FluentThemeMode.HighContrast, palette.Mode);
        Assert.Equal(SystemColors.WindowColor, palette.WindowBackground);
        Assert.Equal(SystemColors.WindowColor, palette.CardHover);
        Assert.Equal(SystemColors.WindowColor, palette.AccentSoft);
        Assert.Equal(SystemColors.WindowTextColor, palette.TextPrimary);
        Assert.Equal(SystemColors.HighlightColor, palette.Accent);
        Assert.Equal(SystemColors.HighlightTextColor, palette.OnAccent);
        Assert.True(palette.ReducedMotion);
    }

    [Fact]
    public void Low_contrast_windows_accent_falls_back_to_wcag_aa_default()
    {
        // Very light yellow on white has poor contrast (< 4.5:1) -> must fall back in Light mode.
        FluentThemePalette light = FluentThemePalette.Resolve(
            appsUseLightTheme: true,
            highContrast: false,
            windowsAccent: Color.FromRgb(0xFF, 0xEE, 0x88),
            reducedMotion: false);

        Assert.Equal(Color.FromRgb(0x00, 0x67, 0xC0), light.Accent);
        Assert.True(FluentThemePalette.ContrastRatio(light.Accent, light.CardBackground) >= 4.5);

        // Very dark navy on dark card (#2B2B2B) has poor contrast -> must fall back in Dark mode.
        FluentThemePalette dark = FluentThemePalette.Resolve(
            appsUseLightTheme: false,
            highContrast: false,
            windowsAccent: Color.FromRgb(0x10, 0x18, 0x30),
            reducedMotion: false);

        Assert.Equal(Color.FromRgb(0x60, 0xCD, 0xFF), dark.Accent);
        Assert.True(FluentThemePalette.ContrastRatio(dark.Accent, dark.CardBackground) >= 4.5);
    }

    [Fact]
    public void Theme_resources_populate_styles_and_switch_palettes_dynamically()
    {
        StaThread.Run(() =>
        {
            var resources = new ResourceDictionary();
            FluentThemePalette light = FluentThemePalette.Resolve(true, false, null, false);
            FluentThemePalette dark = FluentThemePalette.Resolve(false, false, null, true);

            FluentThemeResources.Apply(resources, light);

            Assert.IsType<Style>(resources[typeof(GroupBox)]);
            Assert.IsType<Style>(resources[typeof(CheckBox)]);
            Assert.IsType<Style>(resources[typeof(Expander)]);
            Assert.IsType<Style>(resources[typeof(Button)]);
            Assert.IsType<Style>(resources[FluentThemeKeys.PrimaryButtonStyle]);
            Assert.IsType<Style>(resources[FluentThemeKeys.SidebarNavItemStyle]);
            Assert.Equal(light.WindowBackground, ((SolidColorBrush)resources[FluentThemeKeys.WindowBackgroundBrush]).Color);
            Assert.Equal(light.TextPrimary, ((SolidColorBrush)resources[FluentThemeKeys.TextPrimaryBrush]).Color);

            FluentThemeResources.Apply(resources, dark);

            Assert.Equal(dark.WindowBackground, ((SolidColorBrush)resources[FluentThemeKeys.WindowBackgroundBrush]).Color);
            Assert.Equal(dark.TextPrimary, ((SolidColorBrush)resources[FluentThemeKeys.TextPrimaryBrush]).Color);
            Assert.True((bool)resources[FluentThemeKeys.IsReducedMotion]);
        });
    }
}
