using System.Globalization;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// High-DPI procedural WPF vector renderer for the main cat, mini blobs (Hei Xiu),
/// slingshot bands &amp; trajectory preview, and celebratory particles.
/// </summary>
public sealed class PetRenderer
{
    private static readonly Typeface UiTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    // Cached skin brushes so 60fps drawing causes minimal allocations
    private string? _cachedSkinId;
    private Brush _bodyBrush = Brushes.Black;
    private Brush _bodyHighlightBrush = Brushes.DimGray;
    private Brush _miniBrush = Brushes.Black;
    private Brush _miniHighlightBrush = Brushes.DimGray;
    private Brush _innerEarBrush = Brushes.Wheat;
    private Brush _scleraBrush = Brushes.White;
    private Brush _pupilBrush = Brushes.Black;
    private Brush _blushBrush = Brushes.Pink;
    private Brush _stripeBrush = Brushes.SaddleBrown;
    private Brush _patchABrush = Brushes.Orange;
    private Brush _patchBBrush = Brushes.Black;
    private Pen _outlinePen = new(Brushes.Black, 2.0);
    private Pen _miniOutlinePen = new(Brushes.Black, 1.5);
    private Pen _closedEyePen = new(Brushes.White, 2.2);

    private readonly Brush _shadowBrush;
    private readonly Brush _slingshotWoodBrush;
    private readonly Pen _slingshotWoodOutline;
    private readonly Pen _rubberBackPen;
    private readonly Pen _rubberFrontPen;
    private readonly Brush _trajectoryDotBrush;

    public PetRenderer()
    {
        _shadowBrush = Freeze(new SolidColorBrush(Color.FromArgb(46, 15, 18, 28)));
        _slingshotWoodBrush = Freeze(new SolidColorBrush(Color.FromRgb(236, 178, 72)));
        _slingshotWoodOutline = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(145, 92, 32))), 2.2));
        _rubberBackPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(198, 74, 92))), 4.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        _rubberFrontPen = FreezePen(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(235, 98, 118))), 4.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        _trajectoryDotBrush = Freeze(new SolidColorBrush(Color.FromArgb(195, 245, 102, 126)));
    }

    private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }
    private static Pen FreezePen(Pen p) { p.Freeze(); return p; }

    private void EnsureSkinCache(PetSkin skin)
    {
        if (_cachedSkinId == skin.Id)
            return;

        _cachedSkinId = skin.Id;
        _bodyBrush = Freeze(new SolidColorBrush(skin.BodyColor));
        _bodyHighlightBrush = Freeze(new SolidColorBrush(Color.FromArgb(95, skin.BodyHighlightColor.R, skin.BodyHighlightColor.G, skin.BodyHighlightColor.B)));
        _miniBrush = Freeze(new SolidColorBrush(skin.MiniBlobColor));
        _miniHighlightBrush = Freeze(new SolidColorBrush(Color.FromArgb(90, skin.MiniBlobHighlightColor.R, skin.MiniBlobHighlightColor.G, skin.MiniBlobHighlightColor.B)));
        _innerEarBrush = Freeze(new SolidColorBrush(skin.InnerEarColor));
        _scleraBrush = Freeze(new SolidColorBrush(skin.EyeScleraColor));
        _pupilBrush = Freeze(new SolidColorBrush(skin.PupilColor));
        _blushBrush = Freeze(new SolidColorBrush(Color.FromArgb(145, skin.BlushColor.R, skin.BlushColor.G, skin.BlushColor.B)));
        _stripeBrush = Freeze(new SolidColorBrush(skin.StripeColor));
        _patchABrush = Freeze(new SolidColorBrush(skin.PatchColorA));
        _patchBBrush = Freeze(new SolidColorBrush(skin.PatchColorB));

        var outlineBrush = Freeze(new SolidColorBrush(skin.OutlineColor));
        _outlinePen = FreezePen(new Pen(outlineBrush, 2.2) { LineJoin = PenLineJoin.Round });
        _miniOutlinePen = FreezePen(new Pen(outlineBrush, 1.6) { LineJoin = PenLineJoin.Round });

        // Closed-eye arc contrasts nicely against dark or light fur
        double lum = 0.299 * skin.BodyColor.R + 0.587 * skin.BodyColor.G + 0.114 * skin.BodyColor.B;
        Color closedEyeColor = lum < 110 ? Colors.White : skin.PupilColor;
        _closedEyePen = FreezePen(new Pen(Freeze(new SolidColorBrush(closedEyeColor)), 2.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
    }

    public void Render(DrawingContext dc, PetWorld world, double dpiScale)
    {
        var skin = world.CurrentSkin;
        EnsureSkinCache(skin);

        // 1. If aiming slingshot, draw back fork + back rubber band + dotted trajectory behind the pet
        if (world.IsSlingshotAiming && world.ActivePet != null)
        {
            DrawSlingshotTrajectory(dc, world);
            DrawSlingshotBack(dc, world);
        }

        // 2. Draw soft ground shadows on the taskbar line
        foreach (var pet in world.Pets)
        {
            if (pet.State == PetState.Merged || pet.State == PetState.Stacked || pet.State == PetState.Peeking)
                continue;

            double heightAboveFloor = Math.Max(0, world.FloorY - pet.Y);
            double shadowScale = Math.Clamp(1.0 - heightAboveFloor / 280.0, 0.25, 1.0);
            double rx = pet.EffectiveRadius * (pet.Kind == PetKind.MainCat ? 0.72 : 0.85) * shadowScale;
            double ry = 5.5 * shadowScale;
            dc.DrawEllipse(_shadowBrush, null, new Point(pet.X, world.FloorY - 1.5), rx, ry);
        }

        // 3. Draw pets in clean depth order: MainCat first, then stacked blobs bottom-to-top, then remaining blobs
        DrawPet(dc, world.MainCat, world, skin);

        foreach (var blob in world.Pets
                     .Where(p => p.Kind == PetKind.MiniBlob && p.State != PetState.Merged)
                     .OrderBy(p => p.State == PetState.Stacked ? p.StackIndex : 100))
        {
            DrawPet(dc, blob, world, skin);
        }

        // 4. Draw front slingshot rubber band + fork tip over the pet
        if (world.IsSlingshotAiming && world.ActivePet != null)
        {
            DrawSlingshotFront(dc, world);
        }

        // 5. Draw particles & floating text
        DrawParticles(dc, world.Particles, dpiScale);
    }

    private void DrawPet(DrawingContext dc, PetEntity pet, PetWorld world, PetSkin skin)
    {
        if (pet.State == PetState.Merged)
            return;

        // Clip peeking pets cleanly at the taskbar floor so they appear to emerge from behind it!
        bool isPeeking = pet.PeekProgress > 0.02;
        if (isPeeking)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, world.StageWidth, world.FloorY)));
        }

        double peekDrop = pet.PeekProgress * pet.EffectiveRadius * 0.85;
        double typingLift = pet.TypingBounceTimer > 0 ? Math.Sin((pet.TypingBounceTimer / 0.16) * Math.PI) * 5.0 : 0.0;
        double drawY = pet.Y + peekDrop - typingLift;

        dc.PushTransform(new TranslateTransform(pet.X, drawY));
        dc.PushTransform(new RotateTransform(pet.RotationDeg));
        dc.PushTransform(new ScaleTransform(pet.ScaleX * pet.VisualScale, pet.ScaleY * pet.VisualScale));

        if (pet.Kind == PetKind.MainCat)
            DrawMainCatGeometry(dc, pet, skin);
        else
            DrawMiniBlobGeometry(dc, pet, skin);

        dc.Pop();
        dc.Pop();
        dc.Pop();

        if (isPeeking)
            dc.Pop();
    }

    private void DrawMainCatGeometry(DrawingContext dc, PetEntity pet, PetSkin skin)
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
        var tailPen = new Pen(_bodyBrush, 8.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var tailOutline = new Pen(_outlinePen.Brush, 11.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, tailOutline, tailGeo);
        dc.DrawGeometry(null, tailPen, tailGeo);

        // --- Compact cute sitting / walking body ---
        double walkBob = pet.State == PetState.Walking ? Math.Abs(Math.Sin(pet.WalkPhase)) * 3.5 : 0;
        double legSwing = pet.State == PetState.Walking ? Math.Sin(pet.WalkPhase) * 4.5 : 0;

        // Torso
        dc.DrawRoundedRectangle(_bodyBrush, _outlinePen, new Rect(-r * 0.48, -r * 0.88 - walkBob, r * 0.96, r * 0.78), r * 0.38, r * 0.38);

        // Cute front paws (similar to the little sitting cat paws in the photo!)
        dc.DrawRoundedRectangle(_bodyBrush, _outlinePen, new Rect(-r * 0.34 + legSwing * 0.5, -r * 0.32 - walkBob, r * 0.28, r * 0.32), 6, 6);
        dc.DrawRoundedRectangle(_bodyBrush, _outlinePen, new Rect(r * 0.06 - legSwing * 0.5, -r * 0.32 - walkBob, r * 0.28, r * 0.32), 6, 6);

        // Subtle paw highlight lines
        var pawHighlightPen = new Pen(_bodyHighlightBrush, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pawHighlightPen, new Point(-r * 0.22 + legSwing * 0.5, -r * 0.24 - walkBob), new Point(-r * 0.22 + legSwing * 0.5, -r * 0.08 - walkBob));
        dc.DrawLine(pawHighlightPen, new Point(r * 0.18 - legSwing * 0.5, -r * 0.24 - walkBob), new Point(r * 0.18 - legSwing * 0.5, -r * 0.08 - walkBob));

        // --- Head Center ---
        double headCy = -r * 1.38 - walkBob * 0.6;
        double headRx = r * 1.04;
        double headRy = r * 0.86;

        // --- Pointed Cat Ears (left & right, slightly angled outward like Luo Xiaohei!) ---
        DrawCatEar(dc, new Point(-headRx * 0.58, headCy - headRy * 0.50), new Point(-headRx * 1.06, headCy - headRy * 1.04), new Point(-headRx * 0.12, headCy - headRy * 0.86), true);
        DrawCatEar(dc, new Point(headRx * 0.58, headCy - headRy * 0.50), new Point(headRx * 1.06, headCy - headRy * 1.04), new Point(headRx * 0.12, headCy - headRy * 0.86), false);

        // --- Big Iconic Round Head ---
        dc.DrawEllipse(_bodyBrush, _outlinePen, new Point(0, headCy), headRx, headRy);

        // Optional Calico patches
        if (skin.HasCalicoPatches)
        {
            dc.PushClip(new EllipseGeometry(new Point(0, headCy), headRx - 1, headRy - 1));
            dc.DrawEllipse(_patchABrush, null, new Point(-headRx * 0.55, headCy - headRy * 0.45), headRx * 0.52, headRy * 0.46);
            dc.DrawEllipse(_patchBBrush, null, new Point(headRx * 0.62, headCy - headRy * 0.35), headRx * 0.46, headRy * 0.42);
            dc.Pop();
        }

        // Optional Tabby forehead stripes
        if (skin.HasTabbyStripes)
        {
            var stripePen = new Pen(_stripeBrush, 3.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(stripePen, new Point(0, headCy - headRy * 0.88), new Point(0, headCy - headRy * 0.54));
            dc.DrawLine(stripePen, new Point(-10, headCy - headRy * 0.82), new Point(-7, headCy - headRy * 0.54));
            dc.DrawLine(stripePen, new Point(10, headCy - headRy * 0.82), new Point(7, headCy - headRy * 0.54));
        }

        // Glossy top-left sheen on head
        dc.DrawEllipse(_bodyHighlightBrush, null, new Point(-headRx * 0.30, headCy - headRy * 0.48), headRx * 0.32, headRy * 0.16);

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
            dc.DrawEllipse(_blushBrush, null, new Point(-headRx * 0.62, eyeY + eyeRy * 0.65), 6.5, 3.8);
            dc.DrawEllipse(_blushBrush, null, new Point(headRx * 0.62, eyeY + eyeRy * 0.65), 6.5, 3.8);
        }

        // Tiny cute cat mouth ("w") when happy or surprised
        if (pet.HappyTimer > 0)
        {
            var mouthPen = _closedEyePen;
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
        dc.DrawGeometry(_bodyBrush, _outlinePen, outerGeo);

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
        dc.DrawGeometry(_innerEarBrush, null, innerGeo);
    }

    private void DrawMiniBlobGeometry(DrawingContext dc, PetEntity blob, PetSkin skin)
    {
        double r = blob.BaseRadius; // 18.5
        double cy = -r * 0.86;
        double rx = r * 1.12;
        double ry = r * 0.86;

        // Tiny cat-ear nubs at the top corners (iconic Hei Xiu ears!)
        DrawMiniEarNub(dc, -rx * 0.56, cy - ry * 0.74, -rx * 0.78, cy - ry * 1.26, -rx * 0.20, cy - ry * 0.90);
        DrawMiniEarNub(dc, rx * 0.56, cy - ry * 0.74, rx * 0.78, cy - ry * 1.26, rx * 0.20, cy - ry * 0.90);

        // Squishy round mochi-bun body
        dc.DrawEllipse(_miniBrush, _miniOutlinePen, new Point(0, cy), rx, ry);

        if (skin.HasCalicoPatches && blob.VariantSeed % 2 == 0)
        {
            dc.PushClip(new EllipseGeometry(new Point(0, cy), rx - 1, ry - 1));
            dc.DrawEllipse(blob.VariantSeed % 4 == 0 ? _patchABrush : _patchBBrush, null, new Point(rx * 0.45, cy - ry * 0.3), rx * 0.55, ry * 0.55);
            dc.Pop();
        }
        else if (skin.HasTabbyStripes)
        {
            var sp = new Pen(_stripeBrush, 2.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(sp, new Point(-4, cy - ry * 0.82), new Point(-3, cy - ry * 0.52));
            dc.DrawLine(sp, new Point(4, cy - ry * 0.82), new Point(3, cy - ry * 0.52));
        }

        // Top gloss highlight
        dc.DrawEllipse(_miniHighlightBrush, null, new Point(-rx * 0.26, cy - ry * 0.46), rx * 0.28, ry * 0.14);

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
        dc.DrawGeometry(_miniBrush, _miniOutlinePen, geo);
    }

    private void DrawBigExpressiveEye(DrawingContext dc, double cx, double cy, double rx, double ry, double lookX, double lookY, double pupilScale)
    {
        dc.DrawEllipse(_scleraBrush, _miniOutlinePen, new Point(cx, cy), rx, ry);

        double prx = rx * pupilScale;
        double pry = ry * pupilScale;
        double px = cx + Math.Clamp(lookX, -(rx - prx) * 0.85, (rx - prx) * 0.85);
        double py = cy + Math.Clamp(lookY, -(ry - pry) * 0.85, (ry - pry) * 0.85);

        dc.DrawEllipse(_pupilBrush, null, new Point(px, py), prx, pry);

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
        dc.DrawGeometry(null, _closedEyePen, geo);
    }

    private void DrawSlingshotTrajectory(DrawingContext dc, PetWorld world)
    {
        var pts = world.GetSlingshotTrajectoryPreview(18);
        for (int i = 0; i < pts.Count; i++)
        {
            double frac = 1.0 - (double)i / Math.Max(1, pts.Count);
            double radius = 2.6 + frac * 3.4;
            dc.PushOpacity(0.25 + frac * 0.65);
            dc.DrawEllipse(_trajectoryDotBrush, null, pts[i], radius, radius);
            dc.Pop();
        }
    }

    private void DrawSlingshotBack(DrawingContext dc, PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        var pet = world.ActivePet!;
        Point leftFork = new(anchor.X - 18, anchor.Y - 46);
        Point rightFork = new(anchor.X + 18, anchor.Y - 46);
        Point stemTop = new(anchor.X, anchor.Y - 22);
        Point stemBottom = new(anchor.X, Math.Min(world.FloorY, anchor.Y + 6));

        // Back elastic band (right fork -> pet center)
        dc.DrawLine(_rubberBackPen, rightFork, new Point(pet.X, pet.CenterY));

        // Cute wooden/golden Y-slingshot body
        var forkGeo = new StreamGeometry();
        using (var ctx = forkGeo.Open())
        {
            ctx.BeginFigure(new Point(stemBottom.X - 5, stemBottom.Y), true, true);
            ctx.LineTo(new Point(stemTop.X - 5, stemTop.Y), true, true);
            ctx.LineTo(new Point(leftFork.X - 5, leftFork.Y), true, true);
            ctx.LineTo(new Point(leftFork.X + 5, leftFork.Y), true, true);
            ctx.LineTo(new Point(stemTop.X, stemTop.Y - 4), true, true);
            ctx.LineTo(new Point(rightFork.X - 5, rightFork.Y), true, true);
            ctx.LineTo(new Point(rightFork.X + 5, rightFork.Y), true, true);
            ctx.LineTo(new Point(stemTop.X + 5, stemTop.Y), true, true);
            ctx.LineTo(new Point(stemBottom.X + 5, stemBottom.Y), true, true);
        }
        forkGeo.Freeze();
        dc.DrawGeometry(_slingshotWoodBrush, _slingshotWoodOutline, forkGeo);
    }

    private void DrawSlingshotFront(DrawingContext dc, PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        var pet = world.ActivePet!;
        Point leftFork = new(anchor.X - 18, anchor.Y - 46);
        dc.DrawLine(_rubberFrontPen, leftFork, new Point(pet.X, pet.CenterY));
    }

    private void DrawParticles(DrawingContext dc, IReadOnlyList<Particle> particles, double dpiScale)
    {
        foreach (var p in particles)
        {
            dc.PushOpacity(p.Alpha);

            switch (p.Kind)
            {
                case ParticleKind.Heart:
                    DrawHeart(dc, p.X, p.Y, p.Size, p.Color);
                    break;

                case ParticleKind.Sparkle:
                case ParticleKind.HitStar:
                    DrawStar(dc, p.X, p.Y, p.Size, p.Rotation, p.Color);
                    break;

                case ParticleKind.SleepZ:
                    DrawTextLabel(dc, p.Text, p.X, p.Y, p.Size, p.Color, dpiScale, withPill: false);
                    break;

                case ParticleKind.KeyPop:
                    DrawTextLabel(dc, p.Text, p.X, p.Y, 12, Color.FromRgb(62, 54, 72), dpiScale, withPill: true, pillColor: Color.FromArgb(225, 255, 245, 248));
                    break;

                case ParticleKind.FloatingText:
                    DrawTextLabel(dc, p.Text, p.X, p.Y, p.Size, p.Color, dpiScale, withPill: true, pillColor: Color.FromArgb(238, 255, 255, 255));
                    break;
            }

            dc.Pop();
        }
    }

    private static void DrawHeart(DrawingContext dc, double x, double y, double size, Color color)
    {
        var brush = new SolidColorBrush(color);
        var geo = new StreamGeometry();
        double s = size * 0.65;
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(x, y + s * 0.7), true, true);
            ctx.BezierTo(new Point(x - s * 1.2, y - s * 0.1), new Point(x - s * 0.6, y - s * 1.1), new Point(x, y - s * 0.35), true, true);
            ctx.BezierTo(new Point(x + s * 0.6, y - s * 1.1), new Point(x + s * 1.2, y - s * 0.1), new Point(x, y + s * 0.7), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
    }

    private static void DrawStar(DrawingContext dc, double x, double y, double size, double rotDeg, Color color)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(rotDeg));
        var brush = new SolidColorBrush(color);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            for (int i = 0; i < 8; i++)
            {
                double r = (i % 2 == 0) ? size : size * 0.38;
                double a = i * Math.PI / 4.0;
                var pt = new Point(Math.Cos(a) * r, Math.Sin(a) * r);
                if (i == 0) ctx.BeginFigure(pt, true, true);
                else ctx.LineTo(pt, true, true);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
        dc.Pop();
        dc.Pop();
    }

    private static void DrawTextLabel(DrawingContext dc, string text, double cx, double cy, double fontSize, Color textColor, double dpiScale, bool withPill, Color? pillColor = null)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            UiTypeface,
            fontSize,
            new SolidColorBrush(textColor),
            Math.Max(1.0, dpiScale));

        double x = cx - ft.Width * 0.5;
        double y = cy - ft.Height * 0.5;

        if (withPill)
        {
            var padX = 10.0;
            var padY = 4.0;
            var rect = new Rect(x - padX, y - padY, ft.Width + padX * 2, ft.Height + padY * 2);
            var bg = new SolidColorBrush(pillColor ?? Color.FromArgb(235, 255, 255, 255));
            var border = new Pen(new SolidColorBrush(Color.FromArgb(80, 120, 120, 140)), 1.0);
            dc.DrawRoundedRectangle(bg, border, rect, rect.Height * 0.5, rect.Height * 0.5);
        }

        dc.DrawText(ft, new Point(x, y));
    }

    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
