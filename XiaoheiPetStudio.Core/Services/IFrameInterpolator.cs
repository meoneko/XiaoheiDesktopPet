using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Pluggable frame interpolation strategy for Grid Sheet in-between synthesis.
/// Enables pure-.NET engines (e.g. <see cref="LandmarkMeshWarpInterpolator"/>,
/// <see cref="FlowMeshWarpInterpolator"/>) and future neural VFI plugins (such as ONNX RIFE)
/// to be swapped without modifying core walk-baking logic.
/// </summary>
public interface IFrameInterpolator
{
    string Name { get; }

    FrameInterpolationResult Interpolate(FrameInterpolationRequest request);
}
