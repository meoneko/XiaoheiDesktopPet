using Microsoft.Win32;

namespace XiaoheiDesktopPet.UI.Theme;

public sealed record FluentThemePalette
{
    private const double MinimumWcagAaContrast = 4.5;
    private const double AccentSoftLightOpacity = 0.10;
    private const double AccentSoftDarkOpacity = 0.14;
    private const byte AccentHoverLightDelta = 24;
    private const byte AccentHoverDarkDelta = 26;

    private static readonly Color DefaultLightAccent = Color.FromRgb(0x00, 0x67, 0xC0);
    private static readonly Color DefaultDarkAccent = Color.FromRgb(0x60, 0xCD, 0xFF);
    private static readonly Color LightWindowBg = Color.FromRgb(0xF3, 0xF3, 0xF3);
    private static readonly Color DarkWindowBg = Color.FromRgb(0x20, 0x20, 0x20);
    private static readonly Color LightCardBg = Color.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly Color DarkCardBg = Color.FromRgb(0x2B, 0x2B, 0x2B);

    public required FluentThemeMode Mode { get; init; }
    public required bool ReducedMotion { get; init; }
    public required Color WindowBackground { get; init; }
    public required Color SidebarBackground { get; init; }
    public required Color CardBackground { get; init; }
    public required Color CardSubtle { get; init; }
    public required Color CardHover { get; init; }
    public required Color CardBorder { get; init; }
    public required Color CardBorderStrong { get; init; }
    public required Color Divider { get; init; }
    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color Accent { get; init; }
    public required Color AccentHover { get; init; }
    public required Color AccentSoft { get; init; }
    public required Color OnAccent { get; init; }
    public required Color InputBackground { get; init; }
    public required Color InputBorder { get; init; }
    public required Color ToggleOffBackground { get; init; }
    public required Color ToggleOffBorder { get; init; }
    public required Color ToggleOffThumb { get; init; }
    public required Color Success { get; init; }
    public required Color SuccessBackground { get; init; }
    public required Color WarningBackground { get; init; }
    public required Color WarningBorder { get; init; }
    public required Color WarningText { get; init; }
    public required Color Danger { get; init; }
    public required Color DangerBackground { get; init; }
    public required Color FocusRing { get; init; }

    public static FluentThemePalette ResolveCurrent()
    {
        bool highContrast = SystemParameters.HighContrast;
        bool appsUseLight = ReadAppsUseLightTheme();
        Color? windowsAccent = ReadWindowsAccentColor();
        bool reducedMotion = !SystemParameters.ClientAreaAnimation;
        return Resolve(appsUseLight, highContrast, windowsAccent, reducedMotion);
    }

    public static FluentThemePalette Resolve(
        bool appsUseLightTheme,
        bool highContrast,
        Color? windowsAccent,
        bool reducedMotion)
    {
        if (highContrast)
        {
            return CreateHighContrast(reducedMotion);
        }

        return appsUseLightTheme
            ? CreateLight(windowsAccent, reducedMotion)
            : CreateDark(windowsAccent, reducedMotion);
    }

    public static double ContrastRatio(Color foreground, Color background)
    {
        double l1 = RelativeLuminance(foreground);
        double l2 = RelativeLuminance(background);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static FluentThemePalette CreateLight(Color? windowsAccent, bool reducedMotion)
    {
        Color accent = PickAccessibleAccent(windowsAccent, LightCardBg, DefaultLightAccent);
        Color onAccent = PickOnAccent(accent);
        return new FluentThemePalette
        {
            Mode = FluentThemeMode.Light,
            ReducedMotion = reducedMotion,
            WindowBackground = LightWindowBg,
            SidebarBackground = Color.FromRgb(0xEC, 0xEC, 0xEC),
            CardBackground = LightCardBg,
            CardSubtle = Color.FromRgb(0xF9, 0xF9, 0xF9),
            CardHover = Color.FromRgb(0xF5, 0xF5, 0xF5),
            CardBorder = Color.FromArgb(0x14, 0x00, 0x00, 0x00),
            CardBorderStrong = Color.FromArgb(0x29, 0x00, 0x00, 0x00),
            Divider = Color.FromArgb(0x12, 0x00, 0x00, 0x00),
            TextPrimary = Color.FromRgb(0x1B, 0x1B, 0x1B),
            TextSecondary = Color.FromRgb(0x5C, 0x5C, 0x5C),
            Accent = accent,
            AccentHover = Darken(accent, AccentHoverLightDelta),
            AccentSoft = WithOpacity(accent, AccentSoftLightOpacity),
            OnAccent = onAccent,
            InputBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
            InputBorder = Color.FromArgb(0x2E, 0x00, 0x00, 0x00),
            ToggleOffBackground = Color.FromRgb(0xFF, 0xFF, 0xFF),
            ToggleOffBorder = Color.FromRgb(0x6B, 0x6B, 0x6B),
            ToggleOffThumb = Color.FromRgb(0x5C, 0x5C, 0x5C),
            Success = Color.FromRgb(0x0F, 0x7B, 0x0F),
            SuccessBackground = Color.FromRgb(0xDF, 0xF6, 0xDD),
            WarningBackground = Color.FromRgb(0xFF, 0xF4, 0xCE),
            WarningBorder = Color.FromRgb(0xD9, 0x77, 0x06),
            WarningText = Color.FromRgb(0x6B, 0x3E, 0x00),
            Danger = Color.FromRgb(0xC4, 0x2B, 0x1C),
            DangerBackground = Color.FromRgb(0xFD, 0xE7, 0xE9),
            FocusRing = Color.FromRgb(0x1B, 0x1B, 0x1B)
        };
    }

    private static FluentThemePalette CreateDark(Color? windowsAccent, bool reducedMotion)
    {
        Color accent = PickAccessibleAccent(windowsAccent, DarkCardBg, DefaultDarkAccent);
        Color onAccent = PickOnAccent(accent);
        return new FluentThemePalette
        {
            Mode = FluentThemeMode.Dark,
            ReducedMotion = reducedMotion,
            WindowBackground = DarkWindowBg,
            SidebarBackground = Color.FromRgb(0x1C, 0x1C, 0x1C),
            CardBackground = DarkCardBg,
            CardSubtle = Color.FromRgb(0x25, 0x25, 0x25),
            CardHover = Color.FromRgb(0x32, 0x32, 0x32),
            CardBorder = Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF),
            CardBorderStrong = Color.FromArgb(0x29, 0xFF, 0xFF, 0xFF),
            Divider = Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF),
            TextPrimary = Color.FromRgb(0xF5, 0xF5, 0xF5),
            TextSecondary = Color.FromRgb(0xB5, 0xB5, 0xB5),
            Accent = accent,
            AccentHover = Lighten(accent, AccentHoverDarkDelta),
            AccentSoft = WithOpacity(accent, AccentSoftDarkOpacity),
            OnAccent = onAccent,
            InputBackground = Color.FromRgb(0x1F, 0x1F, 0x1F),
            InputBorder = Color.FromArgb(0x29, 0xFF, 0xFF, 0xFF),
            ToggleOffBackground = Colors.Transparent,
            ToggleOffBorder = Color.FromRgb(0x9E, 0x9E, 0x9E),
            ToggleOffThumb = Color.FromRgb(0xCF, 0xCF, 0xCF),
            Success = Color.FromRgb(0x6C, 0xCB, 0x5F),
            SuccessBackground = Color.FromArgb(0x24, 0x6C, 0xCB, 0x5F),
            WarningBackground = Color.FromRgb(0x3A, 0x2F, 0x15),
            WarningBorder = Color.FromRgb(0xF5, 0x9E, 0x0B),
            WarningText = Color.FromRgb(0xFC, 0xE1, 0x00),
            Danger = Color.FromRgb(0xFF, 0x99, 0xA4),
            DangerBackground = Color.FromArgb(0x26, 0xFF, 0x99, 0xA4),
            FocusRing = Color.FromRgb(0xFF, 0xFF, 0xFF)
        };
    }

    private static FluentThemePalette CreateHighContrast(bool reducedMotion)
    {
        Color window = SystemColors.WindowColor;
        Color windowText = SystemColors.WindowTextColor;
        Color highlight = SystemColors.HighlightColor;
        Color highlightText = SystemColors.HighlightTextColor;
        Color grayText = SystemColors.GrayTextColor;
        Color hotTrack = SystemColors.HotTrackColor;

        return new FluentThemePalette
        {
            Mode = FluentThemeMode.HighContrast,
            ReducedMotion = reducedMotion,
            WindowBackground = window,
            SidebarBackground = window,
            CardBackground = window,
            CardSubtle = window,
            CardHover = highlight,
            CardBorder = windowText,
            CardBorderStrong = windowText,
            Divider = windowText,
            TextPrimary = windowText,
            TextSecondary = grayText,
            Accent = highlight,
            AccentHover = hotTrack,
            AccentSoft = highlight,
            OnAccent = highlightText,
            InputBackground = window,
            InputBorder = windowText,
            ToggleOffBackground = window,
            ToggleOffBorder = windowText,
            ToggleOffThumb = windowText,
            Success = windowText,
            SuccessBackground = window,
            WarningBackground = window,
            WarningBorder = windowText,
            WarningText = windowText,
            Danger = windowText,
            DangerBackground = window,
            FocusRing = hotTrack
        };
    }

    private static Color PickAccessibleAccent(Color? candidate, Color surface, Color fallback)
    {
        if (candidate is not Color accent)
        {
            return fallback;
        }

        Color opaque = Color.FromRgb(accent.R, accent.G, accent.B);
        if (ContrastRatio(opaque, surface) < MinimumWcagAaContrast)
        {
            return fallback;
        }

        return opaque;
    }

    private static Color PickOnAccent(Color accent)
    {
        Color white = Colors.White;
        Color dark = Color.FromRgb(0x0B, 0x0B, 0x0B);
        return ContrastRatio(white, accent) >= ContrastRatio(dark, accent) ? white : dark;
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linearize(byte channel)
        {
            double srgb = channel / 255.0;
            return srgb <= 0.03928 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        double r = Linearize(color.R);
        double g = Linearize(color.G);
        double b = Linearize(color.B);
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    private static Color WithOpacity(Color color, double opacity)
    {
        byte alpha = (byte)Math.Clamp(Math.Round(opacity * 255), 0, 255);
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    private static Color Darken(Color color, byte delta)
    {
        return Color.FromRgb(
            (byte)Math.Max(0, color.R - delta),
            (byte)Math.Max(0, color.G - delta),
            (byte)Math.Max(0, color.B - delta));
    }

    private static Color Lighten(Color color, byte delta)
    {
        return Color.FromRgb(
            (byte)Math.Min(255, color.R + delta),
            (byte)Math.Min(255, color.G + delta),
            (byte)Math.Min(255, color.B + delta));
    }

    private static bool ReadAppsUseLightTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int intValue ? intValue != 0 : true;
        }
        catch
        {
            return true;
        }
    }

    private static Color? ReadWindowsAccentColor()
    {
        try
        {
            return SystemParameters.WindowGlassColor;
        }
        catch
        {
            return null;
        }
    }
}
