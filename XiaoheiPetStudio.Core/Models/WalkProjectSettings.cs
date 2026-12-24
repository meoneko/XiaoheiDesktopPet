using System.Collections.Generic;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Persisted walk-baking, gait, eye-socket, baked-sheet, and optimization settings stored inside a Studio Project.
/// Implemented as an immutable record so <c>with</c>-expressions preserve all fields across updates.
/// </summary>
public sealed record WalkProjectSettings
{
    public WalkBakeMode BakeMode { get; init; } = WalkBakeMode.MeshBone;
    public WalkBoneRig BoneRig { get; init; } = new();
    public WalkEyeSocketSpec EyeSockets { get; init; } = new();
    public bool EyeTrackingInWalk { get; init; }
    public bool RequiresBackgroundRemoval { get; init; } = true;
    public int FrameCount { get; init; } = WalkMeshBakeRequest.DefaultFrameCount;
    public int Fps { get; init; } = WalkMeshBakeRequest.DefaultFps;
    public int FrameWidth { get; init; } = WalkMeshBakeRequest.DefaultFrameWidth;
    public int FrameHeight { get; init; } = WalkMeshBakeRequest.DefaultFrameHeight;
    public int GridColumns { get; init; } = WalkSheetImportRequest.DefaultColumns;
    public int GridRows { get; init; } = WalkSheetImportRequest.DefaultRows;
    public WalkInterpolationEngine InterpolationEngine { get; init; } = WalkInterpolationEngine.LandmarkMeshWarp;
    public bool AutoFallbackToSource { get; init; } = true;
    public string? SourceImageRelativePath { get; init; }
    public string? BakedWalkSheetRelativePath { get; init; }
    public WalkSheetConfig? BakedWalkSheetConfig { get; init; }
    public string? OptimizationStylePreset { get; init; }
    public int? OptimizationSeed { get; init; }
    public GaitProfile GaitProfile { get; init; } = GaitProfile.CreateDefault();
    public Dictionary<string, double> GaitParameters { get; init; } = new();
    public Dictionary<string, double> OptimizationObjectiveWeights { get; init; } = new();
    public List<GridFrameLandmarks> GridSheetLandmarks { get; init; } = new();

    public WalkProjectSettings WithSourceImageRelativePath(string? relativePath)
    {
        return this with
        {
            SourceImageRelativePath = relativePath,
            GaitParameters = new Dictionary<string, double>(GaitParameters),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights),
            GridSheetLandmarks = new List<GridFrameLandmarks>(GridSheetLandmarks)
        };
    }

    public WalkProjectSettings WithBoneRig(WalkBoneRig boneRig)
    {
        return this with
        {
            BoneRig = boneRig ?? new WalkBoneRig(),
            GaitParameters = new Dictionary<string, double>(GaitParameters),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights),
            GridSheetLandmarks = new List<GridFrameLandmarks>(GridSheetLandmarks)
        };
    }

    public WalkProjectSettings WithGaitProfile(GaitProfile gaitProfile)
    {
        GaitProfile normalized = (gaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return this with
        {
            GaitProfile = normalized,
            GaitParameters = normalized.ToParameterDictionary(),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights),
            GridSheetLandmarks = new List<GridFrameLandmarks>(GridSheetLandmarks)
        };
    }
}
