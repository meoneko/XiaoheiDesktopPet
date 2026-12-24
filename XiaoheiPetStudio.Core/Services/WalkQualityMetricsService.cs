using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Computes deterministic Tier-1 analytic trajectory metrics (<c>footSlide</c>, <c>jerk</c>,
/// <c>LDLJ</c>, <c>contactKink</c>) and Tier-2 pixel smoothness metrics (<c>bodyAnchorJitter</c>,
/// <c>baselineJitter</c>, <c>loopSeam</c>, <c>flickerScore</c>, <c>maskIoU</c>).
/// </summary>
public sealed class WalkQualityMetricsService
{
    private const double FiniteDiffEpsilon = 2e-5;
    private const double TorsoPatchHalfHeightRatio = 0.06;
    private const double TorsoPatchHalfWidthRatio = 0.10;
    private const double MaxAlphaSecondDiff = 510.0;
    private const int FlickerMapGridSize = 8;
    private readonly WalkMeshDeformer _deformer;

    public WalkQualityMetricsService(WalkMeshDeformer? deformer = null)
    {
        _deformer = deformer ?? new WalkMeshDeformer();
    }

    public WalkTier1Metrics ComputeTier1Analytic(
        WalkBoneRig boneRig,
        GaitProfile gaitProfile,
        int samplesPerCycle = 120)
    {
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        int samples = Math.Clamp(samplesPerCycle, 24, 720);
        double dt = 1.0 / samples;

        (WalkNormalizedPoint Pin, double Offset)[] limbs =
        {
            (boneRig.FrontLeftLeg, profile.FrontLeftPhaseOffset),
            (boneRig.BackRightLeg, profile.BackRightPhaseOffset),
            (boneRig.FrontRightLeg, profile.FrontRightPhaseOffset),
            (boneRig.BackLeftLeg, profile.BackLeftPhaseOffset)
        };

        double expectedStanceVelocity = (-2.0 * profile.LegStrideAmplitudeX) / profile.DutyFactor;
        double footSlideSqSum = 0.0;
        int stanceSampleCount = 0;

        for (int limbIdx = 0; limbIdx < limbs.Length; limbIdx++)
        {
            WalkNormalizedPoint pin = limbs[limbIdx].Pin;
            double offset = limbs[limbIdx].Offset;

            for (int i = 0; i < samples; i++)
            {
                double phase = (double)i / samples;
                double localPhase = GaitProfile.WrapPhase(phase - offset);
                if ((localPhase <= FiniteDiffEpsilon) || (localPhase >= (profile.DutyFactor - FiniteDiffEpsilon)))
                {
                    continue;
                }

                (double xPrev, _) = _deformer.TransformNormalizedPoint(pin, boneRig, profile, phase - (dt * 0.5));
                (double xNext, _) = _deformer.TransformNormalizedPoint(pin, boneRig, profile, phase + (dt * 0.5));
                double vx = (xNext - xPrev) / dt;
                double err = vx - expectedStanceVelocity;
                footSlideSqSum += err * err;
                stanceSampleCount++;
            }
        }

        double footSlide = stanceSampleCount > 0
            ? Math.Sqrt(footSlideSqSum / stanceSampleCount)
            : 0.0;

        double maxContactKink = ComputeMaxContactKink(profile);
        (double totalJerk, double ldlj) = ComputeTrajectoryJerkAndLdlj(boneRig, profile, samples);

        return new WalkTier1Metrics
        {
            FootSlide = Math.Round(footSlide, 6),
            Jerk = Math.Round(totalJerk, 4),
            Ldlj = Math.Round(ldlj, 4),
            ContactKink = Math.Round(maxContactKink, 6)
        };
    }

    public WalkTier1Metrics ComputeTier1SinusoidalBaseline(
        GaitProfile gaitProfile,
        int samplesPerCycle = 120)
    {
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        int samples = Math.Clamp(samplesPerCycle, 24, 720);
        double dt = 1.0 / samples;
        double expectedStanceVelocity = (-2.0 * profile.LegStrideAmplitudeX) / profile.DutyFactor;

        double footSlideSqSum = 0.0;
        int stanceCount = 0;

        for (int i = 0; i < samples; i++)
        {
            double u = (double)i / samples;
            if (u <= profile.DutyFactor)
            {
                double vx = 2.0 * Math.PI * profile.LegStrideAmplitudeX * Math.Cos(u * 2.0 * Math.PI);
                double err = vx - expectedStanceVelocity;
                footSlideSqSum += err * err;
                stanceCount++;
            }
        }

        // Legacy sinusoidal lift: -Max(0, cos(2*pi*u)) has a velocity/acceleration kink at u=0.25 and u=0.75.
        double h = FiniteDiffEpsilon;
        double vBefore = FirstDerivativeSinusoidY(0.25 - h, profile.LegLiftAmplitudeY);
        double vAfter = FirstDerivativeSinusoidY(0.25 + h, profile.LegLiftAmplitudeY);
        double contactKink = Math.Abs(vAfter - vBefore) / (2.0 * h);

        return new WalkTier1Metrics
        {
            FootSlide = Math.Round(stanceCount > 0 ? Math.Sqrt(footSlideSqSum / stanceCount) : 0.0, 6),
            Jerk = 0.0,
            Ldlj = 0.0,
            ContactKink = Math.Round(contactKink, 4)
        };
    }

    public WalkTier2Metrics ComputeTier2Pixel(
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

        var baselines = new double[frameCount];
        var anchorCentroidsX = new double[frameCount];
        var anchorCentroidsY = new double[frameCount];

        int bandTop = Math.Clamp((int)Math.Round((anchorPoint.Y - TorsoPatchHalfHeightRatio) * frameHeight), 0, frameHeight - 1);
        int bandBottom = Math.Clamp(
            (int)Math.Round((anchorPoint.Y + TorsoPatchHalfHeightRatio) * frameHeight),
            bandTop + 1,
            frameHeight);
        int bandLeft = Math.Clamp((int)Math.Round((anchorPoint.X - TorsoPatchHalfWidthRatio) * frameWidth), 0, frameWidth - 1);
        int bandRight = Math.Clamp(
            (int)Math.Round((anchorPoint.X + TorsoPatchHalfWidthRatio) * frameWidth),
            bandLeft + 1,
            frameWidth);

        for (int f = 0; f < frameCount; f++)
        {
            int offsetX = f * frameWidth;
            int maxY = -1;
            double sumX = 0.0;
            double sumY = 0.0;
            int count = 0;

            for (int y = 0; y < frameHeight; y++)
            {
                int rowStart = (y * stripWidth) + offsetX;
                bool inTorsoY = (y >= bandTop) && (y < bandBottom);

                for (int x = 0; x < frameWidth; x++)
                {
                    if (pixels[rowStart + x].Alpha > alphaCutoff)
                    {
                        if (y > maxY)
                        {
                            maxY = y;
                        }

                        if (inTorsoY && (x >= bandLeft) && (x < bandRight))
                        {
                            sumX += x;
                            sumY += y;
                            count++;
                        }
                    }
                }
            }

            baselines[f] = maxY >= 0 ? maxY : frameHeight - 1;
            anchorCentroidsX[f] = count > 0 ? sumX / count : frameWidth * 0.5;
            anchorCentroidsY[f] = count > 0 ? sumY / count : frameHeight * anchorPoint.Y;
        }

        double baselineJitter = ComputeRange(baselines);
        double bodyAnchorJitter = ComputeCentroidRmsJitter(anchorCentroidsX, anchorCentroidsY);
        (double loopSeam, double maskIoU, double flickerScore) = ComputeTemporalPixelMetrics(
            pixels,
            stripWidth,
            frameCount,
            frameWidth,
            frameHeight,
            alphaCutoff);

        double[] flickerMap = DownsampleFlickerMap(
            ComputeFlickerHeatmap(walkStrip, frameCount, frameWidth, frameHeight),
            frameWidth,
            frameHeight,
            FlickerMapGridSize);

        return new WalkTier2Metrics
        {
            BodyAnchorJitter = Math.Round(bodyAnchorJitter, 4),
            BaselineJitter = Math.Round(baselineJitter, 4),
            LoopSeam = Math.Round(loopSeam, 4),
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

        int cellSize = frameWidth * frameHeight;
        var heatmap = new float[cellSize];
        if (frameCount < 3)
        {
            return heatmap;
        }

        SKColor[] pixels = walkStrip.Pixels;
        int stripWidth = walkStrip.Width;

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
                    SKColor pPrev = pixels[rowBase + (fPrev * frameWidth) + x];
                    SKColor pCurr = pixels[rowBase + (f * frameWidth) + x];
                    SKColor pNext = pixels[rowBase + (fNext * frameWidth) + x];

                    float secondDiff = (float)(Math.Abs(pNext.Alpha - (2 * pCurr.Alpha) + pPrev.Alpha) / MaxAlphaSecondDiff);
                    heatmap[outRow + x] += secondDiff / frameCount;
                }
            }
        }

        return heatmap;
    }

    private static double ComputeMaxContactKink(GaitProfile profile)
    {
        const double h = 1e-5;
        double d = profile.DutyFactor;

        double kinkLiftoffX = Math.Abs(
            LimbSecondDerivative(d, h, profile, isY: false, forward: true)
            - LimbSecondDerivative(d, h, profile, isY: false, forward: false));
        double kinkLiftoffY = Math.Abs(
            LimbSecondDerivative(d, h, profile, isY: true, forward: true)
            - LimbSecondDerivative(d, h, profile, isY: true, forward: false));

        double kinkTouchdownX = Math.Abs(
            LimbSecondDerivative(0.0, h, profile, isY: false, forward: true)
            - LimbSecondDerivative(1.0, h, profile, isY: false, forward: false));
        double kinkTouchdownY = Math.Abs(
            LimbSecondDerivative(0.0, h, profile, isY: true, forward: true)
            - LimbSecondDerivative(1.0, h, profile, isY: true, forward: false));

        return Math.Max(
            Math.Max(kinkLiftoffX, kinkLiftoffY),
            Math.Max(kinkTouchdownX, kinkTouchdownY));
    }

    private static double LimbSecondDerivative(
        double u,
        double h,
        GaitProfile profile,
        bool isY,
        bool forward)
    {
        double u0 = forward ? u : u - (2.0 * h);
        double u1 = forward ? u + h : u - h;
        double u2 = forward ? u + (2.0 * h) : u;

        (double x0, double y0, _) = WalkMeshDeformer.EvaluateLimbDisplacement(
            u0, profile.DutyFactor, profile.LegStrideAmplitudeX, profile.LegLiftAmplitudeY);
        (double x1, double y1, _) = WalkMeshDeformer.EvaluateLimbDisplacement(
            u1, profile.DutyFactor, profile.LegStrideAmplitudeX, profile.LegLiftAmplitudeY);
        (double x2, double y2, _) = WalkMeshDeformer.EvaluateLimbDisplacement(
            u2, profile.DutyFactor, profile.LegStrideAmplitudeX, profile.LegLiftAmplitudeY);

        double v0 = isY ? y0 : x0;
        double v1 = isY ? y1 : x1;
        double v2 = isY ? y2 : x2;
        return (v2 - (2.0 * v1) + v0) / (h * h);
    }

    private static double FirstDerivativeSinusoidY(double u, double ay)
    {
        double h = FiniteDiffEpsilon * 0.25;
        double y0 = -Math.Max(0.0, Math.Cos((u - h) * 2.0 * Math.PI)) * ay;
        double y2 = -Math.Max(0.0, Math.Cos((u + h) * 2.0 * Math.PI)) * ay;
        return (y2 - y0) / (2.0 * h);
    }

    private (double TotalJerk, double Ldlj) ComputeTrajectoryJerkAndLdlj(
        WalkBoneRig boneRig,
        GaitProfile profile,
        int samples)
    {
        WalkNormalizedPoint[] tracked = { boneRig.Head, boneRig.Tail, profile.AnchorPoint };
        double dt = 1.0 / samples;
        double jerkSqIntegral = 0.0;
        double peakSpeedSq = 1e-8;

        for (int p = 0; p < tracked.Length; p++)
        {
            var xs = new double[samples];
            var ys = new double[samples];
            for (int i = 0; i < samples; i++)
            {
                (xs[i], ys[i]) = _deformer.TransformNormalizedPoint(
                    tracked[p],
                    boneRig,
                    profile,
                    (double)i / samples);
            }

            for (int i = 0; i < samples; i++)
            {
                int iPrev = (i - 1 + samples) % samples;
                int iNext = (i + 1) % samples;
                int iNext2 = (i + 2) % samples;

                double vx = (xs[iNext] - xs[iPrev]) / (2.0 * dt);
                double vy = (ys[iNext] - ys[iPrev]) / (2.0 * dt);
                peakSpeedSq = Math.Max(peakSpeedSq, (vx * vx) + (vy * vy));

                double jx = (xs[iNext2] - (3.0 * xs[iNext]) + (3.0 * xs[i]) - xs[iPrev]) / (dt * dt * dt);
                double jy = (ys[iNext2] - (3.0 * ys[iNext]) + (3.0 * ys[i]) - ys[iPrev]) / (dt * dt * dt);
                jerkSqIntegral += ((jx * jx) + (jy * jy)) * dt;
            }
        }

        double dimensionlessJerk = jerkSqIntegral / peakSpeedSq;
        double ldlj = -Math.Log(1.0 + dimensionlessJerk);
        return (Math.Sqrt(jerkSqIntegral), ldlj);
    }

    private static (double LoopSeam, double MaskIoU, double FlickerScore) ComputeTemporalPixelMetrics(
        SKColor[] pixels,
        int stripWidth,
        int frameCount,
        int frameWidth,
        int frameHeight,
        byte alphaCutoff)
    {
        if (frameCount < 2)
        {
            return (0.0, 1.0, 0.0);
        }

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

                    pairDiff += (Math.Abs(a.Red - b.Red)
                        + Math.Abs(a.Green - b.Green)
                        + Math.Abs(a.Blue - b.Blue)
                        + Math.Abs(a.Alpha - b.Alpha)) / (4.0 * 255.0);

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

            double normalizedPairDiff = pairDiff / (frameWidth * frameHeight);
            if (f == (frameCount - 1))
            {
                seamDelta = normalizedPairDiff;
            }
            else
            {
                adjacentDeltaSum += normalizedPairDiff;
            }

            iouSum += union > 0 ? (double)intersection / union : 1.0;
        }

        double meanAdjacent = adjacentDeltaSum / Math.Max(1, frameCount - 1);
        double loopSeam = meanAdjacent > 1e-6 ? seamDelta / meanAdjacent : seamDelta;
        double maskIoU = iouSum / frameCount;

        double flickerSum = 0.0;
        if (frameCount >= 3)
        {
            for (int f = 0; f < frameCount; f++)
            {
                int fPrev = (f - 1 + frameCount) % frameCount;
                int fNext = (f + 1) % frameCount;
                for (int y = 0; y < frameHeight; y += 2)
                {
                    int rowBase = y * stripWidth;
                    for (int x = 0; x < frameWidth; x += 2)
                    {
                        byte a0 = pixels[rowBase + (fPrev * frameWidth) + x].Alpha;
                        byte a1 = pixels[rowBase + (f * frameWidth) + x].Alpha;
                        byte a2 = pixels[rowBase + (fNext * frameWidth) + x].Alpha;
                        flickerSum += Math.Abs(a2 - (2 * a1) + a0) / MaxAlphaSecondDiff;
                    }
                }
            }

            int sampledPixels = ((frameHeight + 1) / 2) * ((frameWidth + 1) / 2) * frameCount;
            flickerSum /= Math.Max(1, sampledPixels);
        }

        return (loopSeam, maskIoU, flickerSum);
    }

    private static double ComputeRange(double[] values)
    {
        double min = double.MaxValue;
        double max = double.MinValue;
        for (int i = 0; i < values.Length; i++)
        {
            min = Math.Min(min, values[i]);
            max = Math.Max(max, values[i]);
        }

        return max - min;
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

    private static double[] DownsampleFlickerMap(
        float[] heatmap,
        int width,
        int height,
        int gridSize)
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
