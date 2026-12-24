using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless interaction controller for positioning and resizing the two Mini Companion eye sockets
/// and its horizontal center, with normalized (0..1) coordinates written to <see cref="CharacterRigConfig"/>.
/// </summary>
public sealed class MiniCompanionController
{
    private const float ViewportPadding = 32f;
    private const float HandleHitRadius = 11f;
    private const double MinEyeRadius = 0.02;
    private const double MaxEyeRadius = 0.30;
    private const double CenterHandleY = 0.96;

    public MiniCompanionController(CharacterRigConfig rigConfig)
    {
        RigConfig = rigConfig ?? throw new ArgumentNullException(nameof(rigConfig));
    }

    public CharacterRigConfig RigConfig { get; private set; }
    public MiniHandleKind ActiveHandle { get; set; } = MiniHandleKind.None;

    public void SyncState(CharacterRigConfig rigConfig)
    {
        RigConfig = rigConfig ?? new CharacterRigConfig();
    }

    public SKRect ComputeImageRect(float viewportWidth, float viewportHeight, int imageWidth, int imageHeight)
    {
        float safeImageW = Math.Max(1, imageWidth);
        float safeImageH = Math.Max(1, imageHeight);
        float availW = Math.Max(1f, viewportWidth - (ViewportPadding * 2f));
        float availH = Math.Max(1f, viewportHeight - (ViewportPadding * 2f));

        float scale = Math.Min(availW / safeImageW, availH / safeImageH);
        float drawW = safeImageW * scale;
        float drawH = safeImageH * scale;
        float left = (viewportWidth - drawW) / 2f;
        float top = (viewportHeight - drawH) / 2f;
        return new SKRect(left, top, left + drawW, top + drawH);
    }

    public SKPoint GetHandleCanvasPoint(MiniHandleKind handle, SKRect imageRect)
    {
        return handle switch
        {
            MiniHandleKind.CenterX => ToCanvas(RigConfig.MiniCenterX, CenterHandleY, imageRect),
            MiniHandleKind.LeftEyeCenter => ToCanvas(RigConfig.MiniLeftEyeX, RigConfig.MiniLeftEyeY, imageRect),
            MiniHandleKind.RightEyeCenter => ToCanvas(RigConfig.MiniRightEyeX, RigConfig.MiniRightEyeY, imageRect),
            MiniHandleKind.LeftEyeRadius => ToCanvas(
                RigConfig.MiniLeftEyeX + RigConfig.MiniEyeRx,
                RigConfig.MiniLeftEyeY + RigConfig.MiniEyeRy,
                imageRect),
            MiniHandleKind.RightEyeRadius => ToCanvas(
                RigConfig.MiniRightEyeX + RigConfig.MiniEyeRx,
                RigConfig.MiniRightEyeY + RigConfig.MiniEyeRy,
                imageRect),
            _ => SKPoint.Empty
        };
    }

    public MiniHandleKind HitTestHandle(float canvasX, float canvasY, SKRect imageRect)
    {
        // Radius handles first so they win over the eye-center handle when overlapping.
        MiniHandleKind[] priorityOrder =
        {
            MiniHandleKind.LeftEyeRadius,
            MiniHandleKind.RightEyeRadius,
            MiniHandleKind.LeftEyeCenter,
            MiniHandleKind.RightEyeCenter,
            MiniHandleKind.CenterX
        };

        float hitRadiusSquared = HandleHitRadius * HandleHitRadius;
        foreach (MiniHandleKind kind in priorityOrder)
        {
            SKPoint point = GetHandleCanvasPoint(kind, imageRect);
            float dx = canvasX - point.X;
            float dy = canvasY - point.Y;
            if (((dx * dx) + (dy * dy)) <= hitRadiusSquared)
            {
                return kind;
            }
        }

        return MiniHandleKind.None;
    }

    public void DragHandle(MiniHandleKind handle, float canvasX, float canvasY, SKRect imageRect)
    {
        if ((handle == MiniHandleKind.None) || (imageRect.Width <= 0f) || (imageRect.Height <= 0f))
        {
            return;
        }

        double nx = Math.Clamp((canvasX - imageRect.Left) / imageRect.Width, 0.0, 1.0);
        double ny = Math.Clamp((canvasY - imageRect.Top) / imageRect.Height, 0.0, 1.0);

        RigConfig = handle switch
        {
            MiniHandleKind.CenterX => CloneWith(centerX: nx),
            MiniHandleKind.LeftEyeCenter => CloneWith(leftEyeX: nx, leftEyeY: ny),
            MiniHandleKind.RightEyeCenter => CloneWith(rightEyeX: nx, rightEyeY: ny),
            MiniHandleKind.LeftEyeRadius => CloneWith(
                eyeRx: ClampRadius(nx - RigConfig.MiniLeftEyeX),
                eyeRy: ClampRadius(ny - RigConfig.MiniLeftEyeY)),
            MiniHandleKind.RightEyeRadius => CloneWith(
                eyeRx: ClampRadius(nx - RigConfig.MiniRightEyeX),
                eyeRy: ClampRadius(ny - RigConfig.MiniRightEyeY)),
            _ => RigConfig
        };
    }

    private static double ClampRadius(double delta)
    {
        return Math.Clamp(Math.Abs(delta), MinEyeRadius, MaxEyeRadius);
    }

    private CharacterRigConfig CloneWith(
        double? centerX = null,
        double? leftEyeX = null,
        double? leftEyeY = null,
        double? rightEyeX = null,
        double? rightEyeY = null,
        double? eyeRx = null,
        double? eyeRy = null)
    {
        return new CharacterRigConfig
        {
            MainCenterX = RigConfig.MainCenterX,
            NeckPivotX = RigConfig.NeckPivotX,
            NeckPivotY = RigConfig.NeckPivotY,
            TailPivotX = RigConfig.TailPivotX,
            TailPivotY = RigConfig.TailPivotY,
            EarLeftPivotX = RigConfig.EarLeftPivotX,
            EarLeftPivotY = RigConfig.EarLeftPivotY,
            EarRightPivotX = RigConfig.EarRightPivotX,
            EarRightPivotY = RigConfig.EarRightPivotY,
            MainLeftEyeX = RigConfig.MainLeftEyeX,
            MainLeftEyeY = RigConfig.MainLeftEyeY,
            MainRightEyeX = RigConfig.MainRightEyeX,
            MainRightEyeY = RigConfig.MainRightEyeY,
            MainEyeRx = RigConfig.MainEyeRx,
            MainEyeRy = RigConfig.MainEyeRy,
            MiniCenterX = centerX ?? RigConfig.MiniCenterX,
            MiniLeftEyeX = leftEyeX ?? RigConfig.MiniLeftEyeX,
            MiniLeftEyeY = leftEyeY ?? RigConfig.MiniLeftEyeY,
            MiniRightEyeX = rightEyeX ?? RigConfig.MiniRightEyeX,
            MiniRightEyeY = rightEyeY ?? RigConfig.MiniRightEyeY,
            MiniEyeRx = eyeRx ?? RigConfig.MiniEyeRx,
            MiniEyeRy = eyeRy ?? RigConfig.MiniEyeRy,
            EyelidColorHex = RigConfig.EyelidColorHex,
            IrisColorHex = RigConfig.IrisColorHex,
            PupilColorHex = RigConfig.PupilColorHex,
            BlushColorHex = RigConfig.BlushColorHex
        };
    }

    private static SKPoint ToCanvas(double nx, double ny, SKRect imageRect)
    {
        return new SKPoint(
            imageRect.Left + (float)(nx * imageRect.Width),
            imageRect.Top + (float)(ny * imageRect.Height));
    }
}
