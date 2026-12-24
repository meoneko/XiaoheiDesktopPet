using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Renders alignment guides, draggable part-split lines, bone pivots, and live palette-colored
/// eye sockets on top of the SkiaSharp rigging canvas.
/// </summary>
public sealed class RiggingCanvasOverlayRenderer
{
    private const float PivotRadius = 6.5f;
    private const float SplitHandleRadius = 6f;
    private const float EyeResizeHandleRadius = 4.5f;
    private const float LabelTextSize = 11f;
    private const float LabelPadX = 5f;
    private const float LabelPadY = 2.5f;

    private static readonly SKColor SplitLineColor = new(0x52, 0xD1, 0xFF, 0xD8);
    private static readonly SKColor CenterGuideColor = new(0xA6, 0x8C, 0xFF, 0xC0);
    private static readonly SKColor NeckPivotColor = new(0xFF, 0xC8, 0x57);
    private static readonly SKColor TailPivotColor = new(0xFF, 0x7A, 0x59);
    private static readonly SKColor EarPivotColor = new(0x63, 0xE6, 0xBE);
    private static readonly SKColor HandleOutlineColor = new(0x16, 0x15, 0x1C);
    private static readonly SKColor LabelBackdropColor = new(0x14, 0x13, 0x1A, 0xCC);
    private static readonly SKTypeface LabelTypeface = SKTypeface.FromFamilyName("Segoe UI");

    public void Render(SKCanvas canvas, RiggingCanvasController controller, SKRect imageRect)
    {
        if ((imageRect.Width <= 0f) || (imageRect.Height <= 0f))
        {
            return;
        }

        DrawImageBorder(canvas, imageRect);

        if (controller.ShowSplitGuides)
        {
            DrawSplitGuides(canvas, controller, imageRect);
        }

        if (controller.ShowRigGuides)
        {
            DrawRigGuides(canvas, controller, imageRect);
        }
    }

    private static void DrawImageBorder(SKCanvas canvas, SKRect imageRect)
    {
        using var borderPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x45),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1f,
            IsAntialias = true
        };
        canvas.DrawRect(imageRect, borderPaint);
    }

    private static void DrawSplitGuides(SKCanvas canvas, RiggingCanvasController controller, SKRect imageRect)
    {
        PartSplitBounds bounds = controller.SplitBounds;
        float headY = imageRect.Top + (float)(bounds.HeadBottomY * imageRect.Height);
        float earY = imageRect.Top + (float)(bounds.EarBottomY * imageRect.Height);
        float leftEarX = imageRect.Left + (float)(bounds.LeftEarRightX * imageRect.Width);
        float rightEarX = imageRect.Left + (float)(bounds.RightEarLeftX * imageRect.Width);
        float tailX = imageRect.Left + (float)(bounds.TailSplitX * imageRect.Width);

        using var dashEffect = SKPathEffect.CreateDash(new[] { 6f, 4f }, 0f);
        using var linePaint = new SKPaint
        {
            Color = SplitLineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            PathEffect = dashEffect,
            IsAntialias = true
        };

        canvas.DrawLine(imageRect.Left, headY, imageRect.Right, headY, linePaint);
        canvas.DrawLine(imageRect.Left, earY, imageRect.Right, earY, linePaint);
        canvas.DrawLine(leftEarX, imageRect.Top, leftEarX, earY, linePaint);
        canvas.DrawLine(rightEarX, imageRect.Top, rightEarX, earY, linePaint);
        canvas.DrawLine(tailX, headY, tailX, imageRect.Bottom, linePaint);

        DrawHandle(canvas, controller, RigHandleKind.SplitHeadBottomY, imageRect, SplitHandleRadius, SplitLineColor, "Cắt cổ", 10f, -12f);
        DrawHandle(canvas, controller, RigHandleKind.SplitEarBottomY, imageRect, SplitHandleRadius, SplitLineColor, "Đáy tai", -54f, -12f);
        DrawHandle(canvas, controller, RigHandleKind.SplitLeftEarRightX, imageRect, SplitHandleRadius, SplitLineColor, "Tai trái", -52f, -14f);
        DrawHandle(canvas, controller, RigHandleKind.SplitRightEarLeftX, imageRect, SplitHandleRadius, SplitLineColor, "Tai phải", 8f, -14f);
        DrawHandle(canvas, controller, RigHandleKind.SplitTailX, imageRect, SplitHandleRadius, SplitLineColor, "Cắt đuôi", 10f, -10f);
    }

    private static void DrawRigGuides(SKCanvas canvas, RiggingCanvasController controller, SKRect imageRect)
    {
        CharacterRigConfig rig = controller.RigConfig;

        // Vertical horizontal-center alignment guide.
        float centerX = imageRect.Left + (float)(rig.MainCenterX * imageRect.Width);
        using (var dashEffect = SKPathEffect.CreateDash(new[] { 4f, 4f }, 0f))
        using (var centerPaint = new SKPaint
        {
            Color = CenterGuideColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            PathEffect = dashEffect,
            IsAntialias = true
        })
        {
            canvas.DrawLine(centerX, imageRect.Top, centerX, imageRect.Bottom, centerPaint);
        }

        DrawEyeSocketPreview(canvas, controller, imageRect, isLeftEye: true);
        DrawEyeSocketPreview(canvas, controller, imageRect, isLeftEye: false);

        DrawHandle(canvas, controller, RigHandleKind.MainCenterX, imageRect, PivotRadius, CenterGuideColor, "Trục giữa", 10f, -4f);
        DrawPivotPin(canvas, controller.GetHandleCanvasPoint(RigHandleKind.NeckPivot, imageRect), NeckPivotColor, "Khớp cổ");
        DrawPivotPin(canvas, controller.GetHandleCanvasPoint(RigHandleKind.TailPivot, imageRect), TailPivotColor, "Gốc đuôi");
        DrawPivotPin(canvas, controller.GetHandleCanvasPoint(RigHandleKind.EarLeftPivot, imageRect), EarPivotColor, "Khớp tai T");
        DrawPivotPin(canvas, controller.GetHandleCanvasPoint(RigHandleKind.EarRightPivot, imageRect), EarPivotColor, "Khớp tai P");
    }

    private static void DrawEyeSocketPreview(
        SKCanvas canvas,
        RiggingCanvasController controller,
        SKRect imageRect,
        bool isLeftEye)
    {
        CharacterRigConfig rig = controller.RigConfig;
        RigHandleKind centerHandle = isLeftEye ? RigHandleKind.MainLeftEyeCenter : RigHandleKind.MainRightEyeCenter;
        RigHandleKind radiusHandle = isLeftEye ? RigHandleKind.MainLeftEyeRadius : RigHandleKind.MainRightEyeRadius;

        SKPoint center = controller.GetHandleCanvasPoint(centerHandle, imageRect);
        float rx = (float)(rig.MainEyeRx * imageRect.Width);
        float ry = (float)(rig.MainEyeRy * imageRect.Height);

        SKColor eyelidColor = ParseColorOrDefault(rig.EyelidColorHex, new SKColor(0x2A, 0x27, 0x2D));
        SKColor irisColor = ParseColorOrDefault(rig.IrisColorHex, new SKColor(0x2C, 0x29, 0x2F));
        SKColor pupilColor = ParseColorOrDefault(rig.PupilColorHex, new SKColor(0x14, 0x12, 0x18));
        SKColor blushColor = ParseColorOrDefault(rig.BlushColorHex, new SKColor(0xFF, 0x8F, 0xA3));

        // Cheek blush oval below each eye socket.
        using (var blushPaint = new SKPaint
        {
            Color = blushColor.WithAlpha(115),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        })
        {
            canvas.DrawOval(center.X, center.Y + (ry * 1.35f), rx * 0.72f, ry * 0.38f, blushPaint);
        }

        // Sclera preview + iris + pupil.
        using (var scleraPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0xAA),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        })
        {
            canvas.DrawOval(center.X, center.Y, rx, ry, scleraPaint);
        }

        using (var irisPaint = new SKPaint
        {
            Color = irisColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        })
        {
            canvas.DrawOval(center.X, center.Y, rx * 0.62f, ry * 0.70f, irisPaint);
        }

        using (var pupilPaint = new SKPaint
        {
            Color = pupilColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        })
        {
            canvas.DrawOval(center.X, center.Y, rx * 0.34f, ry * 0.42f, pupilPaint);
        }

        // Upper eyelid contour preview.
        using (var eyelidPaint = new SKPaint
        {
            Color = eyelidColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.4f,
            IsAntialias = true
        })
        {
            var eyeBounds = new SKRect(center.X - rx, center.Y - ry, center.X + rx, center.Y + ry);
            canvas.DrawArc(eyeBounds, 200f, 140f, useCenter: false, eyelidPaint);
        }

        DrawHandleDot(canvas, center, 4f, SKColors.White);
        DrawHandle(canvas, controller, radiusHandle, imageRect, EyeResizeHandleRadius, NeckPivotColor, "Cỡ mắt", 8f, 6f);
        DrawLabelPill(canvas, new SKPoint(center.X - 18f, center.Y - ry - 14f), isLeftEye ? "Mắt T" : "Mắt P", SKColors.White);
    }

    private static void DrawHandle(
        SKCanvas canvas,
        RiggingCanvasController controller,
        RigHandleKind handle,
        SKRect imageRect,
        float radius,
        SKColor fillColor,
        string? label = null,
        float labelOffsetX = 10f,
        float labelOffsetY = -10f)
    {
        SKPoint point = controller.GetHandleCanvasPoint(handle, imageRect);
        DrawHandleDot(canvas, point, radius, fillColor);
        if (!string.IsNullOrEmpty(label))
        {
            DrawLabelPill(canvas, new SKPoint(point.X + labelOffsetX, point.Y + labelOffsetY), label, fillColor);
        }
    }

    private static void DrawPivotPin(SKCanvas canvas, SKPoint center, SKColor fillColor, string label)
    {
        DrawHandleDot(canvas, center, PivotRadius, fillColor);
        using var crossPaint = new SKPaint
        {
            Color = HandleOutlineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.4f,
            IsAntialias = true
        };
        canvas.DrawLine(center.X - 3.5f, center.Y, center.X + 3.5f, center.Y, crossPaint);
        canvas.DrawLine(center.X, center.Y - 3.5f, center.X, center.Y + 3.5f, crossPaint);
        DrawLabelPill(canvas, new SKPoint(center.X + 10f, center.Y - 8f), label, fillColor);
    }

    private static void DrawLabelPill(SKCanvas canvas, SKPoint anchor, string text, SKColor accentColor)
    {
        using var textPaint = new SKPaint
        {
            Color = accentColor,
            TextSize = LabelTextSize,
            Typeface = LabelTypeface,
            IsAntialias = true,
            SubpixelText = true
        };

        float textWidth = textPaint.MeasureText(text);
        var bgRect = new SKRect(
            anchor.X - LabelPadX,
            anchor.Y - LabelTextSize - LabelPadY,
            anchor.X + textWidth + LabelPadX,
            anchor.Y + LabelPadY + 2f);

        using var bgPaint = new SKPaint
        {
            Color = LabelBackdropColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        using var borderPaint = new SKPaint
        {
            Color = accentColor.WithAlpha(130),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1f,
            IsAntialias = true
        };

        canvas.DrawRoundRect(bgRect, 4f, 4f, bgPaint);
        canvas.DrawRoundRect(bgRect, 4f, 4f, borderPaint);
        canvas.DrawText(text, anchor.X, anchor.Y, textPaint);
    }

    private static void DrawHandleDot(SKCanvas canvas, SKPoint center, float radius, SKColor fillColor)
    {
        using var fillPaint = new SKPaint
        {
            Color = fillColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        using var strokePaint = new SKPaint
        {
            Color = HandleOutlineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            IsAntialias = true
        };
        canvas.DrawCircle(center, radius, fillPaint);
        canvas.DrawCircle(center, radius, strokePaint);
    }

    private static SKColor ParseColorOrDefault(string hex, SKColor fallback)
    {
        return SKColor.TryParse(hex, out SKColor parsed) ? parsed : fallback;
    }
}
