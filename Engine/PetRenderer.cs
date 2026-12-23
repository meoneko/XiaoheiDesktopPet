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

    public void Render(DrawingContext dc, PetWorld world, double dpiScale)
    {
        PetSkin skin = world.CurrentSkin;
        CharacterSpritePack? spritePack = SpritePackLoader.GetPack(skin.Id);
        _palette.EnsureFor(skin, spritePack?.Rig);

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

            double floorY = world.GetFloorYAt(pet.X);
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
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, world.StageWidth, world.GetFloorYAt(pet.X))));
        }

        double peekDrop = pet.PeekProgress * pet.EffectiveRadius * 0.85;
        double typingLift = pet.TypingBounceTimer > 0 ? Math.Sin((pet.TypingBounceTimer / 0.16) * Math.PI) * 5.0 : 0.0;
        double drawY = pet.Y + peekDrop - typingLift;

        dc.PushTransform(new TranslateTransform(pet.X, drawY));
        dc.PushTransform(new RotateTransform(pet.RotationDeg));
        dc.PushTransform(new ScaleTransform(pet.ScaleX * pet.VisualScale, pet.ScaleY * pet.VisualScale));

        if (pet.Kind == PetKind.MainCat)
        {
            if (spritePack is { HasMain: true })
            {
                DrawMainCatSprite(dc, pet, spritePack);
            }
            else
            {
                DrawMainCatGeometry(dc, pet, skin);
            }
        }
        else
        {
            if (spritePack is { HasMini: true })
            {
                DrawMiniBlobSprite(dc, pet, spritePack);
            }
            else
            {
                DrawMiniBlobGeometry(dc, pet, skin);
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

        // 1. Sleeping -> Hand-painted Ghibli curled-up sleeping sprite with gentle breathing
        if ((pet.State == PetState.Sleeping) && (pack.MainSleep != null))
        {
            double breath = pose.BreathScale;
            dc.PushTransform(new ScaleTransform(1.0 + breath, 1.0 - breath));
            DrawSpriteAnchoredBottomCenter(dc, pack.MainSleep, pet.BaseRadius * 1.92, flipX);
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
            DrawSpriteAnchoredBottomCenter(dc, pack.MainFly, pet.BaseRadius * 2.48, flipX);
            return;
        }

        // 3. Walking / Parading / Recalling -> Baked walk_sheet.png (with optional live eyes) or legacy walk frames
        bool isMoving = (pet.State == PetState.Walking)
            || (pet.State == PetState.Parade)
            || (pet.State == PetState.Recalling)
            || (Math.Abs(pet.Vx) > 12.0);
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
            DrawSpriteAnchoredBottomCenter(dc, pack.MainWalkFrames[frameIdx], pet.BaseRadius * 2.28, flipX);
            dc.Pop();
            return;
        }

        // 4. Sitting Idle / Stacked / Happy -> 100% cohesive hand-painted Ghibli puppet
        BitmapSource? headBitmap = pack.MainHead ?? pack.MainHeadCore;
        if (!pack.HasMainPuppet || (pack.MainBody == null) || (headBitmap == null))
        {
            if (pack.MainIdle != null)
            {
                DrawSpriteAnchoredBottomCenter(dc, pack.MainIdle, pet.BaseRadius * 2.55, flipX);
            }

            return;
        }

        var rig = pack.Rig;
        double targetH = pet.BaseRadius * 2.55;
        double aspect = headBitmap.PixelWidth / (double)Math.Max(1, headBitmap.PixelHeight);
        double w = targetH * aspect;
        double h = targetH;

        double left = -w * rig.MainCenterX;
        double top = -h + 2.0;
        var spriteRect = new Rect(left, top, w, h);

        if (flipX)
        {
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        }

        if (pack.MainTail != null)
        {
            double tailPivotX = left + (w * rig.TailPivotX);
            double tailPivotY = top + (h * rig.TailPivotY);
            double tailAngle = Math.Clamp(pose.TailAngle1, -14.0, 14.0);

            dc.PushTransform(new RotateTransform(tailAngle, tailPivotX, tailPivotY));
            dc.DrawImage(pack.MainTail, spriteRect);
            dc.Pop();
        }

        dc.PushTransform(new ScaleTransform(1.0 - pose.BreathScale, 1.0 + pose.BreathScale, 0, 0));
        dc.DrawImage(pack.MainBody, spriteRect);
        dc.Pop();

        double neckX = left + (w * rig.NeckPivotX);
        double neckY = top + (h * rig.NeckPivotY);
        dc.PushTransform(new TranslateTransform(0, pose.HeadBobY));
        dc.PushTransform(new RotateTransform(pose.HeadTiltDeg, neckX, neckY));
        dc.DrawImage(headBitmap, spriteRect);

        double lookXLocal = flipX ? -pet.LookOffsetX : pet.LookOffsetX;
        LivePuppetEyeRenderer.DrawEyes(
            dc,
            _palette,
            left + (w * rig.MainLeftEyeX),
            top + (h * rig.MainLeftEyeY),
            left + (w * rig.MainRightEyeX),
            top + (h * rig.MainRightEyeY),
            w * rig.MainEyeRx,
            h * rig.MainEyeRy,
            lookXLocal,
            pet.LookOffsetY,
            pet.BlinkDuration,
            pose.HappyWeight > 0.35,
            pet.SurprisedTimer > 0.05,
            isMini: false);

        dc.Pop();
        dc.Pop();

        if (flipX)
        {
            dc.Pop();
        }
    }

    private void DrawBakedWalkSheetFrame(DrawingContext dc, PetEntity pet, CharacterSpritePack pack, bool flipX)
    {
        WalkSheetConfig? walkConfig = pack.Animation?.WalkSheet;
        int frameIdx = WalkSheetPlayback.SelectFrameIndex(
            pet.WalkPhase,
            pack.WalkSheetFrames.Count,
            walkConfig?.Fps ?? 12);
        BitmapSource frame = pack.WalkSheetFrames[frameIdx];

        double targetH = pet.BaseRadius * 2.28;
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
        if ((blob.State == PetState.Sleeping) && (pack.MiniSleep != null))
        {
            double sleepBreath = Math.Sin((blob.TailPhase * 0.9) + blob.Id) * 0.03;
            dc.PushTransform(new ScaleTransform(1.0 + sleepBreath, 1.0 - sleepBreath));
            DrawSpriteAnchoredBottomCenter(dc, pack.MiniSleep, blob.BaseRadius * 1.92, blob.Facing < 0);
            dc.Pop();
            return;
        }

        if (((blob.State == PetState.Flying) || (blob.State == PetState.Dragging) || (blob.State == PetState.SlingshotAim))
            && (pack.MiniFly != null))
        {
            DrawSpriteAnchoredBottomCenter(dc, pack.MiniFly, blob.BaseRadius * 2.38, false);
            return;
        }

        if (!pack.HasMiniPuppet || (pack.MiniRigBase == null))
        {
            var fallback = blob.HappyTimer > 0.05 ? (pack.MiniHappy ?? pack.MiniIdle) : pack.MiniIdle;
            if (fallback != null)
            {
                DrawSpriteAnchoredBottomCenter(dc, fallback, blob.BaseRadius * 2.25, blob.Facing < 0);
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

        dc.Pop();
        dc.Pop();
        if (flipX)
        {
            dc.Pop();
        }

        dc.Pop();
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

        // 1. Parabolic dotted trajectory up to first impact
        for (int i = 0; i < traj.Dots.Count; i++)
        {
            double frac = 1.0 - (double)i / Math.Max(1, traj.Dots.Count);
            double radius = 2.6 + frac * 2.6;
            dc.PushOpacity(0.38 + frac * 0.60);
            dc.DrawEllipse(_palette.TrajectoryHaloBrush, null, traj.Dots[i], radius + 1.4, radius + 1.4);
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
            Pen haloPen = traj.HitPet ? _palette.TrajectoryHitHaloPen : _palette.TrajectoryHaloPen;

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

        Color powerColor = GetSlingshotPowerColor(world.SlingshotPowerFraction);
        double bandThickness = 3.5 + (1.0 - world.SlingshotPowerFraction) * 1.4;
        var frontBandPen = new Pen(new SolidColorBrush(powerColor), bandThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawLine(frontBandPen, leftFork, pouch);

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
