using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Computes Tier-2 pixel-level walk smoothness metrics (<c>bodyAnchorJitter</c>,
/// <c>baselineJitter</c>, <c>loopSeam</c> C0/C1, <c>flickerScore</c>, <c>maskIoU</c>,
/// and <c>flickerMap</c>) on a baked horizontal walk sprite strip.
/// </summary>
public sealed class WalkPixelMetricsAnalyzer
{
    private const double TorsoMatchHalfWidthRatio = 0.13;
    private const double TorsoMatchHalfHeightRatio = 0.16;
    private const int TorsoSearchRadiusX = 10;
    private const int TorsoSearchRadiusY = 6;
    private const int TorsoSampleStep = 2;
    private const double MaxAlphaSecondDiff = 510.0;
    private const double C1SeamWeight = 0.5;
    private const int FlickerMapGridSize = 8;

    public WalkTier2Metrics Compute(
        SKBitmap walkStrip,
        int frameCount,
        int frameWidth,
        int frameHeight,
        WalkNormalizedPoint anchorPoint,
        byte alphaCutoff = 16)
    {
        ArgumentNullException.ThrowIfNull(walkStrip);

        if ((frameCount <= 0) || (frameWidth <= 0) || (frameHeight <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(frameCount), "Frame dimensions and count must be positive.");
        }

        SKColor[] pixels = walkStrip.Pixels;
        int stripWidth = walkStrip.Width;

        double baselineJitter = ComputeBaselineRange(pixels, stripWidth, frameCount, frameWidth, frameHeight, alphaCutoff);
        double bodyAnchorJitter = ComputeTorsoTemplateJitter(
            pixels,
            stripWidth,
            frameCount,
            frameWidth,
            frameHeight,
            anchorPoint);

        (double loopSeam, double loopSeamC0, double loopSeamC1, double maskIoU) = ComputeSeamAndIoU(
            pixels,
            stripWidth,
            frameCount,
            frameWidth,
            frameHeight,
            alphaCutoff);

        float[] heatmap = ComputeFlickerHeatmapCore(
            pixels,
            stripWidth,
            frameCount,
            frameWidth,
            frameHeight,
            out double flickerScore);
        double[] flickerMap = DownsampleFlickerMap(heatmap, frameWidth, frameHeight, FlickerMapGridSize);

        return new WalkTier2Metrics
        {
            BodyAnchorJitter = Math.Round(bodyAnchorJitter, 4),
            BaselineJitter = Math.Round(baselineJitter, 4),
            LoopSeam = Math.Round(loopSeam, 4),
            LoopSeamC0 = Math.Round(loopSeamC0, 4),
            LoopSeamC1 = Math.Round(loopSeamC1, 4),
            FlickerScore = Math.Round(flickerScore, 4),
            MaskIoU = Math.Round(maskIoU, 4),
            FlickerMap = flickerMap
        };
    }

    public float[] ComputeFlickerHeatmap(
        SKBitmap walkStrip,
        int frameCount,
        int frameWidth,
        int frameHeight)
    {
        ArgumentNullException.ThrowIfNull(walkStrip);

        return ComputeFlickerHeatmapCore(
            walkStrip.Pixels,
            walkStrip.Width,
            frameCount,
            frameWidth,
            frameHeight,
            out _);
    }

    private static double ComputeBaselineRange(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight,
        byte alphaCutoff)
    {
        double minY = double.MaxValue;
        double maxY = double.MinValue;

        for (int f = 0; f < frameCount; f++)
        {
            int offsetX = f * frameWidth;
            int bottomY = -1;

            for (int y = frameHeight - 1; (y >= 0) && (bottomY < 0); y--)
            {
                int rowStart = (y * stripWidth) + offsetX;
                for (int x = 0; x < frameWidth; x++)
                {
                    if (pixels[rowStart + x].Alpha > alphaCutoff)
                    {
                        bottomY = y;
                        break;
                    }
                }
            }

            double val = bottomY >= 0 ? bottomY : frameHeight - 1;
            minY = Math.Min(minY, val);
            maxY = Math.Max(maxY, val);
        }

        return maxY - minY;
    }

    /// <summary>
    /// Tracks torso translation across frames via 2D RGBA template matching with parabolic
    /// sub-pixel refinement over a torso window centered on AnchorPoint.
    /// </summary>
    private static double ComputeTorsoTemplateJitter(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight,
        WalkNormalizedPoint anchorPoint)
    {
        if (frameCount < 2)
        {
            return 0.0;
        }

        int searchX = Math.Min(TorsoSearchRadiusX, Math.Max(1, frameWidth / 8));
        int searchY = Math.Min(TorsoSearchRadiusY, Math.Max(1, frameHeight / 10));

        int halfW = Math.Max(4, (int)Math.Round(frameWidth * TorsoMatchHalfWidthRatio));
        int halfH = Math.Max(4, (int)Math.Round(frameHeight * TorsoMatchHalfHeightRatio));
        int centerX = (int)Math.Round(anchorPoint.X * frameWidth);
        int centerY = (int)Math.Round(anchorPoint.Y * frameHeight);

        int patchLeft = Math.Clamp(centerX - halfW, searchX, Math.Max(searchX, frameWidth - searchX - 2));
        int patchRight = Math.Clamp(centerX + halfW, patchLeft + 2, frameWidth - searchX);
        int patchTop = Math.Clamp(centerY - halfH, searchY, Math.Max(searchY, frameHeight - searchY - 2));
        int patchBottom = Math.Clamp(centerY + halfH, patchTop + 2, frameHeight - searchY);

        var shiftsX = new double[frameCount];
        var shiftsY = new double[frameCount];

        for (int f = 1; f < frameCount; f++)
        {
            int bestDx = 0;
            int bestDy = 0;
            double bestSad = double.MaxValue;

            for (int dy = -searchY; dy <= searchY; dy++)
            {
                for (int dx = -searchX; dx <= searchX; dx++)
                {
                    double sad = ComputePatchSad(
                        pixels, stripWidth, f * frameWidth, patchLeft, patchRight, patchTop, patchBottom, dx, dy);
                    if (sad < bestSad)
                    {
                        bestSad = sad;
                        bestDx = dx;
                        bestDy = dy;
                    }
                }
            }

            double refinedDx = bestDx;
            if ((bestDx > -searchX) && (bestDx < searchX))
            {
                double sadLeft = ComputePatchSad(
                    pixels, stripWidth, f * frameWidth, patchLeft, patchRight, patchTop, patchBottom, bestDx - 1, bestDy);
                double sadRight = ComputePatchSad(
                    pixels, stripWidth, f * frameWidth, patchLeft, patchRight, patchTop, patchBottom, bestDx + 1, bestDy);
                refinedDx += ParabolicSubpixelOffset(sadLeft, bestSad, sadRight);
            }

            double refinedDy = bestDy;
            if ((bestDy > -searchY) && (bestDy < searchY))
            {
                double sadUp = ComputePatchSad(
                    pixels, stripWidth, f * frameWidth, patchLeft, patchRight, patchTop, patchBottom, bestDx, bestDy - 1);
                double sadDown = ComputePatchSad(
                    pixels, stripWidth, f * frameWidth, patchLeft, patchRight, patchTop, patchBottom, bestDx, bestDy + 1);
                refinedDy += ParabolicSubpixelOffset(sadUp, bestSad, sadDown);
            }

            shiftsX[f] = refinedDx;
            shiftsY[f] = refinedDy;
        }

        return ComputeCentroidRmsJitter(shiftsX, shiftsY);
    }

    private static double ComputePatchSad(
        SKColor[] pixels,
        int stripWidth,
        int frameOffsetX,
        int left,
        int right,
        int top,
        int bottom,
        int dx,
        int dy)
    {
        long sum = 0;
        for (int y = top; y < bottom; y += TorsoSampleStep)
        {
            int refRow = y * stripWidth;
            int cmpRow = ((y + dy) * stripWidth) + frameOffsetX;
            for (int x = left; x < right; x += TorsoSampleStep)
            {
                SKColor a = pixels[refRow + x];
                SKColor b = pixels[cmpRow + x + dx];
                sum += Math.Abs(a.Red - b.Red)
                    + Math.Abs(a.Green - b.Green)
                    + Math.Abs(a.Blue - b.Blue)
                    + (2 * Math.Abs(a.Alpha - b.Alpha));
            }
        }

        return sum;
    }

    private static double ParabolicSubpixelOffset(double left, double center, double right)
    {
        double denom = 2.0 * ((left - (2.0 * center)) + right);
        if (Math.Abs(denom) < 1e-9)
        {
            return 0.0;
        }

        return Math.Clamp((left - right) / denom, -0.5, 0.5);
    }

    private static (double LoopSeam, double LoopSeamC0, double LoopSeamC1, double MaskIoU) ComputeSeamAndIoU(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight,
        byte alphaCutoff)
    {
        if (frameCount < 2)
        {
            return (0.0, 0.0, 0.0, 1.0);
        }

        double pixelNorm = 4.0 * 255.0 * frameWidth * frameHeight;
        double adjacentDeltaSum = 0.0;
        double seamDelta = 0.0;
        double iouSum = 0.0;

        for (int f = 0; f < frameCount; f++)
        {
            int nextF = (f + 1) % frameCount;
            double pairDiff = 0.0;
            int intersection = 0;
            int union = 0;

            for (int y = 0; y < frameHeight; y++)
            {
                int rowBase = y * stripWidth;
                for (int x = 0; x < frameWidth; x++)
                {
                    SKColor a = pixels[rowBase + (f * frameWidth) + x];
                    SKColor b = pixels[rowBase + (nextF * frameWidth) + x];
                    pairDiff += Math.Abs(a.Red - b.Red)
                        + Math.Abs(a.Green - b.Green)
                        + Math.Abs(a.Blue - b.Blue)
                        + Math.Abs(a.Alpha - b.Alpha);

                    bool aOpaque = a.Alpha > alphaCutoff;
                    bool bOpaque = b.Alpha > alphaCutoff;
                    if (aOpaque && bOpaque)
                    {
                        intersection++;
                        union++;
                    }
                    else if (aOpaque || bOpaque)
                    {
                        union++;
                    }
                }
            }

            double normalized = pairDiff / pixelNorm;
            if (f == (frameCount - 1))
            {
                seamDelta = normalized;
            }
            else
            {
                adjacentDeltaSum += normalized;
            }

            iouSum += union > 0 ? (double)intersection / union : 1.0;
        }

        double meanAdjacent = adjacentDeltaSum / Math.Max(1, frameCount - 1);
        double c0Ratio = meanAdjacent > 1e-6 ? seamDelta / meanAdjacent : 1.0;
        double loopSeamC0 = Math.Abs(c0Ratio - 1.0);
        double loopSeamC1 = ComputeLoopSeamC1(pixels, stripWidth, frameCount, frameWidth, frameHeight);
        double loopSeam = loopSeamC0 + (C1SeamWeight * loopSeamC1);
        return (loopSeam, loopSeamC0, loopSeamC1, iouSum / frameCount);
    }

    private static double ComputeLoopSeamC1(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight)
    {
        if (frameCount < 3)
        {
            return 0.0;
        }

        double interiorAccelSum = 0.0;
        double wrapAccel = 0.0;
        double accelNorm = 4.0 * 510.0 * frameWidth * frameHeight;

        for (int f = 0; f < frameCount; f++)
        {
            int fPrev = (f - 1 + frameCount) % frameCount;
            int fNext = (f + 1) % frameCount;
            double accel = 0.0;

            for (int y = 0; y < frameHeight; y += 2)
            {
                int rowBase = y * stripWidth;
                for (int x = 0; x < frameWidth; x += 2)
                {
                    SKColor p0 = pixels[rowBase + (fPrev * frameWidth) + x];
                    SKColor p1 = pixels[rowBase + (f * frameWidth) + x];
                    SKColor p2 = pixels[rowBase + (fNext * frameWidth) + x];
                    accel += Math.Abs(p2.Red - (2 * p1.Red) + p0.Red)
                        + Math.Abs(p2.Green - (2 * p1.Green) + p0.Green)
                        + Math.Abs(p2.Blue - (2 * p1.Blue) + p0.Blue)
                        + Math.Abs(p2.Alpha - (2 * p1.Alpha) + p0.Alpha);
                }
            }

            double normAccel = (accel * 4.0) / accelNorm;
            if ((f == 0) || (f == (frameCount - 1)))
            {
                wrapAccel += normAccel * 0.5;
            }
            else
            {
                interiorAccelSum += normAccel;
            }
        }

        double meanInteriorAccel = interiorAccelSum / Math.Max(1, frameCount - 2);
        double c1Ratio = meanInteriorAccel > 1e-6 ? wrapAccel / meanInteriorAccel : 1.0;
        return Math.Abs(c1Ratio - 1.0);
    }

    private static float[] ComputeFlickerHeatmapCore(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight,
        out double meanScore)
    {
        int cellSize = frameWidth * frameHeight;
        var heatmap = new float[cellSize];
        if (frameCount < 3)
        {
            meanScore = 0.0;
            return heatmap;
        }

        double total = 0.0;
        for (int f = 0; f < frameCount; f++)
        {
            int fPrev = (f - 1 + frameCount) % frameCount;
            int fNext = (f + 1) % frameCount;

            for (int y = 0; y < frameHeight; y++)
            {
                int rowBase = y * stripWidth;
                int outRow = y * frameWidth;

                for (int x = 0; x < frameWidth; x++)
                {
                    byte a0 = pixels[rowBase + (fPrev * frameWidth) + x].Alpha;
                    byte a1 = pixels[rowBase + (f * frameWidth) + x].Alpha;
                    byte a2 = pixels[rowBase + (fNext * frameWidth) + x].Alpha;

                    double secondDiff = Math.Abs(a2 - (2 * a1) + a0) / MaxAlphaSecondDiff;
                    heatmap[outRow + x] += (float)(secondDiff / frameCount);
                    total += secondDiff;
                }
            }
        }

        meanScore = total / Math.Max(1, (long)cellSize * frameCount);
        return heatmap;
    }

    private static double ComputeCentroidRmsJitter(double[] xs, double[] ys)
    {
        double meanX = 0.0;
        double meanY = 0.0;
        for (int i = 0; i < xs.Length; i++)
        {
            meanX += xs[i];
            meanY += ys[i];
        }

        meanX /= xs.Length;
        meanY /= ys.Length;

        double sqSum = 0.0;
        for (int i = 0; i < xs.Length; i++)
        {
            double dx = xs[i] - meanX;
            double dy = ys[i] - meanY;
            sqSum += (dx * dx) + (dy * dy);
        }

        return Math.Sqrt(sqSum / xs.Length);
    }

    private static double[] DownsampleFlickerMap(float[] heatmap, int width, int height, int gridSize)
    {
        var map = new double[gridSize * gridSize];
        for (int gy = 0; gy < gridSize; gy++)
        {
            int yStart = (gy * height) / gridSize;
            int yEnd = Math.Max(yStart + 1, ((gy + 1) * height) / gridSize);
            for (int gx = 0; gx < gridSize; gx++)
            {
                int xStart = (gx * width) / gridSize;
                int xEnd = Math.Max(xStart + 1, ((gx + 1) * width) / gridSize);
                double sum = 0.0;
                int count = 0;
                for (int y = yStart; y < yEnd; y++)
                {
                    int row = y * width;
                    for (int x = xStart; x < xEnd; x++)
                    {
                        sum += heatmap[row + x];
                        count++;
                    }
                }

                map[(gy * gridSize) + gx] = count > 0 ? Math.Round(sum / count, 4) : 0.0;
            }
        }

        return map;
    }
}
