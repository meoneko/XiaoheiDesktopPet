using XiaoheiDesktopPet.World;

namespace XiaoheiDesktopPet.Theme;

public static class PawIcon
{
    public const string PathData = "M7,9 A1.6,1.6 0 1 1 6.99,9 M12,6.5 A1.6,1.6 0 1 1 11.99,6.5 M17,9 A1.6,1.6 0 1 1 16.99,9 " +
        "M7.5,16.5 C7.5,13.5 9.5,11.5 12,11.5 C14.5,11.5 16.5,13.5 16.5,16.5 C16.5,18 15.3,19 13.8,19 " +
        "C13,19 12.5,18.6 12,18.6 C11.5,18.6 11,19 10.2,19 C8.7,19 7.5,18 7.5,16.5 Z";

    private const double BadgeWidth = 28;
    private const double BadgeHeight = 24;

    private static readonly Color IconColor = Color.FromRgb(62, 54, 72);
    private static readonly Color BadgeColor = Color.FromArgb(225, 255, 245, 248);

    public static Geometry Shape { get; } = CreateFrozenShape();

    public static void DrawBadge(DrawingContext dc, double centerX, double centerY, FrozenRenderPaletteCache palette)
    {
        var badge = new Rect(centerX - (BadgeWidth * 0.5), centerY - (BadgeHeight * 0.5), BadgeWidth, BadgeHeight);
        dc.DrawRoundedRectangle(
            palette.GetFrozenBrush(BadgeColor), palette.PillBorderPen, badge, BadgeHeight * 0.5, BadgeHeight * 0.5);

        Rect glyph = Shape.Bounds;
        dc.PushTransform(new TranslateTransform(
            centerX - (glyph.Left + (glyph.Width * 0.5)), centerY - (glyph.Top + (glyph.Height * 0.5))));
        dc.DrawGeometry(palette.GetFrozenBrush(IconColor), null, Shape);
        dc.Pop();
    }

    private static Geometry CreateFrozenShape()
    {
        Geometry shape = Geometry.Parse(PathData);
        shape.Freeze();
        return shape;
    }
}
