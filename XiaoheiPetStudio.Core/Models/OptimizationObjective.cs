using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Style-weighted multi-objective cost function with a Fidelity Penalty that prevents
/// walk optimization from collapsing toward degenerate zero-motion stillness.
/// Lower total score is better.
/// </summary>
public sealed record OptimizationObjective
{
    public const string PresetBalanced = "balanced";
    public const string PresetGrounded = "grounded";
    public const string PresetGhibli = "ghibli";

    public const double DefaultMinimumMotionRatio = 0.35;
    public const double DefaultFidelityPenaltyWeight = 2.50;

    public string PresetName { get; init; } = PresetBalanced;

    public double FootSlideWeight { get; init; } = 1.00;
    public double JerkWeight { get; init; } = 0.15;
    public double LdljWeight { get; init; } = 0.25;
    public double ContactKinkWeight { get; init; } = 0.50;

    public double BodyAnchorJitterWeight { get; init; } = 1.20;
    public double BaselineJitterWeight { get; init; } = 0.80;
    public double LoopSeamWeight { get; init; } = 1.50;
    public double FlickerScoreWeight { get; init; } = 1.00;
    public double MaskIoUPenaltyWeight { get; init; } = 1.00;

    public double FidelityPenaltyWeight { get; init; } = DefaultFidelityPenaltyWeight;
    public double MinimumMotionRatio { get; init; } = DefaultMinimumMotionRatio;

    public double? TargetLegStrideAmplitudeX { get; init; }
    public double? TargetLegLiftAmplitudeY { get; init; }
    public double? TargetHeadBobAmplitudeX { get; init; }
    public double? TargetHeadBobAmplitudeY { get; init; }
    public double? TargetTailSwayAmplitudeX { get; init; }
    public double? TargetTailSwayAmplitudeY { get; init; }

    public static OptimizationObjective CreatePreset(string? presetName)
    {
        string normalized = string.IsNullOrWhiteSpace(presetName)
            ? PresetBalanced
            : presetName.Trim().ToLowerInvariant();

        return normalized switch
        {
            PresetGrounded or "crisp" or "physical" => new OptimizationObjective
            {
                PresetName = PresetGrounded,
                FootSlideWeight = 2.50,
                JerkWeight = 0.20,
                LdljWeight = 0.20,
                ContactKinkWeight = 0.80,
                BodyAnchorJitterWeight = 1.80,
                BaselineJitterWeight = 1.30,
                LoopSeamWeight = 1.50,
                FlickerScoreWeight = 1.00,
                MaskIoUPenaltyWeight = 1.00,
                FidelityPenaltyWeight = 2.50,
                MinimumMotionRatio = 0.40
            },
            PresetGhibli or "bouncy" or "soft" or "lazy" => new OptimizationObjective
            {
                PresetName = PresetGhibli,
                FootSlideWeight = 0.75,
                JerkWeight = 0.45,
                LdljWeight = 0.60,
                ContactKinkWeight = 0.40,
                BodyAnchorJitterWeight = 0.90,
                BaselineJitterWeight = 0.50,
                LoopSeamWeight = 1.80,
                FlickerScoreWeight = 1.10,
                MaskIoUPenaltyWeight = 0.90,
                FidelityPenaltyWeight = 3.20,
                MinimumMotionRatio = 0.45
            },
            _ => new OptimizationObjective
            {
                PresetName = PresetBalanced
            }
        };
    }

    public OptimizationObjective Normalized()
    {
        return this with
        {
            PresetName = string.IsNullOrWhiteSpace(PresetName)
                ? PresetBalanced
                : PresetName.Trim().ToLowerInvariant(),
            FootSlideWeight = ClampNonNegative(FootSlideWeight),
            JerkWeight = ClampNonNegative(JerkWeight),
            LdljWeight = ClampNonNegative(LdljWeight),
            ContactKinkWeight = ClampNonNegative(ContactKinkWeight),
            BodyAnchorJitterWeight = ClampNonNegative(BodyAnchorJitterWeight),
            BaselineJitterWeight = ClampNonNegative(BaselineJitterWeight),
            LoopSeamWeight = ClampNonNegative(LoopSeamWeight),
            FlickerScoreWeight = ClampNonNegative(FlickerScoreWeight),
            MaskIoUPenaltyWeight = ClampNonNegative(MaskIoUPenaltyWeight),
            FidelityPenaltyWeight = ClampNonNegative(FidelityPenaltyWeight),
            MinimumMotionRatio = Math.Clamp(MinimumMotionRatio, 0.05, 1.0)
        };
    }

    public Dictionary<string, double> ToWeightDictionary()
    {
        OptimizationObjective n = Normalized();
        return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["footSlideWeight"] = n.FootSlideWeight,
            ["jerkWeight"] = n.JerkWeight,
            ["ldljWeight"] = n.LdljWeight,
            ["contactKinkWeight"] = n.ContactKinkWeight,
            ["bodyAnchorJitterWeight"] = n.BodyAnchorJitterWeight,
            ["baselineJitterWeight"] = n.BaselineJitterWeight,
            ["loopSeamWeight"] = n.LoopSeamWeight,
            ["flickerScoreWeight"] = n.FlickerScoreWeight,
            ["maskIoUPenaltyWeight"] = n.MaskIoUPenaltyWeight,
            ["fidelityPenaltyWeight"] = n.FidelityPenaltyWeight,
            ["minimumMotionRatio"] = n.MinimumMotionRatio
        };
    }

    public static OptimizationObjective FromWeightDictionary(
        IReadOnlyDictionary<string, double>? weights,
        string? presetName = null)
    {
        OptimizationObjective baseObj = CreatePreset(presetName);
        if ((weights is null) || (weights.Count == 0))
        {
            return baseObj;
        }

        double GetOr(string key, double fallback)
        {
            if (weights.TryGetValue(key, out double val) && double.IsFinite(val))
            {
                return val;
            }

            return fallback;
        }

        return baseObj with
        {
            FootSlideWeight = GetOr("footSlideWeight", baseObj.FootSlideWeight),
            JerkWeight = GetOr("jerkWeight", baseObj.JerkWeight),
            LdljWeight = GetOr("ldljWeight", baseObj.LdljWeight),
            ContactKinkWeight = GetOr("contactKinkWeight", baseObj.ContactKinkWeight),
            BodyAnchorJitterWeight = GetOr("bodyAnchorJitterWeight", baseObj.BodyAnchorJitterWeight),
            BaselineJitterWeight = GetOr("baselineJitterWeight", baseObj.BaselineJitterWeight),
            LoopSeamWeight = GetOr("loopSeamWeight", baseObj.LoopSeamWeight),
            FlickerScoreWeight = GetOr("flickerScoreWeight", baseObj.FlickerScoreWeight),
            MaskIoUPenaltyWeight = GetOr("maskIoUPenaltyWeight", baseObj.MaskIoUPenaltyWeight),
            FidelityPenaltyWeight = GetOr("fidelityPenaltyWeight", baseObj.FidelityPenaltyWeight),
            MinimumMotionRatio = GetOr("minimumMotionRatio", baseObj.MinimumMotionRatio)
        };
    }

    private static double ClampNonNegative(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Max(0.0, value);
    }
}
