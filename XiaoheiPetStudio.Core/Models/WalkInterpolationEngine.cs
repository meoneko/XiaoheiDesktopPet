namespace XiaoheiPetStudio.Models;

/// <summary>
/// Selects the pure-.NET or custom <see cref="Services.IFrameInterpolator"/> engine
/// used for Grid Sheet in-between synthesis.
/// </summary>
public enum WalkInterpolationEngine
{
    LandmarkMeshWarp,
    FlowMeshWarp
}
