using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

// A small keyboard in front of the cat and two paws tapping on it. Drawn over whatever the pack shows sitting,
// so it needs no sprite of its own. Everything is in units of the cat's radius, from its bottom center.
public static class TypingPoseRenderer
{
    public const double TapSeconds = 0.2;
    public const double BurstSeconds = TapSeconds * TapsPerBurst;
    private const int TapsPerBurst = 8;
    private const double RestSeconds = 0.8;
    private const double CycleSeconds = BurstSeconds + RestSeconds;

    private const double KeyboardHalfWidth = 0.86;
    private const double KeyboardTop = -0.26;
    private const double KeyboardHeight = 0.34;
    private const double KeyboardCorner = 0.1;
    private const int KeysPerRow = 7;
    private const double KeyWidth = 0.15;
    private const double KeyHeight = 0.07;
    private const double KeyStep = 0.22;
    private const double KeyRowTop = -0.21;
    private const double KeyRowStep = 0.13;
    private const double PawAway = 0.38;
    private const double PawRx = 0.19;
    private const double PawRy = 0.15;
    private const double PawRestY = -0.3;
    private const double PawLift = 0.2;

    public static Brush KeyboardBrush { get; } = Frozen(Color.FromRgb(52, 58, 78));

    private static readonly Brush KeyBrush = Frozen(Color.FromRgb(208, 214, 232));
    private static readonly Pen KeyboardPen = FrozenPen(Color.FromRgb(150, 158, 186));

    internal static void Draw(DrawingContext dc, FrozenRenderPaletteCache palette, PetEntity cat)
    {
        if (cat.TypingPoseSeconds <= 0)
        {
            return;
        }

        double r = cat.BaseRadius;
        var keyboard = new Rect(-KeyboardHalfWidth * r, KeyboardTop * r, KeyboardHalfWidth * 2 * r, KeyboardHeight * r);
        dc.DrawRoundedRectangle(KeyboardBrush, KeyboardPen, keyboard, KeyboardCorner * r, KeyboardCorner * r);
        DrawKeys(dc, r, KeyRowTop, KeysPerRow);
        DrawKeys(dc, r, KeyRowTop + KeyRowStep, KeysPerRow - 1);
        DrawPaw(dc, palette, r, -PawAway, LiftOf(cat.TypingPoseSeconds, paw: 0));
        DrawPaw(dc, palette, r, PawAway, LiftOf(cat.TypingPoseSeconds, paw: 1));
    }

    private static void DrawKeys(DrawingContext dc, double r, double top, int count)
    {
        double left = -((count - 1) * KeyStep / 2) - (KeyWidth / 2);
        for (int key = 0; key < count; key++)
        {
            var area = new Rect((left + (key * KeyStep)) * r, top * r, KeyWidth * r, KeyHeight * r);
            dc.DrawRectangle(KeyBrush, null, area);
        }
    }

    private static void DrawPaw(DrawingContext dc, FrozenRenderPaletteCache palette, double r, double x, double lift)
        => dc.DrawEllipse(
            palette.PawBrush, palette.PawPen, new Point(x * r, (PawRestY - lift) * r), PawRx * r, PawRy * r);

    // Bursts of taps, one paw after the other, with a rest between: it stays calm for hours.
    private static double LiftOf(double seconds, int paw)
    {
        double inCycle = seconds % CycleSeconds;
        int tap = (int)(inCycle / TapSeconds);
        if ((inCycle >= BurstSeconds) || ((tap % 2) != paw))
        {
            return 0;
        }

        return PawLift * Math.Sin((inCycle % TapSeconds) / TapSeconds * Math.PI);
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Color color)
    {
        var pen = new Pen(Frozen(color), 1);
        pen.Freeze();
        return pen;
    }
}
