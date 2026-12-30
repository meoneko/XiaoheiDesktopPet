using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Performs 3-step pre-synthesis normalization on extracted Grid Sheet cells:
/// 1) Content-aware cell isolation (stripping stray neighbor-cell bleed),
/// 2) Per-frame torso/silhouette scale normalization, and
/// 3) Fixed anatomical Anchor Point alignment onto a uniform working canvas.
/// </summary>
public sealed class GridSheetPreNormalizer
{
    private const int BorderBleedMarginPx = 3;
    private const double MaxBleedAreaRatio = 0.25;
    private const int MinSpeckleAreaPx = 12;
    private const int WorkingPaddingPx = 8;
    private const int MinWorkingCanvasSizePx = 32;
    private const double MinScaleFactor = 0.5;
    private const double MaxScaleFactor = 2.0;

    /// <summary>
    /// Runs all three pre-normalization steps and returns aligned, uniform-scale,
    /// same-sized RGBA bitmaps alongside the exact working-canvas Anchor Point.
    /// </summary>
    public NormalizedGridCellSet NormalizeCells(
        IReadOnlyList<SKBitmap> cleanedCells,
        WalkNormalizedPoint anchorPoint,
        byte alphaCutoff,
        IReadOnlyList<GridFrameLandmarks>? landmarks = null)
    {
        ArgumentNullException.ThrowIfNull(cleanedCells);

        if (cleanedCells.Count == 0)
        {
            throw new ArgumentException("At least one cell is required.", nameof(cleanedCells));
        }

        WalkNormalizedPoint clampedAnchor = anchorPoint.Clamp();
        var isolatedCells = new List<SKBitmap>(cleanedCells.Count);
        try
        {
            var scales = new double[cleanedCells.Count];
            var anchors = new SKPoint[cleanedCells.Count];
            var bounds = new SKRect[cleanedCells.Count];

            for (int i = 0; i < cleanedCells.Count; i++)
            {
                SKBitmap isolated = IsolatePrimaryCharacter(cleanedCells[i], alphaCutoff);
                isolatedCells.Add(isolated);

                (double scale, SKPoint anchor, SKRect contentBounds) = MeasureSilhouetteAndAnchor(
                    isolated,
                    clampedAnchor,
                    alphaCutoff,
                    (landmarks is not null) && (i < landmarks.Count) ? landmarks[i] : null);

                scales[i] = scale;
                anchors[i] = anchor;
                bounds[i] = contentBounds;
            }

            double referenceScale = ComputeMedian(scales);
            float[] scaleFactors = new float[cleanedCells.Count];
            float maxLeft = 1f;
            float maxRight = 1f;
            float maxTop = 1f;
            float maxBottom = 1f;

            for (int i = 0; i < cleanedCells.Count; i++)
            {
                double rawFactor = scales[i] > 1e-3 ? referenceScale / scales[i] : 1.0;
                float factor = (float)Math.Clamp(rawFactor, MinScaleFactor, MaxScaleFactor);
                scaleFactors[i] = factor;

                SKRect b = bounds[i];
                SKPoint a = anchors[i];
                maxLeft = Math.Max(maxLeft, (a.X - b.Left) * factor);
                maxRight = Math.Max(maxRight, (b.Right - a.X) * factor);
                maxTop = Math.Max(maxTop, (a.Y - b.Top) * factor);
                maxBottom = Math.Max(maxBottom, (b.Bottom - a.Y) * factor);
            }

            int workWidth = Math.Max(
                MinWorkingCanvasSizePx,
                (int)Math.Ceiling(maxLeft + maxRight) + (WorkingPaddingPx * 2));
            int workHeight = Math.Max(
                MinWorkingCanvasSizePx,
                (int)Math.Ceiling(maxTop + maxBottom) + (WorkingPaddingPx * 2));
            float targetAnchorX = WorkingPaddingPx + maxLeft;
            float targetAnchorY = WorkingPaddingPx + maxTop;

            var normalized = new List<SKBitmap>(cleanedCells.Count);
            List<GridFrameLandmarks>? normalizedLandmarks = landmarks is not null
                ? new List<GridFrameLandmarks>(cleanedCells.Count)
                : null;
            try
            {
                for (int i = 0; i < isolatedCells.Count; i++)
                {
                    float factor = scaleFactors[i];
                    SKRect src = bounds[i];
                    SKPoint anchor = anchors[i];

                    float destLeft = targetAnchorX - ((anchor.X - src.Left) * factor);
                    float destTop = targetAnchorY - ((anchor.Y - src.Top) * factor);
                    var dest = new SKRect(
                        destLeft,
                        destTop,
                        destLeft + (src.Width * factor),
                        destTop + (src.Height * factor));

                    normalized.Add(RenderToWorkingCanvas(isolatedCells[i], src, dest, workWidth, workHeight));

                    if ((normalizedLandmarks is not null) && (landmarks is not null) && (i < landmarks.Count))
                    {
                        normalizedLandmarks.Add(TransformLandmarksToWorkingCanvas(
                            landmarks[i],
                            cleanedCells[i].Width,
                            cleanedCells[i].Height,
                            src,
                            dest,
                            workWidth,
                            workHeight));
                    }
                }

                return new NormalizedGridCellSet(
                    normalized,
                    new SKPoint(targetAnchorX, targetAnchorY),
                    normalizedLandmarks);
            }
            catch
            {
                foreach (SKBitmap bmp in normalized)
                {
                    bmp.Dispose();
                }

                throw;
            }
        }
        finally
        {
            foreach (SKBitmap bmp in isolatedCells)
            {
                bmp.Dispose();
            }
        }
    }

    /// <summary>
    /// Step 1: Strips stray neighbor-cell pixels touching cell boundaries and tiny disconnected
    /// speckles while preserving the primary character silhouette.
    /// </summary>
    public static SKBitmap IsolatePrimaryCharacter(SKBitmap cell, byte alphaCutoff)
    {
        ArgumentNullException.ThrowIfNull(cell);

        int width = cell.Width;
        int height = cell.Height;
        SKColor[] pixels = cell.Pixels;
        int totalPixels = width * height;
        int[] labels = new int[totalPixels];
        var componentAreas = new List<int> { 0 };
        var touchesBorder = new List<bool> { false };
        var queue = new Queue<int>();

        int currentLabel = 0;
        for (int startIdx = 0; startIdx < totalPixels; startIdx++)
        {
            if ((labels[startIdx] != 0) || (pixels[startIdx].Alpha <= alphaCutoff))
            {
                continue;
            }

            currentLabel++;
            int area = 0;
            bool borderHit = false;

            labels[startIdx] = currentLabel;
            queue.Enqueue(startIdx);

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                area++;

                int x = idx % width;
                int y = idx / width;

                if ((x < BorderBleedMarginPx)
                    || (x >= width - BorderBleedMarginPx)
                    || (y < BorderBleedMarginPx)
                    || (y >= height - BorderBleedMarginPx))
                {
                    borderHit = true;
                }

                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = y + dy;
                    if ((ny < 0) || (ny >= height))
                    {
                        continue;
                    }

                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0) && (dy == 0))
                        {
                            continue;
                        }

                        int nx = x + dx;
                        if ((nx < 0) || (nx >= width))
                        {
                            continue;
                        }

                        int nIdx = (ny * width) + nx;
                        if ((labels[nIdx] == 0) && (pixels[nIdx].Alpha > alphaCutoff))
                        {
                            labels[nIdx] = currentLabel;
                            queue.Enqueue(nIdx);
                        }
                    }
                }
            }

            componentAreas.Add(area);
            touchesBorder.Add(borderHit);
        }

        if (currentLabel == 0)
        {
            return cell.Copy();
        }

        int largestLabel = 1;
        int largestArea = componentAreas[1];
        for (int label = 2; label <= currentLabel; label++)
        {
            if (componentAreas[label] > largestArea)
            {
                largestArea = componentAreas[label];
                largestLabel = label;
            }
        }

        bool[] keepLabel = new bool[currentLabel + 1];
        for (int label = 1; label <= currentLabel; label++)
        {
            if (label == largestLabel)
            {
                keepLabel[label] = true;
                continue;
            }

            int area = componentAreas[label];
            bool isBorderBleed = touchesBorder[label] && (area < (largestArea * MaxBleedAreaRatio));
            bool isTinySpeckle = area < MinSpeckleAreaPx;
            keepLabel[label] = !isBorderBleed && !isTinySpeckle;
        }

        var outputPixels = new SKColor[totalPixels];
        for (int i = 0; i < totalPixels; i++)
        {
            int label = labels[i];
            outputPixels[i] = ((label > 0) && keepLabel[label]) ? pixels[i] : SKColors.Transparent;
        }

        var result = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        result.Pixels = outputPixels;
        return result;
    }

    private static (double Scale, SKPoint Anchor, SKRect Bounds) MeasureSilhouetteAndAnchor(
        SKBitmap bitmap,
        WalkNormalizedPoint anchorPoint,
        byte alphaCutoff,
        GridFrameLandmarks? landmarks)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;

        double sumX = 0.0;
        double sumY = 0.0;
        double sumX2 = 0.0;
        double sumY2 = 0.0;
        int count = 0;

        int minX = width;
        int minY = height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x].Alpha <= alphaCutoff)
                {
                    continue;
                }

                count++;
                sumX += x;
                sumY += y;
                sumX2 += (double)x * x;
                sumY2 += (double)y * y;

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

        if (count == 0)
        {
            var fallbackBounds = new SKRect(0, 0, Math.Max(1, width), Math.Max(1, height));
            var fallbackAnchor = new SKPoint(
                (float)(anchorPoint.X * width),
                (float)(anchorPoint.Y * height));
            return (1.0, fallbackAnchor, fallbackBounds);
        }

        double meanX = sumX / count;
        double meanY = sumY / count;
        double stdX = Math.Sqrt(Math.Max(1.0, (sumX2 / count) - (meanX * meanX)));
        double stdY = Math.Sqrt(Math.Max(1.0, (sumY2 / count) - (meanY * meanY)));

        var bounds = new SKRect(minX, minY, maxX + 1, maxY + 1);
        double scale = Math.Sqrt(count);

        SKPoint anchor;
        if (landmarks is not null)
        {
            GridFrameLandmarks clamped = landmarks.Clamp();
            anchor = new SKPoint(
                (float)(clamped.Anchor.X * width),
                (float)(clamped.Anchor.Y * height));
        }
        else
        {
            float ax = (float)(meanX + ((anchorPoint.X - 0.5) * 2.0 * stdX));
            float ay = (float)(meanY + ((anchorPoint.Y - 0.5) * 2.0 * stdY));
            anchor = new SKPoint(ax, ay);
        }

        return (scale, anchor, bounds);
    }

    private static double ComputeMedian(double[] values)
    {
        var sorted = (double[])values.Clone();
        Array.Sort(sorted);
        int mid = sorted.Length / 2;
        if ((sorted.Length % 2) == 1)
        {
            return sorted[mid];
        }

        return (sorted[mid - 1] + sorted[mid]) * 0.5;
    }

    private static GridFrameLandmarks TransformLandmarksToWorkingCanvas(
        GridFrameLandmarks raw,
        int cellWidth,
        int cellHeight,
        SKRect srcBounds,
        SKRect destRect,
        int workWidth,
        int workHeight)
    {
        GridFrameLandmarks clamped = raw.Clamp();
        float scaleX = destRect.Width / Math.Max(1f, srcBounds.Width);
        float scaleY = destRect.Height / Math.Max(1f, srcBounds.Height);

        WalkNormalizedPoint MapPoint(WalkNormalizedPoint pt)
        {
            double px = pt.X * cellWidth;
            double py = pt.Y * cellHeight;
            double wx = destRect.Left + ((px - srcBounds.Left) * scaleX);
            double wy = destRect.Top + ((py - srcBounds.Top) * scaleY);
            return new WalkNormalizedPoint(wx / workWidth, wy / workHeight).Clamp();
        }

        return new GridFrameLandmarks
        {
            Head = MapPoint(clamped.Head),
            Tail = MapPoint(clamped.Tail),
            FrontLeftLeg = MapPoint(clamped.FrontLeftLeg),
            FrontRightLeg = MapPoint(clamped.FrontRightLeg),
            BackLeftLeg = MapPoint(clamped.BackLeftLeg),
            BackRightLeg = MapPoint(clamped.BackRightLeg),
            Anchor = MapPoint(clamped.Anchor)
        };
    }

    private static SKBitmap RenderToWorkingCanvas(
        SKBitmap source,
        SKRect sourceRect,
        SKRect destRect,
        int width,
        int height)
    {
        var surfaceInfo = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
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
        var resultInfo = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(resultInfo);
        using SKPixmap pixmap = result.PeekPixels();
        snapshot.ReadPixels(pixmap, 0, 0);
        return result;
    }
}
