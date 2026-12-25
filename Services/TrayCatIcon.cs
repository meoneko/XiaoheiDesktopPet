using System.Drawing;
using System.Drawing.Drawing2D;

namespace XiaoheiDesktopPet.Services;

public static class TrayCatIcon
{
    private const int Size = 32;
    private const float SleepingCatScale = 0.72f;

    private static readonly System.Drawing.Color Amber = System.Drawing.Color.FromArgb(255, 176, 0);

    public static Bitmap Draw(bool isSafeMode)
    {
        var bitmap = new Bitmap(Size, Size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(System.Drawing.Color.Transparent);

        using var dark = new SolidBrush(System.Drawing.Color.FromArgb(26, 24, 30));
        using var white = new SolidBrush(System.Drawing.Color.White);

        if (isSafeMode)
        {
            using var amber = new SolidBrush(Amber);
            graphics.FillEllipse(amber, 0, 0, Size - 1, Size - 1);
            graphics.TranslateTransform(Size / 2f, Size / 2f);
            graphics.ScaleTransform(SleepingCatScale, SleepingCatScale);
            graphics.TranslateTransform(-Size / 2f, -Size / 2f);
        }

        graphics.FillPolygon(dark, new[] { new PointF(4, 14), new PointF(7, 3), new PointF(14, 10) });
        graphics.FillPolygon(dark, new[] { new PointF(28, 14), new PointF(25, 3), new PointF(18, 10) });
        graphics.FillEllipse(dark, 3, 7, 26, 22);
        if (isSafeMode)
        {
            // Closed eyes: it is not watching.
            graphics.FillRectangle(white, 7, 17, 8, 3);
            graphics.FillRectangle(white, 17, 17, 8, 3);
        }
        else
        {
            graphics.FillEllipse(white, 7, 13, 8, 10);
            graphics.FillEllipse(white, 17, 13, 8, 10);
            graphics.FillEllipse(dark, 9, 15, 5, 7);
            graphics.FillEllipse(dark, 19, 15, 5, 7);
        }

        return bitmap;
    }
}
