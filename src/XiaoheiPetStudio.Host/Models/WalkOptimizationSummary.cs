using System.Collections.Generic;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Host.Models;

/// <summary>
/// Compact optimization summary returned to Roslyn Code Mode scripts.
/// </summary>
public sealed record WalkOptimizationSummary
{
    public required string HandleId { get; init; }
    public required string ProjectPath { get; init; }
    public required string RunId { get; init; }
    public required string StylePreset { get; init; }
    public int Seed { get; init; }
    public int Tier1Evaluations { get; init; }
    public int Tier2Evaluations { get; init; }
    public double ScoreImprovement { get; init; }
    public required OptimizationObjective Objective { get; init; }
    public required WalkOptimizationCandidate Baseline { get; init; }
    public required WalkOptimizationCandidate Winner { get; init; }
    public IReadOnlyList<WalkOptimizationCandidate> TopKCandidates { get; init; } = [];
    public string? ContactSheetPath { get; init; }
    public string? DiagnosticOverlayPath { get; init; }
    public string? AnimatedPreviewPath { get; init; }
    public string? MetricsPath { get; init; }
}
