using System;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Maps between unit-hypercube optimization vectors and <see cref="GaitProfile"/>, and evaluates
/// style-weighted Tier-1, Tier-2, and Fidelity Penalty scores.
/// </summary>
public sealed class WalkObjectiveEvaluator
{
    public const int SearchDimensions = 14;

    private const double JerkScale = 0.05;
    private const double LdljScale = 0.05;
    private const double ContactKinkScale = 0.01;
    private const double FlickerScale = 10.0;
    private const double IoUPenaltyScale = 5.0;
    private const double MaxScaledTerm = 50.0;
    private const double LegFloorWeight = 4.0;
    private const double HeadFloorWeight = 0.5;
    private const double TailFloorWeight = 0.75;
    private const double AmplitudeTrackingWeight = 0.15;
    private const double TrackedAmplitudeCount = 6.0;

    public double[] Encode(GaitProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        GaitProfile n = profile.Normalized();
        return new[]
        {
            NormalizeRange(n.DutyFactor, GaitProfile.MinDutyFactor, GaitProfile.MaxDutyFactor),
            n.FrontLeftPhaseOffset,
            n.BackRightPhaseOffset,
            n.FrontRightPhaseOffset,
            n.BackLeftPhaseOffset,
            NormalizeRange(n.LegStrideAmplitudeX, 0.0, GaitProfile.MaxLegAmplitude),
            NormalizeRange(n.LegLiftAmplitudeY, 0.0, GaitProfile.MaxLegAmplitude),
            NormalizeRange(n.HeadBobAmplitudeX, 0.0, GaitProfile.MaxHeadBobAmplitude),
            NormalizeRange(n.HeadBobAmplitudeY, 0.0, GaitProfile.MaxHeadBobAmplitude),
            NormalizeRange(n.TailSwayAmplitudeX, 0.0, GaitProfile.MaxTailSwayAmplitude),
            NormalizeRange(n.TailSwayAmplitudeY, 0.0, GaitProfile.MaxTailSwayAmplitude),
            NormalizeRange(n.LegInfluenceSigma, GaitProfile.MinLegInfluenceSigma, GaitProfile.MaxLegInfluenceSigma),
            NormalizeRange(n.TailInfluenceSigma, GaitProfile.MinTailInfluenceSigma, GaitProfile.MaxTailInfluenceSigma),
            NormalizeRange(n.HeadInfluenceSigma, GaitProfile.MinHeadInfluenceSigma, GaitProfile.MaxHeadInfluenceSigma)
        };
    }

    public GaitProfile Decode(double[] vector, GaitProfile template)
    {
        ArgumentNullException.ThrowIfNull(vector);
        ArgumentNullException.ThrowIfNull(template);

        if (vector.Length < SearchDimensions)
        {
            throw new ArgumentException($"Expected at least {SearchDimensions} dimensions.", nameof(vector));
        }

        return new GaitProfile
        {
            DutyFactor = DenormalizeRange(vector[0], GaitProfile.MinDutyFactor, GaitProfile.MaxDutyFactor),
            FrontLeftPhaseOffset = vector[1],
            BackRightPhaseOffset = vector[2],
            FrontRightPhaseOffset = vector[3],
            BackLeftPhaseOffset = vector[4],
            LegStrideAmplitudeX = DenormalizeRange(vector[5], 0.0, GaitProfile.MaxLegAmplitude),
            LegLiftAmplitudeY = DenormalizeRange(vector[6], 0.0, GaitProfile.MaxLegAmplitude),
            HeadBobAmplitudeX = DenormalizeRange(vector[7], 0.0, GaitProfile.MaxHeadBobAmplitude),
            HeadBobAmplitudeY = DenormalizeRange(vector[8], 0.0, GaitProfile.MaxHeadBobAmplitude),
            TailSwayAmplitudeX = DenormalizeRange(vector[9], 0.0, GaitProfile.MaxTailSwayAmplitude),
            TailSwayAmplitudeY = DenormalizeRange(vector[10], 0.0, GaitProfile.MaxTailSwayAmplitude),
            LegInfluenceSigma = DenormalizeRange(
                vector[11],
                GaitProfile.MinLegInfluenceSigma,
                GaitProfile.MaxLegInfluenceSigma),
            TailInfluenceSigma = DenormalizeRange(
                vector[12],
                GaitProfile.MinTailInfluenceSigma,
                GaitProfile.MaxTailInfluenceSigma),
            HeadInfluenceSigma = DenormalizeRange(
                vector[13],
                GaitProfile.MinHeadInfluenceSigma,
                GaitProfile.MaxHeadInfluenceSigma),
            GridColumns = template.GridColumns,
            GridRows = template.GridRows,
            AnchorPoint = template.AnchorPoint
        }.Normalized();
    }

    public double ComputeFidelityPenalty(
        GaitProfile candidate,
        GaitProfile reference,
        OptimizationObjective objective)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(objective);

        OptimizationObjective obj = objective.Normalized();
        double minRatio = obj.MinimumMotionRatio;

        double targetStrideX = ResolveTarget(
            obj.TargetLegStrideAmplitudeX,
            reference.LegStrideAmplitudeX,
            GaitProfile.DefaultLegStrideAmplitudeX);
        double targetLiftY = ResolveTarget(
            obj.TargetLegLiftAmplitudeY,
            reference.LegLiftAmplitudeY,
            GaitProfile.DefaultLegLiftAmplitudeY);
        double targetHeadX = ResolveTarget(
            obj.TargetHeadBobAmplitudeX,
            reference.HeadBobAmplitudeX,
            GaitProfile.DefaultHeadBobAmplitudeX);
        double targetHeadY = ResolveTarget(
            obj.TargetHeadBobAmplitudeY,
            reference.HeadBobAmplitudeY,
            GaitProfile.DefaultHeadBobAmplitudeY);
        double targetTailX = ResolveTarget(
            obj.TargetTailSwayAmplitudeX,
            reference.TailSwayAmplitudeX,
            GaitProfile.DefaultTailSwayAmplitudeX);
        double targetTailY = ResolveTarget(
            obj.TargetTailSwayAmplitudeY,
            reference.TailSwayAmplitudeY,
            GaitProfile.DefaultTailSwayAmplitudeY);

        double legFloorPenalty =
            ComputeFloorDeficit(candidate.LegStrideAmplitudeX, targetStrideX, minRatio, LegFloorWeight)
            + ComputeFloorDeficit(candidate.LegLiftAmplitudeY, targetLiftY, minRatio, LegFloorWeight);

        double secondaryFloorPenalty =
            ComputeFloorDeficit(candidate.HeadBobAmplitudeX, targetHeadX, minRatio, HeadFloorWeight)
            + ComputeFloorDeficit(candidate.HeadBobAmplitudeY, targetHeadY, minRatio, HeadFloorWeight)
            + ComputeFloorDeficit(candidate.TailSwayAmplitudeX, targetTailX, minRatio, TailFloorWeight)
            + ComputeFloorDeficit(candidate.TailSwayAmplitudeY, targetTailY, minRatio, TailFloorWeight);

        double trackingPenalty = AmplitudeTrackingWeight * (
            NormalizedSquaredDiff(candidate.LegStrideAmplitudeX, targetStrideX, GaitProfile.MaxLegAmplitude)
            + NormalizedSquaredDiff(candidate.LegLiftAmplitudeY, targetLiftY, GaitProfile.MaxLegAmplitude)
            + NormalizedSquaredDiff(candidate.HeadBobAmplitudeX, targetHeadX, GaitProfile.MaxHeadBobAmplitude)
            + NormalizedSquaredDiff(candidate.HeadBobAmplitudeY, targetHeadY, GaitProfile.MaxHeadBobAmplitude)
            + NormalizedSquaredDiff(candidate.TailSwayAmplitudeX, targetTailX, GaitProfile.MaxTailSwayAmplitude)
            + NormalizedSquaredDiff(candidate.TailSwayAmplitudeY, targetTailY, GaitProfile.MaxTailSwayAmplitude))
            / TrackedAmplitudeCount;

        return obj.FidelityPenaltyWeight * (legFloorPenalty + secondaryFloorPenalty + trackingPenalty);
    }

    public double ScoreTier1(
        WalkTier1Metrics metrics,
        double fidelityPenalty,
        OptimizationObjective objective)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(objective);

        OptimizationObjective obj = objective.Normalized();
        double jerkTerm = Math.Min(MaxScaledTerm, Math.Max(0.0, metrics.Jerk) * JerkScale);
        double ldljTerm = Math.Min(MaxScaledTerm, Math.Max(0.0, -metrics.Ldlj) * LdljScale);
        double kinkTerm = Math.Min(MaxScaledTerm, Math.Max(0.0, metrics.ContactKink) * ContactKinkScale);

        return (obj.FootSlideWeight * metrics.FootSlide)
            + (obj.JerkWeight * jerkTerm)
            + (obj.LdljWeight * ldljTerm)
            + (obj.ContactKinkWeight * kinkTerm)
            + fidelityPenalty;
    }

    public double ScoreTier2(
        WalkTier2Metrics metrics,
        OptimizationObjective objective)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(objective);

        OptimizationObjective obj = objective.Normalized();
        double iouPenalty = Math.Max(0.0, 1.0 - metrics.MaskIoU) * IoUPenaltyScale;

        return (obj.BodyAnchorJitterWeight * metrics.BodyAnchorJitter)
            + (obj.BaselineJitterWeight * metrics.BaselineJitter)
            + (obj.LoopSeamWeight * metrics.LoopSeam)
            + (obj.FlickerScoreWeight * metrics.FlickerScore * FlickerScale)
            + (obj.MaskIoUPenaltyWeight * iouPenalty);
    }

    private static double ResolveTarget(double? explicitTarget, double referenceValue, double defaultValue)
    {
        if (explicitTarget.HasValue && double.IsFinite(explicitTarget.Value) && (explicitTarget.Value > 1e-6))
        {
            return explicitTarget.Value;
        }

        if (double.IsFinite(referenceValue) && (referenceValue > 1e-6))
        {
            return referenceValue;
        }

        return defaultValue;
    }

    private static double ComputeFloorDeficit(double actual, double target, double minRatio, double weight)
    {
        double floor = target * minRatio;
        if ((floor <= 1e-9) || (actual >= floor))
        {
            return 0.0;
        }

        double deficit = (floor - actual) / floor;
        return weight * deficit * deficit;
    }

    private static double NormalizedSquaredDiff(double actual, double target, double maxRange)
    {
        double diff = (actual - target) / Math.Max(1e-6, maxRange);
        return diff * diff;
    }

    private static double NormalizeRange(double value, double min, double max)
    {
        if (max <= min)
        {
            return 0.0;
        }

        return Math.Clamp((value - min) / (max - min), 0.0, 1.0);
    }

    private static double DenormalizeRange(double u, double min, double max)
    {
        return min + (Math.Clamp(u, 0.0, 1.0) * (max - min));
    }
}
