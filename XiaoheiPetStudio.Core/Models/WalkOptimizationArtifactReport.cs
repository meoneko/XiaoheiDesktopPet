using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Compact JSON report persisted as <c>metrics.json</c> for a <c>walk_optimize</c> Run Artifact.
/// </summary>
public sealed class WalkOptimizationArtifactReport
{
    public string RunId { get; init; } = string.Empty;
    public DateTimeOffset GeneratedUtc { get; init; }
    public int Seed { get; init; }
    public string PresetName { get; init; } = OptimizationObjective.PresetBalanced;
    public int Tier1Evaluations { get; init; }
    public int Tier2Evaluations { get; init; }
    public double ScoreImprovement { get; init; }
    public WalkOptimizationCandidate Baseline { get; init; } = new();
    public WalkOptimizationCandidate Winner { get; init; } = new();
    public IReadOnlyList<WalkOptimizationCandidate> TopKCandidates { get; init; } =
        Array.Empty<WalkOptimizationCandidate>();
    public string ContactSheetPath { get; init; } = string.Empty;
    public string? DiagnosticOverlayPath { get; init; }
    public string AnimatedPreviewPath { get; init; } = string.Empty;
    public string MetricsPath { get; init; } = string.Empty;
}
