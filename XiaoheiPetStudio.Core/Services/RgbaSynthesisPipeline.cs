using System;
using SkiaSharp;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Shared RGBA ink-preserving warp helpers: pre-warp edge-color dilation,
/// bilinear RGBA sampling, and Forward-Backward occlusion-aware outline-preserving blending.
/// </summary>
internal static class RgbaSynthesisPipeline
{
    private const int MaxEdgeDilationRadiusPx = 8;
    private const byte InkAlphaThreshold = 140;
    private const double InkLuminanceThreshold = 95.0;
    private const double InkWeightSteepness = 2.4;

    /// <summary>
    /// Dilates RGB colors from opaque pixels outward into adjacent transparent pixels
    /// (keeping their alpha = 0) so bilinear warp sampling never bleeds black or white fringes.
    /// </summary>
    public static SKColor[] DilateEdgeColors(SKBitmap source, byte alphaCutoff, int radiusPx)
    {
        int width = source.Width;
        int height = source.Height;
        int total = width * height;
        SKColor[] srcPixels = source.Pixels;
        var current = new SKColor[total];
        Array.Copy(srcPixels, current, total);

        int passes = Math.Clamp(radiusPx, 0, MaxEdgeDilationRadiusPx);
        if (passes == 0)
        {
            return current;
        }

        var hasColor = new bool[total];
        for (int i = 0; i < total; i++)
        {
            hasColor[i] = srcPixels[i].Alpha > alphaCutoff;
        }

        var next = new SKColor[total];
        var nextHasColor = new bool[total];

        for (int pass = 0; pass < passes; pass++)
        {
            Array.Copy(current, next, total);
            Array.Copy(hasColor, nextHasColor, total);

            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowOffset + x;
                    if (hasColor[idx])
                    {
                        continue;
                    }

                    int sumR = 0;
                    int sumG = 0;
                    int sumB = 0;
                    int count = 0;

                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = y + dy;
                        if ((ny < 0) || (ny >= height))
                        {
                            continue;
                        }

                        int nRow = ny * width;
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

                            int nIdx = nRow + nx;
                            if (!hasColor[nIdx])
                            {
                                continue;
                            }

                            SKColor nc = current[nIdx];
                            sumR += nc.Red;
                            sumG += nc.Green;
                            sumB += nc.Blue;
                            count++;
                        }
                    }

                    if (count > 0)
                    {
                        next[idx] = new SKColor(
                            (byte)(sumR / count),
                            (byte)(sumG / count),
                            (byte)(sumB / count),
                            0);
                        nextHasColor[idx] = true;
                    }
                }
            }

            Array.Copy(next, current, total);
            Array.Copy(nextHasColor, hasColor, total);
        }

        return current;
    }

    public static SKColor SampleBilinear(SKColor[] pixels, int width, int height, double x, double y)
    {
        if ((x < -0.5) || (x > width - 0.5) || (y < -0.5) || (y > height - 0.5))
        {
            return SKColors.Transparent;
        }

        double cx = Math.Clamp(x, 0.0, width - 1.0);
        double cy = Math.Clamp(y, 0.0, height - 1.0);

        int x0 = (int)Math.Floor(cx);
        int y0 = (int)Math.Floor(cy);
        int x1 = Math.Min(width - 1, x0 + 1);
        int y1 = Math.Min(height - 1, y0 + 1);

        double fx = cx - x0;
        double fy = cy - y0;
        double w00 = (1.0 - fx) * (1.0 - fy);
        double w10 = fx * (1.0 - fy);
        double w01 = (1.0 - fx) * fy;
        double w11 = fx * fy;

        SKColor c00 = pixels[(y0 * width) + x0];
        SKColor c10 = pixels[(y0 * width) + x1];
        SKColor c01 = pixels[(y1 * width) + x0];
        SKColor c11 = pixels[(y1 * width) + x1];

        byte a = (byte)Math.Clamp(
            Math.Round((c00.Alpha * w00) + (c10.Alpha * w10) + (c01.Alpha * w01) + (c11.Alpha * w11)),
            0,
            255);

        if (a == 0)
        {
            return SKColors.Transparent;
        }

        byte r = (byte)Math.Clamp(
            Math.Round((c00.Red * w00) + (c10.Red * w10) + (c01.Red * w01) + (c11.Red * w11)),
            0,
            255);
        byte g = (byte)Math.Clamp(
            Math.Round((c00.Green * w00) + (c10.Green * w10) + (c01.Green * w01) + (c11.Green * w11)),
            0,
            255);
        byte b = (byte)Math.Clamp(
            Math.Round((c00.Blue * w00) + (c10.Blue * w10) + (c01.Blue * w01) + (c11.Blue * w11)),
            0,
            255);

        return new SKColor(r, g, b, a);
    }

    public static SKBitmap BlendWarpedFrames(
        SKColor[] warpedA,
        SKColor[] warpedB,
        bool[] occludedA,
        bool[] occludedB,
        int width,
        int height,
        double t,
        byte alphaCutoff)
    {
        int total = width * height;
        var output = new SKColor[total];
        double clampedT = Math.Clamp(t, 0.0, 1.0);

        for (int i = 0; i < total; i++)
        {
            SKColor ca = warpedA[i];
            SKColor cb = warpedB[i];
            bool occA = occludedA[i];
            bool occB = occludedB[i];

            if (occA && !occB)
            {
                output[i] = cb.Alpha > alphaCutoff ? cb : SKColors.Transparent;
                continue;
            }

            if (occB && !occA)
            {
                output[i] = ca.Alpha > alphaCutoff ? ca : SKColors.Transparent;
                continue;
            }

            if ((ca.Alpha <= alphaCutoff) && (cb.Alpha <= alphaCutoff))
            {
                output[i] = SKColors.Transparent;
                continue;
            }

            double weightB = clampedT;
            if (IsInkPixel(ca) || IsInkPixel(cb))
            {
                // Sharpen blend weight on dark ink outlines to prevent double-outline ghosting.
                weightB = Math.Clamp(((clampedT - 0.5) * InkWeightSteepness) + 0.5, 0.0, 1.0);
            }

            double weightA = 1.0 - weightB;
            byte a = (byte)Math.Clamp(Math.Round((ca.Alpha * weightA) + (cb.Alpha * weightB)), 0, 255);
            if (a <= alphaCutoff)
            {
                output[i] = SKColors.Transparent;
                continue;
            }

            double alphaSum = (ca.Alpha * weightA) + (cb.Alpha * weightB);
            double r = ((ca.Red * ca.Alpha * weightA) + (cb.Red * cb.Alpha * weightB)) / Math.Max(1.0, alphaSum);
            double g = ((ca.Green * ca.Alpha * weightA) + (cb.Green * cb.Alpha * weightB)) / Math.Max(1.0, alphaSum);
            double b = ((ca.Blue * ca.Alpha * weightA) + (cb.Blue * cb.Alpha * weightB)) / Math.Max(1.0, alphaSum);

            output[i] = new SKColor(
                (byte)Math.Clamp(Math.Round(r), 0, 255),
                (byte)Math.Clamp(Math.Round(g), 0, 255),
                (byte)Math.Clamp(Math.Round(b), 0, 255),
                a);
        }

        var result = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        result.Pixels = output;
        return result;
    }

    public static double ComputeLuminance(SKColor c)
    {
        return (0.299 * c.Red) + (0.587 * c.Green) + (0.114 * c.Blue);
    }

    private static bool IsInkPixel(SKColor c)
    {
        return (c.Alpha >= InkAlphaThreshold) && (ComputeLuminance(c) < InkLuminanceThreshold);
    }
}
