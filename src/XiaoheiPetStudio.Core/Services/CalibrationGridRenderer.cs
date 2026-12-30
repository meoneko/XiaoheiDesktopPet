using System;
using System.Globalization;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Renders a normalized <c>0.0</c> to <c>1.0</c> coordinate ruler (<c>0.05</c> ticks)
/// and grid overlay around source character artwork so AI vision models and creators
/// can read exact split, pivot, eye-socket, and bone-pin coordinates on the first pass.
/// </summary>
public sealed class CalibrationGridRenderer
{
    private const int RulerMargin = 42;
    private const int MajorTickLength = 8;
    private const int MinorTickLength = 4;
    private const float LabelTextSize = 10f;

    private static readonly SKColor BackdropColor = new(0x18, 0x1A, 0x22);
    private static readonly SKColor ImageAreaBorderColor = new(0x88, 0x94, 0xB0);
    private static readonly SKColor MajorGridColor = new(0x52, 0xD1, 0xFF, 0x58);
    private static readonly SKColor MinorGridColor = new(0xFF, 0xFF, 0xFF, 0x26);
    private static readonly SKColor TickColor = new(0xE8, 0xEC, 0xF5);
    private static readonly SKColor GuessSplitColor = new(0x52, 0xD1, 0xFF, 0xC8);
    private static readonly SKColor GuessPivotColor = new(0xFF, 0xC8, 0x57);
    private static readonly SKColor GuessEyeColor = new(0x63, 0xE6, 0xBE);
    private static readonly SKTypeface LabelTypeface = SKTypeface.FromFamilyName("Consolas");

    public SKBitmap Render(SKBitmap sourceBitmap, CalibrationEstimateResult? estimate = null)
    {
        ArgumentNullException.ThrowIfNull(sourceBitmap);

        int imgW = Math.Max(1, sourceBitmap.Width);
        int imgH = Math.Max(1, sourceBitmap.Height);
        int outW = imgW + (RulerMargin * 2);
        int outH = imgH + (RulerMargin * 2);

        var output = new SKBitmap(outW, outH, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(output);
            canvas.Clear(BackdropColor);

            var imageRect = new SKRect(RulerMargin, RulerMargin, RulerMargin + imgW, RulerMargin + imgH);
            canvas.DrawBitmap(sourceBitmap, imageRect);

            DrawNormalizedGrid(canvas, imageRect);
            DrawRulerTicks(canvas, imageRect);

            if (estimate is not null)
            {
                DrawEstimateMarkers(canvas, imageRect, estimate);
            }

            using var borderPaint = new SKPaint
            {
                Color = ImageAreaBorderColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.2f,
                IsAntialias = false
            };
            canvas.DrawRect(imageRect, borderPaint);

            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private static void DrawNormalizedGrid(SKCanvas canvas, SKRect imageRect)
    {
        using var minorPaint = new SKPaint
        {
            Color = MinorGridColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1f,
            IsAntialias = false
        };

        using var dashEffect = SKPathEffect.CreateDash(new[] { 4f, 4f }, 0f);
        using var majorPaint = new SKPaint
        {
            Color = MajorGridColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1f,
            PathEffect = dashEffect,
            IsAntialias = false
        };

        for (int step = 1; step < 20; step++)
        {
            double t = step * 0.05;
            bool isMajor = (step % 2) == 0;
            SKPaint paint = isMajor ? majorPaint : minorPaint;

            float x = imageRect.Left + (float)(t * imageRect.Width);
            float y = imageRect.Top + (float)(t * imageRect.Height);

            canvas.DrawLine(x, imageRect.Top, x, imageRect.Bottom, paint);
            canvas.DrawLine(imageRect.Left, y, imageRect.Right, y, paint);
        }
    }

    private static void DrawRulerTicks(SKCanvas canvas, SKRect imageRect)
    {
        using var tickPaint = new SKPaint
        {
            Color = TickColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1f,
            IsAntialias = false
        };

        using var labelPaint = new SKPaint
        {
            Color = TickColor,
            TextSize = LabelTextSize,
            Typeface = LabelTypeface,
            IsAntialias = true
        };

        for (int step = 0; step <= 20; step++)
        {
            double t = step * 0.05;
            bool isMajor = (step % 2) == 0;
            int tickLen = isMajor ? MajorTickLength : MinorTickLength;

            float x = imageRect.Left + (float)(t * imageRect.Width);
            float y = imageRect.Top + (float)(t * imageRect.Height);

            // Top and bottom edge ticks
            canvas.DrawLine(x, imageRect.Top - tickLen, x, imageRect.Top, tickPaint);
            canvas.DrawLine(x, imageRect.Bottom, x, imageRect.Bottom + tickLen, tickPaint);

            // Left and right edge ticks
            canvas.DrawLine(imageRect.Left - tickLen, y, imageRect.Left, y, tickPaint);
            canvas.DrawLine(imageRect.Right, y, imageRect.Right + tickLen, y, tickPaint);

            if (isMajor)
            {
                string label = t.ToString("0.0", CultureInfo.InvariantCulture);
                float textWidth = labelPaint.MeasureText(label);

                canvas.DrawText(label, x - (textWidth * 0.5f), imageRect.Top - MajorTickLength - 4f, labelPaint);
                canvas.DrawText(label, x - (textWidth * 0.5f), imageRect.Bottom + MajorTickLength + 12f, labelPaint);

                canvas.DrawText(label, imageRect.Left - MajorTickLength - textWidth - 4f, y + 3.5f, labelPaint);
                canvas.DrawText(label, imageRect.Right + MajorTickLength + 4f, y + 3.5f, labelPaint);
            }
        }
    }

    private static void DrawEstimateMarkers(SKCanvas canvas, SKRect imageRect, CalibrationEstimateResult estimate)
    {
        PartSplitBounds split = estimate.SplitBounds;
        CharacterRigConfig rig = estimate.RigConfig;

        using var splitDash = SKPathEffect.CreateDash(new[] { 6f, 3f }, 0f);
        using var splitPaint = new SKPaint
        {
            Color = GuessSplitColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            PathEffect = splitDash,
            IsAntialias = true
        };

        float earY = imageRect.Top + (float)(split.EarBottomY * imageRect.Height);
        float headY = imageRect.Top + (float)(split.HeadBottomY * imageRect.Height);
        float leftEarX = imageRect.Left + (float)(split.LeftEarRightX * imageRect.Width);
        float rightEarX = imageRect.Left + (float)(split.RightEarLeftX * imageRect.Width);
        float tailX = imageRect.Left + (float)(split.TailSplitX * imageRect.Width);

        canvas.DrawLine(imageRect.Left, earY, imageRect.Right, earY, splitPaint);
        canvas.DrawLine(imageRect.Left, headY, imageRect.Right, headY, splitPaint);
        canvas.DrawLine(leftEarX, imageRect.Top, leftEarX, earY, splitPaint);
        canvas.DrawLine(rightEarX, imageRect.Top, rightEarX, earY, splitPaint);
        canvas.DrawLine(tailX, headY, tailX, imageRect.Bottom, splitPaint);

        DrawCrosshair(canvas, imageRect, rig.NeckPivotX, rig.NeckPivotY, GuessPivotColor);
        DrawCrosshair(canvas, imageRect, rig.TailPivotX, rig.TailPivotY, GuessPivotColor);
        DrawCrosshair(canvas, imageRect, rig.EarLeftPivotX, rig.EarLeftPivotY, GuessPivotColor);
        DrawCrosshair(canvas, imageRect, rig.EarRightPivotX, rig.EarRightPivotY, GuessPivotColor);

        using var eyePaint = new SKPaint
        {
            Color = GuessEyeColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            IsAntialias = true
        };

        float rx = (float)(rig.MainEyeRx * imageRect.Width);
        float ry = (float)(rig.MainEyeRy * imageRect.Height);
        canvas.DrawOval(
            imageRect.Left + (float)(rig.MainLeftEyeX * imageRect.Width),
            imageRect.Top + (float)(rig.MainLeftEyeY * imageRect.Height),
            rx,
            ry,
            eyePaint);
        canvas.DrawOval(
            imageRect.Left + (float)(rig.MainRightEyeX * imageRect.Width),
            imageRect.Top + (float)(rig.MainRightEyeY * imageRect.Height),
            rx,
            ry,
            eyePaint);
    }

    private static void DrawCrosshair(SKCanvas canvas, SKRect imageRect, double nx, double ny, SKColor color)
    {
        float x = imageRect.Left + (float)(nx * imageRect.Width);
        float y = imageRect.Top + (float)(ny * imageRect.Height);

        using var paint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.5f,
            IsAntialias = true
        };

        canvas.DrawCircle(x, y, 4f, paint);
        canvas.DrawLine(x - 7f, y, x + 7f, y, paint);
        canvas.DrawLine(x, y - 7f, x, y + 7f, paint);
    }
}
