using XiaoheiDesktopPet.Characters;

namespace XiaoheiDesktopPet.World;

internal sealed class VectorCatRenderer
{
    private readonly FrozenRenderPaletteCache _palette;

    public VectorCatRenderer(FrozenRenderPaletteCache palette)
    {
        _palette = palette;
    }

    public void DrawMainCat(DrawingContext dc, PetEntity pet, PetSkin skin, bool coverEyes)
    {
        double r = pet.BaseRadius; // 38
        double dir = pet.Facing >= 0 ? 1.0 : -1.0;

        // --- Tail (wagging softly behind the body) ---
        double tailWag = Math.Sin(pet.TailPhase) * 9.0;
        var tailGeo = new StreamGeometry();
        using (var ctx = tailGeo.Open())
        {
            ctx.BeginFigure(new Point(-dir * r * 0.42, -r * 0.30), false, false);
            ctx.QuadraticBezierTo(
                new Point(-dir * (r * 1.15), -r * 0.52 + tailWag * 0.4),
                new Point(-dir * (r * 0.96), -r * 1.05 + tailWag),
                true, true);
        }
        tailGeo.Freeze();
        dc.DrawGeometry(null, _palette.TailOutlinePen, tailGeo);
        dc.DrawGeometry(null, _palette.TailPen, tailGeo);

        // --- Compact cute sitting / walking body ---
        double walkBob = pet.State == PetState.Walking ? Math.Abs(Math.Sin(pet.WalkPhase)) * 3.5 : 0;
        double legSwing = pet.State == PetState.Walking ? Math.Sin(pet.WalkPhase) * 4.5 : 0;

        // Torso
        dc.DrawRoundedRectangle(_palette.BodyBrush, _palette.OutlinePen, new Rect(-r * 0.48, -r * 0.88 - walkBob, r * 0.96, r * 0.78), r * 0.38, r * 0.38);

        // Cute front paws (similar to the little sitting cat paws in the photo!)
        dc.DrawRoundedRectangle(_palette.BodyBrush, _palette.OutlinePen, new Rect(-r * 0.34 + legSwing * 0.5, -r * 0.32 - walkBob, r * 0.28, r * 0.32), 6, 6);
        dc.DrawRoundedRectangle(_palette.BodyBrush, _palette.OutlinePen, new Rect(r * 0.06 - legSwing * 0.5, -r * 0.32 - walkBob, r * 0.28, r * 0.32), 6, 6);

        // Subtle paw highlight lines
        dc.DrawLine(_palette.PawHighlightPen, new Point(-r * 0.22 + legSwing * 0.5, -r * 0.24 - walkBob), new Point(-r * 0.22 + legSwing * 0.5, -r * 0.08 - walkBob));
        dc.DrawLine(_palette.PawHighlightPen, new Point(r * 0.18 - legSwing * 0.5, -r * 0.24 - walkBob), new Point(r * 0.18 - legSwing * 0.5, -r * 0.08 - walkBob));

        // --- Head Center ---
        double headCy = -r * 1.38 - walkBob * 0.6;
        double headRx = r * 1.04;
        double headRy = r * 0.86;

        // --- Pointed Cat Ears (left & right, slightly angled outward like Luo Xiaohei!) ---
        DrawCatEar(dc, new Point(-headRx * 0.58, headCy - headRy * 0.50), new Point(-headRx * 1.06, headCy - headRy * 1.04), new Point(-headRx * 0.12, headCy - headRy * 0.86), true);
        DrawCatEar(dc, new Point(headRx * 0.58, headCy - headRy * 0.50), new Point(headRx * 1.06, headCy - headRy * 1.04), new Point(headRx * 0.12, headCy - headRy * 0.86), false);

        // --- Big Iconic Round Head ---
        dc.DrawEllipse(_palette.BodyBrush, _palette.OutlinePen, new Point(0, headCy), headRx, headRy);

        // Optional Calico patches
        if (skin.HasCalicoPatches)
        {
            dc.PushClip(new EllipseGeometry(new Point(0, headCy), headRx - 1, headRy - 1));
            dc.DrawEllipse(_palette.PatchABrush, null, new Point(-headRx * 0.55, headCy - headRy * 0.45), headRx * 0.52, headRy * 0.46);
            dc.DrawEllipse(_palette.PatchBBrush, null, new Point(headRx * 0.62, headCy - headRy * 0.35), headRx * 0.46, headRy * 0.42);
            dc.Pop();
        }

        // Optional Tabby forehead stripes
        if (skin.HasTabbyStripes)
        {
            dc.DrawLine(_palette.MainStripePen, new Point(0, headCy - headRy * 0.88), new Point(0, headCy - headRy * 0.54));
            dc.DrawLine(_palette.MainStripePen, new Point(-10, headCy - headRy * 0.82), new Point(-7, headCy - headRy * 0.54));
            dc.DrawLine(_palette.MainStripePen, new Point(10, headCy - headRy * 0.82), new Point(7, headCy - headRy * 0.54));
        }

        // Glossy top-left sheen on head
        dc.DrawEllipse(_palette.BodyHighlightBrush, null, new Point(-headRx * 0.30, headCy - headRy * 0.48), headRx * 0.32, headRy * 0.16);

        // --- Huge Expressive Eyes ---
        double eyeSpacing = headRx * 0.43;
        double eyeY = headCy + headRy * 0.06;
        double eyeRx = headRx * 0.34;
        double eyeRy = headRy * 0.46;

        bool eyesClosed = pet.State == PetState.Sleeping || pet.BlinkDuration > 0;
        bool eyesHappy = pet.HappyTimer > 0 && !eyesClosed;

        if (eyesClosed)
        {
            DrawClosedEyeArc(dc, -eyeSpacing, eyeY + 2, eyeRx * 0.72, false);
            DrawClosedEyeArc(dc, eyeSpacing, eyeY + 2, eyeRx * 0.72, false);
        }
        else if (eyesHappy)
        {
            DrawClosedEyeArc(dc, -eyeSpacing, eyeY + 4, eyeRx * 0.78, true);
            DrawClosedEyeArc(dc, eyeSpacing, eyeY + 4, eyeRx * 0.78, true);
        }
        else
        {
            double pupilScale = pet.SurprisedTimer > 0 ? 0.52 : 0.70;
            DrawBigExpressiveEye(dc, -eyeSpacing, eyeY, eyeRx, eyeRy, pet.LookOffsetX, pet.LookOffsetY, pupilScale);
            DrawBigExpressiveEye(dc, eyeSpacing, eyeY, eyeRx, eyeRy, pet.LookOffsetX, pet.LookOffsetY, pupilScale);
        }

        // Cute soft cheek blush when happy or typing
        if (pet.HappyTimer > 0 || pet.TypingBounceTimer > 0)
        {
            dc.DrawEllipse(_palette.BlushBrush, null, new Point(-headRx * 0.62, eyeY + eyeRy * 0.65), 6.5, 3.8);
            dc.DrawEllipse(_palette.BlushBrush, null, new Point(headRx * 0.62, eyeY + eyeRy * 0.65), 6.5, 3.8);
        }

        // Tiny cute cat mouth ("w") when happy or surprised
        if (pet.HappyTimer > 0)
        {
            var mouthPen = _palette.ClosedEyePen;
            var mouthGeo = new StreamGeometry();
            using (var ctx = mouthGeo.Open())
            {
                ctx.BeginFigure(new Point(-5, eyeY + eyeRy * 0.78), false, false);
                ctx.QuadraticBezierTo(new Point(-2.5, eyeY + eyeRy * 0.98), new Point(0, eyeY + eyeRy * 0.78), true, true);
                ctx.QuadraticBezierTo(new Point(2.5, eyeY + eyeRy * 0.98), new Point(5, eyeY + eyeRy * 0.78), true, true);
            }
            mouthGeo.Freeze();
            dc.DrawGeometry(null, mouthPen, mouthGeo);
        }

        if (coverEyes)
        {
            var left = new Point(-eyeSpacing, eyeY);
            EyeCoverRenderer.Draw(dc, _palette, left, new Point(eyeSpacing, eyeY), eyeRx, eyeRy, isMini: false);
        }
    }

    private void DrawCatEar(DrawingContext dc, Point baseOuter, Point tip, Point baseInner, bool isLeft)
    {
        var outerGeo = new StreamGeometry();
        using (var ctx = outerGeo.Open())
        {
            ctx.BeginFigure(baseOuter, true, true);
            ctx.QuadraticBezierTo(
                new Point(tip.X, tip.Y),
                baseInner,
                true, true);
        }
        outerGeo.Freeze();
        dc.DrawGeometry(_palette.BodyBrush, _palette.OutlinePen, outerGeo);

        // Inner ear triangle (light cream / pink, just like Xiaohei's iconic ears!)
        Point midBase = new((baseOuter.X + baseInner.X) * 0.5, (baseOuter.Y + baseInner.Y) * 0.5);
        Point innerOuter = Lerp(baseOuter, midBase, 0.25);
        Point innerInner = Lerp(baseInner, midBase, 0.25);
        Point innerTip = Lerp(tip, midBase, 0.30);

        var innerGeo = new StreamGeometry();
        using (var ctx = innerGeo.Open())
        {
            ctx.BeginFigure(innerOuter, true, true);
            ctx.QuadraticBezierTo(innerTip, innerInner, true, true);
        }
        innerGeo.Freeze();
        dc.DrawGeometry(_palette.InnerEarBrush, null, innerGeo);
    }

    public void DrawMiniBlob(DrawingContext dc, PetEntity blob, PetSkin skin, bool coverEyes)
    {
        double r = blob.BaseRadius; // 18.5
        double cy = -r * 0.86;
        double rx = r * 1.12;
        double ry = r * 0.86;

        // Tiny cat-ear nubs at the top corners (iconic Hei Xiu ears!)
        DrawMiniEarNub(dc, -rx * 0.56, cy - ry * 0.74, -rx * 0.78, cy - ry * 1.26, -rx * 0.20, cy - ry * 0.90);
        DrawMiniEarNub(dc, rx * 0.56, cy - ry * 0.74, rx * 0.78, cy - ry * 1.26, rx * 0.20, cy - ry * 0.90);

        // Squishy round mochi-bun body
        dc.DrawEllipse(_palette.MiniBrush, _palette.MiniOutlinePen, new Point(0, cy), rx, ry);

        if (skin.HasCalicoPatches && blob.VariantSeed % 2 == 0)
        {
            dc.PushClip(new EllipseGeometry(new Point(0, cy), rx - 1, ry - 1));
            dc.DrawEllipse(blob.VariantSeed % 4 == 0 ? _palette.PatchABrush : _palette.PatchBBrush, null, new Point(rx * 0.45, cy - ry * 0.3), rx * 0.55, ry * 0.55);
            dc.Pop();
        }
        else if (skin.HasTabbyStripes)
        {
            dc.DrawLine(_palette.MiniStripePen, new Point(-4, cy - ry * 0.82), new Point(-3, cy - ry * 0.52));
            dc.DrawLine(_palette.MiniStripePen, new Point(4, cy - ry * 0.82), new Point(3, cy - ry * 0.52));
        }

        // Top gloss highlight
        dc.DrawEllipse(_palette.MiniHighlightBrush, null, new Point(-rx * 0.26, cy - ry * 0.46), rx * 0.28, ry * 0.14);

        // Big expressive white-rimmed eyes!
        // When stacked in the middle of the tower, make eyes slightly subtler except the top-most peeking hero
        double eyeSpacing = rx * 0.38;
        double eyeY = cy + ry * 0.02;
        double eyeRx = rx * 0.30;
        double eyeRy = ry * 0.42;

        bool closed = blob.State == PetState.Sleeping || blob.BlinkDuration > 0;
        bool happy = blob.HappyTimer > 0 && !closed;

        if (closed)
        {
            DrawClosedEyeArc(dc, -eyeSpacing, eyeY + 1, eyeRx * 0.75, false);
            DrawClosedEyeArc(dc, eyeSpacing, eyeY + 1, eyeRx * 0.75, false);
        }
        else if (happy)
        {
            DrawClosedEyeArc(dc, -eyeSpacing, eyeY + 2, eyeRx * 0.80, true);
            DrawClosedEyeArc(dc, eyeSpacing, eyeY + 2, eyeRx * 0.80, true);
        }
        else
        {
            double pupilScale = blob.SurprisedTimer > 0 ? 0.50 : 0.68;
            DrawBigExpressiveEye(dc, -eyeSpacing, eyeY, eyeRx, eyeRy, blob.LookOffsetX, blob.LookOffsetY, pupilScale);
            DrawBigExpressiveEye(dc, eyeSpacing, eyeY, eyeRx, eyeRy, blob.LookOffsetX, blob.LookOffsetY, pupilScale);
        }

        if (coverEyes)
        {
            var left = new Point(-eyeSpacing, eyeY);
            EyeCoverRenderer.Draw(dc, _palette, left, new Point(eyeSpacing, eyeY), eyeRx, eyeRy, isMini: true);
        }
    }

    private void DrawMiniEarNub(DrawingContext dc, double x1, double y1, double tx, double ty, double x2, double y2)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(x1, y1), true, true);
            ctx.QuadraticBezierTo(new Point(tx, ty), new Point(x2, y2), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(_palette.MiniBrush, _palette.MiniOutlinePen, geo);
    }

    private void DrawBigExpressiveEye(DrawingContext dc, double cx, double cy, double rx, double ry, double lookX, double lookY, double pupilScale)
    {
        dc.DrawEllipse(_palette.ScleraBrush, _palette.MiniOutlinePen, new Point(cx, cy), rx, ry);

        double prx = rx * pupilScale;
        double pry = ry * pupilScale;
        double px = cx + Math.Clamp(lookX, -(rx - prx) * 0.85, (rx - prx) * 0.85);
        double py = cy + Math.Clamp(lookY, -(ry - pry) * 0.85, (ry - pry) * 0.85);

        dc.DrawEllipse(_palette.PupilBrush, null, new Point(px, py), prx, pry);

        // Crisp anime eye-shine sparkle
        double shineR = Math.Max(1.6, prx * 0.28);
        dc.DrawEllipse(Brushes.White, null, new Point(px - prx * 0.30, py - pry * 0.30), shineR, shineR);
    }

    private void DrawClosedEyeArc(DrawingContext dc, double cx, double cy, double halfWidth, bool smileUp)
    {
        double curve = smileUp ? -halfWidth * 0.78 : halfWidth * 0.55;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(cx - halfWidth, cy), false, false);
            ctx.QuadraticBezierTo(new Point(cx, cy + curve), new Point(cx + halfWidth, cy), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, _palette.ClosedEyePen, geo);
    }

    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
