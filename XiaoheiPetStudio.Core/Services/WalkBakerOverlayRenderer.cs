using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Renders checkerboard backdrops, source character previews, bone pin handles, grid overlays,
/// eye socket guides, and baked walk_sheet.png strip previews for the Walk Cycle Baker tab.
/// </summary>
public sealed class WalkBakerOverlayRenderer
{
    private const int CheckerTileSize = 16;
    private const float PinRadiusPx = 7.5f;
    private const float LabelTextSize = 11.5f;
    private const float LabelPadX = 5f;
    private const float LabelPadY = 2.5f;

    private static readonly SKColor DarkCheckerPrimary = new(0x28, 0x27, 0x30);
    private static readonly SKColor DarkCheckerSecondary = new(0x32, 0x31, 0x3C);
    private static readonly SKColor LightCheckerPrimary = new(0xE8, 0xE8, 0xEC);
    private static readonly SKColor LightCheckerSecondary = new(0xD4, 0xD4, 0xDC);
    private static readonly SKColor LabelBackdropColor = new(0x14, 0x13, 0x1A, 0xDC);
    private static readonly SKColor PinDarkOutlineColor = new(0x16, 0x15, 0x1C);
    private static readonly SKTypeface LabelTypeface = SKTypeface.FromFamilyName("Segoe UI");

    public SKRect RenderSourceCanvas(
        SKCanvas canvas,
        int width,
        int height,
        bool darkBackdrop,
        SKBitmap? sourceBitmap,
        WalkBakeMode mode,
        WalkBoneRig boneRig,
        WalkEyeSocketSpec eyeSockets,
        bool showEyeSockets,
        int gridColumns,
        int gridRows,
        float padding)
    {
        DrawCheckerboard(canvas, width, height, darkBackdrop);

        if (sourceBitmap is null)
        {
            return SKRect.Empty;
        }

        SKRect drawRect = ComputeFitRect(sourceBitmap.Width, sourceBitmap.Height, width, height, padding);
        using var bitmapPaint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };
        canvas.DrawBitmap(sourceBitmap, drawRect, bitmapPaint);

        if (mode == WalkBakeMode.SheetImport)
        {
            DrawGridOverlay(canvas, drawRect, gridColumns, gridRows);
        }
        else
        {
            DrawBonePinsOverlay(canvas, drawRect, boneRig);
        }

        if (showEyeSockets)
        {
            DrawEyeSocketsOverlay(canvas, drawRect, eyeSockets);
        }

        return drawRect;
    }

    public void RenderBakedStripCanvas(
        SKCanvas canvas,
        int width,
        int height,
        bool darkBackdrop,
        WalkBakeResult? baked)
    {
        DrawCheckerboard(canvas, width, height, darkBackdrop);

        if (baked is null)
        {
            return;
        }

        SKRect drawRect = ComputeFitRect(baked.SheetBitmap.Width, baked.SheetBitmap.Height, width, height, 10f);
        using var bitmapPaint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };
        canvas.DrawBitmap(baked.SheetBitmap, drawRect, bitmapPaint);

        using var dividerPaint = new SKPaint
        {
            Color = new SKColor(0x66, 0xA8, 0x88, 180),
            StrokeWidth = 1f,
            Style = SKPaintStyle.Stroke
        };
        canvas.DrawRect(drawRect, dividerPaint);

        int frames = Math.Max(1, baked.Config.FrameCount);
        float cellWidth = drawRect.Width / frames;
        for (int i = 1; i < frames; i++)
        {
            float x = drawRect.Left + (i * cellWidth);
            canvas.DrawLine(x, drawRect.Top, x, drawRect.Bottom, dividerPaint);
        }
    }

    private static void DrawGridOverlay(SKCanvas canvas, SKRect rect, int columns, int rows)
    {
        int safeCols = Math.Max(1, columns);
        int safeRows = Math.Max(1, rows);

        using var linePaint = new SKPaint
        {
            Color = new SKColor(0x4E, 0xC9, 0xB0, 210),
            StrokeWidth = 1.5f,
            Style = SKPaintStyle.Stroke
        };

        canvas.DrawRect(rect, linePaint);

        for (int col = 1; col < safeCols; col++)
        {
            float x = rect.Left + (rect.Width * col / safeCols);
            canvas.DrawLine(x, rect.Top, x, rect.Bottom, linePaint);
        }

        for (int row = 1; row < safeRows; row++)
        {
            float y = rect.Top + (rect.Height * row / safeRows);
            canvas.DrawLine(rect.Left, y, rect.Right, y, linePaint);
        }
    }

    private static void DrawBonePinsOverlay(SKCanvas canvas, SKRect rect, WalkBoneRig boneRig)
    {
        DrawPin(canvas, rect, boneRig.Head, new SKColor(0xF5, 0xC5, 0x42), "Đầu", 12f, -8f);
        DrawPin(canvas, rect, boneRig.Tail, new SKColor(0xB4, 0x7A, 0xF0), "Đuôi", 12f, -8f);
        DrawPin(canvas, rect, boneRig.FrontLeftLeg, new SKColor(0xF0, 0x8A, 0x4B), "Trước 1", -24f, 22f);
        DrawPin(canvas, rect, boneRig.FrontRightLeg, new SKColor(0x66, 0xC7, 0x7A), "Trước 2", 10f, 22f);
        DrawPin(canvas, rect, boneRig.BackLeftLeg, new SKColor(0x66, 0xC7, 0x7A), "Sau 1", 10f, 22f);
        DrawPin(canvas, rect, boneRig.BackRightLeg, new SKColor(0xF0, 0x8A, 0x4B), "Sau 2", -28f, 22f);
    }

    private static void DrawPin(
        SKCanvas canvas,
        SKRect rect,
        WalkNormalizedPoint normalized,
        SKColor fillColor,
        string label,
        float labelOffsetX,
        float labelOffsetY)
    {
        float cx = rect.Left + (float)(normalized.X * rect.Width);
        float cy = rect.Top + (float)(normalized.Y * rect.Height);

        using var fillPaint = new SKPaint
        {
            Color = fillColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        using var outerOutlinePaint = new SKPaint
        {
            Color = PinDarkOutlineColor,
            StrokeWidth = 3.5f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };
        using var innerStrokePaint = new SKPaint
        {
            Color = SKColors.White,
            StrokeWidth = 1.6f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        canvas.DrawCircle(cx, cy, PinRadiusPx, outerOutlinePaint);
        canvas.DrawCircle(cx, cy, PinRadiusPx, fillPaint);
        canvas.DrawCircle(cx, cy, PinRadiusPx - 1f, innerStrokePaint);

        DrawLabelPill(canvas, new SKPoint(cx + labelOffsetX, cy + labelOffsetY), label, fillColor);
    }

    private static void DrawLabelPill(SKCanvas canvas, SKPoint anchor, string text, SKColor accentColor)
    {
        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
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
            Color = accentColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.2f,
            IsAntialias = true
        };

        canvas.DrawRoundRect(bgRect, 4f, 4f, bgPaint);
        canvas.DrawRoundRect(bgRect, 4f, 4f, borderPaint);
        canvas.DrawText(text, anchor.X, anchor.Y, textPaint);
    }

    private static void DrawEyeSocketsOverlay(SKCanvas canvas, SKRect rect, WalkEyeSocketSpec eyeSockets)
    {
        using var eyePaint = new SKPaint
        {
            Color = new SKColor(0x4D, 0xB6, 0xFF, 230),
            StrokeWidth = 2f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true
        };

        float rx = (float)(eyeSockets.Rx * rect.Width);
        float ry = (float)(eyeSockets.Ry * rect.Height);

        float lx = rect.Left + (float)(eyeSockets.LeftX * rect.Width);
        float ly = rect.Top + (float)(eyeSockets.LeftY * rect.Height);
        canvas.DrawOval(lx, ly, rx, ry, eyePaint);

        float rEyeX = rect.Left + (float)(eyeSockets.RightX * rect.Width);
        float rEyeY = rect.Top + (float)(eyeSockets.RightY * rect.Height);
        canvas.DrawOval(rEyeX, rEyeY, rx, ry, eyePaint);
    }

    private static SKRect ComputeFitRect(int srcWidth, int srcHeight, int canvasWidth, int canvasHeight, float padding)
    {
        float availableWidth = Math.Max(1f, canvasWidth - (padding * 2f));
        float availableHeight = Math.Max(1f, canvasHeight - (padding * 2f));
        float scale = Math.Min(availableWidth / srcWidth, availableHeight / srcHeight);
        float drawWidth = srcWidth * scale;
        float drawHeight = srcHeight * scale;
        float left = (canvasWidth - drawWidth) / 2f;
        float top = (canvasHeight - drawHeight) / 2f;
        return new SKRect(left, top, left + drawWidth, top + drawHeight);
    }

    private static void DrawCheckerboard(SKCanvas canvas, int width, int height, bool darkBackdrop)
    {
        SKColor primary = darkBackdrop ? DarkCheckerPrimary : LightCheckerPrimary;
        SKColor secondary = darkBackdrop ? DarkCheckerSecondary : LightCheckerSecondary;

        canvas.Clear(primary);
        using var paint = new SKPaint
        {
            Color = secondary,
            Style = SKPaintStyle.Fill
        };

        for (int y = 0; y < height; y += CheckerTileSize)
        {
            int rowIndex = y / CheckerTileSize;
            for (int x = 0; x < width; x += CheckerTileSize)
            {
                int colIndex = x / CheckerTileSize;
                if (((rowIndex + colIndex) % 2) == 1)
                {
                    canvas.DrawRect(x, y, CheckerTileSize, CheckerTileSize, paint);
                }
            }
        }
    }
}
