using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;

namespace XiaoheiDesktopPet.Engine;

/// <summary>
/// Renders the articulated main puppet layers (tail, body, separated or unified head/ears,
/// and live cursor-tracking eyes) for <see cref="PetRenderer"/>.
/// </summary>
public static class MainPuppetLayerRenderer
{
    public static void DrawMainPuppet(
        DrawingContext dc,
        PetEntity pet,
        PetRigPose pose,
        CharacterSpritePack pack,
        FrozenRenderPaletteCache palette,
        bool flipX,
        bool coverEyes = false)
    {
        BitmapSource? headBitmap = pack.MainHead ?? pack.MainHeadCore;
        if (!pack.HasMainPuppet || (pack.MainBody == null) || (headBitmap == null))
        {
            if (pack.MainIdle != null)
            {
                Rect area = DrawSpriteAnchoredBottomCenter(dc, pack.MainIdle, pet.BaseRadius * 2.55, flipX);
                if (coverEyes)
                {
                    EyeCoverRenderer.DrawOnSprite(dc, palette, pack.Rig, area, flipX, isMini: false);
                }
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

        if ((pack.MainHeadCore is not null)
            && (pack.MainEarLeft is not null)
            && (pack.MainEarRight is not null))
        {
            DrawRotatedLayer(
                dc,
                pack.MainEarLeft,
                spriteRect,
                left + (w * rig.EarLeftPivotX),
                top + (h * rig.EarLeftPivotY),
                pose.EarLeftDeg);
            DrawRotatedLayer(
                dc,
                pack.MainEarRight,
                spriteRect,
                left + (w * rig.EarRightPivotX),
                top + (h * rig.EarRightPivotY),
                pose.EarRightDeg);
            dc.DrawImage(pack.MainHeadCore, spriteRect);
        }
        else
        {
            dc.DrawImage(headBitmap, spriteRect);
        }

        double lookXLocal = flipX ? -pet.LookOffsetX : pet.LookOffsetX;
        LivePuppetEyeRenderer.DrawEyes(
            dc,
            palette,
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

        if (coverEyes)
        {
            EyeCoverRenderer.Draw(
                dc,
                palette,
                new Point(left + (w * rig.MainLeftEyeX), top + (h * rig.MainLeftEyeY)),
                new Point(left + (w * rig.MainRightEyeX), top + (h * rig.MainRightEyeY)),
                w * rig.MainEyeRx,
                h * rig.MainEyeRy,
                isMini: false);
        }

        dc.Pop();
        dc.Pop();

        if (flipX)
        {
            dc.Pop();
        }
    }

    private static void DrawRotatedLayer(
        DrawingContext dc,
        BitmapSource layer,
        Rect spriteRect,
        double pivotX,
        double pivotY,
        double angleDeg)
    {
        dc.PushTransform(new RotateTransform(angleDeg, pivotX, pivotY));
        dc.DrawImage(layer, spriteRect);
        dc.Pop();
    }

    internal static Rect DrawSpriteAnchoredBottomCenter(DrawingContext dc, BitmapSource sprite, double targetHeight, bool flipX)
    {
        double aspect = sprite.PixelWidth / (double)Math.Max(1, sprite.PixelHeight);
        double w = targetHeight * aspect;
        double h = targetHeight;

        if (flipX)
        {
            dc.PushTransform(new ScaleTransform(-1.0, 1.0));
        }

        var area = new Rect(-w * 0.5, -h + 2.0, w, h);
        dc.DrawImage(sprite, area);

        if (flipX)
        {
            dc.Pop();
        }

        return area;
    }
}
