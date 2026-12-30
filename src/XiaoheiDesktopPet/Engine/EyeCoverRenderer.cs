using XiaoheiDesktopPet.Contracts;

namespace XiaoheiDesktopPet.Engine;

internal static class EyeCoverRenderer
{
    private const double PawWidth = 1.45;
    private const double LeastPawWidth = 1.08;
    private const double HalfOfEyeDistance = 0.52;
    private const double PawHeight = 1.15;
    private const double PawDrop = 0.12;
    private const double ArmOut = 0.32;
    private const double ArmDrop = 1.2;
    private const double ArmWidth = 0.62;
    private const double ArmHeight = 0.95;
    private const double ToeSpread = 0.56;
    private const double ToeRise = 0.72;
    private const double MiddleToeExtraRise = 0.14;
    private const double ToeSize = 0.34;

    public static void Draw(
        DrawingContext dc,
        FrozenRenderPaletteCache palette,
        Point leftEye,
        Point rightEye,
        double eyeRx,
        double eyeRy,
        bool isMini)
    {
        Pen pen = isMini ? palette.MiniPawPen : palette.PawPen;
        double halfDistance = Math.Abs(rightEye.X - leftEye.X) * HalfOfEyeDistance;
        double pawRx = Math.Max(eyeRx * LeastPawWidth, Math.Min(eyeRx * PawWidth, halfDistance));
        double pawRy = eyeRy * PawHeight;

        DrawPaw(dc, palette.PawBrush, pen, leftEye, pawRx, pawRy, -1.0);
        DrawPaw(dc, palette.PawBrush, pen, rightEye, pawRx, pawRy, 1.0);
    }

    // A pack without puppet layers has its rig eyes measured on the sitting sprite, anchored at its bottom center.
    public static void DrawOnSprite(
        DrawingContext dc,
        FrozenRenderPaletteCache palette,
        CharacterRigConfig rig,
        Rect area,
        bool flipX,
        bool isMini)
    {
        double mirroredWidth = flipX ? -area.Width : area.Width;
        (double leftX, double leftY, double rightX, double rightY, double rx, double ry) = isMini
            ? (rig.MiniLeftEyeX, rig.MiniLeftEyeY, rig.MiniRightEyeX, rig.MiniRightEyeY, rig.MiniEyeRx, rig.MiniEyeRy)
            : (rig.MainLeftEyeX, rig.MainLeftEyeY, rig.MainRightEyeX, rig.MainRightEyeY, rig.MainEyeRx, rig.MainEyeRy);
        Draw(
            dc,
            palette,
            new Point(mirroredWidth * (leftX - 0.5), area.Top + (area.Height * leftY)),
            new Point(mirroredWidth * (rightX - 0.5), area.Top + (area.Height * rightY)),
            area.Width * rx,
            area.Height * ry,
            isMini);
    }

    private static void DrawPaw(DrawingContext dc, Brush fur, Pen pen, Point eye, double rx, double ry, double side)
    {
        var arm = new Point(eye.X + (side * rx * ArmOut), eye.Y + (ry * ArmDrop));
        dc.DrawEllipse(fur, pen, arm, rx * ArmWidth, ry * ArmHeight);

        var paw = new Point(eye.X, eye.Y + (ry * PawDrop));
        dc.DrawEllipse(fur, pen, paw, rx, ry);

        double toeRadius = rx * ToeSize;
        for (int toe = -1; toe <= 1; toe++)
        {
            double rise = toe == 0 ? ToeRise + MiddleToeExtraRise : ToeRise;
            var center = new Point(paw.X + (toe * rx * ToeSpread), paw.Y - (ry * rise));
            dc.DrawEllipse(fur, pen, center, toeRadius, toeRadius);
        }
    }
}
