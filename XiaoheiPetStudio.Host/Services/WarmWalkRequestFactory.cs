using System;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Shared builder and persistence helpers for walk mesh baking and optimization requests
/// reused across structured host command handlers and Roslyn Code Mode handles.
/// </summary>
internal static class WarmWalkRequestFactory
{
    public static SKBitmap RequireWalkOrCleanedSource(WarmProjectSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        SKBitmap? source = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (source is null)
        {
            throw new InvalidOperationException("No walk source or cleaned character bitmap is loaded.");
        }

        return source;
    }

    public static WalkMeshBakeRequest BuildMeshBakeRequest(
        WarmProjectSession session,
        GaitProfile? profile = null,
        int? frameCount = null,
        int? fps = null,
        int? frameWidth = null,
        int? frameHeight = null,
        bool? requiresBackgroundRemoval = null)
    {
        SKBitmap source = RequireWalkOrCleanedSource(session);
        WalkProjectSettings current = session.Workspace.WalkSettings;
        GaitProfile activeProfile = (profile ?? current.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        bool removeBg = requiresBackgroundRemoval
            ?? (session.Workspace.WalkSourceBitmap is not null && current.RequiresBackgroundRemoval);

        return new WalkMeshBakeRequest
        {
            SourceImage = source,
            BoneRig = current.BoneRig,
            GaitProfile = activeProfile,
            CleanupOptions = session.Workspace.CleanupOptions,
            EyeSockets = current.EyeSockets,
            EyeTrackingInWalk = current.EyeTrackingInWalk,
            RequiresBackgroundRemoval = removeBg,
            FrameCount = frameCount ?? current.FrameCount,
            Fps = fps ?? current.Fps,
            FrameWidth = frameWidth ?? current.FrameWidth,
            FrameHeight = frameHeight ?? current.FrameHeight
        };
    }

    public static WalkOptimizationRequest BuildOptimizationRequest(
        WarmProjectSession session,
        OptimizationObjective? objective,
        int seed,
        int lhsSamples,
        int generations,
        int populationSize,
        int topK,
        int? frameCount = null,
        int? fps = null,
        int? frameWidth = null,
        int? frameHeight = null,
        bool? requiresBackgroundRemoval = null)
    {
        SKBitmap source = RequireWalkOrCleanedSource(session);
        WalkProjectSettings current = session.Workspace.WalkSettings;
        OptimizationObjective activeObjective = (objective
            ?? OptimizationObjective.CreatePreset(current.OptimizationStylePreset)).Normalized();
        bool removeBg = requiresBackgroundRemoval
            ?? (session.Workspace.WalkSourceBitmap is not null && current.RequiresBackgroundRemoval);

        return new WalkOptimizationRequest
        {
            SourceImage = source,
            BoneRig = current.BoneRig,
            BaselineProfile = current.GaitProfile,
            Objective = activeObjective,
            CleanupOptions = session.Workspace.CleanupOptions,
            EyeSockets = current.EyeSockets,
            EyeTrackingInWalk = current.EyeTrackingInWalk,
            RequiresBackgroundRemoval = removeBg,
            FrameCount = frameCount ?? current.FrameCount,
            Fps = fps ?? current.Fps,
            FrameWidth = frameWidth ?? current.FrameWidth,
            FrameHeight = frameHeight ?? current.FrameHeight,
            Seed = seed,
            LhsSamples = lhsSamples,
            CmaEsGenerations = generations,
            CmaEsPopulationSize = populationSize,
            TopKFinalists = topK
        };
    }

    public static void ApplyPersistedWalkBake(
        WarmProjectSession session,
        WalkBakeResult bakeResult,
        GaitProfile gaitProfile,
        int frameCount,
        int fps,
        int frameWidth,
        int frameHeight,
        bool requiresBackgroundRemoval,
        OptimizationObjective? objective = null,
        int? seed = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bakeResult);

        WalkProjectSettings current = session.Workspace.WalkSettings;
        GaitProfile normalized = (gaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        session.Workspace.SetBakedWalkSheet(bakeResult);
        session.Workspace.WalkSettings = current with
        {
            BakeMode = WalkBakeMode.MeshBone,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            OptimizationStylePreset = objective?.PresetName ?? current.OptimizationStylePreset,
            OptimizationSeed = seed ?? current.OptimizationSeed,
            OptimizationObjectiveWeights = objective?.ToWeightDictionary() ?? current.OptimizationObjectiveWeights,
            GaitProfile = normalized,
            GaitParameters = normalized.ToParameterDictionary()
        };
    }
}
