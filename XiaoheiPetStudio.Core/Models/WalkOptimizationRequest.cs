using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Configuration for a two-tier Eureka walk optimization run using seeded Latin Hypercube Sampling
/// and pure-C# CMA-ES.
/// </summary>
public sealed class WalkOptimizationRequest
{
    public const int DefaultSeed = 42;
    public const int DefaultLhsSamples = 1024;
    public const int DefaultCmaEsGenerations = 40;
    public const int DefaultTopKFinalists = 5;
    public const int DefaultTier1SamplesPerCycle = 72;

    public required SKBitmap SourceImage { get; init; }
    public WalkBoneRig BoneRig { get; init; } = new();
    public GaitProfile BaselineProfile { get; init; } = GaitProfile.CreateDefault();
    public OptimizationObjective Objective { get; init; } = new();
    public ImageCleanupOptions CleanupOptions { get; init; } = new();
    public WalkEyeSocketSpec EyeSockets { get; init; } = new();
    public bool EyeTrackingInWalk { get; init; }
    public bool RequiresBackgroundRemoval { get; init; } = true;

    public int FrameCount { get; init; } = WalkMeshBakeRequest.DefaultFrameCount;
    public int Fps { get; init; } = WalkMeshBakeRequest.DefaultFps;
    public int FrameWidth { get; init; } = WalkMeshBakeRequest.DefaultFrameWidth;
    public int FrameHeight { get; init; } = WalkMeshBakeRequest.DefaultFrameHeight;

    public int Seed { get; init; } = DefaultSeed;
    public int LhsSamples { get; init; } = DefaultLhsSamples;
    public int CmaEsGenerations { get; init; } = DefaultCmaEsGenerations;
    public int CmaEsPopulationSize { get; init; }
    public int TopKFinalists { get; init; } = DefaultTopKFinalists;
    public int Tier1SamplesPerCycle { get; init; } = DefaultTier1SamplesPerCycle;
}
