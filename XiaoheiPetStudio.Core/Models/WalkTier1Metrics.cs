namespace XiaoheiPetStudio.Models;

/// <summary>
/// Tier-1 microsecond analytic trajectory smoothness metrics computed directly from the
/// skeletal deformer without bitmap rasterization.
/// </summary>
public sealed class WalkTier1Metrics
{
    public double FootSlide { get; init; }
    public double Jerk { get; init; }
    public double Ldlj { get; init; }
    public double ContactKink { get; init; }
}
