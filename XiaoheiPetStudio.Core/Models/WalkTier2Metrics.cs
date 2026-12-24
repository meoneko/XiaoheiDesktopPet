using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Tier-2 pixel-level smoothness metrics evaluated on a baked horizontal walk sprite strip.
/// </summary>
public sealed class WalkTier2Metrics
{
    public double BodyAnchorJitter { get; init; }
    public double BaselineJitter { get; init; }
    public double LoopSeam { get; init; }
    public double LoopSeamC0 { get; init; }
    public double LoopSeamC1 { get; init; }
    public double FlickerScore { get; init; }
    public double MaskIoU { get; init; }
    public double[] FlickerMap { get; init; } = Array.Empty<double>();
}
