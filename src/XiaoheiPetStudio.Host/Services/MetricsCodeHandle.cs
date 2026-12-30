using System;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Host.Services;

/// <summary>
/// Metrics handle (<c>Metrics</c>) exposed to Roslyn Code Mode scripts for Tier-1 analytic
/// trajectory scoring, Tier-2 pixel evaluation, and split/rig diagnostics.
/// </summary>
public sealed class MetricsCodeHandle
{
    public const int DefaultTier1SamplesPerCycle = 72;
    public const byte DefaultAlphaCutoff = 16;

    private readonly StudioHostDispatcher _dispatcher;
    private readonly CancellationToken _cancellationToken;

    public MetricsCodeHandle(StudioHostDispatcher dispatcher, CancellationToken cancellationToken)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _cancellationToken = cancellationToken;
    }

    public WalkTier1Metrics ComputeTier1(
        string handleOrProjectPath,
        GaitProfile? profile = null,
        int samplesPerCycle = DefaultTier1SamplesPerCycle)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
        WalkProjectSettings settings = session.Workspace.WalkSettings;
        GaitProfile activeProfile = (profile ?? settings.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return _dispatcher.WalkMetrics.ComputeTier1Analytic(settings.BoneRig, activeProfile, samplesPerCycle);
    }

    public WalkTier1Metrics ComputeTier1(
        WalkBoneRig boneRig,
        GaitProfile profile,
        int samplesPerCycle = DefaultTier1SamplesPerCycle)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        return _dispatcher.WalkMetrics.ComputeTier1Analytic(boneRig, profile.Normalized(), samplesPerCycle);
    }

    public double EvaluateObjective(
        WalkTier1Metrics tier1,
        GaitProfile profile,
        GaitProfile baselineProfile,
        OptimizationObjective objective)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        double fidelity = _dispatcher.WalkEvaluator.ComputeFidelityPenalty(profile, baselineProfile, objective);
        return _dispatcher.WalkEvaluator.ScoreTier1(tier1, fidelity, objective);
    }

    public WalkTier2Metrics ComputeTier2(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
        WalkBakeResult? baked = session.Workspace.BakedWalkSheet;
        if (baked is null)
        {
            throw new InvalidOperationException("No baked walk sheet is currently loaded in the workspace.");
        }

        WalkProjectSettings settings = session.Workspace.WalkSettings;
        GaitProfile profile = (settings.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return _dispatcher.WalkMetrics.ComputeTier2Pixel(
            baked.SheetBitmap,
            baked.Config.FrameCount,
            baked.Config.FrameWidth,
            baked.Config.FrameHeight,
            profile.AnchorPoint,
            session.Workspace.CleanupOptions.AlphaCutoff);
    }

    public WalkTier2Metrics ComputeTier2(
        WalkBakeResult bakeResult,
        GaitProfile profile,
        byte alphaCutoff = DefaultAlphaCutoff)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(bakeResult);
        GaitProfile normalized = profile.Normalized();
        return _dispatcher.WalkMetrics.ComputeTier2Pixel(
            bakeResult.SheetBitmap,
            bakeResult.Config.FrameCount,
            bakeResult.Config.FrameWidth,
            bakeResult.Config.FrameHeight,
            normalized.AnchorPoint,
            alphaCutoff);
    }

    public WalkTier2Metrics ComputeBakeTier2(string bakeId, string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
        WarmBakeEntry bake = _dispatcher.Registry.ResolveBake(bakeId);
        WalkProjectSettings settings = session.Workspace.WalkSettings;
        GaitProfile profile = (settings.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();
        return _dispatcher.WalkMetrics.ComputeTier2Pixel(
            bake.BakeResult.SheetBitmap,
            bake.BakeResult.Config.FrameCount,
            bake.BakeResult.Config.FrameWidth,
            bake.BakeResult.Config.FrameHeight,
            profile.AnchorPoint,
            session.Workspace.CleanupOptions.AlphaCutoff);
    }

    public SplitRigDiagnosticsResult EvaluateSplitRig(string handleOrProjectPath)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        WarmProjectSession session = _dispatcher.Registry.ResolveSession(handleOrProjectPath);
        SKBitmap? cleaned = session.Workspace.CleanedPreviewBitmap;
        if (cleaned is null)
        {
            throw new InvalidOperationException("No cleaned character bitmap is loaded in the workspace.");
        }

        return _dispatcher.SplitRigDiagnostics.Analyze(
            cleaned,
            session.Workspace.SplitBounds,
            session.Workspace.RigConfig);
    }
}
