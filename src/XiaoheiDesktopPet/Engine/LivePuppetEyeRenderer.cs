namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Renders 60fps cursor-tracking pupils, anime catchlights, blinking eyelids, and happy blush
/// using pre-frozen brushes and pens from <see cref="FrozenRenderPaletteCache"/> (zero per-frame brush/pen allocations).
/// </summary>
internal static class LivePuppetEyeRenderer
{
    public static void DrawEyes(
        DrawingContext dc,
        FrozenRenderPaletteCache palette,
        double lx,
        double ly,
        double rx,
        double ry,
        double eyeRx,
        double eyeRy,
        double lookX,
        double lookY,
        double blinkDuration,
        bool isHappy,
        bool isSurprised,
        bool isMini)
    {
        Pen lashPen = isMini ? palette.MiniLashPen : palette.MainLashPen;
        double blinkAmt = blinkDuration > 0.0
            ? Math.Sin(Math.Clamp(blinkDuration / 0.13, 0.0, 1.0) * Math.PI)
            : 0.0;

        DrawSingleEye(dc, palette, lashPen, lx, ly, eyeRx, eyeRy, lookX, lookY, blinkAmt, isHappy, isSurprised, isMini);
        DrawSingleEye(dc, palette, lashPen, rx, ry, eyeRx, eyeRy, lookX, lookY, blinkAmt, isHappy, isSurprised, isMini);

        if (isHappy)
        {
            dc.DrawEllipse(
                palette.RigBlushBrush,
                null,
                new Point(lx - (eyeRx * 0.55), ly + (eyeRy * 1.15)),
                eyeRx * 0.65,
                eyeRy * 0.35);
            dc.DrawEllipse(
                palette.RigBlushBrush,
                null,
                new Point(rx + (eyeRx * 0.55), ry + (eyeRy * 1.15)),
                eyeRx * 0.65,
                eyeRy * 0.35);
        }
    }

    private static void DrawSingleEye(
        DrawingContext dc,
        FrozenRenderPaletteCache palette,
        Pen lashPen,
        double cx,
        double cy,
        double eyeRx,
        double eyeRy,
        double lookX,
        double lookY,
        double blinkAmt,
        bool isHappy,
        bool isSurprised,
        bool isMini)
    {
        var clipOval = new EllipseGeometry(new Point(cx, cy), eyeRx, eyeRy);
        dc.PushClip(clipOval);

        if (isHappy)
        {
            dc.DrawEllipse(palette.EyelidBrush, null, new Point(cx, cy), eyeRx + 1.0, eyeRy + 1.0);
            var arc = new StreamGeometry();
            using (StreamGeometryContext ctx = arc.Open())
            {
                ctx.BeginFigure(new Point(cx - (eyeRx * 0.62), cy + (eyeRy * 0.15)), false, false);
                ctx.QuadraticBezierTo(
                    new Point(cx, cy - (eyeRy * 0.45)),
                    new Point(cx + (eyeRx * 0.62), cy + (eyeRy * 0.15)),
                    true,
                    false);
            }

            arc.Freeze();
            dc.DrawGeometry(null, lashPen, arc);
        }
        else
        {
            double maxDx = eyeRx * (isMini ? 0.34 : 0.24);
            double maxDy = eyeRy * (isMini ? 0.30 : 0.20);
            double px = cx + Math.Clamp(lookX * (isMini ? 0.85 : 0.65), -maxDx, maxDx);
            double py = cy + Math.Clamp(lookY * (isMini ? 0.85 : 0.65), -maxDy, maxDy);

            double pupilScale = isSurprised ? 0.86 : 1.0;
            double pRx = eyeRx * (isMini ? 0.56 : 0.80) * pupilScale;
            double pRy = eyeRy * (isMini ? 0.60 : 0.84) * pupilScale;

            dc.DrawEllipse(palette.IrisBrush, null, new Point(px, py), pRx, pRy);
            dc.DrawEllipse(palette.RigPupilBrush, null, new Point(px, py), pRx * 0.74, pRy * 0.74);

            dc.DrawEllipse(
                palette.IrisReflectionBrush,
                null,
                new Point(px, py + (pRy * 0.44)),
                pRx * 0.54,
                pRy * 0.24);

            dc.DrawEllipse(
                Brushes.White,
                null,
                new Point(px - (pRx * 0.30), py - (pRy * 0.32)),
                pRx * 0.32,
                pRx * 0.32);

            if (!isMini)
            {
                dc.DrawEllipse(
                    palette.SecondaryCatchlightBrush,
                    null,
                    new Point(px + (pRx * 0.28), py + (pRy * 0.28)),
                    pRx * 0.15,
                    pRx * 0.15);
            }

            if (blinkAmt > 0.03)
            {
                double lidBottom = (cy - eyeRy - 1.0) + (((eyeRy * 2.0) + 2.0) * blinkAmt);
                dc.DrawRectangle(
                    palette.EyelidBrush,
                    null,
                    new Rect(cx - eyeRx - 2.0, cy - eyeRy - 2.0, (eyeRx * 2.0) + 4.0, lidBottom - (cy - eyeRy - 2.0)));
                dc.DrawLine(lashPen, new Point(cx - eyeRx, lidBottom), new Point(cx + eyeRx, lidBottom));
            }
        }

        dc.Pop();
    }
}
