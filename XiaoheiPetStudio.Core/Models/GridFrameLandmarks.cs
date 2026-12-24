namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) semantic anatomical landmarks for a single keyframe in a Grid Sheet,
/// guiding <see cref="Services.LandmarkMeshWarpInterpolator"/> across large pose jumps.
/// </summary>
public sealed record GridFrameLandmarks
{
    public WalkNormalizedPoint Head { get; init; } = new(0.68, 0.30);
    public WalkNormalizedPoint Tail { get; init; } = new(0.20, 0.45);
    public WalkNormalizedPoint FrontLeftLeg { get; init; } = new(0.56, 0.85);
    public WalkNormalizedPoint FrontRightLeg { get; init; } = new(0.64, 0.85);
    public WalkNormalizedPoint BackLeftLeg { get; init; } = new(0.34, 0.85);
    public WalkNormalizedPoint BackRightLeg { get; init; } = new(0.42, 0.85);
    public WalkNormalizedPoint Anchor { get; init; } = new(0.50, 0.52);

    public GridFrameLandmarks Clamp()
    {
        return new GridFrameLandmarks
        {
            Head = Head.Clamp(),
            Tail = Tail.Clamp(),
            FrontLeftLeg = FrontLeftLeg.Clamp(),
            FrontRightLeg = FrontRightLeg.Clamp(),
            BackLeftLeg = BackLeftLeg.Clamp(),
            BackRightLeg = BackRightLeg.Clamp(),
            Anchor = Anchor.Clamp()
        };
    }
}
