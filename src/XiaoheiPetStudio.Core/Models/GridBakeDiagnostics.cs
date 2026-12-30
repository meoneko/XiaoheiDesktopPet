using System;
using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Summary of Grid Sheet pre-normalization, in-between synthesis, per-pair diagnostics,
/// and whole-sheet fallback status returned alongside a Grid Sheet bake.
/// </summary>
public sealed record GridBakeDiagnostics
{
    public string InterpolatorName { get; init; } = string.Empty;
    public int SourceFrameCount { get; init; }
    public int SynthesizedFrameCount { get; init; }
    public bool UsedFallbackToSource { get; init; }
    public string? FallbackReason { get; init; }
    public IReadOnlyList<PairSynthesisDiagnostic> PerPairDiagnostics { get; init; }
        = Array.Empty<PairSynthesisDiagnostic>();
}
