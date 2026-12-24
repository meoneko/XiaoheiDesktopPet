using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Renders a rig and split Diagnostic Overlay PNG depicting split boundaries, overlap margins,
/// articulated pivots, eye sockets, and any detected seam-gap zones.
/// </summary>
public sealed class DiagnosticOverlayRenderer
{
    private static readonly SKColor BackdropColor = new(0x16, 0x18, 0x20);
    private static readonly SKColor SplitLineColor = new(0x52, 0xD1, 0xFF, 0xE0);
    private static readonly SKColor OverlapBandColor = new(0x52, 0xD1, 0xFF, 0x35);
    private static readonly SKColor PivotColor = new(0xFF, 0xC8, 0x57);
    private static readonly SKColor EyeSocketColor = new(0x63, 0xE6, 0xBE);
    private static readonly SKColor SeamGapColor = new(0xFF, 0x4D, 0x6D, 0xE0);

    public SKBitmap Render(
        SKBitmap cleanedCharacter,
        PartSplitBounds splitBounds,
        CharacterRigConfig rigConfig,
        SplitRigDiagnosticsResult? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(cleanedCharacter);
        ArgumentNullException.ThrowIfNull(splitBounds);
        ArgumentNullException.ThrowIfNull(rigConfig);

        int w = Math.Max(1, cleanedCharacter.Width);
        int h = Math.Max(1, cleanedCharacter.Height);

        var output = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        canvas.Clear(BackdropColor);
        canvas.DrawBitmap(cleanedCharacter, 0f, 0f);

        PartSplitBounds bounds = splitBounds.Normalized();
        float earY = (float)(bounds.EarBottomY * h);
        float headY = (float)(bounds.HeadBottomY * h);
        float leftEarX = (float)(bounds.LeftEarRightX * w);
        float rightEarX = (float)(bounds.RightEarLeftX * w);
        float tailX = (float)(bounds.TailSplitX * w);
        float overlapY = (float)(bounds.JointOverlapRatio * h);
        float overlapX = (float)(bounds.JointOverlapRatio * w);

        using (var bandPaint = new SKPaint { Color = OverlapBandColor, Style = SKPaintStyle.Fill })
        {
            canvas.DrawRect(0f, headY - overlapY, w, overlapY * 2f, bandPaint);
            canvas.DrawRect(0f, earY - overlapY, w, overlapY * 2f, bandPaint);
            canvas.DrawRect(tailX - overlapX, headY, overlapX * 2f, h - headY, bandPaint);
        }

        using (var dash = SKPathEffect.CreateDash(new[] { 5f, 3f }, 0f))
        using (var linePaint = new SKPaint
        {
            Color = SplitLineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            PathEffect = dash,
            IsAntialias = true
        })
        {
            canvas.DrawLine(0f, earY, w, earY, linePaint);
            canvas.DrawLine(0f, headY, w, headY, linePaint);
            canvas.DrawLine(leftEarX, 0f, leftEarX, earY, linePaint);
            canvas.DrawLine(rightEarX, 0f, rightEarX, earY, linePaint);
            canvas.DrawLine(tailX, headY, tailX, h, linePaint);
        }

        DrawPivot(canvas, (float)(rigConfig.NeckPivotX * w), (float)(rigConfig.NeckPivotY * h));
        DrawPivot(canvas, (float)(rigConfig.TailPivotX * w), (float)(rigConfig.TailPivotY * h));
        DrawPivot(canvas, (float)(rigConfig.EarLeftPivotX * w), (float)(rigConfig.EarLeftPivotY * h));
        DrawPivot(canvas, (float)(rigConfig.EarRightPivotX * w), (float)(rigConfig.EarRightPivotY * h));

        using (var eyePaint = new SKPaint
        {
            Color = EyeSocketColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            IsAntialias = true
        })
        {
            float rx = (float)(rigConfig.MainEyeRx * w);
            float ry = (float)(rigConfig.MainEyeRy * h);
            canvas.DrawOval((float)(rigConfig.MainLeftEyeX * w), (float)(rigConfig.MainLeftEyeY * h), rx, ry, eyePaint);
            canvas.DrawOval((float)(rigConfig.MainRightEyeX * w), (float)(rigConfig.MainRightEyeY * h), rx, ry, eyePaint);
        }

        if ((diagnostics is not null) && (diagnostics.SeamGapPoints.Count > 0))
        {
            using var gapPaint = new SKPaint
            {
                Color = SeamGapColor,
                Style = SKPaintStyle.Fill,
                IsAntialias = false
            };

            foreach (SKPoint pt in diagnostics.SeamGapPoints)
            {
                canvas.DrawRect(pt.X - 1f, pt.Y - 1f, 2f, 2f, gapPaint);
            }
        }

        return output;
    }

    private static void DrawPivot(SKCanvas canvas, float x, float y)
    {
        using var paint = new SKPaint
        {
            Color = PivotColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawCircle(x, y, 4.5f, paint);
    }
}
