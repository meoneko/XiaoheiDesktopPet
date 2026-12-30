using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for Issue 07: deterministic seeded pure-C# LHS + CMA-ES walk optimization,
/// two-tier evaluation, style-weighted Optimization Objective, Fidelity Penalty stillness rejection,
/// comparative Run Artifacts, and CLI/MCP <c>walk_optimize</c> round-trip.
/// </summary>
public sealed class WalkOptimizerTests : IDisposable
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor DarkFur = new(36, 34, 42, 255);
    private static readonly SKColor WarmAccent = new(195, 115, 65, 255);

    private readonly string _tempRoot;

    public WalkOptimizerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-opt-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore transient file locks during test cleanup.
        }
    }

    [Fact]
    public void WalkOptimizer_produces_bit_for_bit_reproducible_results_for_same_seed()
    {
        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var cleanup = new ImageCleanupService();
        var baker = new WalkCycleBakerService(cleanup);
        var optimizer = new WalkOptimizerService(baker);

        var request = new WalkOptimizationRequest
        {
            SourceImage = source,
            BoneRig = new WalkBoneRig(),
            BaselineProfile = GaitProfile.CreateDefault(),
            Objective = OptimizationObjective.CreatePreset(OptimizationObjective.PresetBalanced),
            FrameCount = 8,
            FrameWidth = 96,
            FrameHeight = 96,
            RequiresBackgroundRemoval = true,
            Seed = 1337,
            LhsSamples = 64,
            CmaEsGenerations = 6,
            CmaEsPopulationSize = 10,
            TopKFinalists = 3,
            Tier1SamplesPerCycle = 48
        };

        using WalkOptimizationResult runA = optimizer.Optimize(request);
        using WalkOptimizationResult runB = optimizer.Optimize(request);

        Assert.Equal(runA.Tier1Evaluations, runB.Tier1Evaluations);
        Assert.Equal(runA.Tier2Evaluations, runB.Tier2Evaluations);
        Assert.Equal(runA.Winner.TotalScore, runB.Winner.TotalScore);
        Assert.Equal(runA.Winner.GaitProfile.DutyFactor, runB.Winner.GaitProfile.DutyFactor);
        Assert.Equal(runA.Winner.GaitProfile.LegStrideAmplitudeX, runB.Winner.GaitProfile.LegStrideAmplitudeX);
        Assert.Equal(runA.Winner.GaitProfile.LegLiftAmplitudeY, runB.Winner.GaitProfile.LegLiftAmplitudeY);
        Assert.Equal(runA.Winner.GaitProfile.FrontLeftPhaseOffset, runB.Winner.GaitProfile.FrontLeftPhaseOffset);
        Assert.Equal(runA.Winner.GaitProfile.BackRightPhaseOffset, runB.Winner.GaitProfile.BackRightPhaseOffset);
        Assert.Equal(runA.Winner.GaitProfile.TailSwayAmplitudeY, runB.Winner.GaitProfile.TailSwayAmplitudeY);
    }

    [Fact]
    public void WalkOptimizer_improves_objective_over_suboptimal_baseline()
    {
        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var cleanup = new ImageCleanupService();
        var baker = new WalkCycleBakerService(cleanup);
        var optimizer = new WalkOptimizerService(baker);

        var suboptimalBaseline = new GaitProfile
        {
            DutyFactor = 0.51,
            FrontLeftPhaseOffset = 0.0,
            BackRightPhaseOffset = 0.0,
            FrontRightPhaseOffset = 0.05,
            BackLeftPhaseOffset = 0.08,
            LegStrideAmplitudeX = 0.21,
            LegLiftAmplitudeY = 0.19,
            HeadBobAmplitudeX = 0.11,
            HeadBobAmplitudeY = 0.12,
            TailSwayAmplitudeX = 0.16,
            TailSwayAmplitudeY = 0.17,
            LegInfluenceSigma = 0.25,
            TailInfluenceSigma = 0.35,
            HeadInfluenceSigma = 0.35
        };

        var request = new WalkOptimizationRequest
        {
            SourceImage = source,
            BoneRig = new WalkBoneRig(),
            BaselineProfile = suboptimalBaseline,
            Objective = OptimizationObjective.CreatePreset(OptimizationObjective.PresetGrounded),
            FrameCount = 8,
            FrameWidth = 96,
            FrameHeight = 96,
            RequiresBackgroundRemoval = true,
            Seed = 42,
            LhsSamples = 128,
            CmaEsGenerations = 12,
            CmaEsPopulationSize = 12,
            TopKFinalists = 3,
            Tier1SamplesPerCycle = 48
        };

        using WalkOptimizationResult result = optimizer.Optimize(request);

        Assert.True(
            result.Winner.TotalScore < result.Baseline.TotalScore,
            $"Expected winner score ({result.Winner.TotalScore}) < baseline score ({result.Baseline.TotalScore}).");
        Assert.True(result.Tier1Evaluations > 200);
        Assert.Equal(3, result.Tier2Evaluations);
    }

    [Fact]
    public void The_winner_is_never_worse_than_the_gait_it_started_from()
    {
        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var optimizer = new WalkOptimizerService(new WalkCycleBakerService(new ImageCleanupService()));
        GaitProfile gait = GaitProfile.CreateDefault();
        for (int seed = 1; seed <= 6; seed++)
        {
            using WalkOptimizationResult result = optimizer.Optimize(new WalkOptimizationRequest
            {
                SourceImage = source,
                BaselineProfile = gait,
                FrameCount = 8,
                FrameWidth = 64,
                FrameHeight = 64,
                Seed = seed,
                LhsSamples = 8,
                CmaEsGenerations = 2,
                CmaEsPopulationSize = 6,
                TopKFinalists = 1,
                Tier1SamplesPerCycle = 48
            });

            Assert.True(result.Winner.TotalScore <= result.Baseline.TotalScore, $"Seed {seed} made the gait worse.");
            Assert.Single(result.TopKCandidates);
            Assert.False(result.WinningBake.SheetBitmap.Handle == IntPtr.Zero);
            gait = result.Winner.GaitProfile;
        }
    }

    [Fact]
    public void Fidelity_penalty_rejects_degenerate_zero_motion_stillness()
    {
        var evaluator = new WalkObjectiveEvaluator();
        var metricsService = new WalkQualityMetricsService();
        var boneRig = new WalkBoneRig();
        GaitProfile reference = GaitProfile.CreateDefault();
        OptimizationObjective objective = OptimizationObjective.CreatePreset(OptimizationObjective.PresetGhibli);

        var zeroMotion = new GaitProfile
        {
            DutyFactor = 0.62,
            LegStrideAmplitudeX = 0.0,
            LegLiftAmplitudeY = 0.0,
            HeadBobAmplitudeX = 0.0,
            HeadBobAmplitudeY = 0.0,
            TailSwayAmplitudeX = 0.0,
            TailSwayAmplitudeY = 0.0
        };

        double zeroPenalty = evaluator.ComputeFidelityPenalty(zeroMotion, reference, objective);
        double defaultPenalty = evaluator.ComputeFidelityPenalty(reference, reference, objective);

        WalkTier1Metrics zeroT1 = metricsService.ComputeTier1Analytic(boneRig, zeroMotion, 48);
        WalkTier1Metrics refT1 = metricsService.ComputeTier1Analytic(boneRig, reference, 48);

        double zeroScore = evaluator.ScoreTier1(zeroT1, zeroPenalty, objective);
        double refScore = evaluator.ScoreTier1(refT1, defaultPenalty, objective);

        Assert.True(zeroPenalty > 10.0, $"Expected high stillness penalty, got {zeroPenalty}.");
        Assert.True(zeroScore > refScore, $"Zero-motion score ({zeroScore}) must exceed active gait ({refScore}).");

        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var optimizer = new WalkOptimizerService(new WalkCycleBakerService(new ImageCleanupService()));
        using WalkOptimizationResult result = optimizer.Optimize(new WalkOptimizationRequest
        {
            SourceImage = source,
            BoneRig = boneRig,
            BaselineProfile = reference,
            Objective = objective,
            FrameCount = 8,
            FrameWidth = 96,
            FrameHeight = 96,
            RequiresBackgroundRemoval = true,
            Seed = 7,
            LhsSamples = 64,
            CmaEsGenerations = 8,
            CmaEsPopulationSize = 10,
            TopKFinalists = 3,
            Tier1SamplesPerCycle = 48
        });

        Assert.True(result.Winner.GaitProfile.LegStrideAmplitudeX >= 0.025);
        Assert.True(result.Winner.GaitProfile.LegLiftAmplitudeY >= 0.020);
    }

    [Fact]
    public void WalkOptimizer_honors_cancellation_token_cleanly()
    {
        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var optimizer = new WalkOptimizerService(new WalkCycleBakerService(new ImageCleanupService()));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => optimizer.Optimize(new WalkOptimizationRequest
        {
            SourceImage = source,
            LhsSamples = 64,
            CmaEsGenerations = 5
        }, cts.Token));
    }

    [Fact]
    public void WalkOptimizationArtifactService_honors_cancellation_token()
    {
        using SKBitmap source = CreateSyntheticQuadruped(96, 96);
        var baker = new WalkCycleBakerService(new ImageCleanupService());
        var optimizer = new WalkOptimizerService(baker);
        var request = new WalkOptimizationRequest
        {
            SourceImage = source,
            FrameCount = 8,
            FrameWidth = 64,
            FrameHeight = 64,
            Seed = 11,
            LhsSamples = 8,
            CmaEsGenerations = 2,
            CmaEsPopulationSize = 6,
            TopKFinalists = 2
        };

        using WalkOptimizationResult result = optimizer.Optimize(request);
        var artifactService = new WalkOptimizationArtifactService(baker);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => artifactService.Generate(
            request,
            result,
            Path.Combine(_tempRoot, "cancelled-artifact-proj"),
            "cancelled",
            cts.Token));
    }

    [Fact]
    public void Cli_and_mcp_walk_optimize_persist_winner_and_generate_comparative_run_artifact()
    {
        string walkSourcePng = Path.Combine(_tempRoot, "walk-source.png");
        WriteSyntheticQuadrupedPng(walkSourcePng, 112, 112);

        string projectDir = Path.Combine(_tempRoot, "opt-project");

        CliParseResult createCli = CliCommandParser.Parse(new[]
        {
            "project", "create",
            "--project", projectDir,
            "--character-id", "opt-cat",
            "--display-name", "Opt Cat"
        });
        Assert.Null(createCli.Error);
        Assert.NotNull(createCli.Request);

        using var dispatcher = new StudioHostDispatcher();
        Assert.True(dispatcher.Execute(createCli.Request).Success);

        CliParseResult importCli = CliCommandParser.Parse(new[]
        {
            "project", "import-walk",
            "--project", projectDir,
            "--image", walkSourcePng
        });
        Assert.NotNull(importCli.Request);
        Assert.True(dispatcher.Execute(importCli.Request).Success);

        CliParseResult optCli = CliCommandParser.Parse(new[]
        {
            "walk_optimize",
            "--project", projectDir,
            "--style", "ghibli",
            "--seed", "99",
            "--lhs-samples", "48",
            "--generations", "5",
            "--population", "8",
            "--top-k", "3",
            "--frames", "8",
            "--width", "96",
            "--height", "96",
            "--persist"
        });
        Assert.Null(optCli.Error);
        Assert.NotNull(optCli.Request);
        Assert.Equal("walk_optimize", optCli.Request.Command);

        HostCommandResponse cliResponse = dispatcher.Execute(optCli.Request);
        Assert.True(cliResponse.Success, cliResponse.Error);
        Assert.True(cliResponse.Payload.HasValue);

        JsonElement payload = cliResponse.Payload.Value;
        string? contactSheet = payload.GetProperty("contactSheetPath").GetString();
        string? overlay = payload.GetProperty("diagnosticOverlayPath").GetString();
        string? gifPath = payload.GetProperty("animatedPreviewPath").GetString();
        string? metricsPath = payload.GetProperty("metricsPath").GetString();

        Assert.False(string.IsNullOrWhiteSpace(contactSheet));
        Assert.False(string.IsNullOrWhiteSpace(overlay));
        Assert.False(string.IsNullOrWhiteSpace(gifPath));
        Assert.False(string.IsNullOrWhiteSpace(metricsPath));
        Assert.True(File.Exists(contactSheet));
        Assert.True(File.Exists(overlay));
        Assert.True(File.Exists(gifPath));
        Assert.True(File.Exists(metricsPath));
        Assert.Equal("ghibli", payload.GetProperty("stylePreset").GetString());
        Assert.Equal(99, payload.GetProperty("seed").GetInt32());

        var cleanup = new ImageCleanupService();
        using var verifyWorkspace = new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
        var projectService = new StudioProjectService();
        StudioProjectOpenResult reopened = projectService.OpenProject(projectDir, verifyWorkspace);
        Assert.Equal("ghibli", reopened.Manifest.WalkSettings.OptimizationStylePreset);
        Assert.Equal(99, reopened.Manifest.WalkSettings.OptimizationSeed);
        Assert.True(reopened.Manifest.WalkSettings.OptimizationObjectiveWeights.Count > 0);

        var mcpServer = new McpStdioServer(dispatcher);
        string? listJson = mcpServer.ProcessMessage("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}");
        Assert.NotNull(listJson);
        Assert.Contains("\"walk_optimize\"", listJson);

        string callMsg = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new
            {
                name = "walk_optimize",
                arguments = new
                {
                    projectPath = projectDir,
                    style = "grounded",
                    seed = 101,
                    lhsSamples = 32,
                    generations = 4,
                    populationSize = 8,
                    topK = 2,
                    frames = 8,
                    width = 96,
                    height = 96,
                    includeImage = true
                }
            }
        });

        string? mcpResponse = mcpServer.ProcessMessage(callMsg);
        Assert.NotNull(mcpResponse);
        using JsonDocument doc = JsonDocument.Parse(mcpResponse);
        JsonElement resultEl = doc.RootElement.GetProperty("result");
        Assert.False(resultEl.GetProperty("isError").GetBoolean());

        JsonElement content = resultEl.GetProperty("content");
        Assert.Equal(2, content.GetArrayLength());
        Assert.Equal("text", content[0].GetProperty("type").GetString());
        Assert.Equal("image", content[1].GetProperty("type").GetString());
        Assert.Equal("image/png", content[1].GetProperty("mimeType").GetString());
    }

    private static void WriteSyntheticQuadrupedPng(string path, int width, int height)
    {
        using SKBitmap bmp = CreateSyntheticQuadruped(width, height);
        using SKImage img = SKImage.FromBitmap(bmp);
        using SKData data = img.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream fs = File.Create(path);
        data.SaveTo(fs);
    }

    private static SKBitmap CreateSyntheticQuadruped(int width, int height)
    {
        var bmp = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SolidWhite);

        using var furPaint = new SKPaint { Color = DarkFur, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var accentPaint = new SKPaint { Color = WarmAccent, Style = SKPaintStyle.Fill, IsAntialias = true };

        float w = width;
        float h = height;
        canvas.DrawOval(w * 0.50f, h * 0.55f, w * 0.24f, h * 0.14f, furPaint);
        canvas.DrawCircle(w * 0.28f, h * 0.40f, w * 0.13f, furPaint);
        canvas.DrawRect(w * 0.34f, h * 0.64f, w * 0.06f, h * 0.22f, furPaint);
        canvas.DrawRect(w * 0.43f, h * 0.64f, w * 0.06f, h * 0.22f, accentPaint);
        canvas.DrawRect(w * 0.56f, h * 0.64f, w * 0.06f, h * 0.22f, furPaint);
        canvas.DrawRect(w * 0.64f, h * 0.64f, w * 0.06f, h * 0.22f, accentPaint);
        canvas.DrawOval(w * 0.78f, h * 0.48f, w * 0.09f, h * 0.05f, accentPaint);

        return bmp;
    }
}
