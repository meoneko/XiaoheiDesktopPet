using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Real-world end-to-end acceptance benchmark exercising the full AI connector pipeline
/// (MCP stdio + Roslyn Code Mode + Studio Core + Runtime CharacterPackManager &amp; Root-Motion Hybrid)
/// on the repository's calico sample artwork (<c>calico_front.jpg</c>, <c>calico_mini.jpg</c>,
/// and <c>calico_side_walk.jpg</c>).
/// </summary>
public sealed class CalicoEndToEndBenchmarkTests : IDisposable
{
    private const int BenchmarkSeed = 2026;
    private const double BrightScleraLuminanceThreshold = 200.0;
    private const double MaxAllowedDarkPupilRatio = 0.08;
    private const double MinValidStrideWidthRatio = 0.05;
    private const double MaxValidStrideWidthRatio = 2.0;
    private const double MaxAllowedBodyAnchorJitterPixels = 1.5;

    private readonly string _tempRoot;

    public CalicoEndToEndBenchmarkTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "xiaohei-calico-e2e-" + Guid.NewGuid().ToString("N"));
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
            // Ignore transient Windows file locks during temporary directory cleanup.
        }
    }

    [Fact]
    public void Calico_real_world_e2e_pipeline_improves_walk_smoothness_fills_sclera_and_hot_reloads_runtime_pack()
    {
        (string frontPath, string miniPath, string walkPath) = CalicoSampleArtworkProvider.Resolve(_tempRoot);

        string projectDir = Path.Combine(_tempRoot, "StudioProjects", "calico_e2e");
        string charsRoot = Path.Combine(_tempRoot, "Assets", "Characters");
        Directory.CreateDirectory(charsRoot);

        using var dispatcher = new StudioHostDispatcher();
        var mcp = new McpStdioServer(dispatcher);

        // 1. Ingest calico front artwork into a Studio Project and verify Calibration Grid + initial guesses.
        using (JsonDocument createPayload = CallMcpTool(mcp, 1, "project", new
        {
            action = "create",
            projectPath = projectDir,
            characterId = "calico_bench",
            displayName = "Mèo Tam Thể (E2E)",
            badgeColorHex = "#E6A259",
            rawImagePath = frontPath
        }))
        {
            string? frontGridPath = createPayload.RootElement.GetProperty("calibrationGridPath").GetString();
            AssertNonEmptyPng(frontGridPath);
            Assert.True(createPayload.RootElement.TryGetProperty("initialGuesses", out JsonElement guesses));
            Assert.Equal(JsonValueKind.Object, guesses.ValueKind);
        }

        // 2. Import side-view calico walk artwork and verify walk Calibration Grid + walk rig estimates.
        using (JsonDocument walkImportPayload = CallMcpTool(mcp, 2, "project", new
        {
            action = "import-walk",
            projectPath = projectDir,
            imagePath = walkPath
        }))
        {
            string? walkGridPath = walkImportPayload.RootElement.GetProperty("calibrationGridPath").GetString();
            AssertNonEmptyPng(walkGridPath);
            Assert.True(walkImportPayload.RootElement.TryGetProperty("walkInitialGuesses", out JsonElement walkGuesses));
            Assert.Equal(JsonValueKind.Object, walkGuesses.ValueKind);
        }

        // 3. Tune Articulated Puppet cleanup/split margins and inspect seam/halo diagnostics.
        using (JsonDocument splitPayload = CallMcpTool(mcp, 3, "cleanup_split", new
        {
            projectPath = projectDir,
            autoEstimate = true,
            jointOverlapRatio = 0.055,
            jointFeatherRatio = 0.025
        }))
        {
            Assert.True(splitPayload.RootElement.TryGetProperty("seamGap", out _));
            Assert.True(splitPayload.RootElement.TryGetProperty("haloPixelCount", out _));
            AssertNonEmptyPng(splitPayload.RootElement.GetProperty("diagnosticOverlayPath").GetString());
        }

        // 4. Calibrate Articulated Puppet rig, mini companion artwork, and default-on sclera socket filling.
        const double mainLeftEyeX = 0.37;
        const double mainLeftEyeY = 0.42;
        const double mainRightEyeX = 0.63;
        const double mainRightEyeY = 0.42;
        const double mainEyeRx = 0.065;
        const double mainEyeRy = 0.065;

        const double miniLeftEyeX = 0.37;
        const double miniLeftEyeY = 0.48;
        const double miniRightEyeX = 0.63;
        const double miniRightEyeY = 0.48;
        const double miniEyeRx = 0.085;
        const double miniEyeRy = 0.085;

        using (JsonDocument rigPayload = CallMcpTool(mcp, 4, "rig", new
        {
            projectPath = projectDir,
            mainLeftEyeX,
            mainLeftEyeY,
            mainRightEyeX,
            mainRightEyeY,
            mainEyeRx,
            mainEyeRy,
            miniLeftEyeX,
            miniLeftEyeY,
            miniRightEyeX,
            miniRightEyeY,
            miniEyeRx,
            miniEyeRy,
            fillEyeSocketsSclera = true,
            scleraColorHex = "#FFFFFF",
            miniBaseImagePath = miniPath,
            requiresBackgroundRemoval = true
        }))
        {
            AssertNonEmptyPng(rigPayload.RootElement.GetProperty("diagnosticOverlayPath").GetString());
            Assert.True(rigPayload.RootElement.GetProperty("fillEyeSocketsSclera").GetBoolean());
        }

        // 5. Render Idle & MiniCompanion Run Artifacts and verify Contact Sheet, Overlay, GIF, and metrics.
        using (JsonDocument idlePreview = CallMcpTool(mcp, 5, "preview", new
        {
            projectPath = projectDir,
            state = "Idle",
            frames = 4,
            fps = 8,
            width = 112,
            height = 112,
            label = "calico-idle"
        }))
        {
            AssertRunArtifactFiles(idlePreview.RootElement);
        }

        // 6. Seed a suboptimal initial Walk Cycle baseline via walk_bake, then run CMA-ES walk_optimize.
        double unoptimizedFootSlide;
        double unoptimizedBodyAnchorJitter;
        using (JsonDocument baselineBake = CallMcpTool(mcp, 6, "walk_bake", new
        {
            projectPath = projectDir,
            mode = "mesh",
            frames = 8,
            fps = 10,
            width = 112,
            height = 112,
            dutyFactor = 0.51,
            frontLeftPhaseOffset = 0.0,
            backRightPhaseOffset = 0.02,
            frontRightPhaseOffset = 0.08,
            backLeftPhaseOffset = 0.12,
            legStrideAmplitudeX = 0.19,
            legLiftAmplitudeY = 0.17,
            headBobAmplitudeX = 0.09,
            headBobAmplitudeY = 0.10,
            tailSwayAmplitudeX = 0.15,
            tailSwayAmplitudeY = 0.16,
            legInfluenceSigma = 0.24,
            headInfluenceSigma = 0.34,
            tailInfluenceSigma = 0.34,
            anchorX = 0.50,
            anchorY = 0.52
        }))
        {
            unoptimizedFootSlide = baselineBake.RootElement
                .GetProperty("tier1Metrics")
                .GetProperty("footSlide")
                .GetDouble();
            unoptimizedBodyAnchorJitter = baselineBake.RootElement
                .GetProperty("tier2Metrics")
                .GetProperty("bodyAnchorJitter")
                .GetDouble();
            AssertNonEmptyPng(baselineBake.RootElement.GetProperty("diagnosticOverlayPath").GetString());
        }

        // Compare sinusoidal legacy baseline against CMA-ES optimized winner on real calico_side_walk.jpg.
        double baselineTotalScore;
        double winnerTotalScore;
        double winnerFootSlide;
        double winnerContactKink;
        double winnerBodyAnchorJitter;
        double winnerStrideAmp;
        double sinusoidalFootSlide;
        double sinusoidalContactKink;

        using (JsonDocument optPayload = CallMcpTool(mcp, 7, "walk_optimize", new
        {
            projectPath = projectDir,
            style = "grounded",
            seed = BenchmarkSeed,
            lhsSamples = 96,
            generations = 10,
            populationSize = 12,
            topK = 3,
            frames = 8,
            fps = 10,
            width = 112,
            height = 112,
            persist = true,
            label = "calico-cmaes"
        }))
        {
            AssertRunArtifactFiles(optPayload.RootElement);

            baselineTotalScore = optPayload.RootElement
                .GetProperty("baseline")
                .GetProperty("totalScore")
                .GetDouble();
            JsonElement winner = optPayload.RootElement.GetProperty("winner");
            winnerTotalScore = winner.GetProperty("totalScore").GetDouble();
            winnerFootSlide = winner.GetProperty("tier1Metrics").GetProperty("footSlide").GetDouble();
            winnerContactKink = winner.GetProperty("tier1Metrics").GetProperty("contactKink").GetDouble();
            winnerBodyAnchorJitter = winner.GetProperty("tier2Metrics").GetProperty("bodyAnchorJitter").GetDouble();
            winnerStrideAmp = winner.GetProperty("gaitProfile").GetProperty("legStrideAmplitudeX").GetDouble();

            var metricsService = new WalkQualityMetricsService();
            var baselineProfileForSinusoid = new GaitProfile
            {
                DutyFactor = 0.62,
                LegStrideAmplitudeX = winnerStrideAmp,
                LegLiftAmplitudeY = winner.GetProperty("gaitProfile").GetProperty("legLiftAmplitudeY").GetDouble()
            };
            WalkTier1Metrics sinusoidal = metricsService.ComputeTier1SinusoidalBaseline(baselineProfileForSinusoid);
            sinusoidalFootSlide = sinusoidal.FootSlide;
            sinusoidalContactKink = sinusoidal.ContactKink;
        }

        // Measurable before-vs-after walk smoothness gains (footSlide, contactKink, bodyAnchorJitter, objective).
        Assert.True(
            winnerTotalScore < baselineTotalScore,
            $"Expected CMA-ES winner score ({winnerTotalScore:F4}) < baseline ({baselineTotalScore:F4}).");
        Assert.True(
            winnerFootSlide < sinusoidalFootSlide,
            $"Expected optimized footSlide ({winnerFootSlide:F6}) < sinusoidal baseline ({sinusoidalFootSlide:F6}).");
        Assert.True(
            winnerFootSlide < unoptimizedFootSlide,
            $"Expected optimized footSlide ({winnerFootSlide:F6}) < suboptimal baseline ({unoptimizedFootSlide:F6}).");
        Assert.True(
            winnerContactKink < (sinusoidalContactKink * 0.05),
            $"Expected C2 contactKink ({winnerContactKink:F6}) << sinusoidal kink ({sinusoidalContactKink:F4}).");
        Assert.True(
            winnerBodyAnchorJitter <= (unoptimizedBodyAnchorJitter + 0.05),
            $"Expected optimized bodyAnchorJitter ({winnerBodyAnchorJitter:F4}px) <= "
            + $"baseline ({unoptimizedBodyAnchorJitter:F4}px).");
        Assert.True(
            winnerBodyAnchorJitter < MaxAllowedBodyAnchorJitterPixels,
            $"Expected fixed Anchor Point alignment to keep bodyAnchorJitter < {MaxAllowedBodyAnchorJitterPixels}px, "
            + $"got {winnerBodyAnchorJitter:F4}px.");
        Assert.True(
            winnerStrideAmp >= 0.025,
            $"Expected Fidelity Penalty to preserve active walk stride, got {winnerStrideAmp:F4}.");

        // 7. Exercise Roslyn Code Mode (execute_code) against the warm workspace handle to render Walk Run Artifact.
        string codeModeScript = $$"""
            var h = Studio.Open(@"{{projectDir}}");
            var t2 = Metrics.ComputeTier2(h);
            var walkArtifact = Preview.RenderContactSheet(
                h,
                PreviewAnimationState.Walk,
                frames: 8,
                fps: 10,
                width: 112,
                height: 112,
                label: "calico-walk-final",
                pin: true);
            return new
            {
                handleId = h,
                anchorJitter = t2.BodyAnchorJitter,
                contactSheetPath = walkArtifact.ContactSheetPath,
                diagnosticOverlayPath = walkArtifact.DiagnosticOverlayPath,
                animatedPreviewPath = walkArtifact.AnimatedPreviewPath,
                metricsPath = walkArtifact.MetricsPath
            };
            """;

        using (JsonDocument codePayload = CallMcpTool(mcp, 8, "execute_code", new
        {
            code = codeModeScript,
            timeoutSeconds = 60
        }))
        {
            Assert.Equal("ok", codePayload.RootElement.GetProperty("status").GetString());
            JsonElement ret = codePayload.RootElement.GetProperty("returnValue");
            AssertRunArtifactFiles(ret);
        }

        // 8. Atomically export Character Pack and verify sclera-filled sockets, metadata, runtime load & hot-reload.
        string characterDir;
        using (JsonDocument exportPayload = CallMcpTool(mcp, 9, "export", new
        {
            projectPath = projectDir,
            outputRoot = charsRoot
        }))
        {
            characterDir = exportPayload.RootElement.GetProperty("characterDirectory").GetString() ?? string.Empty;
            Assert.True(Directory.Exists(characterDir));
            Assert.True(File.Exists(Path.Combine(characterDir, "rig.json")));
            Assert.True(File.Exists(Path.Combine(characterDir, "anim.json")));
            Assert.True(File.Exists(Path.Combine(characterDir, "walk_sheet.png")));
            Assert.True(File.Exists(Path.Combine(characterDir, "main_head_core.png")));
            Assert.True(File.Exists(Path.Combine(characterDir, "main_ear_l.png")));
            Assert.True(File.Exists(Path.Combine(characterDir, "main_ear_r.png")));
            Assert.True(File.Exists(Path.Combine(characterDir, "mini_rig_base.png")));
        }

        // Verify sclera fill removed painted dark pupils on both MainHeadCore and MiniRigBase.
        AssertEyeSocketsFilledWithCleanSclera(
            Path.Combine(characterDir, "main_head_core.png"),
            mainLeftEyeX,
            mainLeftEyeY,
            mainRightEyeX,
            mainRightEyeY,
            mainEyeRx,
            mainEyeRy);
        AssertEyeSocketsFilledWithCleanSclera(
            Path.Combine(characterDir, "mini_rig_base.png"),
            miniLeftEyeX,
            miniLeftEyeY,
            miniRightEyeX,
            miniRightEyeY,
            miniEyeRx,
            miniEyeRy);

        // Load exported Character Pack through XiaoheiDesktopPet's real runtime CharacterPackManager.
        using var debounce = new TestDebounceScheduler();
        using var packManager = new CharacterPackManager(
            charsRoot,
            debounceDelay: TimeSpan.FromMilliseconds(50),
            debounceScheduler: debounce);

        CharacterSpritePack? runtimePack = packManager.GetPack("calico_bench");
        Assert.NotNull(runtimePack);
        Assert.NotNull(runtimePack.MainHeadCore);
        Assert.NotNull(runtimePack.MainEarLeft);
        Assert.NotNull(runtimePack.MainEarRight);
        Assert.NotNull(runtimePack.MainBody);
        Assert.NotNull(runtimePack.MainTail);
        Assert.NotNull(runtimePack.MiniRigBase);
        Assert.NotNull(runtimePack.WalkSheetBitmap);
        Assert.NotNull(runtimePack.Animation?.WalkSheet);

        WalkSheetConfig walkSheet = runtimePack.Animation.WalkSheet;
        Assert.Equal(8, walkSheet.FrameCount);
        Assert.True(walkSheet.StrideWidthRatio.HasValue, "Exported anim.json must carry Stride Calibration.");
        double strideRatio = walkSheet.StrideWidthRatio.Value;
        Assert.InRange(strideRatio, MinValidStrideWidthRatio, MaxValidStrideWidthRatio);
        Assert.Equal(0.0, walkSheet.WalkTiltDegrees ?? -1.0, precision: 4);

        // Verify runtime Scale-Invariant Root-Motion Hybrid derives positive, scale-proportional natural speed.
        double naturalSpeed1x = WalkSheetPlayback.ComputeNaturalWalkSpeed(walkSheet, baseRadius: 36.0, visualScale: 1.0);
        double naturalSpeed2x = WalkSheetPlayback.ComputeNaturalWalkSpeed(walkSheet, baseRadius: 36.0, visualScale: 2.0);
        Assert.True(naturalSpeed1x > 0.0);
        Assert.Equal(naturalSpeed1x * 2.0, naturalSpeed2x, precision: 4);

        // Verify hot-reload fires when Studio Host exports an updated version of the pack.
        int reloadCount = 0;
        CharacterPackReloadedEventArgs? reloadArgs = null;
        packManager.ActivePackReloaded += (_, args) =>
        {
            reloadCount++;
            reloadArgs = args;
        };
        packManager.StartWatching();

        using (CallMcpTool(mcp, 10, "export", new
        {
            projectPath = projectDir,
            outputRoot = charsRoot,
            displayName = "Mèo Tam Thể (Refined)"
        }))
        {
        }

        Assert.True(debounce.WaitForSchedule(TimeSpan.FromSeconds(5)));
        debounce.Flush();
        Assert.True(reloadCount >= 1);
        Assert.NotNull(reloadArgs);
        Assert.Equal("Mèo Tam Thể (Refined)", reloadArgs.Pack?.Animation?.DisplayName);
    }

    private static JsonDocument CallMcpTool(McpStdioServer mcp, int id, string toolName, object arguments)
    {
        string requestJson = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id,
            method = "tools/call",
            @params = new
            {
                name = toolName,
                arguments
            }
        });

        string? responseJson = mcp.ProcessMessage(requestJson);
        Assert.NotNull(responseJson);

        using JsonDocument envelope = JsonDocument.Parse(responseJson);
        JsonElement resultEl = envelope.RootElement.GetProperty("result");
        string text = resultEl.GetProperty("content")[0].GetProperty("text").GetString() ?? string.Empty;
        Assert.False(resultEl.GetProperty("isError").GetBoolean(), $"MCP tool '{toolName}' failed: {text}");
        Assert.False(string.IsNullOrWhiteSpace(text));
        return JsonDocument.Parse(text);
    }

    private static void AssertRunArtifactFiles(JsonElement payload)
    {
        AssertNonEmptyPng(payload.GetProperty("contactSheetPath").GetString());
        AssertNonEmptyPng(payload.GetProperty("diagnosticOverlayPath").GetString());
        AssertNonEmptyGif(payload.GetProperty("animatedPreviewPath").GetString());

        string? metricsPath = payload.GetProperty("metricsPath").GetString();
        Assert.False(string.IsNullOrWhiteSpace(metricsPath));
        Assert.True(File.Exists(metricsPath), $"Missing metrics.json at '{metricsPath}'.");
        Assert.True(new FileInfo(metricsPath).Length > 20);
    }

    private static void AssertNonEmptyPng(string? path)
    {
        Assert.False(string.IsNullOrWhiteSpace(path));
        Assert.True(File.Exists(path), $"Expected PNG file at '{path}'.");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 64, $"PNG file at '{path}' is unexpectedly small ({bytes.Length} bytes).");
        Assert.Equal(0x89, bytes[0]);
        Assert.Equal((byte)'P', bytes[1]);
        Assert.Equal((byte)'N', bytes[2]);
        Assert.Equal((byte)'G', bytes[3]);
    }

    private static void AssertNonEmptyGif(string? path)
    {
        Assert.False(string.IsNullOrWhiteSpace(path));
        Assert.True(File.Exists(path), $"Expected GIF file at '{path}'.");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 64, $"GIF file at '{path}' is unexpectedly small ({bytes.Length} bytes).");
        Assert.Equal((byte)'G', bytes[0]);
        Assert.Equal((byte)'I', bytes[1]);
        Assert.Equal((byte)'F', bytes[2]);
    }

    private static void AssertEyeSocketsFilledWithCleanSclera(
        string pngPath,
        double leftEyeX,
        double leftEyeY,
        double rightEyeX,
        double rightEyeY,
        double rx,
        double ry)
    {
        using SKBitmap? bitmap = SKBitmap.Decode(File.ReadAllBytes(pngPath));
        Assert.NotNull(bitmap);

        AssertSingleSocketClean(bitmap, leftEyeX, leftEyeY, rx, ry, pngPath, "left");
        AssertSingleSocketClean(bitmap, rightEyeX, rightEyeY, rx, ry, pngPath, "right");
    }

    private static void AssertSingleSocketClean(
        SKBitmap bitmap,
        double normX,
        double normY,
        double normRx,
        double normRy,
        string pngPath,
        string side)
    {
        double cx = normX * bitmap.Width;
        double cy = normY * bitmap.Height;
        double innerRx = Math.Max(2.0, normRx * bitmap.Width * 0.55);
        double innerRy = Math.Max(2.0, normRy * bitmap.Height * 0.55);

        int minX = Math.Max(0, (int)Math.Floor(cx - innerRx));
        int maxX = Math.Min(bitmap.Width - 1, (int)Math.Ceiling(cx + innerRx));
        int minY = Math.Max(0, (int)Math.Floor(cy - innerRy));
        int maxY = Math.Min(bitmap.Height - 1, (int)Math.Ceiling(cy + innerRy));

        int total = 0;
        int darkCount = 0;
        double luminanceSum = 0.0;

        for (int y = minY; y <= maxY; y++)
        {
            double dy = (y - cy) / innerRy;
            for (int x = minX; x <= maxX; x++)
            {
                double dx = (x - cx) / innerRx;
                if (((dx * dx) + (dy * dy)) > 1.0)
                {
                    continue;
                }

                SKColor px = bitmap.GetPixel(x, y);
                if (px.Alpha < 128)
                {
                    continue;
                }

                double lum = (0.299 * px.Red) + (0.587 * px.Green) + (0.114 * px.Blue);
                luminanceSum += lum;
                if (lum < 120.0)
                {
                    darkCount++;
                }

                total++;
            }
        }

        Assert.True(total > 0, $"No opaque pixels sampled inside {side} eye socket of '{pngPath}'.");
        double meanLum = luminanceSum / total;
        double darkRatio = (double)darkCount / total;
        Assert.True(
            meanLum >= BrightScleraLuminanceThreshold,
            $"Expected sclera-filled {side} socket in '{pngPath}' mean luminance >= "
            + $"{BrightScleraLuminanceThreshold}, got {meanLum:F1}.");
        Assert.True(
            darkRatio <= MaxAllowedDarkPupilRatio,
            $"Detected residual painted pupil pixels in {side} socket of '{pngPath}' (darkRatio={darkRatio:P1}).");
    }
}
