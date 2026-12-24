using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Handles the <c>walk_optimize</c> command for <see cref="StudioHostDispatcher"/>,
/// running two-tier seeded LHS + pure-C# CMA-ES optimization, optionally persisting the
/// winning <see cref="GaitProfile"/> and <see cref="OptimizationObjective"/>, and generating
/// a comparative <c>Run Artifact</c>.
/// </summary>
public sealed class WalkOptimizeCommandHandler
{
    private readonly WalkOptimizerService _optimizer;
    private readonly WalkOptimizationArtifactService _artifactService;
    private readonly StudioProjectService _projectService;

    public WalkOptimizeCommandHandler(
        WalkOptimizerService optimizer,
        WalkOptimizationArtifactService artifactService,
        StudioProjectService projectService)
    {
        _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));
        _artifactService = artifactService ?? throw new ArgumentNullException(nameof(artifactService));
        _projectService = projectService ?? throw new ArgumentNullException(nameof(projectService));
    }

    public HostCommandResponse Execute(
        WarmProjectSession session,
        string normalizedProjectPath,
        bool wasWarm,
        JsonElement args)
    {
        ArgumentNullException.ThrowIfNull(session);

        SKBitmap? sourceBitmap = session.Workspace.WalkSourceBitmap ?? session.Workspace.CleanedPreviewBitmap;
        if (sourceBitmap is null)
        {
            return HostJsonArgs.Fail("No walk source image or raw character image is loaded in the project.");
        }

        WalkProjectSettings current = session.Workspace.WalkSettings;
        OptimizationObjective objective = ResolveObjective(current, args);

        int seed = HostJsonArgs.GetInt(
            args,
            "seed",
            current.OptimizationSeed ?? WalkOptimizationRequest.DefaultSeed);
        int lhsSamples = HostJsonArgs.GetInt(args, "lhsSamples", WalkOptimizationRequest.DefaultLhsSamples);
        int generations = HostJsonArgs.GetInt(
            args,
            "generations",
            HostJsonArgs.GetInt(args, "cmaEsGenerations", WalkOptimizationRequest.DefaultCmaEsGenerations));
        int populationSize = HostJsonArgs.GetInt(args, "populationSize", 0);
        int topK = HostJsonArgs.GetInt(args, "topK", WalkOptimizationRequest.DefaultTopKFinalists);

        int frameCount = HostJsonArgs.GetInt(args, "frames", HostJsonArgs.GetInt(args, "frameCount", current.FrameCount));
        int fps = HostJsonArgs.GetInt(args, "fps", current.Fps);
        int frameWidth = HostJsonArgs.GetInt(args, "width", HostJsonArgs.GetInt(args, "frameWidth", current.FrameWidth));
        int frameHeight = HostJsonArgs.GetInt(args, "height", HostJsonArgs.GetInt(args, "frameHeight", current.FrameHeight));
        bool persist = HostJsonArgs.GetBool(args, "persist", true);
        bool includeImage = HostJsonArgs.GetBool(args, "includeImage", false);
        string? label = HostJsonArgs.GetString(args, "label");
        bool requiresBackgroundRemoval = HostJsonArgs.GetBool(
            args,
            "requiresBackgroundRemoval",
            session.Workspace.WalkSourceBitmap is not null && current.RequiresBackgroundRemoval);

        var request = new WalkOptimizationRequest
        {
            SourceImage = sourceBitmap,
            BoneRig = current.BoneRig,
            BaselineProfile = current.GaitProfile,
            Objective = objective,
            CleanupOptions = session.Workspace.CleanupOptions,
            EyeSockets = current.EyeSockets,
            EyeTrackingInWalk = current.EyeTrackingInWalk,
            RequiresBackgroundRemoval = requiresBackgroundRemoval,
            FrameCount = frameCount,
            Fps = fps,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            Seed = seed,
            LhsSamples = lhsSamples,
            CmaEsGenerations = generations,
            CmaEsPopulationSize = populationSize,
            TopKFinalists = topK
        };

        using WalkOptimizationResult result = _optimizer.Optimize(request);
        WalkOptimizationArtifactReport artifact = _artifactService.Generate(
            request,
            result,
            normalizedProjectPath,
            label);

        if (persist)
        {
            var persistedBake = new WalkBakeResult(
                result.WinningBake.SheetBitmap.Copy(),
                result.WinningBake.Config);
            session.Workspace.SetBakedWalkSheet(persistedBake);
            session.Workspace.WalkSettings = current with
            {
                BakeMode = WalkBakeMode.MeshBone,
                FrameCount = frameCount,
                Fps = fps,
                FrameWidth = frameWidth,
                FrameHeight = frameHeight,
                RequiresBackgroundRemoval = requiresBackgroundRemoval,
                OptimizationStylePreset = objective.PresetName,
                OptimizationSeed = seed,
                OptimizationObjectiveWeights = objective.ToWeightDictionary(),
                GaitProfile = result.Winner.GaitProfile,
                GaitParameters = result.Winner.GaitProfile.ToParameterDictionary()
            };

            _projectService.SaveProject(
                normalizedProjectPath,
                session.Workspace,
                session.CharacterId,
                session.DisplayName,
                session.BadgeColorHex);
        }

        var payload = new
        {
            projectPath = normalizedProjectPath,
            wasWarm,
            persisted = persist,
            runId = artifact.RunId,
            seed = result.Seed,
            stylePreset = result.PresetName,
            tier1Evaluations = result.Tier1Evaluations,
            tier2Evaluations = result.Tier2Evaluations,
            scoreImprovement = artifact.ScoreImprovement,
            objective,
            baseline = result.Baseline,
            winner = result.Winner,
            topKCandidates = result.TopKCandidates,
            contactSheetPath = artifact.ContactSheetPath,
            diagnosticOverlayPath = artifact.DiagnosticOverlayPath,
            animatedPreviewPath = artifact.AnimatedPreviewPath,
            metricsPath = artifact.MetricsPath
        };

        return HostJsonArgs.Ok(payload, includeImage ? artifact.ContactSheetPath : null);
    }

    private static OptimizationObjective ResolveObjective(WalkProjectSettings current, JsonElement args)
    {
        string? styleArg = HostJsonArgs.GetString(args, "style") ?? HostJsonArgs.GetString(args, "preset");
        OptimizationObjective baseObj = !string.IsNullOrWhiteSpace(styleArg)
            ? OptimizationObjective.CreatePreset(styleArg)
            : OptimizationObjective.FromWeightDictionary(
                current.OptimizationObjectiveWeights,
                current.OptimizationStylePreset);

        return (baseObj with
        {
            FootSlideWeight = HostJsonArgs.GetDouble(args, "footSlideWeight", baseObj.FootSlideWeight),
            JerkWeight = HostJsonArgs.GetDouble(args, "jerkWeight", baseObj.JerkWeight),
            LdljWeight = HostJsonArgs.GetDouble(args, "ldljWeight", baseObj.LdljWeight),
            ContactKinkWeight = HostJsonArgs.GetDouble(args, "contactKinkWeight", baseObj.ContactKinkWeight),
            BodyAnchorJitterWeight = HostJsonArgs.GetDouble(
                args,
                "bodyAnchorJitterWeight",
                baseObj.BodyAnchorJitterWeight),
            BaselineJitterWeight = HostJsonArgs.GetDouble(
                args,
                "baselineJitterWeight",
                baseObj.BaselineJitterWeight),
            LoopSeamWeight = HostJsonArgs.GetDouble(args, "loopSeamWeight", baseObj.LoopSeamWeight),
            FlickerScoreWeight = HostJsonArgs.GetDouble(args, "flickerScoreWeight", baseObj.FlickerScoreWeight),
            MaskIoUPenaltyWeight = HostJsonArgs.GetDouble(
                args,
                "maskIoUPenaltyWeight",
                baseObj.MaskIoUPenaltyWeight),
            FidelityPenaltyWeight = HostJsonArgs.GetDouble(
                args,
                "fidelityPenaltyWeight",
                baseObj.FidelityPenaltyWeight),
            MinimumMotionRatio = HostJsonArgs.GetDouble(args, "minimumMotionRatio", baseObj.MinimumMotionRatio)
        }).Normalized();
    }
}
