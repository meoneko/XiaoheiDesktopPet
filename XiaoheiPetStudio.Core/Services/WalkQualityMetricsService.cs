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
                double localPhase = WrapPhase(phase - offset);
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

        int bandTop = Math.Clamp((int)Math.Round((anchorPoint.Y - 0.06) * frameHeight), 0, frameHeight - 1);
        int bandBottom = Math.Clamp((int)Math.Round((anchorPoint.Y + 0.06) * frameHeight), bandTop + 1, frameHeight);
        int bandLeft = Math.Clamp((int)Math.Round((anchorPoint.X - 0.10) * frameWidth), 0, frameWidth - 1);
        int bandRight = Math.Clamp((int)Math.Round((anchorPoint.X + 0.10) * frameWidth), bandLeft + 1, frameWidth);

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

        return new WalkTier2Metrics
        {
            BodyAnchorJitter = Math.Round(bodyAnchorJitter, 4),
            BaselineJitter = Math.Round(baselineJitter, 4),
            LoopSeam = Math.Round(loopSeam, 4),
            FlickerScore = Math.Round(flickerScore, 4),
            MaskIoU = Math.Round(maskIoU, 4)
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

                    float secondDiff = (Math.Abs(pNext.Alpha - (2 * pCurr.Alpha) + pPrev.Alpha) / 510f);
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
        double ax = profile.LegStrideAmplitudeX;
        double ay = profile.LegLiftAmplitudeY;

        double kinkLiftoffX = Math.Abs(
            ForwardSecondDerivativeX(d, h, d, ax, ay) - BackwardSecondDerivativeX(d, h, d, ax, ay));
        double kinkLiftoffY = Math.Abs(
            ForwardSecondDerivativeY(d, h, d, ax, ay) - BackwardSecondDerivativeY(d, h, d, ax, ay));

        double kinkTouchdownX = Math.Abs(
            ForwardSecondDerivativeX(0.0, h, d, ax, ay) - BackwardSecondDerivativeX(1.0, h, d, ax, ay));
        double kinkTouchdownY = Math.Abs(
            ForwardSecondDerivativeY(0.0, h, d, ax, ay) - BackwardSecondDerivativeY(1.0, h, d, ax, ay));

        return Math.Max(
            Math.Max(kinkLiftoffX, kinkLiftoffY),
            Math.Max(kinkTouchdownX, kinkTouchdownY));
    }

    private static double ForwardSecondDerivativeX(double u, double h, double d, double ax, double ay)
    {
        (double x0, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u, d, ax, ay);
        (double x1, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u + h, d, ax, ay);
        (double x2, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u + (2.0 * h), d, ax, ay);
        return (x2 - (2.0 * x1) + x0) / (h * h);
    }

    private static double BackwardSecondDerivativeX(double u, double h, double d, double ax, double ay)
    {
        (double x0, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u - (2.0 * h), d, ax, ay);
        (double x1, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u - h, d, ax, ay);
        (double x2, _, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u, d, ax, ay);
        return (x2 - (2.0 * x1) + x0) / (h * h);
    }

    private static double ForwardSecondDerivativeY(double u, double h, double d, double ax, double ay)
    {
        (_, double y0, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u, d, ax, ay);
        (_, double y1, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u + h, d, ax, ay);
        (_, double y2, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u + (2.0 * h), d, ax, ay);
        return (y2 - (2.0 * y1) + y0) / (h * h);
    }

    private static double BackwardSecondDerivativeY(double u, double h, double d, double ax, double ay)
    {
        (_, double y0, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u - (2.0 * h), d, ax, ay);
        (_, double y1, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u - h, d, ax, ay);
        (_, double y2, _) = WalkMeshDeformer.EvaluateLimbDisplacement(u, d, ax, ay);
        return (y2 - (2.0 * y1) + y0) / (h * h);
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
                        flickerSum += Math.Abs(a2 - (2 * a1) + a0) / 510.0;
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

    private static double WrapPhase(double phase)
    {
        double wrapped = phase % 1.0;
        if (wrapped < 0.0)
        {
            wrapped += 1.0;
        }

        return wrapped;
    }
}
