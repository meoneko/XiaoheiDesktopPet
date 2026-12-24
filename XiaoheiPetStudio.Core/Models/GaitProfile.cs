using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Parameterized locomotion profile governing constant-velocity stance, C2-smooth swing arcs,
/// per-limb phase offsets, Gaussian influence radii, mesh density, and fixed Anchor Point alignment.
/// </summary>
public sealed class GaitProfile
{
    public const double MinDutyFactor = 0.50;
    public const double MaxDutyFactor = 0.75;
    public const double MaxLegAmplitude = 0.25;
    public const double MaxHeadBobAmplitude = 0.15;
    public const double MaxTailSwayAmplitude = 0.20;
    public const double MinLegInfluenceSigma = 0.04;
    public const double MaxLegInfluenceSigma = 0.45;
    public const double MinTailInfluenceSigma = 0.04;
    public const double MaxTailInfluenceSigma = 0.50;
    public const double MinHeadInfluenceSigma = 0.05;
    public const double MaxHeadInfluenceSigma = 0.55;
    public const int MinGridDensity = 6;
    public const int MaxGridDensity = 48;

    public const double DefaultDutyFactor = 0.62;
    public const double DefaultLegStrideAmplitudeX = 0.085;
    public const double DefaultLegLiftAmplitudeY = 0.065;
    public const double DefaultHeadBobAmplitudeX = 0.010;
    public const double DefaultHeadBobAmplitudeY = 0.020;
    public const double DefaultTailSwayAmplitudeX = 0.028;
    public const double DefaultTailSwayAmplitudeY = 0.042;
    public const double DefaultLegInfluenceSigma = 0.055;
    public const double DefaultTailInfluenceSigma = 0.16;
    public const double DefaultHeadInfluenceSigma = 0.22;
    public const int DefaultGridColumns = 16;
    public const int DefaultGridRows = 16;

    public double DutyFactor { get; init; } = DefaultDutyFactor;
    public double FrontLeftPhaseOffset { get; init; } = 0.00;
    public double BackRightPhaseOffset { get; init; } = 0.05;
    public double FrontRightPhaseOffset { get; init; } = 0.50;
    public double BackLeftPhaseOffset { get; init; } = 0.55;

    public double LegStrideAmplitudeX { get; init; } = DefaultLegStrideAmplitudeX;
    public double LegLiftAmplitudeY { get; init; } = DefaultLegLiftAmplitudeY;
    public double HeadBobAmplitudeX { get; init; } = DefaultHeadBobAmplitudeX;
    public double HeadBobAmplitudeY { get; init; } = DefaultHeadBobAmplitudeY;
    public double TailSwayAmplitudeX { get; init; } = DefaultTailSwayAmplitudeX;
    public double TailSwayAmplitudeY { get; init; } = DefaultTailSwayAmplitudeY;

    public double LegInfluenceSigma { get; init; } = DefaultLegInfluenceSigma;
    public double TailInfluenceSigma { get; init; } = DefaultTailInfluenceSigma;
    public double HeadInfluenceSigma { get; init; } = DefaultHeadInfluenceSigma;

    public int GridColumns { get; init; } = DefaultGridColumns;
    public int GridRows { get; init; } = DefaultGridRows;

    /// <summary>
    /// Fixed anatomical Anchor Point in normalized (0..1) source coordinates used to align frames
    /// horizontally and vertically so the torso does not sway when limbs or tail extend.
    /// </summary>
    public WalkNormalizedPoint AnchorPoint { get; init; } = new(0.50, 0.55);

    public static GaitProfile CreateDefault()
    {
        return new GaitProfile();
    }

    public GaitProfile Normalized()
    {
        return new GaitProfile
        {
            DutyFactor = Math.Clamp(DutyFactor, MinDutyFactor, MaxDutyFactor),
            FrontLeftPhaseOffset = WrapPhase(FrontLeftPhaseOffset),
            BackRightPhaseOffset = WrapPhase(BackRightPhaseOffset),
            FrontRightPhaseOffset = WrapPhase(FrontRightPhaseOffset),
            BackLeftPhaseOffset = WrapPhase(BackLeftPhaseOffset),
            LegStrideAmplitudeX = Math.Clamp(LegStrideAmplitudeX, 0.0, MaxLegAmplitude),
            LegLiftAmplitudeY = Math.Clamp(LegLiftAmplitudeY, 0.0, MaxLegAmplitude),
            HeadBobAmplitudeX = Math.Clamp(HeadBobAmplitudeX, 0.0, MaxHeadBobAmplitude),
            HeadBobAmplitudeY = Math.Clamp(HeadBobAmplitudeY, 0.0, MaxHeadBobAmplitude),
            TailSwayAmplitudeX = Math.Clamp(TailSwayAmplitudeX, 0.0, MaxTailSwayAmplitude),
            TailSwayAmplitudeY = Math.Clamp(TailSwayAmplitudeY, 0.0, MaxTailSwayAmplitude),
            LegInfluenceSigma = Math.Clamp(LegInfluenceSigma, MinLegInfluenceSigma, MaxLegInfluenceSigma),
            TailInfluenceSigma = Math.Clamp(TailInfluenceSigma, MinTailInfluenceSigma, MaxTailInfluenceSigma),
            HeadInfluenceSigma = Math.Clamp(HeadInfluenceSigma, MinHeadInfluenceSigma, MaxHeadInfluenceSigma),
            GridColumns = Math.Clamp(GridColumns, MinGridDensity, MaxGridDensity),
            GridRows = Math.Clamp(GridRows, MinGridDensity, MaxGridDensity),
            AnchorPoint = AnchorPoint.Clamp()
        };
    }

    public Dictionary<string, double> ToParameterDictionary()
    {
        GaitProfile n = Normalized();
        return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["dutyFactor"] = n.DutyFactor,
            ["frontLeftPhaseOffset"] = n.FrontLeftPhaseOffset,
            ["backRightPhaseOffset"] = n.BackRightPhaseOffset,
            ["frontRightPhaseOffset"] = n.FrontRightPhaseOffset,
            ["backLeftPhaseOffset"] = n.BackLeftPhaseOffset,
            ["legStrideAmplitudeX"] = n.LegStrideAmplitudeX,
            ["legLiftAmplitudeY"] = n.LegLiftAmplitudeY,
            ["headBobAmplitudeX"] = n.HeadBobAmplitudeX,
            ["headBobAmplitudeY"] = n.HeadBobAmplitudeY,
            ["tailSwayAmplitudeX"] = n.TailSwayAmplitudeX,
            ["tailSwayAmplitudeY"] = n.TailSwayAmplitudeY,
            ["legInfluenceSigma"] = n.LegInfluenceSigma,
            ["tailInfluenceSigma"] = n.TailInfluenceSigma,
            ["headInfluenceSigma"] = n.HeadInfluenceSigma,
            ["gridColumns"] = n.GridColumns,
            ["gridRows"] = n.GridRows,
            ["anchorX"] = n.AnchorPoint.X,
            ["anchorY"] = n.AnchorPoint.Y
        };
    }

    public static GaitProfile FromParameterDictionary(
        IReadOnlyDictionary<string, double>? parameters,
        GaitProfile? fallback = null)
    {
        GaitProfile baseProfile = fallback ?? CreateDefault();
        if ((parameters is null) || (parameters.Count == 0))
        {
            return baseProfile.Normalized();
        }

        double GetOrDefault(string key, double defaultValue)
        {
            if (parameters.TryGetValue(key, out double val) && double.IsFinite(val))
            {
                return val;
            }

            return defaultValue;
        }

        return new GaitProfile
        {
            DutyFactor = GetOrDefault("dutyFactor", baseProfile.DutyFactor),
            FrontLeftPhaseOffset = GetOrDefault("frontLeftPhaseOffset", baseProfile.FrontLeftPhaseOffset),
            BackRightPhaseOffset = GetOrDefault("backRightPhaseOffset", baseProfile.BackRightPhaseOffset),
            FrontRightPhaseOffset = GetOrDefault("frontRightPhaseOffset", baseProfile.FrontRightPhaseOffset),
            BackLeftPhaseOffset = GetOrDefault("backLeftPhaseOffset", baseProfile.BackLeftPhaseOffset),
            LegStrideAmplitudeX = GetOrDefault("legStrideAmplitudeX", baseProfile.LegStrideAmplitudeX),
            LegLiftAmplitudeY = GetOrDefault("legLiftAmplitudeY", baseProfile.LegLiftAmplitudeY),
            HeadBobAmplitudeX = GetOrDefault("headBobAmplitudeX", baseProfile.HeadBobAmplitudeX),
            HeadBobAmplitudeY = GetOrDefault("headBobAmplitudeY", baseProfile.HeadBobAmplitudeY),
            TailSwayAmplitudeX = GetOrDefault("tailSwayAmplitudeX", baseProfile.TailSwayAmplitudeX),
            TailSwayAmplitudeY = GetOrDefault("tailSwayAmplitudeY", baseProfile.TailSwayAmplitudeY),
            LegInfluenceSigma = GetOrDefault("legInfluenceSigma", baseProfile.LegInfluenceSigma),
            TailInfluenceSigma = GetOrDefault("tailInfluenceSigma", baseProfile.TailInfluenceSigma),
            HeadInfluenceSigma = GetOrDefault("headInfluenceSigma", baseProfile.HeadInfluenceSigma),
            GridColumns = (int)Math.Round(GetOrDefault("gridColumns", baseProfile.GridColumns)),
            GridRows = (int)Math.Round(GetOrDefault("gridRows", baseProfile.GridRows)),
            AnchorPoint = new WalkNormalizedPoint(
                GetOrDefault("anchorX", baseProfile.AnchorPoint.X),
                GetOrDefault("anchorY", baseProfile.AnchorPoint.Y))
        }.Normalized();
    }

    public static double WrapPhase(double phase)
    {
        if (!double.IsFinite(phase))
        {
            return 0.0;
        }

        double wrapped = phase % 1.0;
        if (wrapped < 0.0)
        {
            wrapped += 1.0;
        }

        return wrapped;
    }
}
