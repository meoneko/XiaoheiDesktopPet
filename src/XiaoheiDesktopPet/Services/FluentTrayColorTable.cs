using XiaoheiDesktopPet.UI.Theme;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;

namespace XiaoheiDesktopPet.Services;

internal sealed class FluentTrayColorTable : WinForms.ProfessionalColorTable
{
    private readonly Drawing.Color _surface;
    private readonly Drawing.Color _hover;
    private readonly Drawing.Color _border;
    private readonly Drawing.Color _divider;
    private readonly Drawing.Color _checkFill;

    public FluentTrayColorTable(FluentThemePalette palette)
    {
        bool isHighContrast = palette.Mode == FluentThemeMode.HighContrast;
        _surface = ToDrawingColor(palette.CardBackground);
        _hover = isHighContrast
            ? ToDrawingColor(palette.Accent)
            : BlendOver(palette.CardHover, palette.CardBackground);
        _border = isHighContrast
            ? ToDrawingColor(palette.CardBorderStrong)
            : BlendOver(palette.CardBorderStrong, palette.CardBackground);
        _divider = isHighContrast
            ? ToDrawingColor(palette.Divider)
            : BlendOver(palette.Divider, palette.CardBackground);
        _checkFill = isHighContrast
            ? ToDrawingColor(palette.Accent)
            : BlendOver(palette.AccentSoft, palette.CardBackground);
    }

    public override Drawing.Color ToolStripDropDownBackground => _surface;
    public override Drawing.Color ImageMarginGradientBegin => _surface;
    public override Drawing.Color ImageMarginGradientMiddle => _surface;
    public override Drawing.Color ImageMarginGradientEnd => _surface;
    public override Drawing.Color MenuBorder => _border;
    public override Drawing.Color MenuItemBorder => _hover;
    public override Drawing.Color MenuItemSelected => _hover;
    public override Drawing.Color MenuItemSelectedGradientBegin => _hover;
    public override Drawing.Color MenuItemSelectedGradientEnd => _hover;
    public override Drawing.Color MenuItemPressedGradientBegin => _checkFill;
    public override Drawing.Color MenuItemPressedGradientMiddle => _checkFill;
    public override Drawing.Color MenuItemPressedGradientEnd => _checkFill;
    public override Drawing.Color SeparatorDark => _divider;
    public override Drawing.Color SeparatorLight => _divider;
    public override Drawing.Color CheckBackground => _checkFill;
    public override Drawing.Color CheckSelectedBackground => _checkFill;
    public override Drawing.Color CheckPressedBackground => _checkFill;

    internal static Drawing.Color ToDrawingColor(WpfColor color)
    {
        return Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);
    }

    internal static Drawing.Color BlendOver(WpfColor foreground, WpfColor background)
    {
        if (foreground.A == byte.MaxValue)
        {
            return ToDrawingColor(foreground);
        }

        double alpha = foreground.A / 255.0;
        double inverse = 1.0 - alpha;
        byte r = (byte)Math.Round((foreground.R * alpha) + (background.R * inverse));
        byte g = (byte)Math.Round((foreground.G * alpha) + (background.G * inverse));
        byte b = (byte)Math.Round((foreground.B * alpha) + (background.B * inverse));
        return Drawing.Color.FromArgb(byte.MaxValue, r, g, b);
    }
}
