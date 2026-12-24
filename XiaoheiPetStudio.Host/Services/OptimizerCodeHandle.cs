using System;
using System.Collections.Generic;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Optimizer handle (<c>Optimizer</c>) exposed to Roslyn Code Mode scripts for running
/// deterministic seeded CMA-ES + LHS optimization and multi-objective Pareto sweeps.
/// </summary>
public sealed class OptimizerCodeHandle
{
    private const int DefaultSweepLhsSamples = 64;
    private const int DefaultSweepGenerations = 10;
    private const int DefaultSweepTopK = 3;

    private readonly StudioHostDispatcher _dispatcher;
    private readonly CancellationToken _cancellationToken;

    public OptimizerCodeHandle(StudioHostDispatcher dispatcher, CancellationToken cancellationToken)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _cancellationToken = cancellationToken;
    }

    public OptimizationObjective CreateObjective(string style = "balanced")
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return OptimizationObjective.CreatePreset(style);
    }

    public WalkOptimizationSummary OptimizeWalk(
        string handleOrProjectPath,
        OptimizationObjective? objective = null,
        int seed = WalkOptimizationRequest.DefaultSeed,
        int lhsSamples = WalkOptimizationRequest.DefaultLhsSamples,
        int generations = WalkOptimizationRequest.DefaultCmaEsGenerations,
        int populationSize = 0,
        int topK = WalkOptimizationRequest.DefaultTopKFinalists,
        bool persist = true,
        string? label = null)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
        WalkOptimizationRequest request = WarmWalkRequestFactory.BuildOptimizationRequest(
            session,
            objective,
            seed,
            lhsSamples,
            generations,
            populationSize,
            topK);

        using WalkOptimizationResult result = _dispatcher.WalkOptimizer.Optimize(request, _cancellationToken);
        WalkOptimizationArtifactReport artifact = _dispatcher.WalkOptimizationArtifacts.Generate(
            request,
            result,
            session.ProjectDirectory,
            label,
            _cancellationToken);

        if (persist)
        {
            var persistedBake = new WalkBakeResult(
                result.WinningBake.SheetBitmap.Copy(),
                result.WinningBake.Config);
            WarmWalkRequestFactory.ApplyPersistedWalkBake(
                session,
                persistedBake,
                result.Winner.GaitProfile,
                request.FrameCount,
                request.Fps,
                request.FrameWidth,
                request.FrameHeight,
                request.RequiresBackgroundRemoval,
                request.Objective,
                seed);
        }

        return new WalkOptimizationSummary
        {
            HandleId = session.HandleId,
            ProjectPath = session.ProjectDirectory,
            RunId = artifact.RunId,
            StylePreset = result.PresetName,
            Seed = result.Seed,
            Tier1Evaluations = result.Tier1Evaluations,
            Tier2Evaluations = result.Tier2Evaluations,
            ScoreImprovement = artifact.ScoreImprovement,
            Objective = request.Objective,
            Baseline = result.Baseline,
            Winner = result.Winner,
            TopKCandidates = result.TopKCandidates,
            ContactSheetPath = artifact.ContactSheetPath,
            DiagnosticOverlayPath = artifact.DiagnosticOverlayPath,
            AnimatedPreviewPath = artifact.AnimatedPreviewPath,
            MetricsPath = artifact.MetricsPath
        };
    }

    public IReadOnlyList<WalkOptimizationSummary> SweepObjectives(
        string handleOrProjectPath,
        IEnumerable<OptimizationObjective> objectives,
        int seed = WalkOptimizationRequest.DefaultSeed,
        int lhsSamples = DefaultSweepLhsSamples,
        int generations = DefaultSweepGenerations,
        int topK = DefaultSweepTopK,
        bool persistBest = true)
    {
        ArgumentNullException.ThrowIfNull(objectives);
        _cancellationToken.ThrowIfCancellationRequested();

        var results = new List<WalkOptimizationSummary>();
        WalkOptimizationSummary? bestSummary = null;
        int index = 0;
        foreach (OptimizationObjective objective in objectives)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            index++;
            WalkOptimizationSummary summary = OptimizeWalk(
                handleOrProjectPath,
                objective,
                seed: seed,
                lhsSamples: lhsSamples,
                generations: generations,
                topK: topK,
                persist: false,
                label: $"sweep-{index}-{objective.PresetName}");
            results.Add(summary);

            if ((bestSummary is null) || (summary.Winner.TotalScore < bestSummary.Winner.TotalScore))
            {
                bestSummary = summary;
            }
        }

        if (persistBest && (bestSummary is not null))
        {
            WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
            WalkMeshBakeRequest bakeRequest = WarmWalkRequestFactory.BuildMeshBakeRequest(
                session,
                bestSummary.Winner.GaitProfile);
            WalkBakeResult winningBake = _dispatcher.WalkBaker.BakeFromMesh(bakeRequest, _cancellationToken);
            WarmWalkRequestFactory.ApplyPersistedWalkBake(
                session,
                winningBake,
                bestSummary.Winner.GaitProfile,
                bakeRequest.FrameCount,
                bakeRequest.Fps,
                bakeRequest.FrameWidth,
                bakeRequest.FrameHeight,
                bakeRequest.RequiresBackgroundRemoval,
                bestSummary.Objective,
                seed);
        }

        return results;
    }
}
