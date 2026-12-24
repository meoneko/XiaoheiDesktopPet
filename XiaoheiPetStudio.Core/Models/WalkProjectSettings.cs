using System.Collections.Generic;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Persisted walk-baking, gait, eye-socket, and optimization settings stored inside a Studio Project.
/// </summary>
public sealed class WalkProjectSettings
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
    public string? SourceImageRelativePath { get; init; }
    public string? OptimizationStylePreset { get; init; }
    public int? OptimizationSeed { get; init; }
    public GaitProfile GaitProfile { get; init; } = GaitProfile.CreateDefault();
    public Dictionary<string, double> GaitParameters { get; init; } = new();
    public Dictionary<string, double> OptimizationObjectiveWeights { get; init; } = new();

    public WalkProjectSettings WithSourceImageRelativePath(string? relativePath)
    {
        return new WalkProjectSettings
        {
            BakeMode = BakeMode,
            BoneRig = BoneRig,
            EyeSockets = EyeSockets,
            EyeTrackingInWalk = EyeTrackingInWalk,
            RequiresBackgroundRemoval = RequiresBackgroundRemoval,
            FrameCount = FrameCount,
            Fps = Fps,
            FrameWidth = FrameWidth,
            FrameHeight = FrameHeight,
            GridColumns = GridColumns,
            GridRows = GridRows,
            SourceImageRelativePath = relativePath,
            OptimizationStylePreset = OptimizationStylePreset,
            OptimizationSeed = OptimizationSeed,
            GaitProfile = GaitProfile,
            GaitParameters = new Dictionary<string, double>(GaitParameters),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights)
        };
    }

    public WalkProjectSettings WithBoneRig(WalkBoneRig boneRig)
    {
        return new WalkProjectSettings
        {
            BakeMode = BakeMode,
            BoneRig = boneRig ?? new WalkBoneRig(),
            EyeSockets = EyeSockets,
            EyeTrackingInWalk = EyeTrackingInWalk,
            RequiresBackgroundRemoval = RequiresBackgroundRemoval,
            FrameCount = FrameCount,
            Fps = Fps,
            FrameWidth = FrameWidth,
            FrameHeight = FrameHeight,
            GridColumns = GridColumns,
            GridRows = GridRows,
            SourceImageRelativePath = SourceImageRelativePath,
            OptimizationStylePreset = OptimizationStylePreset,
            OptimizationSeed = OptimizationSeed,
            GaitProfile = GaitProfile,
            GaitParameters = new Dictionary<string, double>(GaitParameters),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights)
        };
    }

    public WalkProjectSettings WithGaitProfile(GaitProfile gaitProfile)
    {
        GaitProfile normalized = (gaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return new WalkProjectSettings
        {
            BakeMode = BakeMode,
            BoneRig = BoneRig,
            EyeSockets = EyeSockets,
            EyeTrackingInWalk = EyeTrackingInWalk,
            RequiresBackgroundRemoval = RequiresBackgroundRemoval,
            FrameCount = FrameCount,
            Fps = Fps,
            FrameWidth = FrameWidth,
            FrameHeight = FrameHeight,
            GridColumns = GridColumns,
            GridRows = GridRows,
            SourceImageRelativePath = SourceImageRelativePath,
            OptimizationStylePreset = OptimizationStylePreset,
            OptimizationSeed = OptimizationSeed,
            GaitProfile = normalized,
            GaitParameters = normalized.ToParameterDictionary(),
            OptimizationObjectiveWeights = new Dictionary<string, double>(OptimizationObjectiveWeights)
        };
    }
}
