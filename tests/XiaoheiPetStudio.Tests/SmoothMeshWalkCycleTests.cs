using System;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless Seam 1 & Core math tests for Issue 04: GaitProfile persistence, C2 stance/swing
/// continuity, foot-slide reduction, fixed Anchor Point alignment, Stride Calibration,
/// Tier-1/Tier-2 metrics, Diagnostic Overlay, and CLI/MCP walk_bake execution.
/// </summary>
public sealed class SmoothMeshWalkCycleTests
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor DarkFur = new(34, 32, 40, 255);
    private static readonly SKColor AccentTail = new(185, 110, 60, 255);

    [Fact]
    public void GaitProfile_persists_all_tunable_parameters_and_anchor_point_in_studio_project()
    {
        string tempDir = CreateTempDir();
        try
        {
            var cleanup = new ImageCleanupService();
            var exporter = new AtomicPackExporter(cleanup);
            var projectService = new StudioProjectService();

            var customProfile = new GaitProfile
            {
                DutyFactor = 0.68,
                FrontLeftPhaseOffset = 0.02,
                BackRightPhaseOffset = 0.12,
                FrontRightPhaseOffset = 0.52,
                BackLeftPhaseOffset = 0.62,
                LegStrideAmplitudeX = 0.095,
                LegLiftAmplitudeY = 0.072,
                HeadBobAmplitudeX = 0.015,
                HeadBobAmplitudeY = 0.025,
                TailSwayAmplitudeX = 0.04,
                TailSwayAmplitudeY = 0.055,
                LegInfluenceSigma = 0.08,
                TailInfluenceSigma = 0.18,
                HeadInfluenceSigma = 0.24,
                GridColumns = 20,
                GridRows = 18,
                AnchorPoint = new WalkNormalizedPoint(0.48, 0.53)
            };

            using (var workspace = new StudioWorkspaceService(cleanup, exporter))
            {
                workspace.WalkSettings = workspace.WalkSettings.WithGaitProfile(customProfile);
                projectService.SaveProject(tempDir, workspace, "gait-cat", "Gait Cat");
            }

            using var reopened = new StudioWorkspaceService(cleanup, exporter);
            StudioProjectOpenResult openResult = projectService.OpenProject(tempDir, reopened);

            GaitProfile loaded = openResult.Manifest.WalkSettings.GaitProfile;
            Assert.Equal(0.68, loaded.DutyFactor, 4);
            Assert.Equal(0.02, loaded.FrontLeftPhaseOffset, 4);
            Assert.Equal(0.12, loaded.BackRightPhaseOffset, 4);
            Assert.Equal(0.52, loaded.FrontRightPhaseOffset, 4);
            Assert.Equal(0.62, loaded.BackLeftPhaseOffset, 4);
            Assert.Equal(0.095, loaded.LegStrideAmplitudeX, 4);
            Assert.Equal(0.072, loaded.LegLiftAmplitudeY, 4);
            Assert.Equal(0.015, loaded.HeadBobAmplitudeX, 4);
            Assert.Equal(0.025, loaded.HeadBobAmplitudeY, 4);
            Assert.Equal(0.04, loaded.TailSwayAmplitudeX, 4);
            Assert.Equal(0.055, loaded.TailSwayAmplitudeY, 4);
            Assert.Equal(0.08, loaded.LegInfluenceSigma, 4);
            Assert.Equal(0.18, loaded.TailInfluenceSigma, 4);
            Assert.Equal(0.24, loaded.HeadInfluenceSigma, 4);
            Assert.Equal(20, loaded.GridColumns);
            Assert.Equal(18, loaded.GridRows);
            Assert.Equal(0.48, loaded.AnchorPoint.X, 4);
            Assert.Equal(0.53, loaded.AnchorPoint.Y, 4);
        }
        finally
        {
            CleanupTempDir(tempDir);
        }
    }

    [Fact]
    public void C2_stance_swing_curve_eliminates_touchdown_kink_and_cuts_foot_slide_vs_sinusoid()
    {
        var rig = new WalkBoneRig();
        GaitProfile profile = GaitProfile.CreateDefault();
        var metricsService = new WalkQualityMetricsService();

        WalkTier1Metrics c2Metrics = metricsService.ComputeTier1Analytic(rig, profile, samplesPerCycle: 180);
        WalkTier1Metrics sinBaseline = metricsService.ComputeTier1SinusoidalBaseline(profile, samplesPerCycle: 180);

        Assert.True(
            c2Metrics.ContactKink < 1e-2,
            $"Expected near-zero C2 touchdown/liftoff acceleration kink, got {c2Metrics.ContactKink}.");
        Assert.True(
            sinBaseline.ContactKink > 1.0,
            $"Expected sinusoidal baseline to exhibit a clear contact kink, got {sinBaseline.ContactKink}.");
        Assert.True(
            c2Metrics.FootSlide < (sinBaseline.FootSlide * 0.4),
            $"Expected C2 stance footSlide ({c2Metrics.FootSlide}) to be sharply lower than sinusoid ({sinBaseline.FootSlide}).");
    }

    [Fact]
    public void Anchor_point_alignment_keeps_body_anchor_jitter_near_zero_and_computes_stride_calibration()
    {
        using SKBitmap sideView = CreateSideViewWithLongTail(240, 200);
        var baker = new WalkCycleBakerService(new ImageCleanupService());
        var metricsService = new WalkQualityMetricsService();

        var profile = new GaitProfile
        {
            DutyFactor = 0.62,
            LegStrideAmplitudeX = 0.09,
            LegLiftAmplitudeY = 0.06,
            TailSwayAmplitudeX = 0.08,
            TailSwayAmplitudeY = 0.08,
            AnchorPoint = new WalkNormalizedPoint(0.50, 0.54)
        };

        using WalkBakeResult result = baker.BakeFromMesh(new WalkMeshBakeRequest
        {
            SourceImage = sideView,
            BoneRig = new WalkBoneRig(),
            GaitProfile = profile,
            FrameCount = 10,
            Fps = 12,
            FrameWidth = 140,
            FrameHeight = 120,
            RequiresBackgroundRemoval = true
        });

        Assert.NotNull(result.Config.StrideWidthRatio);
        Assert.InRange(result.Config.StrideWidthRatio.Value, 0.05, 0.50);
        Assert.Equal(0.0, result.Config.WalkTiltDegrees);

        WalkTier2Metrics tier2First = metricsService.ComputeTier2Pixel(
            result.SheetBitmap,
            result.Config.FrameCount,
            result.Config.FrameWidth,
            result.Config.FrameHeight,
            profile.AnchorPoint);

        WalkTier2Metrics tier2Second = metricsService.ComputeTier2Pixel(
            result.SheetBitmap,
            result.Config.FrameCount,
            result.Config.FrameWidth,
            result.Config.FrameHeight,
            profile.AnchorPoint);

        Assert.Equal(tier2First.BodyAnchorJitter, tier2Second.BodyAnchorJitter);
        Assert.Equal(tier2First.BaselineJitter, tier2Second.BaselineJitter);
        Assert.Equal(tier2First.LoopSeam, tier2Second.LoopSeam);
        Assert.Equal(tier2First.FlickerScore, tier2Second.FlickerScore);
        Assert.Equal(tier2First.MaskIoU, tier2Second.MaskIoU);

        Assert.True(
            tier2First.BodyAnchorJitter < 0.85,
            $"Expected near-zero bodyAnchorJitter under Anchor Point alignment, got {tier2First.BodyAnchorJitter}.");
        Assert.InRange(tier2First.BaselineJitter, 0.0, 2.0);
        Assert.InRange(tier2First.MaskIoU, 0.5, 1.0);
        Assert.Equal(64, tier2First.FlickerMap.Length);
    }

    [Fact]
    public void Walk_bake_executes_via_cli_parser_and_mcp_returning_metrics_and_diagnostic_overlay()
    {
        string tempDir = CreateTempDir();
        try
        {
            string projectDir = Path.Combine(tempDir, "walk-project");
            string walkSourcePath = Path.Combine(tempDir, "walk-source.png");
            using (SKBitmap sideView = CreateSideViewWithLongTail(220, 180))
            using (SKImage img = SKImage.FromBitmap(sideView))
            using (SKData data = img.Encode(SKEncodedImageFormat.Png, 100))
            {
                File.WriteAllBytes(walkSourcePath, data.ToArray());
            }

            using var dispatcher = new StudioHostDispatcher();
            var mcp = new McpStdioServer(dispatcher);

            // 1. Verify walk_bake is advertised in MCP tools/list.
            string? listJson = mcp.ProcessMessage(
                """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""");
            Assert.NotNull(listJson);
            Assert.Contains("\"walk_bake\"", listJson, StringComparison.Ordinal);

            // 2. Create project and import walk source via CLI parser + dispatcher.
            CliParseResult createParse = CliCommandParser.Parse(new[]
            {
                "--no-daemon",
                "project",
                "create",
                "--project", projectDir,
                "--character-id", "calico-walk"
            });
            Assert.Null(createParse.Error);
            Assert.NotNull(createParse.Request);
            HostCommandResponse createResp = dispatcher.Execute(createParse.Request);
            Assert.True(createResp.Success, createResp.Error);

            CliParseResult importParse = CliCommandParser.Parse(new[]
            {
                "--no-daemon",
                "project",
                "import-walk",
                "--project", projectDir,
                "--image", walkSourcePath
            });
            Assert.Null(importParse.Error);
            Assert.NotNull(importParse.Request);
            HostCommandResponse importResp = dispatcher.Execute(importParse.Request);
            Assert.True(importResp.Success, importResp.Error);
            Assert.True(importResp.Payload.HasValue);
            string? walkGridPath = importResp.Payload.Value.GetProperty("calibrationGridPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(walkGridPath));
            Assert.True(File.Exists(walkGridPath));

            // 3. Execute walk_bake via CLI parser.
            CliParseResult bakeParse = CliCommandParser.Parse(new[]
            {
                "--no-daemon",
                "walk_bake",
                "--project", projectDir,
                "--frames", "10",
                "--fps", "12",
                "--width", "128",
                "--height", "104",
                "--duty-factor", "0.64",
                "--stride-x", "0.09",
                "--anchor-x", "0.50",
                "--anchor-y", "0.54",
                "--grid-cols", "16",
                "--grid-rows", "16"
            });
            Assert.Null(bakeParse.Error);
            Assert.NotNull(bakeParse.Request);
            HostCommandResponse cliBakeResp = dispatcher.Execute(bakeParse.Request);
            Assert.True(cliBakeResp.Success, cliBakeResp.Error);
            Assert.True(cliBakeResp.Payload.HasValue);

            JsonElement payload = cliBakeResp.Payload.Value;
            string? overlayPath = payload.GetProperty("diagnosticOverlayPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(overlayPath));
            Assert.True(File.Exists(overlayPath));

            JsonElement configEl = payload.GetProperty("walkSheetConfig");
            Assert.True(configEl.GetProperty("strideWidthRatio").GetDouble() > 0.05);
            Assert.Equal(0.0, configEl.GetProperty("walkTiltDegrees").GetDouble());

            JsonElement tier1El = payload.GetProperty("tier1Metrics");
            Assert.True(tier1El.GetProperty("contactKink").GetDouble() < 1e-2);

            JsonElement tier2El = payload.GetProperty("tier2Metrics");
            Assert.True(tier2El.GetProperty("bodyAnchorJitter").GetDouble() < 1.0);

            // 4. Execute walk_bake via MCP with includeImage=true and verify inline PNG attachment.
            string mcpCallJson = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "tools/call",
                @params = new
                {
                    name = "walk_bake",
                    arguments = new
                    {
                        projectPath = projectDir,
                        dutyFactor = 0.62,
                        includeImage = true
                    }
                }
            });
            string? mcpRespJson = mcp.ProcessMessage(mcpCallJson);
            Assert.NotNull(mcpRespJson);
            using JsonDocument mcpDoc = JsonDocument.Parse(mcpRespJson);
            JsonElement content = mcpDoc.RootElement.GetProperty("result").GetProperty("content");
            Assert.Equal(2, content.GetArrayLength());
            Assert.Equal("image", content[1].GetProperty("type").GetString());
            Assert.Equal("image/png", content[1].GetProperty("mimeType").GetString());
        }
        finally
        {
            CleanupTempDir(tempDir);
        }
    }

    [Fact]
    public void Stride_width_ratio_scales_inversely_with_duty_factor_and_reflects_deformed_paw_travel()
    {
        using SKBitmap sideView = CreateSideViewWithLongTail(240, 200);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        using WalkBakeResult lowDuty = baker.BakeFromMesh(new WalkMeshBakeRequest
        {
            SourceImage = sideView,
            BoneRig = new WalkBoneRig(),
            GaitProfile = new GaitProfile { DutyFactor = 0.50, LegStrideAmplitudeX = 0.09 },
            FrameCount = 10,
            Fps = 12,
            FrameWidth = 140,
            FrameHeight = 120
        });

        using WalkBakeResult highDuty = baker.BakeFromMesh(new WalkMeshBakeRequest
        {
            SourceImage = sideView,
            BoneRig = new WalkBoneRig(),
            GaitProfile = new GaitProfile { DutyFactor = 0.74, LegStrideAmplitudeX = 0.09 },
            FrameCount = 10,
            Fps = 12,
            FrameWidth = 140,
            FrameHeight = 120
        });

        Assert.NotNull(lowDuty.Config.StrideWidthRatio);
        Assert.NotNull(highDuty.Config.StrideWidthRatio);
        Assert.True(
            lowDuty.Config.StrideWidthRatio.Value > (highDuty.Config.StrideWidthRatio.Value * 1.15),
            $"Expected lower dutyFactor ({lowDuty.Config.StrideWidthRatio}) to yield larger per-cycle strideWidthRatio "
            + $"than higher dutyFactor ({highDuty.Config.StrideWidthRatio}).");
    }

    [Fact]
    public void Body_anchor_jitter_detects_real_horizontal_sway_on_opaque_torso()
    {
        const int frameCount = 6;
        const int frameW = 120;
        const int frameH = 100;
        var metricsService = new WalkQualityMetricsService();
        int[] offsets = { 0, 5, -4, 6, -5, 3 };

        using var swayedStrip = new SKBitmap(frameW * frameCount, frameH, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using (var canvas = new SKCanvas(swayedStrip))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = DarkFur, Style = SKPaintStyle.Fill, IsAntialias = true };
            for (int f = 0; f < frameCount; f++)
            {
                float cx = (f * frameW) + (frameW * 0.5f) + offsets[f];
                canvas.DrawOval(cx, frameH * 0.54f, 30f, 18f, paint);
            }
        }

        WalkTier2Metrics metrics = metricsService.ComputeTier2Pixel(
            swayedStrip,
            frameCount,
            frameW,
            frameH,
            new WalkNormalizedPoint(0.50, 0.54));

        Assert.True(
            metrics.BodyAnchorJitter > 2.5,
            $"Expected template-matching bodyAnchorJitter to catch +/-5px torso sway, got {metrics.BodyAnchorJitter}.");
    }

    [Fact]
    public void Walk_bake_persists_baked_sheet_for_stateless_preview_and_rejects_invalid_args_without_corrupting_project()
    {
        string tempDir = CreateTempDir();
        try
        {
            string projectDir = Path.Combine(tempDir, "persist-walk");
            string walkSourcePath = Path.Combine(tempDir, "walk.png");
            string charsRoot = Path.Combine(tempDir, "chars");
            using (SKBitmap sideView = CreateSideViewWithLongTail(200, 160))
            using (SKImage img = SKImage.FromBitmap(sideView))
            using (SKData data = img.Encode(SKEncodedImageFormat.Png, 100))
            {
                File.WriteAllBytes(walkSourcePath, data.ToArray());
            }

            using (var d1 = new StudioHostDispatcher())
            {
                Assert.True(d1.Execute(new HostCommandRequest
                {
                    Command = "project",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { action = "create", projectPath = projectDir, characterId = "persistcat" },
                        StudioHostDispatcher.JsonOptions)
                }).Success);

                Assert.True(d1.Execute(new HostCommandRequest
                {
                    Command = "project",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { action = "import-raw", projectPath = projectDir, imagePath = walkSourcePath },
                        StudioHostDispatcher.JsonOptions)
                }).Success);

                Assert.True(d1.Execute(new HostCommandRequest
                {
                    Command = "project",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { action = "import-walk", projectPath = projectDir, imagePath = walkSourcePath },
                        StudioHostDispatcher.JsonOptions)
                }).Success);

                Assert.True(d1.Execute(new HostCommandRequest
                {
                    Command = "walk_bake",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { projectPath = projectDir, frames = 10, fps = 12, width = 120, height = 100 },
                        StudioHostDispatcher.JsonOptions)
                }).Success);

                // Invalid frames (2 < min 8) must fail WITHOUT overwriting persisted valid FrameCount=10.
                HostCommandResponse invalidResp = d1.Execute(new HostCommandRequest
                {
                    Command = "walk_bake",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { projectPath = projectDir, frames = 2 },
                        StudioHostDispatcher.JsonOptions)
                });
                Assert.False(invalidResp.Success);
            }

            // Simulate a brand-new --no-daemon process reopening the project from disk.
            using (var d2 = new StudioHostDispatcher())
            {
                HostCommandResponse previewResp = d2.Execute(new HostCommandRequest
                {
                    Command = "preview",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { projectPath = projectDir, state = "Walk", frames = 4, width = 120, height = 100 },
                        StudioHostDispatcher.JsonOptions)
                });
                Assert.True(previewResp.Success, previewResp.Error);
                Assert.True(previewResp.Payload.HasValue);
                Assert.True(previewResp.Payload.Value.GetProperty("metrics").GetProperty("hasWalkSheet").GetBoolean());
                string? diagPath = previewResp.Payload.Value.GetProperty("diagnosticOverlayPath").GetString();
                Assert.False(string.IsNullOrWhiteSpace(diagPath));
                Assert.True(File.Exists(diagPath));

                HostCommandResponse exportResp = d2.Execute(new HostCommandRequest
                {
                    Command = "export",
                    Arguments = JsonSerializer.SerializeToElement(
                        new { projectPath = projectDir, outputRoot = charsRoot },
                        StudioHostDispatcher.JsonOptions)
                });
                Assert.True(exportResp.Success, exportResp.Error);
                Assert.True(File.Exists(Path.Combine(charsRoot, "persistcat", "walk_sheet.png")));
            }

            // Confirm persisted FrameCount remained 10 despite the rejected invalid walk_bake call.
            var cleanup = new ImageCleanupService();
            using var ws = new StudioWorkspaceService(cleanup, new AtomicPackExporter(cleanup));
            StudioProjectOpenResult reopened = new StudioProjectService().OpenProject(projectDir, ws);
            Assert.Equal(10, reopened.Manifest.WalkSettings.FrameCount);
        }
        finally
        {
            CleanupTempDir(tempDir);
        }
    }

    private static SKBitmap CreateSideViewWithLongTail(int width, int height)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SolidWhite);

        using var furPaint = new SKPaint { Color = DarkFur, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var tailPaint = new SKPaint { Color = AccentTail, Style = SKPaintStyle.Fill, IsAntialias = true };

        // Torso centered near AnchorPoint (0.50, 0.54).
        canvas.DrawOval(width * 0.50f, height * 0.54f, width * 0.24f, height * 0.14f, furPaint);
        // Head.
        canvas.DrawCircle(width * 0.74f, height * 0.34f, width * 0.12f, furPaint);
        // Long tail extending left.
        canvas.DrawRoundRect(
            new SKRect(width * 0.06f, height * 0.44f, width * 0.28f, height * 0.54f),
            8f,
            8f,
            tailPaint);

        // Four legs reaching consistent paw baseline.
        float legTop = height * 0.60f;
        float legBottom = height * 0.90f;
        float[] legCenters = { 0.24f, 0.33f, 0.58f, 0.68f };
        foreach (float lx in legCenters)
        {
            canvas.DrawRoundRect(
                new SKRect((width * lx) - 7f, legTop, (width * lx) + 7f, legBottom),
                5f,
                5f,
                furPaint);
        }

        return bitmap;
    }

    private static string CreateTempDir()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "XiaoheiSmoothWalkTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void CleanupTempDir(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Ignore transient file lock cleanup errors in temp directory.
        }
    }
}
