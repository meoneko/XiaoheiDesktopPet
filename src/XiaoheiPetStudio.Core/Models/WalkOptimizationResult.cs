using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Output of a two-tier Eureka walk optimization run, owning the baked winning walk sheet
/// and holding ranked top-K finalists plus baseline comparison.
/// </summary>
public sealed class WalkOptimizationResult : IDisposable
{
    private bool _disposed;

    public int Seed { get; init; }
    public string PresetName { get; init; } = OptimizationObjective.PresetBalanced;
    public int Tier1Evaluations { get; init; }
    public int Tier2Evaluations { get; init; }
    public WalkOptimizationCandidate Baseline { get; init; } = new();
    public WalkOptimizationCandidate Winner { get; init; } = new();
    public IReadOnlyList<WalkOptimizationCandidate> TopKCandidates { get; init; } =
        Array.Empty<WalkOptimizationCandidate>();
    public required WalkBakeResult WinningBake { get; init; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        WinningBake.Dispose();
    }
}
