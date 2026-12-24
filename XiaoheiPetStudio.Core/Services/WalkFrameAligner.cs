using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Aligns individual walk frames to a shared foot baseline and horizontal center inside uniform
/// cells, and packs aligned frames into a horizontal walk_sheet.png strip.
/// </summary>
public sealed class WalkFrameAligner
{
    private const int DefaultHorizontalMarginPx = 6;
    private const int DefaultTopMarginPx = 6;
    private const int DefaultBottomBaselineMarginPx = 4;

    /// <summary>
    /// Computes uniform scaling across all frames, aligns each frame's bottom opaque pixel to the
    /// cell baseline and centers it horizontally, returning one <see cref="WalkAlignedFrame"/> per input.
    /// </summary>
    public IReadOnlyList<WalkAlignedFrame> AlignFrames(
        IReadOnlyList<SKBitmap> frames,
        int frameWidth,
        int frameHeight,
        byte alphaCutoff)
    {
        ArgumentNullException.ThrowIfNull(frames);

        if (frames.Count == 0)
        {
            throw new ArgumentException("At least one frame is required.", nameof(frames));
        }

        if ((frameWidth <= 0) || (frameHeight <= 0))
        {
            throw new ArgumentException("Frame dimensions must be positive.");
        }

        var boundsList = new SKRect[frames.Count];
        float maxContentWidth = 1f;
        float maxContentHeight = 1f;

        for (int i = 0; i < frames.Count; i++)
        {
            SKRect contentBounds = MeasureContentBounds(frames[i], alphaCutoff);
            boundsList[i] = contentBounds;
            maxContentWidth = Math.Max(maxContentWidth, contentBounds.Width);
            maxContentHeight = Math.Max(maxContentHeight, contentBounds.Height);
        }

        (int horizontalMargin, int topMargin, int bottomMargin) = ComputeFrameMargins(frameWidth, frameHeight);

        float usableWidth = Math.Max(1f, frameWidth - (horizontalMargin * 2));
        float usableHeight = Math.Max(1f, frameHeight - topMargin - bottomMargin);
        float uniformScale = Math.Min(usableWidth / maxContentWidth, usableHeight / maxContentHeight);
        float baselineY = frameHeight - bottomMargin;

        var aligned = new List<WalkAlignedFrame>(frames.Count);
        try
        {
            for (int i = 0; i < frames.Count; i++)
            {
                SKRect srcBounds = boundsList[i];
                float destWidth = srcBounds.Width * uniformScale;
                float destHeight = srcBounds.Height * uniformScale;
                float destLeft = (frameWidth - destWidth) / 2f;
                float destTop = baselineY - destHeight;
                var destRect = new SKRect(destLeft, destTop, destLeft + destWidth, baselineY);

                SKBitmap cellBitmap = RenderAlignedCell(frames[i], srcBounds, destRect, frameWidth, frameHeight);
                aligned.Add(new WalkAlignedFrame(cellBitmap, srcBounds, destRect, uniformScale: uniformScale));
            }

            return aligned;
        }
        catch
        {
            DisposeAlignedFrames(aligned);
            throw;
        }
    }

    /// <summary>
    /// Computes uniform scaling across all frames and locks each frame horizontally and vertically
    /// around its fixed anatomical <paramref name="anchorPoints"/> so the torso never sways when
    /// limbs or tail extend.
    /// </summary>
    public IReadOnlyList<WalkAlignedFrame> AlignFramesToAnchor(
        IReadOnlyList<SKBitmap> frames,
        IReadOnlyList<SKPoint> anchorPoints,
        int frameWidth,
        int frameHeight,
        byte alphaCutoff,
        out float uniformScale)
    {
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(anchorPoints);

        if (frames.Count == 0)
        {
            throw new ArgumentException("At least one frame is required.", nameof(frames));
        }

        if (anchorPoints.Count != frames.Count)
        {
            throw new ArgumentException("Anchor point count must match frame count.", nameof(anchorPoints));
        }

        if ((frameWidth <= 0) || (frameHeight <= 0))
        {
            throw new ArgumentException("Frame dimensions must be positive.");
        }

        var boundsList = new SKRect[frames.Count];
        float maxLeftExtent = 1f;
        float maxRightExtent = 1f;
        float maxTopExtent = 1f;
        float maxBottomExtent = 1f;

        for (int i = 0; i < frames.Count; i++)
        {
            SKRect contentBounds = MeasureContentBounds(frames[i], alphaCutoff);
            boundsList[i] = contentBounds;
            SKPoint anchor = anchorPoints[i];

            maxLeftExtent = Math.Max(maxLeftExtent, anchor.X - contentBounds.Left);
            maxRightExtent = Math.Max(maxRightExtent, contentBounds.Right - anchor.X);
            maxTopExtent = Math.Max(maxTopExtent, anchor.Y - contentBounds.Top);
            maxBottomExtent = Math.Max(maxBottomExtent, contentBounds.Bottom - anchor.Y);
        }

        (int horizontalMargin, int topMargin, int bottomMargin) = ComputeFrameMargins(frameWidth, frameHeight);

        float usableWidth = Math.Max(1f, frameWidth - (horizontalMargin * 2));
        float usableHeight = Math.Max(1f, frameHeight - topMargin - bottomMargin);
        float totalSpanWidth = Math.Max(1f, maxLeftExtent + maxRightExtent);
        float totalSpanHeight = Math.Max(1f, maxTopExtent + maxBottomExtent);

        uniformScale = Math.Min(usableWidth / totalSpanWidth, usableHeight / totalSpanHeight);

        float scaledWidth = totalSpanWidth * uniformScale;
        float targetAnchorX = horizontalMargin + ((usableWidth - scaledWidth) * 0.5f) + (maxLeftExtent * uniformScale);
        float baselineY = frameHeight - bottomMargin;
        float targetAnchorY = baselineY - (maxBottomExtent * uniformScale);
        var fixedAnchorInCell = new SKPoint(targetAnchorX, targetAnchorY);

        var aligned = new List<WalkAlignedFrame>(frames.Count);
        try
        {
            for (int i = 0; i < frames.Count; i++)
            {
                SKRect srcBounds = boundsList[i];
                SKPoint anchor = anchorPoints[i];

                float destLeft = targetAnchorX - ((anchor.X - srcBounds.Left) * uniformScale);
                float destTop = targetAnchorY - ((anchor.Y - srcBounds.Top) * uniformScale);
                float destWidth = srcBounds.Width * uniformScale;
                float destHeight = srcBounds.Height * uniformScale;
                var destRect = new SKRect(destLeft, destTop, destLeft + destWidth, destTop + destHeight);

                SKBitmap cellBitmap = RenderAlignedCell(frames[i], srcBounds, destRect, frameWidth, frameHeight);
                aligned.Add(new WalkAlignedFrame(
                    cellBitmap,
                    srcBounds,
                    destRect,
                    fixedAnchorInCell,
                    uniformScale));
            }

            return aligned;
        }
        catch
        {
            DisposeAlignedFrames(aligned);
            throw;
        }
    }

    /// <summary>
    /// Packs aligned uniform cells left-to-right into a single horizontal strip bitmap.
    /// </summary>
    public SKBitmap PackHorizontalStrip(
        IReadOnlyList<WalkAlignedFrame> alignedFrames,
        int frameWidth,
        int frameHeight)
    {
        ArgumentNullException.ThrowIfNull(alignedFrames);

        if (alignedFrames.Count == 0)
        {
            throw new ArgumentException("At least one aligned frame is required.", nameof(alignedFrames));
        }

        int stripWidth = alignedFrames.Count * frameWidth;
        var surfaceInfo = new SKImageInfo(stripWidth, frameHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(surfaceInfo);
        surface.Canvas.Clear(SKColors.Transparent);

        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };

        for (int i = 0; i < alignedFrames.Count; i++)
        {
            using SKImage cellImage = SKImage.FromBitmap(alignedFrames[i].CellBitmap);
            var dest = new SKRect(i * frameWidth, 0, (i + 1) * frameWidth, frameHeight);
            surface.Canvas.DrawImage(cellImage, dest, paint);
        }

        surface.Canvas.Flush();

        using SKImage snapshot = surface.Snapshot();
        var resultInfo = new SKImageInfo(stripWidth, frameHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(resultInfo);
        using SKPixmap pixmap = result.PeekPixels();
        snapshot.ReadPixels(pixmap, 0, 0);
        return result;
    }

    /// <summary>
    /// Computes the tight opaque bounding box of a bitmap using the given alpha threshold.
    /// </summary>
    public static SKRect MeasureContentBounds(SKBitmap bitmap, byte alphaCutoff)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;

        int minX = width;
        int minY = height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x].Alpha > alphaCutoff)
                {
                    if (x < minX)
                    {
                        minX = x;
                    }

                    if (x > maxX)
                    {
                        maxX = x;
                    }

                    if (y < minY)
                    {
                        minY = y;
                    }

                    if (y > maxY)
                    {
                        maxY = y;
                    }
                }
            }
        }

        if ((maxX < minX) || (maxY < minY))
        {
            return new SKRect(0, 0, Math.Max(1, width), Math.Max(1, height));
        }

        return new SKRect(minX, minY, maxX + 1, maxY + 1);
    }

    private static (int Horizontal, int Top, int Bottom) ComputeFrameMargins(int frameWidth, int frameHeight)
    {
        int horizontalMargin = Math.Min(DefaultHorizontalMarginPx, Math.Max(0, (frameWidth - 2) / 4));
        int topMargin = Math.Min(DefaultTopMarginPx, Math.Max(0, (frameHeight - 2) / 4));
        int bottomMargin = Math.Min(DefaultBottomBaselineMarginPx, Math.Max(0, (frameHeight - 2) / 4));
        return (horizontalMargin, topMargin, bottomMargin);
    }

    private static void DisposeAlignedFrames(List<WalkAlignedFrame> aligned)
    {
        foreach (WalkAlignedFrame frame in aligned)
        {
            frame.Dispose();
        }
    }

    private static SKBitmap RenderAlignedCell(
        SKBitmap source,
        SKRect sourceRect,
        SKRect destRect,
        int frameWidth,
        int frameHeight)
    {
        var surfaceInfo = new SKImageInfo(frameWidth, frameHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(surfaceInfo);
        surface.Canvas.Clear(SKColors.Transparent);

        using SKImage sourceImage = SKImage.FromBitmap(source);
        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };
        surface.Canvas.DrawImage(sourceImage, sourceRect, destRect, paint);
        surface.Canvas.Flush();

        using SKImage snapshot = surface.Snapshot();
        var resultInfo = new SKImageInfo(frameWidth, frameHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(resultInfo);
        using SKPixmap pixmap = result.PeekPixels();
        snapshot.ReadPixels(pixmap, 0, 0);
        return result;
    }
}
