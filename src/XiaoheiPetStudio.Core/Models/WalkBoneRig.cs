namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) bone pin positions for a side-view quadruped character in Mesh/Bone mode.
/// </summary>
public sealed class WalkBoneRig
{
    public WalkNormalizedPoint FrontLeftLeg { get; init; } = new(0.68, 0.86);
    public WalkNormalizedPoint FrontRightLeg { get; init; } = new(0.58, 0.86);
    public WalkNormalizedPoint BackLeftLeg { get; init; } = new(0.32, 0.86);
    public WalkNormalizedPoint BackRightLeg { get; init; } = new(0.24, 0.86);
    public WalkNormalizedPoint Tail { get; init; } = new(0.12, 0.56);
    public WalkNormalizedPoint Head { get; init; } = new(0.76, 0.34);

    public WalkNormalizedPoint GetPin(WalkBonePinKind kind)
    {
        return kind switch
        {
            WalkBonePinKind.FrontLeftLeg => FrontLeftLeg,
            WalkBonePinKind.FrontRightLeg => FrontRightLeg,
            WalkBonePinKind.BackLeftLeg => BackLeftLeg,
            WalkBonePinKind.BackRightLeg => BackRightLeg,
            WalkBonePinKind.Tail => Tail,
            WalkBonePinKind.Head => Head,
            _ => Head
        };
    }

    public WalkBoneRig WithPin(WalkBonePinKind kind, WalkNormalizedPoint point)
    {
        WalkNormalizedPoint clamped = point.Clamp();
        return new WalkBoneRig
        {
            FrontLeftLeg = kind == WalkBonePinKind.FrontLeftLeg ? clamped : FrontLeftLeg,
            FrontRightLeg = kind == WalkBonePinKind.FrontRightLeg ? clamped : FrontRightLeg,
            BackLeftLeg = kind == WalkBonePinKind.BackLeftLeg ? clamped : BackLeftLeg,
            BackRightLeg = kind == WalkBonePinKind.BackRightLeg ? clamped : BackRightLeg,
            Tail = kind == WalkBonePinKind.Tail ? clamped : Tail,
            Head = kind == WalkBonePinKind.Head ? clamped : Head
        };
    }
}
