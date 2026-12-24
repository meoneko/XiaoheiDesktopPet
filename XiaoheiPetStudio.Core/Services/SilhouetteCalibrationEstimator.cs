using System;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Generates heuristic initial coordinate guesses for split guides, pivots, eye sockets,
/// and walk bone pins by analyzing the opaque silhouette of cleaned character artwork.
/// </summary>
public sealed class SilhouetteCalibrationEstimator
{
    private const byte OpaqueAlphaThreshold = 16;
    private const byte DarkEyeLumaThreshold = 95;

    public CalibrationEstimateResult EstimateFromFrontCharacter(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if ((bitmap.Width <= 0) || (bitmap.Height <= 0))
        {
            return new CalibrationEstimateResult();
        }

        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;

        if (!TryComputeSilhouetteStats(
            pixels,
            width,
            height,
            out int minX,
            out int maxX,
            out int minY,
            out int maxY,
            out int[] rowMinX,
            out int[] rowMaxX,
            out double centroidX))
        {
            return new CalibrationEstimateResult();
        }

        double spanW = Math.Max(1, maxX - minX + 1);
        double spanH = Math.Max(1, maxY - minY + 1);
        double normMinY = minY / (double)Math.Max(1, height - 1);
        double normMaxY = maxY / (double)Math.Max(1, height - 1);
        double normSpanH = Math.Max(0.1, normMaxY - normMinY);

        double mainCenterX = Math.Clamp(centroidX / Math.Max(1, width - 1), 0.30, 0.70);

        // Estimate EarBottomY & Left/Right ear X boundaries from upper silhouette valley/width.
        int headTopRow = minY + (int)Math.Round(spanH * 0.14);
        int headMidRow = minY + (int)Math.Round(spanH * 0.42);
        int widestHeadRow = FindWidestRow(rowMinX, rowMaxX, headTopRow, headMidRow);
        int neckSearchStart = Math.Max(widestHeadRow + 1, minY + (int)Math.Round(spanH * 0.36));
        int neckSearchEnd = Math.Min(maxY - 1, minY + (int)Math.Round(spanH * 0.68));
        int neckRow = FindNarrowestRow(rowMinX, rowMaxX, neckSearchStart, neckSearchEnd);

        double headBottomY = Math.Clamp(neckRow / (double)Math.Max(1, height - 1), 0.35, 0.75);
        double earBottomY = Math.Clamp(
            normMinY + ((headBottomY - normMinY) * 0.42),
            PartSplitBounds.MinNormalizedCoord,
            headBottomY - PartSplitBounds.MinBandGap);

        double halfEarSpan = Math.Clamp((spanW / Math.Max(1, width)) * 0.14, 0.06, 0.22);
        double leftEarRightX = Math.Clamp(mainCenterX - halfEarSpan, 0.18, mainCenterX - 0.04);
        double rightEarLeftX = Math.Clamp(mainCenterX + halfEarSpan, mainCenterX + 0.04, 0.82);

        double tailSplitX = Math.Clamp(
            mainCenterX + ((spanW / Math.Max(1, width)) * 0.26),
            mainCenterX + 0.10,
            0.88);

        var splitBounds = new PartSplitBounds
        {
            EarBottomY = earBottomY,
            HeadBottomY = headBottomY,
            LeftEarRightX = leftEarRightX,
            RightEarLeftX = rightEarLeftX,
            TailSplitX = tailSplitX
        }.Normalized();

        EstimateEyeSockets(
            pixels,
            width,
            height,
            mainCenterX,
            splitBounds.EarBottomY,
            splitBounds.HeadBottomY,
            spanW,
            out double leftEyeX,
            out double leftEyeY,
            out double rightEyeX,
            out double rightEyeY,
            out double eyeRx,
            out double eyeRy);

        double earLeftPivotX = Math.Clamp(splitBounds.LeftEarRightX * 0.65, 0.10, splitBounds.LeftEarRightX);
        double earRightPivotX = Math.Clamp(
            splitBounds.RightEarLeftX + ((1.0 - splitBounds.RightEarLeftX) * 0.25),
            splitBounds.RightEarLeftX,
            0.90);
        double earPivotY = Math.Clamp(splitBounds.EarBottomY * 0.88, 0.08, splitBounds.HeadBottomY - 0.04);

        double tailPivotX = Math.Clamp(splitBounds.TailSplitX + 0.02, 0.55, 0.90);
        double tailPivotY = Math.Clamp(
            splitBounds.HeadBottomY + ((normMaxY - splitBounds.HeadBottomY) * 0.65),
            splitBounds.HeadBottomY + 0.05,
            0.92);

        var rigConfig = new CharacterRigConfig
        {
            MainCenterX = mainCenterX,
            NeckPivotX = mainCenterX,
            NeckPivotY = splitBounds.HeadBottomY,
            TailPivotX = tailPivotX,
            TailPivotY = tailPivotY,
            EarLeftPivotX = earLeftPivotX,
            EarLeftPivotY = earPivotY,
            EarRightPivotX = earRightPivotX,
            EarRightPivotY = earPivotY,
            MainLeftEyeX = leftEyeX,
            MainLeftEyeY = leftEyeY,
            MainRightEyeX = rightEyeX,
            MainRightEyeY = rightEyeY,
            MainEyeRx = eyeRx,
            MainEyeRy = eyeRy,
            MiniCenterX = mainCenterX,
            MiniLeftEyeX = Math.Clamp(mainCenterX - 0.16, 0.15, 0.48),
            MiniLeftEyeY = Math.Clamp(normMinY + (normSpanH * 0.46), 0.25, 0.70),
            MiniRightEyeX = Math.Clamp(mainCenterX + 0.16, 0.52, 0.85),
            MiniRightEyeY = Math.Clamp(normMinY + (normSpanH * 0.46), 0.25, 0.70)
        };

        WalkBoneRig walkRig = EstimateWalkPins(bitmap);

        return new CalibrationEstimateResult
        {
            SplitBounds = splitBounds,
            RigConfig = rigConfig,
            WalkRig = walkRig
        };
    }

    public WalkBoneRig EstimateWalkPins(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if ((bitmap.Width <= 0) || (bitmap.Height <= 0))
        {
            return new WalkBoneRig();
        }

        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;

        if (!TryComputeSilhouetteStats(
            pixels,
            width,
            height,
            out int minX,
            out int maxX,
            out int minY,
            out int maxY,
            out _,
            out _,
            out _))
        {
            return new WalkBoneRig();
        }

        double normMinX = minX / (double)Math.Max(1, width - 1);
        double normMaxX = maxX / (double)Math.Max(1, width - 1);
        double normMinY = minY / (double)Math.Max(1, height - 1);
        double normMaxY = maxY / (double)Math.Max(1, height - 1);

        double spanW = Math.Max(0.1, normMaxX - normMinX);
        double spanH = Math.Max(0.1, normMaxY - normMinY);

        double pawY = Math.Clamp(normMaxY - (spanH * 0.08), 0.55, 0.96);

        return new WalkBoneRig
        {
            FrontLeftLeg = new WalkNormalizedPoint(
                Math.Clamp(normMaxX - (spanW * 0.28), 0.40, 0.90),
                pawY),
            FrontRightLeg = new WalkNormalizedPoint(
                Math.Clamp(normMaxX - (spanW * 0.38), 0.35, 0.85),
                pawY),
            BackLeftLeg = new WalkNormalizedPoint(
                Math.Clamp(normMinX + (spanW * 0.32), 0.12, 0.65),
                pawY),
            BackRightLeg = new WalkNormalizedPoint(
                Math.Clamp(normMinX + (spanW * 0.24), 0.10, 0.60),
                pawY),
            Tail = new WalkNormalizedPoint(
                Math.Clamp(normMinX + (spanW * 0.12), 0.06, 0.40),
                Math.Clamp(normMinY + (spanH * 0.54), 0.20, 0.80)),
            Head = new WalkNormalizedPoint(
                Math.Clamp(normMaxX - (spanW * 0.24), 0.50, 0.92),
                Math.Clamp(normMinY + (spanH * 0.32), 0.10, 0.65))
        };
    }

    private static bool TryComputeSilhouetteStats(
        SKColor[] pixels,
        int width,
        int height,
        out int minX,
        out int maxX,
        out int minY,
        out int maxY,
        out int[] rowMinX,
        out int[] rowMaxX,
        out double centroidX)
    {
        minX = width;
        maxX = -1;
        minY = height;
        maxY = -1;
        rowMinX = new int[height];
        rowMaxX = new int[height];
        Array.Fill(rowMinX, width);
        Array.Fill(rowMaxX, -1);

        long sumX = 0;
        long count = 0;

        for (int y = 0; y < height; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x].Alpha < OpaqueAlphaThreshold)
                {
                    continue;
                }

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

                if (x < rowMinX[y])
                {
                    rowMinX[y] = x;
                }

                if (x > rowMaxX[y])
                {
                    rowMaxX[y] = x;
                }

                sumX += x;
                count++;
            }
        }

        if ((count == 0) || (maxX < minX) || (maxY < minY))
        {
            centroidX = width * 0.5;
            return false;
        }

        centroidX = sumX / (double)count;
        return true;
    }

    private static int FindWidestRow(int[] rowMinX, int[] rowMaxX, int startY, int endY)
    {
        int clampedStart = Math.Clamp(startY, 0, rowMinX.Length - 1);
        int clampedEnd = Math.Clamp(endY, clampedStart, rowMinX.Length - 1);
        int bestRow = clampedStart;
        int bestSpan = -1;

        for (int y = clampedStart; y <= clampedEnd; y++)
        {
            if (rowMaxX[y] < rowMinX[y])
            {
                continue;
            }

            int span = rowMaxX[y] - rowMinX[y];
            if (span > bestSpan)
            {
                bestSpan = span;
                bestRow = y;
            }
        }

        return bestRow;
    }

    private static int FindNarrowestRow(int[] rowMinX, int[] rowMaxX, int startY, int endY)
    {
        int clampedStart = Math.Clamp(startY, 0, rowMinX.Length - 1);
        int clampedEnd = Math.Clamp(endY, clampedStart, rowMinX.Length - 1);
        int bestRow = (clampedStart + clampedEnd) / 2;
        int bestSpan = int.MaxValue;

        for (int y = clampedStart; y <= clampedEnd; y++)
        {
            if (rowMaxX[y] < rowMinX[y])
            {
                continue;
            }

            int span = rowMaxX[y] - rowMinX[y];
            if (span < bestSpan)
            {
                bestSpan = span;
                bestRow = y;
            }
        }

        return bestRow;
    }

    private static void EstimateEyeSockets(
        SKColor[] pixels,
        int width,
        int height,
        double mainCenterX,
        double earBottomY,
        double headBottomY,
        double silhouetteWidthPx,
        out double leftEyeX,
        out double leftEyeY,
        out double rightEyeX,
        out double rightEyeY,
        out double eyeRx,
        out double eyeRy)
    {
        int yStart = Math.Clamp((int)Math.Round((earBottomY + 0.04) * (height - 1)), 0, height - 1);
        int yEnd = Math.Clamp((int)Math.Round((headBottomY - 0.04) * (height - 1)), yStart, height - 1);
        int centerPx = Math.Clamp((int)Math.Round(mainCenterX * (width - 1)), 1, width - 2);

        double leftSumX = 0;
        double leftSumY = 0;
        int leftCount = 0;
        double rightSumX = 0;
        double rightSumY = 0;
        int rightCount = 0;

        for (int y = yStart; y <= yEnd; y++)
        {
            int rowOffset = y * width;
            for (int x = 0; x < width; x++)
            {
                SKColor c = pixels[rowOffset + x];
                if (c.Alpha < 128)
                {
                    continue;
                }

                int luma = ((c.Red * 299) + (c.Green * 587) + (c.Blue * 114)) / 1000;
                if (luma > DarkEyeLumaThreshold)
                {
                    continue;
                }

                if (x < centerPx - 4)
                {
                    leftSumX += x;
                    leftSumY += y;
                    leftCount++;
                }
                else if (x > centerPx + 4)
                {
                    rightSumX += x;
                    rightSumY += y;
                    rightCount++;
                }
            }
        }

        double defaultEyeY = earBottomY + ((headBottomY - earBottomY) * 0.45);
        double eyeOffsetX = Math.Clamp((silhouetteWidthPx / Math.Max(1, width)) * 0.22, 0.10, 0.24);

        leftEyeX = (leftCount >= 6)
            ? Math.Clamp((leftSumX / leftCount) / Math.Max(1, width - 1), 0.12, mainCenterX - 0.04)
            : Math.Clamp(mainCenterX - eyeOffsetX, 0.12, mainCenterX - 0.04);
        leftEyeY = (leftCount >= 6)
            ? Math.Clamp((leftSumY / leftCount) / Math.Max(1, height - 1), earBottomY + 0.02, headBottomY - 0.02)
            : defaultEyeY;

        rightEyeX = (rightCount >= 6)
            ? Math.Clamp((rightSumX / rightCount) / Math.Max(1, width - 1), mainCenterX + 0.04, 0.88)
            : Math.Clamp(mainCenterX + eyeOffsetX, mainCenterX + 0.04, 0.88);
        rightEyeY = (rightCount >= 6)
            ? Math.Clamp((rightSumY / rightCount) / Math.Max(1, height - 1), earBottomY + 0.02, headBottomY - 0.02)
            : defaultEyeY;

        eyeRx = 0.075;
        eyeRy = 0.062;
    }
}
