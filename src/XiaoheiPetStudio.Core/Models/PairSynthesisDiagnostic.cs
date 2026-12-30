using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Quality metrics and problem-zone bounding boxes reported for a single synthesized
/// keyframe pair during Grid Sheet in-between synthesis.
/// </summary>
public sealed record PairSynthesisDiagnostic
{
    public int PairIndex { get; init; }
    public int FromFrameIndex { get; init; }
    public int ToFrameIndex { get; init; }
    public double GhostingScore { get; init; }
    public double EdgeSharpnessDrop { get; init; }
    public double OcclusionRatio { get; init; }
    public bool PassedThresholds { get; init; } = true;
    public IReadOnlyList<WalkNormalizedRect> ProblemZones { get; init; } = Array.Empty<WalkNormalizedRect>();
}
