using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Fills configured eye sockets on <c>MainHeadCore</c> and <c>MiniRigBase</c> with clean sclera
/// so hand-painted pupils never appear as double pupils behind live cursor-tracking eyes.
/// </summary>
public static class ScleraSocketFiller
{
    public static SKBitmap CreateWithFilledMainHeadSockets(
        SKBitmap source,
        CharacterRigConfig rig,
        string? scleraColorHex = null)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return CreateWithFilledSockets(
            source,
            rig.MainLeftEyeX,
            rig.MainLeftEyeY,
            rig.MainRightEyeX,
            rig.MainRightEyeY,
            rig.MainEyeRx,
            rig.MainEyeRy,
            scleraColorHex);
    }

    public static void FillMainHeadSocketsInPlace(
        SKBitmap target,
        CharacterRigConfig rig,
        string? scleraColorHex = null)
    {
        ArgumentNullException.ThrowIfNull(rig);
        FillSocketsInPlace(
            target,
            rig.MainLeftEyeX,
            rig.MainLeftEyeY,
            rig.MainRightEyeX,
            rig.MainRightEyeY,
            rig.MainEyeRx,
            rig.MainEyeRy,
            scleraColorHex);
    }

    public static void FillMiniSocketsInPlace(
        SKBitmap target,
        CharacterRigConfig rig,
        string? scleraColorHex = null)
    {
        ArgumentNullException.ThrowIfNull(rig);
        FillSocketsInPlace(
            target,
            rig.MiniLeftEyeX,
            rig.MiniLeftEyeY,
            rig.MiniRightEyeX,
            rig.MiniRightEyeY,
            rig.MiniEyeRx,
            rig.MiniEyeRy,
            scleraColorHex);
    }

    public static SKBitmap CreateWithFilledSockets(
        SKBitmap source,
        double leftX,
        double leftY,
        double rightX,
        double rightY,
        double rx,
        double ry,
        string? scleraColorHex = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        SKBitmap copy = source.Copy();
        FillSocketsInPlace(copy, leftX, leftY, rightX, rightY, rx, ry, scleraColorHex);
        return copy;
    }

    public static void FillSocketsInPlace(
        SKBitmap target,
        double leftX,
        double leftY,
        double rightX,
        double rightY,
        double rx,
        double ry,
        string? scleraColorHex = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if ((target.Width <= 0) || (target.Height <= 0) || (rx <= 0.0) || (ry <= 0.0))
        {
            return;
        }

        SKColor scleraColor = ParseScleraColor(scleraColorHex);
        float radiusX = Math.Max(1f, (float)(rx * target.Width));
        float radiusY = Math.Max(1f, (float)(ry * target.Height));

        using var canvas = new SKCanvas(target);
        using var paint = new SKPaint
        {
            Color = scleraColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true,
            BlendMode = SKBlendMode.SrcATop
        };

        canvas.DrawOval(
            (float)(leftX * target.Width),
            (float)(leftY * target.Height),
            radiusX,
            radiusY,
            paint);

        canvas.DrawOval(
            (float)(rightX * target.Width),
            (float)(rightY * target.Height),
            radiusX,
            radiusY,
            paint);
    }

    private static SKColor ParseScleraColor(string? scleraColorHex)
    {
        if (!string.IsNullOrWhiteSpace(scleraColorHex) && SKColor.TryParse(scleraColorHex, out SKColor parsed))
        {
            return parsed.WithAlpha(255);
        }

        if (SKColor.TryParse(CharacterPackExportRequest.DefaultScleraColorHex, out SKColor fallback))
        {
            return fallback;
        }

        return SKColors.White;
    }
}
