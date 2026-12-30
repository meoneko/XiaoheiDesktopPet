using System.Collections.Generic;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Diagnostic metrics produced by analyzing split overlap, joint articulation seam gaps,
/// and leftover background halo pixels on a cleaned character.
/// </summary>
public sealed class SplitRigDiagnosticsResult
{
    public double SeamGap { get; init; }
    public int HaloPixelCount { get; init; }
    public IReadOnlyList<SKPoint> SeamGapPoints { get; init; } = System.Array.Empty<SKPoint>();
}
