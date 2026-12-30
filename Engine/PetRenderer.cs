using System.Globalization;
using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;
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

    private readonly FrozenRenderPaletteCache _palette = new();
    private readonly VectorCatRenderer _vectorCats;
    private bool _coverEyes;

    public Brush EyeCoverBrush => _palette.PawBrush;

    public PetRenderer()
    {
        _vectorCats = new VectorCatRenderer(_palette);
    }

    public void Render(DrawingContext dc, PetWorld world, double dpiScale)
    {
        PetSkin skin = world.CurrentSkin;
        CharacterSpritePack? spritePack = SpritePackLoader.GetPack(skin.Id);
        _palette.EnsureFor(skin, spritePack?.Rig);
        _coverEyes = world.IsEyeCovered;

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
            {
                continue;
            }

            double floorY = world.GetFloorYAt(pet.X, pet.CenterY);
            double heightAboveFloor = Math.Max(0, floorY - pet.Y);
            double shadowScale = Math.Clamp(1.0 - heightAboveFloor / 280.0, 0.25, 1.0);
            double rx = pet.EffectiveRadius * (pet.Kind == PetKind.MainCat ? 0.72 : 0.85) * shadowScale;
            double ry = 5.5 * shadowScale;
            dc.DrawEllipse(_palette.ShadowBrush, null, new Point(pet.X, floorY - 1.5), rx, ry);
        }

        // 3. Draw pets in clean depth order: MainCat first, then stacked blobs bottom-to-top, then remaining blobs
        DrawPet(dc, world.MainCat, world, skin, spritePack);

        foreach (var blob in world.Pets
                     .Where(p => p.Kind == PetKind.MiniBlob && p.State != PetState.Merged)
                     .OrderBy(p => p.State == PetState.Stacked ? p.StackIndex : 100))
        {
            DrawPet(dc, blob, world, skin, spritePack);
        }

        // 4. Draw front slingshot rubber band + fork tip over the pet
        if (world.IsSlingshotAiming && world.ActivePet != null)
        {
            DrawSlingshotFront(dc, world);
        }

        // 5. Draw particles & floating text
        DrawParticles(dc, world.Particles, dpiScale);
    }

    private void DrawPet(DrawingContext dc, PetEntity pet, PetWorld world, PetSkin skin, CharacterSpritePack? spritePack)
    {
        if (pet.State == PetState.Merged)
        {
            return;
        }

        // Clip peeking pets cleanly at the taskbar floor so they appear to emerge from behind it!
        bool isPeeking = pet.PeekProgress > 0.02;
        if (isPeeking)
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, world.StageWidth, world.GetFloorYAt(pet.X, pet.CenterY))));
        }

        double peekDrop = pet.PeekProgress * pet.EffectiveRadius * 0.85;
        double typingLift = pet.TypingBounceTimer > 0 ? Math.Sin((pet.TypingBounceTimer / 0.16) * Math.PI) * 5.0 : 0.0;
        double drawY = pet.Y + peekDrop - typingLift;

        double renderWalkTiltDeg = WalkSheetPlayback.ComputeRenderWalkTiltDegrees(pet, spritePack);

        dc.PushTransform(new TranslateTransform(pet.X, drawY));
        dc.PushTransform(new RotateTransform(pet.RotationDeg + renderWalkTiltDeg));
        dc.PushTransform(new ScaleTransform(pet.ScaleX * pet.VisualScale, pet.ScaleY * pet.VisualScale));

        if (pet.Kind == PetKind.MainCat)
        {
            if (spritePack is { HasMain: true })
            {
                DrawMainCatSprite(dc, pet, spritePack);
            }
            else
            {
                _vectorCats.DrawMainCat(dc, pet, skin, _coverEyes);
            }
            TypingPoseRenderer.Draw(dc, _palette, pet);
        }
        else
        {
            if (spritePack is { HasMini: true })
            {
                DrawMiniBlobSprite(dc, pet, spritePack);
            }
            else
            {
                _vectorCats.DrawMiniBlob(dc, pet, skin, _coverEyes);
            }
        }

        dc.Pop();
        dc.Pop();
        dc.Pop();

        if (isPeeking)
            dc.Pop();
    }

    private void DrawMainCatSprite(DrawingContext dc, PetEntity pet, CharacterSpritePack pack)
    {
        var pose = pet.RigPose;
        bool flipX = pet.Facing < 0;

        // The cover pose is the sitting one: only there do packs say where the eyes are.
        if (_coverEyes)
        {
            MainPuppetLayerRenderer.DrawMainPuppet(dc, pet, pose, pack, _palette, flipX, coverEyes: true);
            return;
        }

        // 1. Sleeping -> Hand-painted Ghibli curled-up sleeping sprite with gentle breathing
        if ((pet.State == PetState.Sleeping) && (pack.MainSleep != null))
        {
            double breath = pose.BreathScale;
            dc.PushTransform(new ScaleTransform(1.0 + breath, 1.0 - breath));
            MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(dc, pack.MainSleep, pet.BaseRadius * 1.92, flipX);
            dc.Pop();
            return;
        }

        // 2. Flying / Dragging / Slingshot -> Hand-painted Ghibli mid-air sprite (toe beans!)
        if (((pet.State == PetState.Flying)
            || (pet.State == PetState.Dragging)
            || (pet.State == PetState.SlingshotAim)
            || (pet.SurprisedTimer > 0.25))
            && (pack.MainFly != null))
        {
            MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(dc, pack.MainFly, pet.BaseRadius * 2.48, flipX);
            return;
        }

        // 3. Walking / Parading / Recalling -> Baked walk_sheet.png (with optional live eyes) or legacy walk frames
        bool isMoving = (pet.State == PetState.Walking)
            || (pet.State == PetState.Parade)
            || (pet.State == PetState.Recalling)
            || (Math.Abs(pet.Vx) > TypingPose.SlidingSpeed);
        if (isMoving && (pack.WalkSheetFrames.Count > 0))
        {
            DrawBakedWalkSheetFrame(dc, pet, pack, flipX);
            return;
        }

        if (isMoving && (pack.MainWalkFrames.Count > 0))
        {
            int count = pack.MainWalkFrames.Count;
            int frameIdx = WalkSheetPlayback.SelectFrameIndex(pet.WalkPhase, count, fps: 12);
            double gaitBobY = -Math.Abs(Math.Sin(pet.WalkPhase * 1.25)) * 2.8;
            dc.PushTransform(new TranslateTransform(0, gaitBobY));
            MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(
                dc, pack.MainWalkFrames[frameIdx], pet.BaseRadius * 2.28, flipX);
            dc.Pop();
            return;
        }

        // 4. Sitting Idle / Stacked / Happy -> 100% cohesive hand-painted Ghibli puppet
        MainPuppetLayerRenderer.DrawMainPuppet(dc, pet, pose, pack, _palette, flipX, coverEyes: false);
    }

    private void DrawBakedWalkSheetFrame(DrawingContext dc, PetEntity pet, CharacterSpritePack pack, bool flipX)
    {
        WalkSheetConfig? walkConfig = pack.Animation?.WalkSheet;
        int frameIdx = (walkConfig?.StrideWidthRatio is > 0.0) && (pet.State == PetState.Walking)
            ? WalkSheetPlayback.SelectFrameIndexFromCycleProgress(pet.WalkCycleProgress, pack.WalkSheetFrames.Count)
            : WalkSheetPlayback.SelectFrameIndex(
                pet.WalkPhase,
                pack.WalkSheetFrames.Count,
                walkConfig?.Fps ?? 12);
        BitmapSource frame = pack.WalkSheetFrames[frameIdx];

        double targetH = pet.BaseRadius * WalkSheetPlayback.MainCatWalkHeightRatio;
        double aspect = frame.PixelWidth / (double)Math.Max(1, frame.PixelHeight);
        double w = targetH * aspect;
        double h = targetH;
        double left = -w * 0.5;
        double top = -h + 2.0;

        if (flipX)
        {
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        }

        dc.DrawImage(frame, new Rect(left, top, w, h));

        if (WalkSheetPlayback.TryGetFrameEyeSocket(walkConfig, frameIdx, out WalkFrameEyeSocket? eyeSocket)
            && (eyeSocket != null))
        {
            double lookXLocal = flipX ? -pet.LookOffsetX : pet.LookOffsetX;
            LivePuppetEyeRenderer.DrawEyes(
                dc,
                _palette,
                left + (w * eyeSocket.LeftX),
                top + (h * eyeSocket.LeftY),
                left + (w * eyeSocket.RightX),
                top + (h * eyeSocket.RightY),
                w * eyeSocket.Rx,
                h * eyeSocket.Ry,
                lookXLocal,
                pet.LookOffsetY,
                pet.BlinkDuration,
                pet.RigPose.HappyWeight > 0.35,
                pet.SurprisedTimer > 0.05,
                isMini: false);
        }

        if (flipX)
        {
            dc.Pop();
        }
    }

    private void DrawMiniBlobSprite(DrawingContext dc, PetEntity blob, CharacterSpritePack pack)
    {
        if (!_coverEyes && (blob.State == PetState.Sleeping) && (pack.MiniSleep != null))
        {
            double sleepBreath = Math.Sin((blob.TailPhase * 0.9) + blob.Id) * 0.03;
            dc.PushTransform(new ScaleTransform(1.0 + sleepBreath, 1.0 - sleepBreath));
            MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(dc, pack.MiniSleep, blob.BaseRadius * 1.92, blob.Facing < 0);
            dc.Pop();
            return;
        }

        if (!_coverEyes
            && ((blob.State == PetState.Flying) || (blob.State == PetState.Dragging) || (blob.State == PetState.SlingshotAim))
            && (pack.MiniFly != null))
        {
            MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(dc, pack.MiniFly, blob.BaseRadius * 2.38, false);
            return;
        }

        if (!pack.HasMiniPuppet || (pack.MiniRigBase == null))
        {
            // Packs say where the eyes are on the idle sprite, not on the happy one.
            var fallback = !_coverEyes && (blob.HappyTimer > 0.05) ? (pack.MiniHappy ?? pack.MiniIdle) : pack.MiniIdle;
            if (fallback != null)
            {
                Rect area = MainPuppetLayerRenderer.DrawSpriteAnchoredBottomCenter(
                    dc, fallback, blob.BaseRadius * 2.25, blob.Facing < 0);
                if (_coverEyes)
                {
                    EyeCoverRenderer.DrawOnSprite(dc, _palette, pack.Rig, area, blob.Facing < 0, isMini: true);
                }
            }

            return;
        }

        var rig = pack.Rig;
        double targetH = blob.BaseRadius * 2.26;
        double aspect = pack.MiniRigBase.PixelWidth / (double)Math.Max(1, pack.MiniRigBase.PixelHeight);
        double w = targetH * aspect;
        double h = targetH;
        double left = -w * rig.MiniCenterX;
        double top = -h + 2.0;
        var spriteRect = new Rect(left, top, w, h);

        bool isMoving = (blob.State == PetState.Walking)
            || (blob.State == PetState.Parade)
            || (blob.State == PetState.Recalling)
            || (Math.Abs(blob.Vx) > 12.0);
        bool isHappy = blob.HappyTimer > 0.05;
        bool flipX = blob.Facing < 0;

        double hopY = isMoving ? -Math.Abs(Math.Sin(blob.WalkPhase)) * 5.2 : 0.0;
        double breath = Math.Sin((blob.TailPhase * 1.1) + (blob.Id * 0.9)) * 0.024;
        double lookXLocal = flipX ? -blob.LookOffsetX : blob.LookOffsetX;
        double tiltDeg = Math.Clamp(lookXLocal * 1.8, -6.0, 6.0);

        dc.PushTransform(new TranslateTransform(0, hopY));
        if (flipX)
        {
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        }

        dc.PushTransform(new RotateTransform(tiltDeg, 0, -h * 0.35));
        dc.PushTransform(new ScaleTransform(1.0 - breath, 1.0 + breath, 0, 0));

        dc.DrawImage(pack.MiniRigBase, spriteRect);

        LivePuppetEyeRenderer.DrawEyes(
            dc,
            _palette,
            left + (w * rig.MiniLeftEyeX),
            top + (h * rig.MiniLeftEyeY),
            left + (w * rig.MiniRightEyeX),
            top + (h * rig.MiniRightEyeY),
            w * rig.MiniEyeRx,
            h * rig.MiniEyeRy,
            lookXLocal * 1.15,
            blob.LookOffsetY * 1.15,
            blob.BlinkDuration,
            isHappy,
            blob.SurprisedTimer > 0.05,
            isMini: true);

        if (_coverEyes)
        {
            EyeCoverRenderer.Draw(
                dc,
                _palette,
                new Point(left + (w * rig.MiniLeftEyeX), top + (h * rig.MiniLeftEyeY)),
                new Point(left + (w * rig.MiniRightEyeX), top + (h * rig.MiniRightEyeY)),
                w * rig.MiniEyeRx,
                h * rig.MiniEyeRy,
                isMini: true);
        }

        dc.Pop();
        dc.Pop();
        if (flipX)
        {
            dc.Pop();
        }

        dc.Pop();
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
        SlingshotPowerVisuals powerVisuals = _palette.GetSlingshotPowerVisuals(traj.PowerFraction);

        // 1. Parabolic dotted trajectory up to first impact
        for (int i = 0; i < traj.Dots.Count; i++)
        {
            double frac = 1.0 - (double)i / Math.Max(1, traj.Dots.Count);
            double radius = 2.6 + frac * 2.6;
            dc.PushOpacity(0.38 + frac * 0.60);
            dc.DrawEllipse(_palette.TrajectoryHaloBrush, null, traj.Dots[i], radius + 1.4, radius + 1.4);
            dc.DrawEllipse(powerVisuals.DotBrush, null, traj.Dots[i], radius, radius);
            dc.Pop();
        }

        // 2. First-impact target reticle (highlights brighter when locked onto a pet or Bowling pin!)
        if (traj.ImpactPoint.HasValue)
        {
            Point hit = traj.ImpactPoint.Value;
            double outerR = traj.HitPet ? 14.0 : 10.5;
            Pen ringPen = traj.HitPet ? _palette.HitTargetRingPen : powerVisuals.RingPen;
            Brush ringBrush = traj.HitPet ? _palette.HitTargetBrush : powerVisuals.DotBrush;
            Pen haloPen = traj.HitPet ? _palette.TrajectoryHitHaloPen : _palette.TrajectoryHaloPen;

            dc.DrawEllipse(null, haloPen, hit, outerR, outerR);
            dc.DrawEllipse(null, ringPen, hit, outerR, outerR);
            dc.DrawEllipse(ringBrush, null, hit, 3.2, 3.2);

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
                powerVisuals.PowerColor,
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
        double floorY = world.GetFloorYAt(anchor.X, anchor.Y);
        Point leftFork = new(anchor.X - 17, anchor.Y);
        Point rightFork = new(anchor.X + 17, anchor.Y);
        Point pouch = GetSlingshotPouchPoint(world);

        SlingshotPowerVisuals powerVisuals = _palette.GetSlingshotPowerVisuals(world.SlingshotPowerFraction);

        // Back elastic band (right fork -> leather pouch behind pet)
        dc.DrawLine(powerVisuals.BackBandPen, rightFork, pouch);

        // Sturdy wooden launch crate resting firmly on the Taskbar underneath the Y-slingshot
        double crateTop = anchor.Y + 50;
        double crateHeight = floorY - crateTop;
        if (crateHeight > 12 && crateHeight <= 95)
        {
            double crateW = 50;
            var crateRect = new Rect(anchor.X - crateW * 0.5, crateTop, crateW, crateHeight);

            // Ground shadow under crate
            dc.DrawEllipse(_palette.ShadowBrush, null, new Point(anchor.X, floorY - 1.5), crateW * 0.62, 5.0);

            // Main crate body
            dc.DrawRoundedRectangle(_palette.CrateFillBrush, _palette.CrateBorderPen, crateRect, 6, 6);

            // Inner recessed wood panel & diagonal brace
            var innerRect = new Rect(crateRect.Left + 6, crateRect.Top + 6, crateRect.Width - 12, Math.Max(8, crateRect.Height - 12));
            dc.DrawRoundedRectangle(_palette.CrateInnerBrush, _palette.CratePlankPen, innerRect, 3, 3);
            dc.DrawLine(_palette.CratePlankPen, new Point(innerRect.Left + 2, innerRect.Bottom - 2), new Point(innerRect.Right - 2, innerRect.Top + 2));

            // Cute top wood lip where the slingshot handle is mounted
            dc.DrawRoundedRectangle(_palette.CrateDarkBrush, _palette.CrateBorderPen,
                new Rect(anchor.X - 15, crateTop - 3, 30, 7), 3.5, 3.5);

            // Tiny corner nail rivets
            dc.DrawEllipse(_palette.CrateNailBrush, null, new Point(crateRect.Left + 3.8, crateRect.Top + 3.8), 1.4, 1.4);
            dc.DrawEllipse(_palette.CrateNailBrush, null, new Point(crateRect.Right - 3.8, crateRect.Top + 3.8), 1.4, 1.4);
            dc.DrawEllipse(_palette.CrateNailBrush, null, new Point(crateRect.Left + 3.8, crateRect.Bottom - 3.8), 1.4, 1.4);
            dc.DrawEllipse(_palette.CrateNailBrush, null, new Point(crateRect.Right - 3.8, crateRect.Bottom - 3.8), 1.4, 1.4);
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
        dc.DrawGeometry(_palette.SlingshotWoodBrush, _palette.SlingshotWoodOutline, forkGeo);

        // Subtle wooden grip wrap bands on the handle
        dc.DrawLine(_palette.SlingshotGripPen, new Point(anchor.X - 4.5, anchor.Y + 32), new Point(anchor.X + 4.5, anchor.Y + 34));
        dc.DrawLine(_palette.SlingshotGripPen, new Point(anchor.X - 4.5, anchor.Y + 39), new Point(anchor.X + 4.5, anchor.Y + 41));

        // Leather pouch cradling the outer back edge of the pet
        dc.DrawEllipse(_palette.SlingshotPouchBrush, _palette.SlingshotPouchPen, pouch, 6.5, 6.5);
    }

    private void DrawSlingshotFront(DrawingContext dc, PetWorld world)
    {
        var anchor = world.SlingshotAnchor;
        Point leftFork = new(anchor.X - 17, anchor.Y);
        Point pouch = GetSlingshotPouchPoint(world);

        SlingshotPowerVisuals powerVisuals = _palette.GetSlingshotPowerVisuals(world.SlingshotPowerFraction);
        dc.DrawLine(powerVisuals.FrontBandPen, leftFork, pouch);

        // Little wooden cap on left fork tip so the band looks tied around it
        dc.DrawEllipse(_palette.SlingshotWoodBrush, _palette.SlingshotWoodOutline, leftFork, 4.2, 4.2);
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
                    DrawTextLabel(dc, p.Text.Length == 0 ? "z" : p.Text, p.X, p.Y, p.Size, p.Color, dpiScale, withPill: false);
                    break;

                case ParticleKind.KeyPop:
                    PawIcon.DrawBadge(dc, p.X, p.Y, _palette);
                    break;

                case ParticleKind.FloatingText:
                    DrawTextLabel(dc, p.Text, p.X, p.Y, p.Size, p.Color, dpiScale, withPill: true, pillColor: Color.FromArgb(238, 255, 255, 255));
                    break;

                case ParticleKind.Tear:
                    dc.DrawEllipse(_palette.GetFrozenBrush(p.Color), null, new Point(p.X, p.Y), p.Size * 0.4, p.Size * 0.65);
                    break;

                case ParticleKind.AngerMark:
                    DrawTextLabel(dc, "#", p.X, p.Y, p.Size * 1.6, p.Color, dpiScale, withPill: false);
                    break;

                case ParticleKind.Exclamation:
                    DrawTextLabel(dc, "!", p.X, p.Y, p.Size * 1.8, p.Color, dpiScale, withPill: false);
                    break;
            }

            dc.Pop();
        }
    }

    private void DrawHeart(DrawingContext dc, double x, double y, double size, Color color)
    {
        Brush brush = _palette.GetFrozenBrush(color);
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

    private void DrawStar(DrawingContext dc, double x, double y, double size, double rotDeg, Color color)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(rotDeg));
        Brush brush = _palette.GetFrozenBrush(color);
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

    private void DrawTextLabel(DrawingContext dc, string text, double cx, double cy, double fontSize, Color textColor, double dpiScale, bool withPill, Color? pillColor = null)
    {
        var ft = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            UiTypeface,
            fontSize,
            _palette.GetFrozenBrush(textColor),
            Math.Max(1.0, dpiScale));

        double x = cx - ft.Width * 0.5;
        double y = cy - ft.Height * 0.5;

        if (withPill)
        {
            var padX = 10.0;
            var padY = 4.0;
            var rect = new Rect(x - padX, y - padY, ft.Width + padX * 2, ft.Height + padY * 2);
            Brush bg = pillColor.HasValue ? _palette.GetFrozenBrush(pillColor.Value) : _palette.DefaultPillBackgroundBrush;
            dc.DrawRoundedRectangle(bg, _palette.PillBorderPen, rect, rect.Height * 0.5, rect.Height * 0.5);
        }

        dc.DrawText(ft, new Point(x, y));
    }
}
