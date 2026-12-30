using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless SkiaSharp renderer for the Studio live 60fps preview viewport.
/// Renders dark/light desktop backdrops, articulated puppet parts, baked walk sheets,
/// special poses, Mini Companion, live cursor-tracking eyes, and simulated cursor reticle.
/// </summary>
public sealed class LivePreviewRenderer
{
    private const float TaskbarHeight = 38f;
    private const float CharacterViewportScale = 0.62f;

    private static readonly SKColor DarkSkyTop = new(0x16, 0x18, 0x24);
    private static readonly SKColor DarkSkyBottom = new(0x26, 0x24, 0x36);
    private static readonly SKColor DarkTaskbarColor = new(0x12, 0x12, 0x18, 0xE8);

    private static readonly SKColor LightSkyTop = new(0xDC, 0xEC, 0xFA);
    private static readonly SKColor LightSkyBottom = new(0xF5, 0xF1, 0xE8);
    private static readonly SKColor LightTaskbarColor = new(0xE4, 0xE6, 0xEE, 0xEC);

    private static readonly SKColor CursorReticleColor = new(0xFF, 0xC8, 0x57, 0xD8);
    private static readonly SKColor LashColor = new(18, 16, 22);
    private static readonly SKColor IrisReflectionColor = new(175, 164, 152, 95);
    private static readonly SKColor SecondaryCatchlightColor = new(255, 255, 255, 225);

    public void Render(
        SKCanvas canvas,
        int width,
        int height,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        LivePreviewAssetSet assets)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(assets);

        DrawDesktopBackdrop(canvas, width, height, pose.Backdrop);

        switch (pose.State)
        {
            case PreviewAnimationState.Walk:
                DrawWalkPreview(canvas, width, height, pose, rig, assets);
                break;
            case PreviewAnimationState.Sleep:
                DrawSpecialPose(canvas, width, height, pose, rig, assets.SleepPose ?? assets.IdleFallback, isSleep: true);
                break;
            case PreviewAnimationState.Fly:
                DrawSpecialPose(canvas, width, height, pose, rig, assets.FlyPose ?? assets.IdleFallback, isSleep: false);
                break;
            case PreviewAnimationState.MiniCompanion:
                DrawMiniCompanionPreview(canvas, width, height, pose, rig, assets);
                break;
            default:
                DrawArticulatedMainPreview(canvas, width, height, pose, rig, assets);
                break;
        }

        DrawSimulatedCursor(canvas, width, height, pose);
    }

    private static void DrawDesktopBackdrop(SKCanvas canvas, int width, int height, PreviewBackdropTheme theme)
    {
        SKColor top = (theme == PreviewBackdropTheme.Dark) ? DarkSkyTop : LightSkyTop;
        SKColor bottom = (theme == PreviewBackdropTheme.Dark) ? DarkSkyBottom : LightSkyBottom;
        SKColor taskbar = (theme == PreviewBackdropTheme.Dark) ? DarkTaskbarColor : LightTaskbarColor;

        using (var shader = SKShader.CreateLinearGradient(
            new SKPoint(0f, 0f),
            new SKPoint(0f, height),
            new[] { top, bottom },
            SKShaderTileMode.Clamp))
        using (var bgPaint = new SKPaint { Shader = shader })
        {
            canvas.DrawRect(0f, 0f, width, height, bgPaint);
        }

        using var taskbarPaint = new SKPaint { Color = taskbar, Style = SKPaintStyle.Fill };
        canvas.DrawRect(0f, height - TaskbarHeight, width, TaskbarHeight, taskbarPaint);
    }

    private static void DrawArticulatedMainPreview(
        SKCanvas canvas,
        int width,
        int height,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        LivePreviewAssetSet assets)
    {
        SKBitmap? reference = assets.SplitParts?.MainHeadCore ?? assets.IdleFallback;
        if (reference is null)
        {
            return;
        }

        SKRect drawRect = ComputeCharacterRect(width, height, reference.Width, reference.Height, pose.BodyBobY);
        using var bitmapPaint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };

        if (assets.SplitParts is not null)
        {
            DrawRotatedLayer(
                canvas,
                assets.SplitParts.MainTail,
                drawRect,
                rig.TailPivotX,
                rig.TailPivotY,
                pose.TailWagDegrees,
                bitmapPaint);

            canvas.DrawBitmap(assets.SplitParts.MainBody, drawRect, bitmapPaint);

            canvas.Save();
            SKPoint neckPivot = ToPoint(drawRect, rig.NeckPivotX, rig.NeckPivotY);
            canvas.RotateDegrees(pose.HeadTiltDegrees, neckPivot.X, neckPivot.Y);

            DrawRotatedLayer(
                canvas,
                assets.SplitParts.MainEarLeft,
                drawRect,
                rig.EarLeftPivotX,
                rig.EarLeftPivotY,
                pose.LeftEarTwitchDegrees,
                bitmapPaint);

            DrawRotatedLayer(
                canvas,
                assets.SplitParts.MainEarRight,
                drawRect,
                rig.EarRightPivotX,
                rig.EarRightPivotY,
                pose.RightEarTwitchDegrees,
                bitmapPaint);

            canvas.DrawBitmap(assets.SplitParts.MainHeadCore, drawRect, bitmapPaint);
            DrawLiveEyePair(
                canvas,
                drawRect,
                rig.MainLeftEyeX,
                rig.MainLeftEyeY,
                rig.MainRightEyeX,
                rig.MainRightEyeY,
                rig.MainEyeRx,
                rig.MainEyeRy,
                pose,
                rig);

            canvas.Restore();
            return;
        }

        canvas.DrawBitmap(reference, drawRect, bitmapPaint);
        if (assets.DrawEyesOnIdleFallback)
        {
            DrawLiveEyePair(
                canvas,
                drawRect,
                rig.MainLeftEyeX,
                rig.MainLeftEyeY,
                rig.MainRightEyeX,
                rig.MainRightEyeY,
                rig.MainEyeRx,
                rig.MainEyeRy,
                pose,
                rig);
        }
    }

    private static void DrawWalkPreview(
        SKCanvas canvas,
        int width,
        int height,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        LivePreviewAssetSet assets)
    {
        if ((assets.WalkSheetBitmap is null)
            || (assets.WalkSheetConfig is null)
            || (assets.WalkSheetConfig.FrameCount <= 0))
        {
            DrawArticulatedMainPreview(canvas, width, height, pose, rig, assets);
            return;
        }

        int frameW = Math.Max(1, assets.WalkSheetConfig.FrameWidth);
        int frameH = Math.Max(1, assets.WalkSheetConfig.FrameHeight);
        int srcX = pose.WalkFrameIndex * frameW;
        if ((srcX + frameW) > assets.WalkSheetBitmap.Width)
        {
            srcX = 0;
        }

        float srcRight = Math.Min(srcX + frameW, assets.WalkSheetBitmap.Width);
        float srcBottom = Math.Min(frameH, assets.WalkSheetBitmap.Height);
        var srcRect = new SKRect(srcX, 0f, srcRight, srcBottom);
        SKRect drawRect = ComputeCharacterRect(width, height, frameW, frameH, 0f);

        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawBitmap(assets.WalkSheetBitmap, srcRect, drawRect, paint);

        if (pose.ActiveWalkEyeSocket is not null)
        {
            WalkFrameEyeSocket s = pose.ActiveWalkEyeSocket;
            DrawLiveEyePair(canvas, drawRect, s.LeftX, s.LeftY, s.RightX, s.RightY, s.Rx, s.Ry, pose, rig);
        }
    }

    private static void DrawSpecialPose(
        SKCanvas canvas,
        int width,
        int height,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        SKBitmap? sprite,
        bool isSleep)
    {
        if (sprite is null)
        {
            return;
        }

        SKRect drawRect = ComputeCharacterRect(width, height, sprite.Width, sprite.Height, pose.BodyBobY);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };

        canvas.Save();
        if (!isSleep)
        {
            float tilt = -8f + (pose.EyeOffsetX * 10f);
            canvas.RotateDegrees(tilt, drawRect.MidX, drawRect.MidY);
        }

        canvas.DrawBitmap(sprite, drawRect, paint);
        canvas.Restore();

        if (isSleep)
        {
            DrawSleepIndicator(canvas, drawRect, pose.ElapsedSeconds);
        }
    }

    private static void DrawMiniCompanionPreview(
        SKCanvas canvas,
        int width,
        int height,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        LivePreviewAssetSet assets)
    {
        SKBitmap? sprite = assets.MiniSubPose switch
        {
            PreviewAnimationState.Happy => assets.MiniHappy ?? assets.MiniBase,
            PreviewAnimationState.Sleep => assets.MiniSleep ?? assets.MiniBase,
            PreviewAnimationState.Fly => assets.MiniFly ?? assets.MiniBase,
            _ => assets.MiniBase
        };

        if (sprite is null)
        {
            return;
        }

        SKRect drawRect = ComputeCharacterRect(width, height, sprite.Width, sprite.Height, pose.BodyBobY);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        canvas.DrawBitmap(sprite, drawRect, paint);

        bool hasStaticMiniHappy = (assets.MiniSubPose == PreviewAnimationState.Happy) && (assets.MiniHappy is not null);
        if ((assets.MiniSubPose == PreviewAnimationState.Idle)
            || ((assets.MiniSubPose == PreviewAnimationState.Happy) && !hasStaticMiniHappy))
        {
            DrawLiveEyePair(
                canvas,
                drawRect,
                rig.MiniLeftEyeX,
                rig.MiniLeftEyeY,
                rig.MiniRightEyeX,
                rig.MiniRightEyeY,
                rig.MiniEyeRx,
                rig.MiniEyeRy,
                pose,
                rig,
                isMini: true);
        }
    }

    private static void DrawLiveEyePair(
        SKCanvas canvas,
        SKRect drawRect,
        double leftX,
        double leftY,
        double rightX,
        double rightY,
        double rxNorm,
        double ryNorm,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        bool isMini = false)
    {
        float rx = Math.Max(2f, (float)(rxNorm * drawRect.Width));
        float ry = Math.Max(2f, (float)(ryNorm * drawRect.Height));

        SKPoint leftCenter = ToPoint(drawRect, leftX, leftY);
        SKPoint rightCenter = ToPoint(drawRect, rightX, rightY);

        DrawSingleLiveEye(canvas, leftCenter, rx, ry, pose, rig, isMini);
        DrawSingleLiveEye(canvas, rightCenter, rx, ry, pose, rig, isMini);

        if (pose.State == PreviewAnimationState.Happy)
        {
            SKColor blush = ParseHexOrDefault(rig.BlushColorHex, new SKColor(0xFF, 0x8F, 0xA3));
            byte blushAlpha = (byte)Math.Clamp((int)Math.Round(pose.BlushIntensity * 145f), 0, 255);
            using var blushPaint = new SKPaint { Color = blush.WithAlpha(blushAlpha), IsAntialias = true };
            canvas.DrawOval(leftCenter.X - (rx * 0.55f), leftCenter.Y + (ry * 1.15f), rx * 0.65f, ry * 0.35f, blushPaint);
            canvas.DrawOval(rightCenter.X + (rx * 0.55f), rightCenter.Y + (ry * 1.15f), rx * 0.65f, ry * 0.35f, blushPaint);
        }
    }

    private static void DrawSingleLiveEye(
        SKCanvas canvas,
        SKPoint center,
        float rx,
        float ry,
        LivePreviewFramePose pose,
        CharacterRigConfig rig,
        bool isMini)
    {
        SKColor eyelid = ParseHexOrDefault(rig.EyelidColorHex, new SKColor(0x2A, 0x27, 0x2D));
        SKColor iris = ParseHexOrDefault(rig.IrisColorHex, new SKColor(0x2C, 0x29, 0x2F));
        SKColor pupil = ParseHexOrDefault(rig.PupilColorHex, new SKColor(0x14, 0x12, 0x18));
        float lashStroke = isMini ? 1.7f : 2.1f;

        using var lashPaint = new SKPaint
        {
            Color = LashColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = lashStroke,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };

        using var clipPath = new SKPath();
        clipPath.AddOval(new SKRect(center.X - rx, center.Y - ry, center.X + rx, center.Y + ry));

        canvas.Save();
        canvas.ClipPath(clipPath, SKClipOperation.Intersect, antialias: true);

        if (pose.State == PreviewAnimationState.Happy)
        {
            using var eyelidPaint = new SKPaint { Color = eyelid, Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawOval(center.X, center.Y, rx + 1f, ry + 1f, eyelidPaint);

            using var arc = new SKPath();
            arc.MoveTo(center.X - (rx * 0.62f), center.Y + (ry * 0.15f));
            arc.QuadTo(center.X, center.Y - (ry * 0.45f), center.X + (rx * 0.62f), center.Y + (ry * 0.15f));
            canvas.DrawPath(arc, lashPaint);
        }
        else
        {
            float maxDx = rx * (isMini ? 0.34f : 0.24f);
            float maxDy = ry * (isMini ? 0.30f : 0.20f);
            float px = center.X + Math.Clamp(pose.EyeOffsetX * rx * (isMini ? 0.85f : 0.65f), -maxDx, maxDx);
            float py = center.Y + Math.Clamp(pose.EyeOffsetY * ry * (isMini ? 0.85f : 0.65f), -maxDy, maxDy);

            float pRx = rx * (isMini ? 0.56f : 0.80f);
            float pRy = ry * (isMini ? 0.60f : 0.84f);

            using (var irisPaint = new SKPaint { Color = iris, IsAntialias = true })
            {
                canvas.DrawOval(px, py, pRx, pRy, irisPaint);
            }

            using (var pupilPaint = new SKPaint { Color = pupil, IsAntialias = true })
            {
                canvas.DrawOval(px, py, pRx * 0.74f, pRy * 0.74f, pupilPaint);
            }

            using (var reflectionPaint = new SKPaint { Color = IrisReflectionColor, IsAntialias = true })
            {
                canvas.DrawOval(px, py + (pRy * 0.44f), pRx * 0.54f, pRy * 0.24f, reflectionPaint);
            }

            using (var primaryCatchlight = new SKPaint { Color = SKColors.White, IsAntialias = true })
            {
                canvas.DrawCircle(
                    px - (pRx * 0.30f),
                    py - (pRy * 0.32f),
                    Math.Max(1.2f, pRx * 0.32f),
                    primaryCatchlight);
            }

            if (!isMini)
            {
                using var secondaryCatchlight = new SKPaint { Color = SecondaryCatchlightColor, IsAntialias = true };
                canvas.DrawCircle(
                    px + (pRx * 0.28f),
                    py + (pRy * 0.28f),
                    Math.Max(1.0f, pRx * 0.15f),
                    secondaryCatchlight);
            }

            if (pose.BlinkProgress > 0.03f)
            {
                float lidBottom = (center.Y - ry - 1f) + (((ry * 2f) + 2f) * pose.BlinkProgress);
                using var eyelidPaint = new SKPaint { Color = eyelid, Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRect(
                    center.X - rx - 2f,
                    center.Y - ry - 2f,
                    (rx * 2f) + 4f,
                    lidBottom - (center.Y - ry - 2f),
                    eyelidPaint);
                canvas.DrawLine(center.X - rx, lidBottom, center.X + rx, lidBottom, lashPaint);
            }
        }

        canvas.Restore();
    }

    private static void DrawRotatedLayer(
        SKCanvas canvas,
        SKBitmap layer,
        SKRect drawRect,
        double pivotXNorm,
        double pivotYNorm,
        float degrees,
        SKPaint paint)
    {
        SKPoint pivot = ToPoint(drawRect, pivotXNorm, pivotYNorm);
        canvas.Save();
        canvas.RotateDegrees(degrees, pivot.X, pivot.Y);
        canvas.DrawBitmap(layer, drawRect, paint);
        canvas.Restore();
    }

    private static void DrawSleepIndicator(SKCanvas canvas, SKRect drawRect, double elapsed)
    {
        float floatOffset = (float)(Math.Sin(elapsed * 2.0) * 6.0);
        using var paint = new SKPaint
        {
            Color = new SKColor(0x9E, 0xB8, 0xFF, 0xCC),
            TextSize = 18f,
            IsAntialias = true
        };
        canvas.DrawText("Zzz", drawRect.Right - 14f, drawRect.Top + 12f + floatOffset, paint);
    }

    private static void DrawSimulatedCursor(SKCanvas canvas, int width, int height, LivePreviewFramePose pose)
    {
        float cx = pose.SimulatedCursorNormalizedX * width;
        float cy = pose.SimulatedCursorNormalizedY * height;

        using var paint = new SKPaint
        {
            Color = CursorReticleColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            IsAntialias = true
        };
        canvas.DrawCircle(cx, cy, 8f, paint);
        canvas.DrawLine(cx - 12f, cy, cx + 12f, cy, paint);
        canvas.DrawLine(cx, cy - 12f, cx, cy + 12f, paint);
    }

    private static SKRect ComputeCharacterRect(
        int viewportWidth,
        int viewportHeight,
        int spriteWidth,
        int spriteHeight,
        float bobNormalizedY)
    {
        float availW = Math.Max(1f, viewportWidth * CharacterViewportScale);
        float availH = Math.Max(1f, (viewportHeight - TaskbarHeight) * CharacterViewportScale);
        float scale = Math.Min(availW / Math.Max(1, spriteWidth), availH / Math.Max(1, spriteHeight));

        float drawW = spriteWidth * scale;
        float drawH = spriteHeight * scale;
        float left = (viewportWidth - drawW) / 2f;
        float bottom = (viewportHeight - TaskbarHeight) - 8f + (bobNormalizedY * drawH);
        return new SKRect(left, bottom - drawH, left + drawW, bottom);
    }

    private static SKPoint ToPoint(SKRect rect, double nx, double ny)
    {
        return new SKPoint(
            rect.Left + (float)(nx * rect.Width),
            rect.Top + (float)(ny * rect.Height));
    }

    private static SKColor ParseHexOrDefault(string hex, SKColor fallback)
    {
        return SKColor.TryParse(hex, out SKColor parsed) ? parsed : fallback;
    }
}
