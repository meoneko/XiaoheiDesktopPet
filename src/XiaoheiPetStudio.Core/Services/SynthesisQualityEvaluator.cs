using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Evaluates per-pair synthesis quality (<c>ghostingScore</c>, <c>edgeSharpnessDrop</c>,
/// <c>occlusionRatio</c>, and problem zones) and orchestrates whole-sheet fallback when
/// quality thresholds fail.
/// </summary>
internal static class SynthesisQualityEvaluator
{
    private const int DiagnosticGridSize = 8;
    private const double MidpointPhase = 0.5;
    private const double PixelGhostThreshold = 0.45;
    private const int MinTileForegroundPixels = 4;
    private const double MaxTileIssueRatio = 0.25;
    private const double KeyframeSnapEpsilon = 1e-4;
    private const double SharpnessEpsilon = 1e-4;

    public static PairSynthesisDiagnostic EvaluatePairDiagnostics(
        int pairIndex,
        int fromIndex,
        int toIndex,
        SKBitmap keyframeA,
        SKBitmap keyframeB,
        WarpedPairBuffers buffers,
        byte alphaCutoff,
        SynthesisQualityThresholds thresholds)
    {
        int width = buffers.Frame.Width;
        int height = buffers.Frame.Height;

        SKColor[] pixelsA = keyframeA.Pixels;
        SKColor[] pixelsB = keyframeB.Pixels;
        SKColor[] pixelsM = buffers.Frame.Pixels;

        int foregroundCount = 0;
        int occludedCount = 0;
        double ghostErrorSum = 0.0;

        var tileForeground = new int[DiagnosticGridSize * DiagnosticGridSize];
        var tileIssues = new int[DiagnosticGridSize * DiagnosticGridSize];

        for (int y = 0; y < height; y++)
        {
            int ty = Math.Min(DiagnosticGridSize - 1, (y * DiagnosticGridSize) / height);
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                int idx = rowOffset + x;
                bool fg = (pixelsA[idx].Alpha > alphaCutoff)
                    || (pixelsB[idx].Alpha > alphaCutoff)
                    || (pixelsM[idx].Alpha > alphaCutoff);

                if (!fg)
                {
                    continue;
                }

                foregroundCount++;
                int tx = Math.Min(DiagnosticGridSize - 1, (x * DiagnosticGridSize) / width);
                int tileIdx = (ty * DiagnosticGridSize) + tx;
                tileForeground[tileIdx]++;

                bool isOccluded = buffers.OccludedA[idx] || buffers.OccludedB[idx];
                if (isOccluded)
                {
                    occludedCount++;
                }

                double alphaDiff = Math.Abs(buffers.WarpedA[idx].Alpha - buffers.WarpedB[idx].Alpha) / 255.0;
                double colorDiff = 0.0;
                if ((buffers.WarpedA[idx].Alpha > alphaCutoff) && (buffers.WarpedB[idx].Alpha > alphaCutoff))
                {
                    colorDiff = (Math.Abs(buffers.WarpedA[idx].Red - buffers.WarpedB[idx].Red)
                        + Math.Abs(buffers.WarpedA[idx].Green - buffers.WarpedB[idx].Green)
                        + Math.Abs(buffers.WarpedA[idx].Blue - buffers.WarpedB[idx].Blue)) / (3.0 * 255.0);
                }

                double pixelGhost = Math.Max(alphaDiff, colorDiff);
                ghostErrorSum += pixelGhost;

                if (isOccluded || (pixelGhost > PixelGhostThreshold))
                {
                    tileIssues[tileIdx]++;
                }
            }
        }

        double occlusionRatio = foregroundCount > 0
            ? Math.Clamp((double)occludedCount / foregroundCount, 0.0, 1.0)
            : 0.0;
        double ghostingScore = foregroundCount > 0
            ? Math.Clamp(ghostErrorSum / foregroundCount, 0.0, 1.0)
            : 0.0;

        double sharpA = ComputeMeanEdgeSharpness(pixelsA, width, height, alphaCutoff);
        double sharpB = ComputeMeanEdgeSharpness(pixelsB, width, height, alphaCutoff);
        double sharpM = ComputeMeanEdgeSharpness(pixelsM, width, height, alphaCutoff);
        double avgRefSharp = 0.5 * (sharpA + sharpB);
        double edgeSharpnessDrop = avgRefSharp > SharpnessEpsilon
            ? Math.Clamp((avgRefSharp - sharpM) / avgRefSharp, 0.0, 1.0)
            : 0.0;

        SynthesisQualityThresholds clamped = thresholds.Clamp();
        bool passed = (ghostingScore <= clamped.MaxGhostingScore)
            && (edgeSharpnessDrop <= clamped.MaxEdgeSharpnessDrop)
            && (occlusionRatio <= clamped.MaxOcclusionRatio);

        return new PairSynthesisDiagnostic
        {
            PairIndex = pairIndex,
            FromFrameIndex = fromIndex,
            ToFrameIndex = toIndex,
            GhostingScore = Math.Round(ghostingScore, 4),
            EdgeSharpnessDrop = Math.Round(edgeSharpnessDrop, 4),
            OcclusionRatio = Math.Round(occlusionRatio, 4),
            PassedThresholds = passed,
            ProblemZones = BuildProblemZones(tileForeground, tileIssues)
        };
    }

    public static FrameInterpolationResult ExecuteWithFallback(
        string interpolatorName,
        FrameInterpolationRequest request,
        Func<int, int, double, WarpedPairBuffers> synthesizeStep)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Keyframes.Count == 0)
        {
            throw new ArgumentException("At least one keyframe is required.", nameof(request));
        }

        if (request.TargetFrameCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "TargetFrameCount must be positive.");
        }

        int keyCount = request.Keyframes.Count;
        int targetCount = request.TargetFrameCount;

        if ((keyCount == 1) || (targetCount <= keyCount))
        {
            var directFrames = new List<SKBitmap>(targetCount);
            for (int i = 0; i < targetCount; i++)
            {
                int srcIdx = (int)Math.Floor(i * (double)keyCount / targetCount) % keyCount;
                directFrames.Add(request.Keyframes[srcIdx].Copy());
            }

            return new FrameInterpolationResult(
                interpolatorName,
                directFrames,
                Array.Empty<PairSynthesisDiagnostic>());
        }

        int pairCount = request.Loop ? keyCount : keyCount - 1;
        var outputFrames = new List<SKBitmap>(targetCount);
        var pairDiagnostics = new PairSynthesisDiagnostic[pairCount];
        var bestMidpointDist = new double[pairCount];
        Array.Fill(bestMidpointDist, double.MaxValue);

        try
        {
            for (int j = 0; j < targetCount; j++)
            {
                double u = request.Loop
                    ? (j * (double)keyCount / targetCount)
                    : (j * (double)(keyCount - 1) / Math.Max(1, targetCount - 1));

                int fromIdx = (int)Math.Floor(u) % keyCount;
                int toIdx = (fromIdx + 1) % keyCount;
                double t = u - Math.Floor(u);

                if ((t < KeyframeSnapEpsilon) || (fromIdx == toIdx))
                {
                    outputFrames.Add(request.Keyframes[fromIdx].Copy());
                    continue;
                }

                WarpedPairBuffers buffers = synthesizeStep(fromIdx, toIdx, t);
                outputFrames.Add(buffers.Frame);

                if (fromIdx < pairCount)
                {
                    double distToMid = Math.Abs(t - MidpointPhase);
                    if (distToMid < bestMidpointDist[fromIdx])
                    {
                        bestMidpointDist[fromIdx] = distToMid;
                        pairDiagnostics[fromIdx] = EvaluatePairDiagnostics(
                            fromIdx,
                            fromIdx,
                            toIdx,
                            request.Keyframes[fromIdx],
                            request.Keyframes[toIdx],
                            buffers,
                            request.AlphaCutoff,
                            request.Thresholds);
                    }
                }
            }

            for (int p = 0; p < pairCount; p++)
            {
                if (bestMidpointDist[p] < double.MaxValue)
                {
                    continue;
                }

                int toIdx = (p + 1) % keyCount;
                using WarpedPairBuffers midBuffers = synthesizeStep(p, toIdx, MidpointPhase);
                pairDiagnostics[p] = EvaluatePairDiagnostics(
                    p,
                    p,
                    toIdx,
                    request.Keyframes[p],
                    request.Keyframes[toIdx],
                    midBuffers,
                    request.AlphaCutoff,
                    request.Thresholds);
            }

            bool allPassed = true;
            string? failureReason = null;
            foreach (PairSynthesisDiagnostic diag in pairDiagnostics)
            {
                if (!diag.PassedThresholds)
                {
                    allPassed = false;
                    failureReason = $"Pair {diag.FromFrameIndex}->{diag.ToFrameIndex} exceeded quality thresholds "
                        + $"(ghosting={diag.GhostingScore:F2}, sharpnessDrop={diag.EdgeSharpnessDrop:F2}, "
                        + $"occlusion={diag.OcclusionRatio:F2}).";
                    break;
                }
            }

            if (!allPassed && request.AutoFallbackToSource)
            {
                foreach (SKBitmap bmp in outputFrames)
                {
                    bmp.Dispose();
                }

                var fallbackFrames = new List<SKBitmap>(keyCount);
                foreach (SKBitmap src in request.Keyframes)
                {
                    fallbackFrames.Add(src.Copy());
                }

                return new FrameInterpolationResult(
                    interpolatorName,
                    fallbackFrames,
                    pairDiagnostics,
                    usedFallbackToSource: true,
                    fallbackReason: failureReason);
            }

            return new FrameInterpolationResult(
                interpolatorName,
                outputFrames,
                pairDiagnostics);
        }
        catch
        {
            foreach (SKBitmap bmp in outputFrames)
            {
                bmp.Dispose();
            }

            throw;
        }
    }

    private static double ComputeMeanEdgeSharpness(SKColor[] pixels, int width, int height, byte alphaCutoff)
    {
        double sumGrad = 0.0;
        int count = 0;

        for (int y = 1; y < height - 1; y++)
        {
            int row = y * width;
            for (int x = 1; x < width - 1; x++)
            {
                int idx = row + x;
                if (pixels[idx].Alpha <= alphaCutoff)
                {
                    continue;
                }

                double gx = (RgbaSynthesisPipeline.ComputeLuminance(pixels[idx + 1])
                    - RgbaSynthesisPipeline.ComputeLuminance(pixels[idx - 1])) * 0.5;
                double gy = (RgbaSynthesisPipeline.ComputeLuminance(pixels[idx + width])
                    - RgbaSynthesisPipeline.ComputeLuminance(pixels[idx - width])) * 0.5;
                double agx = (pixels[idx + 1].Alpha - pixels[idx - 1].Alpha) * 0.5;
                double agy = (pixels[idx + width].Alpha - pixels[idx - width].Alpha) * 0.5;

                sumGrad += Math.Sqrt((gx * gx) + (gy * gy) + (agx * agx) + (agy * agy));
                count++;
            }
        }

        return count > 0 ? sumGrad / count : 0.0;
    }

    private static List<WalkNormalizedRect> BuildProblemZones(int[] tileForeground, int[] tileIssues)
    {
        var zones = new List<WalkNormalizedRect>();
        double step = 1.0 / DiagnosticGridSize;

        for (int ty = 0; ty < DiagnosticGridSize; ty++)
        {
            for (int tx = 0; tx < DiagnosticGridSize; tx++)
            {
                int idx = (ty * DiagnosticGridSize) + tx;
                if (tileForeground[idx] < MinTileForegroundPixels)
                {
                    continue;
                }

                double issueRatio = (double)tileIssues[idx] / tileForeground[idx];
                if (issueRatio > MaxTileIssueRatio)
                {
                    zones.Add(new WalkNormalizedRect(
                        tx * step,
                        ty * step,
                        (tx + 1) * step,
                        (ty + 1) * step).Clamp());
                }
            }
        }

        return zones;
    }
}
