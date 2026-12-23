using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless interaction controller for the visual part-splitting and rigging canvas.
/// Manages zoom/pan transforms, handle hit-testing, normalized (0..1) dragging, and palette colors.
/// </summary>
public sealed class RiggingCanvasController
{
    public const double MinZoom = 0.25;
    public const double MaxZoom = 6.0;

    private const float BaseViewportPadding = 32f;
    private const float HandleHitRadius = 11f;
    private const double MinEyeRadius = 0.02;
    private const double MaxEyeRadius = 0.28;

    public RiggingCanvasController(CharacterRigConfig rigConfig, PartSplitBounds splitBounds)
    {
        RigConfig = rigConfig ?? throw new ArgumentNullException(nameof(rigConfig));
        SplitBounds = (splitBounds ?? throw new ArgumentNullException(nameof(splitBounds))).Normalized();
    }

    public CharacterRigConfig RigConfig { get; private set; }
    public PartSplitBounds SplitBounds { get; private set; }
    public double Zoom { get; private set; } = 1.0;
    public float PanX { get; private set; }
    public float PanY { get; private set; }
    public bool ShowSplitGuides { get; set; } = true;
    public bool ShowRigGuides { get; set; } = true;
    public RigHandleKind ActiveHandle { get; set; } = RigHandleKind.None;

    public void SyncState(CharacterRigConfig rigConfig, PartSplitBounds splitBounds)
    {
        RigConfig = rigConfig ?? new CharacterRigConfig();
        SplitBounds = (splitBounds ?? new PartSplitBounds()).Normalized();
    }

    public void ZoomBy(double factor)
    {
        if (factor <= 0.0)
        {
            return;
        }

        Zoom = Math.Clamp(Zoom * factor, MinZoom, MaxZoom);
    }

    public void PanBy(float deltaX, float deltaY)
    {
        PanX += deltaX;
        PanY += deltaY;
    }

    public void ResetView()
    {
        Zoom = 1.0;
        PanX = 0f;
        PanY = 0f;
    }

    public SKRect ComputeImageRect(float viewportWidth, float viewportHeight, int imageWidth, int imageHeight)
    {
        float safeImageW = Math.Max(1, imageWidth);
        float safeImageH = Math.Max(1, imageHeight);
        float availW = Math.Max(1f, viewportWidth - (BaseViewportPadding * 2f));
        float availH = Math.Max(1f, viewportHeight - (BaseViewportPadding * 2f));

        float fitScale = Math.Min(availW / safeImageW, availH / safeImageH);
        float drawW = safeImageW * fitScale * (float)Zoom;
        float drawH = safeImageH * fitScale * (float)Zoom;

        float centerX = (viewportWidth / 2f) + PanX;
        float centerY = (viewportHeight / 2f) + PanY;
        return new SKRect(
            centerX - (drawW / 2f),
            centerY - (drawH / 2f),
            centerX + (drawW / 2f),
            centerY + (drawH / 2f));
    }

    public SKPoint GetHandleCanvasPoint(RigHandleKind handle, SKRect imageRect)
    {
        return handle switch
        {
            RigHandleKind.SplitHeadBottomY => ToCanvas(0.06, SplitBounds.HeadBottomY, imageRect),
            RigHandleKind.SplitEarBottomY => ToCanvas(0.94, SplitBounds.EarBottomY, imageRect),
            RigHandleKind.SplitLeftEarRightX => ToCanvas(SplitBounds.LeftEarRightX, SplitBounds.EarBottomY * 0.5, imageRect),
            RigHandleKind.SplitRightEarLeftX => ToCanvas(SplitBounds.RightEarLeftX, SplitBounds.EarBottomY * 0.5, imageRect),
            RigHandleKind.SplitTailX => ToCanvas(SplitBounds.TailSplitX, (SplitBounds.HeadBottomY + 1.0) * 0.5, imageRect),
            RigHandleKind.MainCenterX => ToCanvas(RigConfig.MainCenterX, 0.96, imageRect),
            RigHandleKind.NeckPivot => ToCanvas(RigConfig.NeckPivotX, RigConfig.NeckPivotY, imageRect),
            RigHandleKind.TailPivot => ToCanvas(RigConfig.TailPivotX, RigConfig.TailPivotY, imageRect),
            RigHandleKind.EarLeftPivot => ToCanvas(RigConfig.EarLeftPivotX, RigConfig.EarLeftPivotY, imageRect),
            RigHandleKind.EarRightPivot => ToCanvas(RigConfig.EarRightPivotX, RigConfig.EarRightPivotY, imageRect),
            RigHandleKind.MainLeftEyeCenter => ToCanvas(RigConfig.MainLeftEyeX, RigConfig.MainLeftEyeY, imageRect),
            RigHandleKind.MainRightEyeCenter => ToCanvas(RigConfig.MainRightEyeX, RigConfig.MainRightEyeY, imageRect),
            RigHandleKind.MainLeftEyeRadius => ToCanvas(
                RigConfig.MainLeftEyeX + RigConfig.MainEyeRx,
                RigConfig.MainLeftEyeY + RigConfig.MainEyeRy,
                imageRect),
            RigHandleKind.MainRightEyeRadius => ToCanvas(
                RigConfig.MainRightEyeX + RigConfig.MainEyeRx,
                RigConfig.MainRightEyeY + RigConfig.MainEyeRy,
                imageRect),
            _ => SKPoint.Empty
        };
    }

    public RigHandleKind HitTestHandle(float canvasX, float canvasY, SKRect imageRect)
    {
        RigHandleKind[] priorityOrder =
        {
            RigHandleKind.MainLeftEyeRadius,
            RigHandleKind.MainRightEyeRadius,
            RigHandleKind.MainLeftEyeCenter,
            RigHandleKind.MainRightEyeCenter,
            RigHandleKind.NeckPivot,
            RigHandleKind.TailPivot,
            RigHandleKind.EarLeftPivot,
            RigHandleKind.EarRightPivot,
            RigHandleKind.MainCenterX,
            RigHandleKind.SplitHeadBottomY,
            RigHandleKind.SplitEarBottomY,
            RigHandleKind.SplitLeftEarRightX,
            RigHandleKind.SplitRightEarLeftX,
            RigHandleKind.SplitTailX
        };

        float hitRadiusSquared = HandleHitRadius * HandleHitRadius;
        foreach (RigHandleKind kind in priorityOrder)
        {
            if (IsSplitHandle(kind) && !ShowSplitGuides)
            {
                continue;
            }

            if (!IsSplitHandle(kind) && !ShowRigGuides)
            {
                continue;
            }

            SKPoint pt = GetHandleCanvasPoint(kind, imageRect);
            float dx = canvasX - pt.X;
            float dy = canvasY - pt.Y;
            if (((dx * dx) + (dy * dy)) <= hitRadiusSquared)
            {
                return kind;
            }
        }

        return RigHandleKind.None;
    }

    public void DragHandle(RigHandleKind handle, float canvasX, float canvasY, SKRect imageRect)
    {
        if ((handle == RigHandleKind.None) || (imageRect.Width <= 0f) || (imageRect.Height <= 0f))
        {
            return;
        }

        double nx = Math.Clamp((canvasX - imageRect.Left) / imageRect.Width, 0.0, 1.0);
        double ny = Math.Clamp((canvasY - imageRect.Top) / imageRect.Height, 0.0, 1.0);

        if (IsSplitHandle(handle))
        {
            UpdateSplitHandle(handle, nx, ny);
            return;
        }

        UpdateRigHandle(handle, nx, ny);
    }

    public void UpdatePalette(string? eyelidHex, string? irisHex, string? pupilHex, string? blushHex)
    {
        RigConfig = CloneRigWith(
            eyelidHex: NormalizeHexOrFallback(eyelidHex, RigConfig.EyelidColorHex),
            irisHex: NormalizeHexOrFallback(irisHex, RigConfig.IrisColorHex),
            pupilHex: NormalizeHexOrFallback(pupilHex, RigConfig.PupilColorHex),
            blushHex: NormalizeHexOrFallback(blushHex, RigConfig.BlushColorHex));
    }

    private void UpdateSplitHandle(RigHandleKind handle, double nx, double ny)
    {
        PartSplitBounds updated = handle switch
        {
            RigHandleKind.SplitHeadBottomY => new PartSplitBounds
            {
                EarBottomY = SplitBounds.EarBottomY,
                HeadBottomY = ny,
                LeftEarRightX = SplitBounds.LeftEarRightX,
                RightEarLeftX = SplitBounds.RightEarLeftX,
                TailSplitX = SplitBounds.TailSplitX
            },
            RigHandleKind.SplitEarBottomY => new PartSplitBounds
            {
                EarBottomY = ny,
                HeadBottomY = SplitBounds.HeadBottomY,
                LeftEarRightX = SplitBounds.LeftEarRightX,
                RightEarLeftX = SplitBounds.RightEarLeftX,
                TailSplitX = SplitBounds.TailSplitX
            },
            RigHandleKind.SplitLeftEarRightX => new PartSplitBounds
            {
                EarBottomY = SplitBounds.EarBottomY,
                HeadBottomY = SplitBounds.HeadBottomY,
                LeftEarRightX = nx,
                RightEarLeftX = SplitBounds.RightEarLeftX,
                TailSplitX = SplitBounds.TailSplitX
            },
            RigHandleKind.SplitRightEarLeftX => new PartSplitBounds
            {
                EarBottomY = SplitBounds.EarBottomY,
                HeadBottomY = SplitBounds.HeadBottomY,
                LeftEarRightX = SplitBounds.LeftEarRightX,
                RightEarLeftX = nx,
                TailSplitX = SplitBounds.TailSplitX
            },
            RigHandleKind.SplitTailX => new PartSplitBounds
            {
                EarBottomY = SplitBounds.EarBottomY,
                HeadBottomY = SplitBounds.HeadBottomY,
                LeftEarRightX = SplitBounds.LeftEarRightX,
                RightEarLeftX = SplitBounds.RightEarLeftX,
                TailSplitX = nx
            },
            _ => SplitBounds
        };

        SplitBounds = updated.Normalized();
    }

    private void UpdateRigHandle(RigHandleKind handle, double nx, double ny)
    {
        RigConfig = handle switch
        {
            RigHandleKind.MainCenterX => CloneRigWith(mainCenterX: nx),
            RigHandleKind.NeckPivot => CloneRigWith(neckPivotX: nx, neckPivotY: ny),
            RigHandleKind.TailPivot => CloneRigWith(tailPivotX: nx, tailPivotY: ny),
            RigHandleKind.EarLeftPivot => CloneRigWith(earLeftPivotX: nx, earLeftPivotY: ny),
            RigHandleKind.EarRightPivot => CloneRigWith(earRightPivotX: nx, earRightPivotY: ny),
            RigHandleKind.MainLeftEyeCenter => CloneRigWith(mainLeftEyeX: nx, mainLeftEyeY: ny),
            RigHandleKind.MainRightEyeCenter => CloneRigWith(mainRightEyeX: nx, mainRightEyeY: ny),
            RigHandleKind.MainLeftEyeRadius => CloneRigWith(
                mainEyeRx: Math.Clamp(Math.Abs(nx - RigConfig.MainLeftEyeX), MinEyeRadius, MaxEyeRadius),
                mainEyeRy: Math.Clamp(Math.Abs(ny - RigConfig.MainLeftEyeY), MinEyeRadius, MaxEyeRadius)),
            RigHandleKind.MainRightEyeRadius => CloneRigWith(
                mainEyeRx: Math.Clamp(Math.Abs(nx - RigConfig.MainRightEyeX), MinEyeRadius, MaxEyeRadius),
                mainEyeRy: Math.Clamp(Math.Abs(ny - RigConfig.MainRightEyeY), MinEyeRadius, MaxEyeRadius)),
            _ => RigConfig
        };
    }

    private CharacterRigConfig CloneRigWith(
        double? mainCenterX = null,
        double? neckPivotX = null,
        double? neckPivotY = null,
        double? tailPivotX = null,
        double? tailPivotY = null,
        double? earLeftPivotX = null,
        double? earLeftPivotY = null,
        double? earRightPivotX = null,
        double? earRightPivotY = null,
        double? mainLeftEyeX = null,
        double? mainLeftEyeY = null,
        double? mainRightEyeX = null,
        double? mainRightEyeY = null,
        double? mainEyeRx = null,
        double? mainEyeRy = null,
        string? eyelidHex = null,
        string? irisHex = null,
        string? pupilHex = null,
        string? blushHex = null)
    {
        return new CharacterRigConfig
        {
            MainCenterX = mainCenterX ?? RigConfig.MainCenterX,
            NeckPivotX = neckPivotX ?? RigConfig.NeckPivotX,
            NeckPivotY = neckPivotY ?? RigConfig.NeckPivotY,
            TailPivotX = tailPivotX ?? RigConfig.TailPivotX,
            TailPivotY = tailPivotY ?? RigConfig.TailPivotY,
            EarLeftPivotX = earLeftPivotX ?? RigConfig.EarLeftPivotX,
            EarLeftPivotY = earLeftPivotY ?? RigConfig.EarLeftPivotY,
            EarRightPivotX = earRightPivotX ?? RigConfig.EarRightPivotX,
            EarRightPivotY = earRightPivotY ?? RigConfig.EarRightPivotY,
            MainLeftEyeX = mainLeftEyeX ?? RigConfig.MainLeftEyeX,
            MainLeftEyeY = mainLeftEyeY ?? RigConfig.MainLeftEyeY,
            MainRightEyeX = mainRightEyeX ?? RigConfig.MainRightEyeX,
            MainRightEyeY = mainRightEyeY ?? RigConfig.MainRightEyeY,
            MainEyeRx = mainEyeRx ?? RigConfig.MainEyeRx,
            MainEyeRy = mainEyeRy ?? RigConfig.MainEyeRy,
            MiniCenterX = RigConfig.MiniCenterX,
            MiniLeftEyeX = RigConfig.MiniLeftEyeX,
            MiniLeftEyeY = RigConfig.MiniLeftEyeY,
            MiniRightEyeX = RigConfig.MiniRightEyeX,
            MiniRightEyeY = RigConfig.MiniRightEyeY,
            MiniEyeRx = RigConfig.MiniEyeRx,
            MiniEyeRy = RigConfig.MiniEyeRy,
            EyelidColorHex = eyelidHex ?? RigConfig.EyelidColorHex,
            IrisColorHex = irisHex ?? RigConfig.IrisColorHex,
            PupilColorHex = pupilHex ?? RigConfig.PupilColorHex,
            BlushColorHex = blushHex ?? RigConfig.BlushColorHex
        };
    }

    private static bool IsSplitHandle(RigHandleKind kind)
    {
        return (kind == RigHandleKind.SplitHeadBottomY)
            || (kind == RigHandleKind.SplitEarBottomY)
            || (kind == RigHandleKind.SplitLeftEarRightX)
            || (kind == RigHandleKind.SplitRightEarLeftX)
            || (kind == RigHandleKind.SplitTailX);
    }

    private static SKPoint ToCanvas(double nx, double ny, SKRect imageRect)
    {
        float x = imageRect.Left + (float)(nx * imageRect.Width);
        float y = imageRect.Top + (float)(ny * imageRect.Height);
        return new SKPoint(x, y);
    }

    public static string NormalizeHexOrFallback(string? candidate, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return fallback;
        }

        string trimmed = candidate.Trim();
        if (!trimmed.StartsWith('#'))
        {
            trimmed = "#" + trimmed;
        }

        if ((trimmed.Length == 7) && SKColor.TryParse(trimmed, out _))
        {
            return trimmed.ToUpperInvariant();
        }

        return fallback;
    }
}
