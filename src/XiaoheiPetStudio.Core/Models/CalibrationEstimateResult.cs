using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Heuristic initial coordinate guesses derived from a character silhouette for
/// split guides, articulated pivots, eye sockets, and walk bone pins.
/// </summary>
public sealed class CalibrationEstimateResult
{
    public PartSplitBounds SplitBounds { get; init; } = new();
    public CharacterRigConfig RigConfig { get; init; } = new();
    public WalkBoneRig WalkRig { get; init; } = new();
}
