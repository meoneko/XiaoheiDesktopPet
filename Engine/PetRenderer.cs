using System.Globalization;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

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
            DrawSlingshotTrajectory(dc, world, dpiScale);
            DrawSlingshotBack(dc, world);
        }

        // 2. Draw soft ground shadows on the taskbar line
        foreach (var pet in world.Pets)
        {
            if (pet.State == PetState.Merged || pet.State == PetState.Stacked || pet.State == PetState.Peeking)
                continue;

            double floorY = world.GetFloorYAt(pet.X);
            double heightAboveFloor = Math.Max(0, floorY - pet.Y);
            double shadowScale = Math.Clamp(1.0 - heightAboveFloor / 280.0, 0.25, 1.0);
            double rx = pet.EffectiveRadius * (pet.Kind == PetKind.MainCat ? 0.72 : 0.85) * shadowScale;
            double ry = 5.5 * shadowScale;
            dc.DrawEllipse(_shadowBrush, null, new Point(pet.X, floorY - 1.5), rx, ry);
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
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, world.StageWidth, world.GetFloorYAt(pet.X))));
        }

        double peekDrop = pet.PeekProgress * pet.EffectiveRadius * 0.85;
        double typingLift = pet.TypingBounceTimer > 0 ? Math.Sin((pet.TypingBounceTimer / 0.16) * Math.PI) * 5.0 : 0.0;
        double drawY = pet.Y + peekDrop - typingLift;

        dc.PushTransform(new TranslateTransform(pet.X, drawY));
        dc.PushTransform(new RotateTransform(pet.RotationDeg));
        dc.PushTransform(new ScaleTransform(pet.ScaleX * pet.VisualScale, pet.ScaleY * pet.VisualScale));

        var spritePack = SpritePackLoader.GetPack(skin.Id);
        if (pet.Kind == PetKind.MainCat)
        {
            if (spritePack is { HasMain: true })
                DrawMainCatSprite(dc, pet, spritePack);
            else
                DrawMainCatGeometry(dc, pet, skin);
        }
        else
        {
            if (spritePack is { HasMini: true })
                DrawMiniBlobSprite(dc, pet, spritePack);
            else
                DrawMiniBlobGeometry(dc, pet, skin);
        }

        dc.Pop();
        dc.Pop();
        dc.Pop();

        if (isPeeking)
            dc.Pop();
    }

    private static void DrawMainCatSprite(DrawingContext dc, PetEntity pet, CharacterSpritePack pack)
    {
        // 1. Special full-pose states (Curled Sleep / Mid-Air Fly)
        if (pet.State == PetState.Sleeping && pack.MainSleep != null)
        {
            double breath = Math.Sin(pet.TailPhase * 0.9) * 0.025;
            dc.PushTransform(new ScaleTransform(1.0 + breath, 1.0 - breath));
            DrawSpriteAnchoredBottomCenter(dc, pack.MainSleep, pet.BaseRadius * 1.92, pet.Facing < 0);
            dc.Pop();
            return;
        }

        if ((pet.State == PetState.Flying || pet.State == PetState.Dragging || pet.State == PetState.SlingshotAim || pet.SurprisedTimer > 0.25)
            && pack.MainFly != null)
        {
            DrawSpriteAnchoredBottomCenter(dc, pack.MainFly, pet.BaseRadius * 2.48, pet.Facing < 0);
            return;
        }

        // 2. Smooth 60fps Multi-Part Ghibli Puppet (Tail + Breathing Body + Tilting Head + Living Eyes!)
        if (!pack.HasMainPuppet || pack.MainBody == null || pack.MainHead == null)
        {
            if (pack.MainIdle != null)
                DrawSpriteAnchoredBottomCenter(dc, pack.MainIdle, pet.BaseRadius * 2.55, pet.Facing < 0);
            return;
        }

        var rig = pack.Rig;
        double targetH = pet.BaseRadius * 2.55; // ~97 DIPs
        double aspect = pack.MainHead.PixelWidth / (double)Math.Max(1, pack.MainHead.PixelHeight);
        double w = targetH * aspect;
        double h = targetH;

        // Align the cat's visual torso/head center (MainCenterX) cleanly with local X = 0
        double left = -w * rig.MainCenterX;
        double top = -h + 2.0;
        var spriteRect = new Rect(left, top, w, h);

        bool isMoving = pet.State == PetState.Walking || pet.State == PetState.Parade || pet.State == PetState.Recalling || Math.Abs(pet.Vx) > 12.0;
        bool isHappy = pet.HappyTimer > 0.05;
        bool flipX = pet.Facing < 0;

        // Smooth 60fps bouncy trot motion when walking (no choppy 2-frame flipping!)
        double hopY = 0.0;
        double trotLeanDeg = 0.0;
        double strideSquash = 0.0;
        if (isMoving)
        {
            double s = Math.Abs(Math.Sin(pet.WalkPhase));
            hopY = -s * 6.5;
            trotLeanDeg = Math.Sin(pet.WalkPhase * 2.0) * 3.0 + 3.5;
            strideSquash = (s - 0.5) * 0.065;
        }

        // Gentle idle breathing
        double breathWave = Math.Sin(pet.TailPhase * 0.85) * 0.018;

        dc.PushTransform(new TranslateTransform(0, hopY));
        if (flipX)
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        if (Math.Abs(trotLeanDeg) > 0.01)
            dc.PushTransform(new RotateTransform(trotLeanDeg, 0, 0));

        // --- Layer A: Articulated Wagging Tail ---
        if (pack.MainTail != null)
        {
            double tailPivotX = left + w * rig.TailPivotX;
            double tailPivotY = top + h * rig.TailPivotY;
            double tailAmp = isHappy ? 15.0 : (isMoving ? 12.0 : 6.5);
            double tailSpeed = isHappy ? 2.1 : (isMoving ? 1.6 : 1.0);
            double tailAngle = Math.Sin(pet.TailPhase * tailSpeed) * tailAmp;

            dc.PushTransform(new RotateTransform(tailAngle, tailPivotX, tailPivotY));
            dc.DrawImage(pack.MainTail, spriteRect);
            dc.Pop();
        }

        // --- Layer B: Breathing Body & Paws ---
        dc.PushTransform(new ScaleTransform(1.0 - breathWave - strideSquash, 1.0 + breathWave + strideSquash, 0, 0));
        dc.DrawImage(pack.MainBody, spriteRect);
        dc.Pop();

        // --- Layer C: Tilting Head + Live 60fps Cursor-Tracking Ghibli Eyes ---
        double neckX = left + w * rig.NeckPivotX;
        double neckY = top + h * rig.NeckPivotY;
        double lookXLocal = flipX ? -pet.LookOffsetX : pet.LookOffsetX;
        double headTiltDeg = Math.Clamp(lookXLocal * 1.45, -7.5, 7.5)
                             + (isMoving ? Math.Sin(pet.WalkPhase - 0.6) * 2.2 : Math.Sin(pet.TailPhase * 0.5) * 1.1);
        double headBobY = isMoving ? Math.Sin(pet.WalkPhase * 2.0 - 0.7) * 1.4 : -breathWave * 18.0;

        dc.PushTransform(new TranslateTransform(0, headBobY));
        dc.PushTransform(new RotateTransform(headTiltDeg, neckX, neckY));
        dc.DrawImage(pack.MainHead, spriteRect);

        // Draw live expressive Ghibli eyes inside the two hand-inked eye sockets!
        DrawLivePuppetEyes(
            dc,
            left + w * rig.MainLeftEyeX,
            top + h * rig.MainLeftEyeY,
            left + w * rig.MainRightEyeX,
            top + h * rig.MainRightEyeY,
            w * rig.MainEyeRx,
            h * rig.MainEyeRy,
            lookXLocal,
            pet.LookOffsetY,
            pet.BlinkDuration,
            isHappy,
            pet.SurprisedTimer > 0.05,
            rig,
            isMini: false);

        dc.Pop();
        dc.Pop();

        if (Math.Abs(trotLeanDeg) > 0.01)
            dc.Pop();
        if (flipX)
            dc.Pop();
        dc.Pop();
    }

    private static void DrawMiniBlobSprite(DrawingContext dc, PetEntity blob, CharacterSpritePack pack)
    {
        // 1. Special poses (Sleep / Mid-air Fly)
        if (blob.State == PetState.Sleeping && pack.MiniSleep != null)
        {
            double sleepBreath = Math.Sin(blob.TailPhase * 0.9 + blob.Id) * 0.03;
            dc.PushTransform(new ScaleTransform(1.0 + sleepBreath, 1.0 - sleepBreath));
            DrawSpriteAnchoredBottomCenter(dc, pack.MiniSleep, blob.BaseRadius * 1.92, blob.Facing < 0);
            dc.Pop();
            return;
        }

        if ((blob.State == PetState.Flying || blob.State == PetState.Dragging || blob.State == PetState.SlingshotAim)
            && pack.MiniFly != null)
        {
            DrawSpriteAnchoredBottomCenter(dc, pack.MiniFly, blob.BaseRadius * 2.38, false);
            return;
        }

        // 2. Smooth 60fps Living Hei Xiu Puppet with independent blinking & mouse eye-tracking!
        if (!pack.HasMiniPuppet || pack.MiniRigBase == null)
        {
            var fallback = blob.HappyTimer > 0.05 ? (pack.MiniHappy ?? pack.MiniIdle) : pack.MiniIdle;
            if (fallback != null)
                DrawSpriteAnchoredBottomCenter(dc, fallback, blob.BaseRadius * 2.25, blob.Facing < 0);
            return;
        }

        var rig = pack.Rig;
        double targetH = blob.BaseRadius * 2.26; // ~42 DIPs
        double aspect = pack.MiniRigBase.PixelWidth / (double)Math.Max(1, pack.MiniRigBase.PixelHeight);
        double w = targetH * aspect;
        double h = targetH;
        double left = -w * rig.MiniCenterX;
        double top = -h + 2.0;
        var spriteRect = new Rect(left, top, w, h);

        bool isMoving = blob.State == PetState.Walking || blob.State == PetState.Parade || blob.State == PetState.Recalling || Math.Abs(blob.Vx) > 12.0;
        bool isHappy = blob.HappyTimer > 0.05;
        bool flipX = blob.Facing < 0;

        double hopY = isMoving ? -Math.Abs(Math.Sin(blob.WalkPhase)) * 5.2 : 0.0;
        double breath = Math.Sin(blob.TailPhase * 1.1 + blob.Id * 0.9) * 0.024;
        double lookXLocal = flipX ? -blob.LookOffsetX : blob.LookOffsetX;
        double tiltDeg = Math.Clamp(lookXLocal * 1.8, -6.0, 6.0);

        dc.PushTransform(new TranslateTransform(0, hopY));
        if (flipX)
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        dc.PushTransform(new RotateTransform(tiltDeg, 0, -h * 0.35));
        dc.PushTransform(new ScaleTransform(1.0 - breath, 1.0 + breath, 0, 0));

        dc.DrawImage(pack.MiniRigBase, spriteRect);

        DrawLivePuppetEyes(
            dc,
            left + w * rig.MiniLeftEyeX,
            top + h * rig.MiniLeftEyeY,
            left + w * rig.MiniRightEyeX,
            top + h * rig.MiniRightEyeY,
            w * rig.MiniEyeRx,
            h * rig.MiniEyeRy,
            lookXLocal * 1.15,
            blob.LookOffsetY * 1.15,
            blob.BlinkDuration,
            isHappy,
            blob.SurprisedTimer > 0.05,
            rig,
            isMini: true);

        dc.Pop();
        dc.Pop();
        if (flipX)
            dc.Pop();
        dc.Pop();
    }

    private static void DrawLivePuppetEyes(
        DrawingContext dc,
        double lx, double ly,
        double rx, double ry,
        double eyeRx, double eyeRy,
        double lookX, double lookY,
        double blinkDuration,
        bool isHappy,
        bool isSurprised,
        CharacterRigConfig rig,
        bool isMini)
    {
        Color eyelidColor = (Color)ColorConverter.ConvertFromString(rig.EyelidColorHex);
        Color irisColor = (Color)ColorConverter.ConvertFromString(rig.IrisColorHex);
        Color pupilColor = (Color)ColorConverter.ConvertFromString(rig.PupilColorHex);
        Color blushColor = (Color)ColorConverter.ConvertFromString(rig.BlushColorHex);

        var eyelidBrush = new SolidColorBrush(eyelidColor);
        var irisBrush = new SolidColorBrush(irisColor);
        var pupilBrush = new SolidColorBrush(pupilColor);
        var lashPen = new Pen(new SolidColorBrush(Color.FromRgb(18, 16, 22)), isMini ? 1.7 : 2.1)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };

        // Smooth eased blink curve (0 = fully open, 1 = fully closed)
        double blinkAmt = blinkDuration > 0.0
            ? Math.Sin(Math.Clamp(blinkDuration / 0.13, 0.0, 1.0) * Math.PI)
            : 0.0;

        void DrawSingleEye(double cx, double cy)
        {
            var clipOval = new EllipseGeometry(new Point(cx, cy), eyeRx, eyeRy);
            dc.PushClip(clipOval);

            if (isHappy)
            {
                // Fill with soft fur tone & draw joyful Ghibli '^' closed smiling eye
                dc.DrawEllipse(eyelidBrush, null, new Point(cx, cy), eyeRx + 1, eyeRy + 1);
                var arc = new StreamGeometry();
                using (var ctx = arc.Open())
                {
                    ctx.BeginFigure(new Point(cx - eyeRx * 0.62, cy + eyeRy * 0.15), false, false);
                    ctx.QuadraticBezierTo(new Point(cx, cy - eyeRy * 0.45), new Point(cx + eyeRx * 0.62, cy + eyeRy * 0.15), true, false);
                }
                arc.Freeze();
                dc.DrawGeometry(null, lashPen, arc);
            }
            else
            {
                // Clamp pupil travel cleanly inside the eye socket (subtle natural glance — never bug-eyed!)
                double maxDx = eyeRx * (isMini ? 0.34 : 0.24);
                double maxDy = eyeRy * (isMini ? 0.30 : 0.20);
                double px = cx + Math.Clamp(lookX * (isMini ? 0.85 : 0.65), -maxDx, maxDx);
                double py = cy + Math.Clamp(lookY * (isMini ? 0.85 : 0.65), -maxDy, maxDy);

                // Large warm Ghibli iris filling ~80% of the eye socket (matches original Xiaohei art!)
                double pupilScale = isSurprised ? 0.86 : 1.0;
                double pRx = eyeRx * (isMini ? 0.56 : 0.80) * pupilScale;
                double pRy = eyeRy * (isMini ? 0.60 : 0.84) * pupilScale;

                // Soft warm Ghibli iris + deep core pupil + dual anime catchlights
                dc.DrawEllipse(irisBrush, null, new Point(px, py), pRx, pRy);
                dc.DrawEllipse(pupilBrush, null, new Point(px, py), pRx * 0.74, pRy * 0.74);

                // Warm lower-iris crescent reflection (gives soft Ghibli anime depth!)
                dc.DrawEllipse(
                    new SolidColorBrush(Color.FromArgb(95, 175, 164, 152)),
                    null,
                    new Point(px, py + pRy * 0.44),
                    pRx * 0.54,
                    pRy * 0.24);

                // Big bright upper-left catchlight + tiny lower-right catchlight (matches main_fly.png!)
                dc.DrawEllipse(Brushes.White, null, new Point(px - pRx * 0.30, py - pRy * 0.32), pRx * 0.32, pRx * 0.32);
                if (!isMini)
                {
                    dc.DrawEllipse(
                        new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)),
                        null,
                        new Point(px + pRx * 0.28, py + pRy * 0.28),
                        pRx * 0.15,
                        pRx * 0.15);
                }

                // Smooth sweeping upper eyelid during blink
                if (blinkAmt > 0.03)
                {
                    double lidBottom = (cy - eyeRy - 1) + (eyeRy * 2.0 + 2.0) * blinkAmt;
                    dc.DrawRectangle(eyelidBrush, null, new Rect(cx - eyeRx - 2, cy - eyeRy - 2, eyeRx * 2 + 4, lidBottom - (cy - eyeRy - 2)));
                    dc.DrawLine(lashPen, new Point(cx - eyeRx, lidBottom), new Point(cx + eyeRx, lidBottom));
                }
            }

            dc.Pop();
        }

        DrawSingleEye(lx, ly);
        DrawSingleEye(rx, ry);

        // Soft rosy cheek blush when happy!
        if (isHappy)
        {
            var blushBrush = new SolidColorBrush(Color.FromArgb(125, blushColor.R, blushColor.G, blushColor.B));
            dc.DrawEllipse(blushBrush, null, new Point(lx - eyeRx * 0.55, ly + eyeRy * 1.15), eyeRx * 0.65, eyeRy * 0.35);
            dc.DrawEllipse(blushBrush, null, new Point(rx + eyeRx * 0.55, ry + eyeRy * 1.15), eyeRx * 0.65, eyeRy * 0.35);
        }
    }

    private static void DrawSpriteAnchoredBottomCenter(DrawingContext dc, BitmapSource sprite, double targetHeight, bool flipHorizontal)
    {
        double aspect = sprite.PixelWidth / (double)Math.Max(1, sprite.PixelHeight);
        double w = targetHeight * aspect;
        double h = targetHeight;

        if (flipHorizontal)
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));

        // Anchor bottom-center at (0, 2) so paws settle snugly on the Taskbar
        dc.DrawImage(sprite, new Rect(-w * 0.5, -h + 2.0, w, h));

        if (flipHorizontal)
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

    private static Color GetSlingshotPowerColor(double powerFrac)
    {
        double t = Math.Clamp(powerFrac, 0.0, 1.0);
        if (t < 0.5)
        {
            double k = t * 2.0;
            // Emerald (#34D399) -> Amber (#FBBF24)
            byte r = (byte)(52 + (251 - 52) * k);
            byte g = (byte)(211 + (191 - 211) * k);
            byte b = (byte)(153 + (36 - 153) * k);
            return Color.FromRgb(r, g, b);
        }
        else
        {
            double k = (t - 0.5) * 2.0;
            // Amber (#FBBF24) -> Coral Red (#FB7185)
            byte r = (byte)(251 + (251 - 251) * k);
            byte g = (byte)(191 + (113 - 191) * k);
            byte b = (byte)(36 + (133 - 36) * k);
            return Color.FromRgb(r, g, b);
        }
    }

    private void DrawSlingshotTrajectory(DrawingContext dc, PetWorld world, double dpiScale)
    {
        var traj = world.GetSlingshotTrajectoryPreview(42);
        Color powerColor = GetSlingshotPowerColor(traj.PowerFraction);
        var dotBrush = new SolidColorBrush(powerColor);
        var haloBrush = new SolidColorBrush(Color.FromArgb(145, 15, 18, 28));

        // 1. Parabolic dotted trajectory up to first impact
        for (int i = 0; i < traj.Dots.Count; i++)
        {
            double frac = 1.0 - (double)i / Math.Max(1, traj.Dots.Count);
            double radius = 2.6 + frac * 2.6;
            dc.PushOpacity(0.38 + frac * 0.60);
            dc.DrawEllipse(haloBrush, null, traj.Dots[i], radius + 1.4, radius + 1.4);
            dc.DrawEllipse(dotBrush, null, traj.Dots[i], radius, radius);
            dc.Pop();
        }

        // 2. First-impact target reticle (highlights brighter when locked onto a pet or Bowling pin!)
        if (traj.ImpactPoint.HasValue)
        {
            Point hit = traj.ImpactPoint.Value;
            Color ringColor = traj.HitPet ? Color.FromRgb(255, 86, 114) : powerColor;
            double outerR = traj.HitPet ? 14.0 : 10.5;
            var ringPen = new Pen(new SolidColorBrush(ringColor), traj.HitPet ? 2.6 : 2.0);
            var haloPen = new Pen(new SolidColorBrush(Color.FromArgb(165, 12, 15, 24)), traj.HitPet ? 5.0 : 4.0);

            dc.DrawEllipse(null, haloPen, hit, outerR, outerR);
            dc.DrawEllipse(null, ringPen, hit, outerR, outerR);
            dc.DrawEllipse(new SolidColorBrush(ringColor), null, hit, 3.2, 3.2);

            if (traj.HitPet)
            {
                // Crosshair ticks when locked onto a Bowling pin or buddy
                dc.DrawLine(ringPen, new Point(hit.X - outerR - 4, hit.Y), new Point(hit.X - outerR + 3, hit.Y));
                dc.DrawLine(ringPen, new Point(hit.X + outerR - 3, hit.Y), new Point(hit.X + outerR + 4, hit.Y));
                dc.DrawLine(ringPen, new Point(hit.X, hit.Y - outerR - 4), new Point(hit.X, hit.Y - outerR + 3));
                dc.DrawLine(ringPen, new Point(hit.X, hit.Y + outerR - 3), new Point(hit.X, hit.Y + outerR + 4));
            }
        }

        // 3. Compact power percentage pill beside the slingshot fork
        int pct = (int)Math.Round(traj.PowerFraction * 100.0);
        if (pct >= 5)
        {
            var anchor = world.SlingshotAnchor;
            DrawTextLabel(
                dc,
                $"{pct}%",
                anchor.X + 42,
                anchor.Y - 18,
                11.5,
                powerColor,
                dpiScale,
                withPill: true,
                pillColor: Color.FromArgb(228, 20, 23, 34));
        }
    }

    private static Point GetSlingshotPouchPoint(PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        var pet = world.ActivePet!;
        double dx = pet.X - anchor.X;
        double dy = pet.CenterY - anchor.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1.0)
            return new Point(pet.X, pet.CenterY);

        double ux = dx / len;
        double uy = dy / len;
        double offset = pet.EffectiveRadius * 0.96;
        return new Point(pet.X + ux * offset, pet.CenterY + uy * offset);
    }

    private void DrawSlingshotBack(DrawingContext dc, PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        double floorY = world.GetFloorYAt(anchor.X);
        Point leftFork = new(anchor.X - 17, anchor.Y);
        Point rightFork = new(anchor.X + 17, anchor.Y);
        Point pouch = GetSlingshotPouchPoint(world);

        Color powerColor = GetSlingshotPowerColor(world.SlingshotPowerFraction);
        double bandThickness = 3.2 + (1.0 - world.SlingshotPowerFraction) * 1.4;
        var backBandPen = new Pen(new SolidColorBrush(Color.FromArgb(205, powerColor.R, powerColor.G, powerColor.B)), bandThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };

        // Back elastic band (right fork -> leather pouch behind pet)
        dc.DrawLine(backBandPen, rightFork, pouch);

        // Sturdy wooden launch crate resting firmly on the Taskbar underneath the Y-slingshot
        double crateTop = anchor.Y + 50;
        double crateHeight = floorY - crateTop;
        if (crateHeight > 12 && crateHeight <= 95)
        {
            double crateW = 50;
            var crateRect = new Rect(anchor.X - crateW * 0.5, crateTop, crateW, crateHeight);
            var crateFill = new SolidColorBrush(Color.FromRgb(166, 110, 62));
            var crateDark = new SolidColorBrush(Color.FromRgb(118, 72, 36));
            var crateBorder = new Pen(new SolidColorBrush(Color.FromRgb(86, 50, 24)), 2.0);
            var plankPen = new Pen(new SolidColorBrush(Color.FromRgb(120, 74, 38)), 1.6);

            // Ground shadow under crate
            dc.DrawEllipse(_shadowBrush, null, new Point(anchor.X, floorY - 1.5), crateW * 0.62, 5.0);

            // Main crate body
            dc.DrawRoundedRectangle(crateFill, crateBorder, crateRect, 6, 6);

            // Inner recessed wood panel & diagonal brace
            var innerRect = new Rect(crateRect.Left + 6, crateRect.Top + 6, crateRect.Width - 12, Math.Max(8, crateRect.Height - 12));
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(186, 128, 74)), plankPen, innerRect, 3, 3);
            dc.DrawLine(plankPen, new Point(innerRect.Left + 2, innerRect.Bottom - 2), new Point(innerRect.Right - 2, innerRect.Top + 2));

            // Cute top wood lip where the slingshot handle is mounted
            dc.DrawRoundedRectangle(crateDark, crateBorder,
                new Rect(anchor.X - 15, crateTop - 3, 30, 7), 3.5, 3.5);

            // Tiny corner nail rivets
            var nailBrush = new SolidColorBrush(Color.FromRgb(82, 48, 24));
            dc.DrawEllipse(nailBrush, null, new Point(crateRect.Left + 3.8, crateRect.Top + 3.8), 1.4, 1.4);
            dc.DrawEllipse(nailBrush, null, new Point(crateRect.Right - 3.8, crateRect.Top + 3.8), 1.4, 1.4);
            dc.DrawEllipse(nailBrush, null, new Point(crateRect.Left + 3.8, crateRect.Bottom - 3.8), 1.4, 1.4);
            dc.DrawEllipse(nailBrush, null, new Point(crateRect.Right - 3.8, crateRect.Bottom - 3.8), 1.4, 1.4);
        }

        // Compact, organic curved wooden Y-slingshot (~54px tall) firmly mounted on the crate
        var forkGeo = new StreamGeometry();
        using (var ctx = forkGeo.Open())
        {
            ctx.BeginFigure(new Point(anchor.X - 5.5, anchor.Y + 51), true, true);
            ctx.QuadraticBezierTo(new Point(anchor.X - 6.0, anchor.Y + 34), new Point(anchor.X - 6.5, anchor.Y + 25), true, false);
            ctx.QuadraticBezierTo(new Point(anchor.X - 18.0, anchor.Y + 14), new Point(leftFork.X - 4.5, leftFork.Y - 2), true, false);
            ctx.QuadraticBezierTo(new Point(leftFork.X, leftFork.Y - 7), new Point(leftFork.X + 4.5, leftFork.Y - 2), true, false);
            ctx.QuadraticBezierTo(new Point(anchor.X - 8.0, anchor.Y + 11), new Point(anchor.X, anchor.Y + 16), true, false);
            ctx.QuadraticBezierTo(new Point(anchor.X + 8.0, anchor.Y + 11), new Point(rightFork.X - 4.5, rightFork.Y - 2), true, false);
            ctx.QuadraticBezierTo(new Point(rightFork.X, rightFork.Y - 7), new Point(rightFork.X + 4.5, rightFork.Y - 2), true, false);
            ctx.QuadraticBezierTo(new Point(anchor.X + 18.0, anchor.Y + 14), new Point(anchor.X + 6.5, anchor.Y + 25), true, false);
            ctx.QuadraticBezierTo(new Point(anchor.X + 6.0, anchor.Y + 34), new Point(anchor.X + 5.5, anchor.Y + 51), true, false);
            ctx.Close();
        }
        forkGeo.Freeze();
        dc.DrawGeometry(_slingshotWoodBrush, _slingshotWoodOutline, forkGeo);

        // Subtle wooden grip wrap bands on the handle
        var gripPen = new Pen(new SolidColorBrush(Color.FromRgb(126, 76, 38)), 2.0)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawLine(gripPen, new Point(anchor.X - 4.5, anchor.Y + 32), new Point(anchor.X + 4.5, anchor.Y + 34));
        dc.DrawLine(gripPen, new Point(anchor.X - 4.5, anchor.Y + 39), new Point(anchor.X + 4.5, anchor.Y + 41));

        // Leather pouch cradling the outer back edge of the pet
        var pouchBrush = new SolidColorBrush(Color.FromRgb(108, 62, 34));
        var pouchPen = new Pen(new SolidColorBrush(Color.FromRgb(64, 34, 16)), 1.5);
        dc.DrawEllipse(pouchBrush, pouchPen, pouch, 6.5, 6.5);
    }

    private void DrawSlingshotFront(DrawingContext dc, PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        Point leftFork = new(anchor.X - 17, anchor.Y);
        Point pouch = GetSlingshotPouchPoint(world);

        Color powerColor = GetSlingshotPowerColor(world.SlingshotPowerFraction);
        double bandThickness = 3.5 + (1.0 - world.SlingshotPowerFraction) * 1.4;
        var frontBandPen = new Pen(new SolidColorBrush(powerColor), bandThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawLine(frontBandPen, leftFork, pouch);

        // Little wooden cap on left fork tip so the band looks tied around it
        dc.DrawEllipse(_slingshotWoodBrush, _slingshotWoodOutline, leftFork, 4.2, 4.2);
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
