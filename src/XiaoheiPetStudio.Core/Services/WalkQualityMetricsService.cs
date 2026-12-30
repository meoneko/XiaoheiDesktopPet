using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Computes deterministic Tier-1 analytic trajectory metrics (<c>footSlide</c>, <c>jerk</c>,
/// <c>LDLJ</c>, <c>contactKink</c>) and delegates Tier-2 pixel smoothness metrics to
/// <see cref="WalkPixelMetricsAnalyzer"/>.
/// </summary>
public sealed class WalkQualityMetricsService
{
    private const double FiniteDiffEpsilon = 2e-5;
    private const double StanceEdgeMargin = 0.015;

    private readonly WalkMeshDeformer _deformer;
    private readonly WalkPixelMetricsAnalyzer _pixelAnalyzer;

    public WalkQualityMetricsService(
        WalkMeshDeformer? deformer = null,
        WalkPixelMetricsAnalyzer? pixelAnalyzer = null)
    {
        _deformer = deformer ?? new WalkMeshDeformer();
        _pixelAnalyzer = pixelAnalyzer ?? new WalkPixelMetricsAnalyzer();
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

        // Batch-sample all 7 tracked points (4 paws + head + tail + anchor) in one bone pass per phase.
        ReadOnlySpan<WalkNormalizedPoint> tracked = stackalloc WalkNormalizedPoint[]
        {
            boneRig.FrontLeftLeg,
            boneRig.BackRightLeg,
            boneRig.FrontRightLeg,
            boneRig.BackLeftLeg,
            boneRig.Head,
            boneRig.Tail,
            profile.AnchorPoint
        };

        double[] offsets =
        {
            profile.FrontLeftPhaseOffset,
            profile.BackRightPhaseOffset,
            profile.FrontRightPhaseOffset,
            profile.BackLeftPhaseOffset
        };

        var xs = new double[7, samples];
        var ys = new double[7, samples];
        Span<(double X, double Y)> buffer = stackalloc (double X, double Y)[7];

        for (int i = 0; i < samples; i++)
        {
            _deformer.TransformNormalizedPoints(tracked, boneRig, profile, (double)i / samples, buffer);
            for (int p = 0; p < 7; p++)
            {
                xs[p, i] = buffer[p].X;
                ys[p, i] = buffer[p].Y;
            }
        }

        double footSlide = ComputeRelativeFootSlide(xs, ys, offsets, profile.DutyFactor, samples, dt);
        double maxContactKink = ComputeMaxContactKink(profile);
        (double totalJerk, double ldlj) = ComputeTrajectoryJerkAndLdlj(xs, ys, samples, dt);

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

        // Legacy sinusoidal deformer: dx = sin(2*pi*u) * Ax, dy = -max(0, cos(2*pi*u)) * Ay.
        // True stance (dy == 0, paw moving backward) is u in [0.25, 0.75] with mean vx = -4 * Ax.
        double meanStanceVx = -4.0 * profile.LegStrideAmplitudeX;
        double footSlideSqSum = 0.0;
        int stanceCount = 0;

        for (int i = 0; i < samples; i++)
        {
            double u = (double)i / samples;
            if ((u > (0.25 + StanceEdgeMargin)) && (u < (0.75 - StanceEdgeMargin)))
            {
                double vx = 2.0 * Math.PI * profile.LegStrideAmplitudeX * Math.Cos(u * 2.0 * Math.PI);
                double err = vx - meanStanceVx;
                footSlideSqSum += err * err;
                stanceCount++;
            }
        }

        double h = FiniteDiffEpsilon;
        double vBefore = FirstDerivativeSinusoidY(0.25 - h, profile.LegLiftAmplitudeY);
        double vAfter = FirstDerivativeSinusoidY(0.25 + h, profile.LegLiftAmplitudeY);
        double contactKink = Math.Abs(vAfter - vBefore) / (2.0 * h);

        (double jerk, double ldlj) = ComputeSinusoidalHeadTailJerk(profile, samples, dt);

        return new WalkTier1Metrics
        {
            FootSlide = Math.Round(stanceCount > 0 ? Math.Sqrt(footSlideSqSum / stanceCount) : 0.0, 6),
            Jerk = Math.Round(jerk, 4),
            Ldlj = Math.Round(ldlj, 4),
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
        return _pixelAnalyzer.Compute(walkStrip, frameCount, frameWidth, frameHeight, anchorPoint, alphaCutoff);
    }

    public float[] ComputeFlickerHeatmap(
        SKBitmap walkStrip,
        int frameCount,
        int frameWidth,
        int frameHeight)
    {
        return _pixelAnalyzer.ComputeFlickerHeatmap(walkStrip, frameCount, frameWidth, frameHeight);
    }

    private static double ComputeRelativeFootSlide(
        double[,] xs,
        double[,] ys,
        double[] offsets,
        double dutyFactor,
        int samples,
        double dt)
    {
        const int anchorIdx = 6;
        var stanceVxs = new double[4 * samples];
        var stanceVys = new double[4 * samples];
        int count = 0;
        double meanVx = 0.0;

        for (int limb = 0; limb < 4; limb++)
        {
            double offset = offsets[limb];
            for (int i = 0; i < samples; i++)
            {
                double phase = (double)i / samples;
                double localPhase = GaitProfile.WrapPhase(phase - offset);
                if ((localPhase <= StanceEdgeMargin) || (localPhase >= (dutyFactor - StanceEdgeMargin)))
                {
                    continue;
                }

                int prev = (i - 1 + samples) % samples;
                int next = (i + 1) % samples;

                double relPrevX = xs[limb, prev] - xs[anchorIdx, prev];
                double relNextX = xs[limb, next] - xs[anchorIdx, next];
                double relPrevY = ys[limb, prev] - ys[anchorIdx, prev];
                double relNextY = ys[limb, next] - ys[anchorIdx, next];

                double vx = (relNextX - relPrevX) / (2.0 * dt);
                double vy = (relNextY - relPrevY) / (2.0 * dt);

                stanceVxs[count] = vx;
                stanceVys[count] = vy;
                meanVx += vx;
                count++;
            }
        }

        if (count == 0)
        {
            return 0.0;
        }

        meanVx /= count;
        double sqErrSum = 0.0;
        for (int i = 0; i < count; i++)
        {
            double errX = stanceVxs[i] - meanVx;
            double errY = stanceVys[i];
            sqErrSum += (errX * errX) + (errY * errY);
        }

        return Math.Sqrt(sqErrSum / count);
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

    private static (double TotalJerk, double Ldlj) ComputeTrajectoryJerkAndLdlj(
        double[,] xs,
        double[,] ys,
        int samples,
        double dt)
    {
        int[] indices = { 4, 5, 6 };
        double jerkSqIntegral = 0.0;
        double peakSpeedSq = 1e-8;
        double dt3 = dt * dt * dt;

        for (int idx = 0; idx < indices.Length; idx++)
        {
            int p = indices[idx];
            for (int i = 0; i < samples; i++)
            {
                int iPrev = (i - 1 + samples) % samples;
                int iNext = (i + 1) % samples;
                int iNext2 = (i + 2) % samples;

                double vx = (xs[p, iNext] - xs[p, iPrev]) / (2.0 * dt);
                double vy = (ys[p, iNext] - ys[p, iPrev]) / (2.0 * dt);
                peakSpeedSq = Math.Max(peakSpeedSq, (vx * vx) + (vy * vy));

                double jx = (xs[p, iNext2] - (3.0 * xs[p, iNext]) + (3.0 * xs[p, i]) - xs[p, iPrev]) / dt3;
                double jy = (ys[p, iNext2] - (3.0 * ys[p, iNext]) + (3.0 * ys[p, i]) - ys[p, iPrev]) / dt3;
                jerkSqIntegral += ((jx * jx) + (jy * jy)) * dt;
            }
        }

        double dimensionlessJerk = jerkSqIntegral / peakSpeedSq;
        double ldlj = -Math.Log(1.0 + dimensionlessJerk);
        return (Math.Sqrt(jerkSqIntegral), ldlj);
    }

    private static (double TotalJerk, double Ldlj) ComputeSinusoidalHeadTailJerk(
        GaitProfile profile,
        int samples,
        double dt)
    {
        var xs = new double[7, samples];
        var ys = new double[7, samples];

        for (int i = 0; i < samples; i++)
        {
            double angle = ((double)i / samples) * (Math.PI * 2.0);
            xs[4, i] = Math.Cos(angle) * profile.HeadBobAmplitudeX;
            ys[4, i] = -Math.Sin(2.0 * angle) * profile.HeadBobAmplitudeY;
            xs[5, i] = Math.Sin(angle) * profile.TailSwayAmplitudeX;
            ys[5, i] = -Math.Cos(angle) * profile.TailSwayAmplitudeY;
        }

        return ComputeTrajectoryJerkAndLdlj(xs, ys, samples, dt);
    }
}
