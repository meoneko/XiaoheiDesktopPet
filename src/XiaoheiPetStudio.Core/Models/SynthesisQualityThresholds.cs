using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Quality acceptance thresholds for Grid Sheet in-between synthesis.
/// When any pair exceeds a threshold and <c>AutoFallbackToSource</c> is enabled,
/// the baker falls back whole-sheet to the pre-normalized source keyframes.
/// </summary>
public sealed record SynthesisQualityThresholds
{
    public const double DefaultMaxGhostingScore = 0.35;
    public const double DefaultMaxEdgeSharpnessDrop = 0.45;
    public const double DefaultMaxOcclusionRatio = 0.30;

    public double MaxGhostingScore { get; init; } = DefaultMaxGhostingScore;
    public double MaxEdgeSharpnessDrop { get; init; } = DefaultMaxEdgeSharpnessDrop;
    public double MaxOcclusionRatio { get; init; } = DefaultMaxOcclusionRatio;

    public SynthesisQualityThresholds Clamp()
    {
        return new SynthesisQualityThresholds
        {
            MaxGhostingScore = Math.Clamp(MaxGhostingScore, 0.01, 1.0),
            MaxEdgeSharpnessDrop = Math.Clamp(MaxEdgeSharpnessDrop, 0.01, 1.0),
            MaxOcclusionRatio = Math.Clamp(MaxOcclusionRatio, 0.01, 1.0)
        };
    }
}
