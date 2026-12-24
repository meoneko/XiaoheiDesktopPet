using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Pure-C#/SkiaSharp coarse-to-fine alpha-and-outline optical flow mesh warp interpolator.
/// Designed for denser 6-8+ frame AI grid sheets where inter-frame motion is moderate.
/// </summary>
public sealed class FlowMeshWarpInterpolator : IFrameInterpolator
{
    private const int CoarseSearchRadius = 5;
    private const int RefineSearchRadius = 2;
    private const int PatchRadius = 1;

    public string Name => "FlowMeshWarp";

    public FrameInterpolationResult Interpolate(FrameInterpolationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        int keyCount = request.Keyframes.Count;
        var dilatedCache = new SKColor[keyCount][];
        for (int i = 0; i < keyCount; i++)
        {
            dilatedCache[i] = RgbaSynthesisPipeline.DilateEdgeColors(
                request.Keyframes[i],
                request.AlphaCutoff,
                request.EdgeDilationRadiusPx);
        }

        return SynthesisQualityEvaluator.ExecuteWithFallback(
            Name,
            request,
            (fromIdx, toIdx, t) => SynthesizePairFrame(
                request.Keyframes[fromIdx],
                request.Keyframes[toIdx],
                dilatedCache[fromIdx],
                dilatedCache[toIdx],
                t,
                request.AlphaCutoff,
                request.OcclusionThresholdPx));
    }

    private static WarpedPairBuffers SynthesizePairFrame(
        SKBitmap keyA,
        SKBitmap keyB,
        SKColor[] dilatedA,
        SKColor[] dilatedB,
        double t,
        byte alphaCutoff,
        double occlusionThresholdPx)
    {
        int width = keyA.Width;
        int height = keyA.Height;
        int total = width * height;

        (float[] flowABx, float[] flowABy) = ComputeCoarseToFineFlow(keyA, keyB, alphaCutoff);
        (float[] flowBAx, float[] flowBAy) = ComputeCoarseToFineFlow(keyB, keyA, alphaCutoff);

        // Advect source flows to target time t so transparent target pixels near moving limbs pull cleanly.
        (float[] advABx, float[] advABy) = AdvectFlowToTarget(flowABx, flowABy, width, height, t);
        (float[] advBAx, float[] advBAy) = AdvectFlowToTarget(flowBAx, flowBAy, width, height, 1.0 - t);

        var warpedA = new SKColor[total];
        var warpedB = new SKColor[total];
        var occA = new bool[total];
        var occB = new bool[total];

        double occThreshSq = occlusionThresholdPx * occlusionThresholdPx;

        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                int idx = row + x;

                double ax = x - (t * advABx[idx]);
                double ay = y - (t * advABy[idx]);
                double bx = x - ((1.0 - t) * advBAx[idx]);
                double by = y - ((1.0 - t) * advBAy[idx]);

                warpedA[idx] = RgbaSynthesisPipeline.SampleBilinear(dilatedA, width, height, ax, ay);
                warpedB[idx] = RgbaSynthesisPipeline.SampleBilinear(dilatedB, width, height, bx, by);

                int refAx = Math.Clamp((int)Math.Round(ax), 0, width - 1);
                int refAy = Math.Clamp((int)Math.Round(ay), 0, height - 1);
                int refAIdx = (refAy * width) + refAx;

                float fxAB = flowABx[refAIdx];
                float fyAB = flowABy[refAIdx];
                int mappedBx = Math.Clamp((int)Math.Round(refAx + fxAB), 0, width - 1);
                int mappedBy = Math.Clamp((int)Math.Round(refAy + fyAB), 0, height - 1);
                int mappedBIdx = (mappedBy * width) + mappedBx;

                float roundTripX = fxAB + flowBAx[mappedBIdx];
                float roundTripY = fyAB + flowBAy[mappedBIdx];
                bool fbInconsistent = ((roundTripX * roundTripX) + (roundTripY * roundTripY)) > occThreshSq;

                occA[idx] = fbInconsistent && (warpedA[idx].Alpha <= alphaCutoff) && (warpedB[idx].Alpha > alphaCutoff);
                occB[idx] = fbInconsistent && (warpedB[idx].Alpha <= alphaCutoff) && (warpedA[idx].Alpha > alphaCutoff);
            }
        }

        SKBitmap blended = RgbaSynthesisPipeline.BlendWarpedFrames(
            warpedA,
            warpedB,
            occA,
            occB,
            width,
            height,
            t,
            alphaCutoff);

        return new WarpedPairBuffers(blended, warpedA, warpedB, occA, occB);
    }

    private static (float[] AdvX, float[] AdvY) AdvectFlowToTarget(
        float[] flowX,
        float[] flowY,
        int width,
        int height,
        double t)
    {
        var advX = new float[width * height];
        var advY = new float[width * height];
        var weights = new float[width * height];

        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                int idx = row + x;
                float fx = flowX[idx];
                float fy = flowY[idx];
                if ((fx == 0f) && (fy == 0f))
                {
                    continue;
                }

                int tx = Math.Clamp((int)Math.Round(x + (t * fx)), 0, width - 1);
                int ty = Math.Clamp((int)Math.Round(y + (t * fy)), 0, height - 1);
                int tIdx = (ty * width) + tx;
                advX[tIdx] += fx;
                advY[tIdx] += fy;
                weights[tIdx] += 1f;
            }
        }

        for (int i = 0; i < advX.Length; i++)
        {
            if (weights[i] > 0f)
            {
                advX[i] /= weights[i];
                advY[i] /= weights[i];
            }
        }

        SmoothFlow(advX, advY, width, height);
        return (advX, advY);
    }

    private static (float[] FlowX, float[] FlowY) ComputeCoarseToFineFlow(
        SKBitmap src,
        SKBitmap dst,
        byte alphaCutoff)
    {
        int w0 = src.Width;
        int h0 = src.Height;

        int w1 = Math.Max(8, w0 / 2);
        int h1 = Math.Max(8, h0 / 2);
        int w2 = Math.Max(8, w0 / 4);
        int h2 = Math.Max(8, h0 / 4);

        using SKBitmap src1 = ResizeForPyramid(src, w1, h1);
        using SKBitmap dst1 = ResizeForPyramid(dst, w1, h1);
        using SKBitmap src2 = ResizeForPyramid(src, w2, h2);
        using SKBitmap dst2 = ResizeForPyramid(dst, w2, h2);

        var flowX2 = new float[w2 * h2];
        var flowY2 = new float[w2 * h2];
        EstimateFlowLevel(src2, dst2, flowX2, flowY2, CoarseSearchRadius, alphaCutoff);
        SmoothFlow(flowX2, flowY2, w2, h2);

        (float[] flowX1, float[] flowY1) = UpsampleFlow(flowX2, flowY2, w2, h2, w1, h1);
        EstimateFlowLevel(src1, dst1, flowX1, flowY1, RefineSearchRadius, alphaCutoff);
        SmoothFlow(flowX1, flowY1, w1, h1);

        (float[] flowX0, float[] flowY0) = UpsampleFlow(flowX1, flowY1, w1, h1, w0, h0);
        EstimateFlowLevel(src, dst, flowX0, flowY0, RefineSearchRadius, alphaCutoff);
        SmoothFlow(flowX0, flowY0, w0, h0);

        return (flowX0, flowY0);
    }

    private static void EstimateFlowLevel(
        SKBitmap src,
        SKBitmap dst,
        float[] flowX,
        float[] flowY,
        int searchRadius,
        byte alphaCutoff)
    {
        int width = src.Width;
        int height = src.Height;
        FeaturePixel[] featSrc = ExtractFeatures(src);
        FeaturePixel[] featDst = ExtractFeatures(dst);

        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                int idx = row + x;
                if (featSrc[idx].Alpha <= alphaCutoff)
                {
                    continue;
                }

                int baseDx = (int)Math.Round(flowX[idx]);
                int baseDy = (int)Math.Round(flowY[idx]);

                int bestDx = baseDx;
                int bestDy = baseDy;
                double bestCost = double.MaxValue;

                for (int dy = -searchRadius; dy <= searchRadius; dy++)
                {
                    int candDy = baseDy + dy;
                    for (int dx = -searchRadius; dx <= searchRadius; dx++)
                    {
                        int candDx = baseDx + dx;
                        double cost = ComputePatchSad(featSrc, featDst, width, height, x, y, candDx, candDy);
                        if (cost < bestCost)
                        {
                            bestCost = cost;
                            bestDx = candDx;
                            bestDy = candDy;
                        }
                    }
                }

                flowX[idx] = bestDx;
                flowY[idx] = bestDy;
            }
        }
    }

    private static double ComputePatchSad(
        FeaturePixel[] src,
        FeaturePixel[] dst,
        int width,
        int height,
        int x,
        int y,
        int dx,
        int dy)
    {
        double cost = 0.0;
        for (int py = -PatchRadius; py <= PatchRadius; py++)
        {
            int sy = Math.Clamp(y + py, 0, height - 1);
            int ty = Math.Clamp(sy + dy, 0, height - 1);
            int sRow = sy * width;
            int tRow = ty * width;

            for (int px = -PatchRadius; px <= PatchRadius; px++)
            {
                int sx = Math.Clamp(x + px, 0, width - 1);
                int tx = Math.Clamp(sx + dx, 0, width - 1);

                FeaturePixel a = src[sRow + sx];
                FeaturePixel b = dst[tRow + tx];

                cost += (Math.Abs(a.Alpha - b.Alpha) * 1.5)
                    + (Math.Abs(a.Edge - b.Edge) * 1.2)
                    + (Math.Abs(a.Luma - b.Luma) * 0.5);
            }
        }

        // Slight regularization favoring small displacements on flat regions.
        return cost + (0.05 * ((dx * dx) + (dy * dy)));
    }

    private static FeaturePixel[] ExtractFeatures(SKBitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;
        var features = new FeaturePixel[width * height];

        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            int yPrev = Math.Max(0, y - 1) * width;
            int yNext = Math.Min(height - 1, y + 1) * width;

            for (int x = 0; x < width; x++)
            {
                int idx = row + x;
                SKColor c = pixels[idx];
                float luma = (float)RgbaSynthesisPipeline.ComputeLuminance(c);

                int xPrev = Math.Max(0, x - 1);
                int xNext = Math.Min(width - 1, x + 1);
                float gx = Math.Abs(pixels[row + xNext].Alpha - pixels[row + xPrev].Alpha);
                float gy = Math.Abs(pixels[yNext + x].Alpha - pixels[yPrev + x].Alpha);
                float edge = Math.Min(255f, gx + gy);

                features[idx] = new FeaturePixel(c.Alpha, edge, luma);
            }
        }

        return features;
    }

    private static (float[] FlowX, float[] FlowY) UpsampleFlow(
        float[] srcX,
        float[] srcY,
        int srcW,
        int srcH,
        int dstW,
        int dstH)
    {
        var outX = new float[dstW * dstH];
        var outY = new float[dstW * dstH];
        float scaleX = (float)dstW / srcW;
        float scaleY = (float)dstH / srcH;

        for (int y = 0; y < dstH; y++)
        {
            int sy = Math.Clamp((y * srcH) / dstH, 0, srcH - 1);
            int dRow = y * dstW;
            int sRow = sy * srcW;

            for (int x = 0; x < dstW; x++)
            {
                int sx = Math.Clamp((x * srcW) / dstW, 0, srcW - 1);
                outX[dRow + x] = srcX[sRow + sx] * scaleX;
                outY[dRow + x] = srcY[sRow + sx] * scaleY;
            }
        }

        return (outX, outY);
    }

    private static void SmoothFlow(float[] flowX, float[] flowY, int width, int height)
    {
        var tmpX = new float[flowX.Length];
        var tmpY = new float[flowY.Length];

        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                float sumX = 0f;
                float sumY = 0f;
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
                        int nx = x + dx;
                        if ((nx < 0) || (nx >= width))
                        {
                            continue;
                        }

                        int nIdx = nRow + nx;
                        sumX += flowX[nIdx];
                        sumY += flowY[nIdx];
                        count++;
                    }
                }

                int idx = row + x;
                tmpX[idx] = sumX / count;
                tmpY[idx] = sumY / count;
            }
        }

        Array.Copy(tmpX, flowX, flowX.Length);
        Array.Copy(tmpY, flowY, flowY.Length);
    }

    private static SKBitmap ResizeForPyramid(SKBitmap source, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        return source.Resize(info, SKFilterQuality.Medium) ?? source.Copy();
    }

    private readonly record struct FeaturePixel(float Alpha, float Edge, float Luma);
}
