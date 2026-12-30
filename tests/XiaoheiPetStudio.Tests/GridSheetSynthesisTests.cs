using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using SkiaSharp;
using XiaoheiPetStudio.Host.Models;
using XiaoheiPetStudio.Host.Services;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;
using Xunit;

namespace XiaoheiPetStudio.Tests;

/// <summary>
/// Headless tests for Issue 06: Grid Sheet 3-step pre-normalization (cell isolation,
/// per-frame scale normalization, fixed Anchor Point alignment), pluggable IFrameInterpolator
/// (LandmarkMeshWarp &amp; FlowMeshWarp), RGBA edge-color preservation, perPairDiagnostics,
/// Diagnostic Overlay highlighting, whole-sheet autoFallbackToSource, and CLI/MCP walk_bake grid mode.
/// </summary>
public sealed class GridSheetSynthesisTests
{
    private static readonly SKColor SolidWhite = new(255, 255, 255, 255);
    private static readonly SKColor InkOutline = new(24, 24, 30, 255);
    private static readonly SKColor FurFill = new(65, 65, 78, 255);
    private static readonly SKColor BleedRed = new(220, 45, 55, 255);

    [Fact]
    public void PreNormalizer_isolates_neighbor_bleed_and_normalizes_uneven_scales_and_anchors()
    {
        var cells = new List<SKBitmap>();
        try
        {
            double[] scales = { 0.78, 1.0, 1.24, 0.92 };
            SKPoint[] offsets =
            {
                new(-10f, -8f),
                new(0f, 0f),
                new(12f, 6f),
                new(-6f, 10f)
            };

            for (int i = 0; i < 4; i++)
            {
                SKBitmap cell = CreateSyntheticCharacterCell(
                    128,
                    128,
                    scales[i],
                    offsets[i],
                    legSwingPx: (i - 1.5f) * 4f,
                    addBorderBleed: i == 1,
                    transparentBackground: true);
                cells.Add(cell);
            }

            var normalizer = new GridSheetPreNormalizer();
            using NormalizedGridCellSet normalizedSet = normalizer.NormalizeCells(
                cells,
                new WalkNormalizedPoint(0.50, 0.52),
                alphaCutoff: 24);
            IReadOnlyList<SKBitmap> normalized = normalizedSet.Cells;

            Assert.Equal(4, normalized.Count);
            int baseW = normalized[0].Width;
            int baseH = normalized[0].Height;
            var areas = new int[4];

            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(baseW, normalized[i].Width);
                Assert.Equal(baseH, normalized[i].Height);
                areas[i] = CountOpaquePixels(normalized[i], 24);

                // Verify red neighbor-cell bleed pixels were stripped.
                Assert.False(ContainsColorNear(normalized[i], BleedRed, 24));
            }

            // Scale normalization keeps all 4 cells within a tight area band despite 0.78x..1.24x inputs.
            int minArea = Math.Min(Math.Min(areas[0], areas[1]), Math.Min(areas[2], areas[3]));
            int maxArea = Math.Max(Math.Max(areas[0], areas[1]), Math.Max(areas[2], areas[3]));
            double areaSpread = (double)(maxArea - minArea) / Math.Max(1, maxArea);
            Assert.True(areaSpread < 0.22, $"Expected normalized area spread < 0.22, got {areaSpread:F3}");
        }
        finally
        {
            foreach (SKBitmap cell in cells)
            {
                cell.Dispose();
            }
        }
    }

    [Fact]
    public void LandmarkMeshWarp_expands_4_frame_grid_sheet_to_8_frames_with_clean_edges()
    {
        using SKBitmap gridSheet = CreateSynthetic2x2GridSheet(256, 256, unevenScale: true);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 2,
            Rows = 2,
            FrameCount = 4,
            TargetFrameCount = 8,
            Fps = 10,
            FrameWidth = 96,
            FrameHeight = 96,
            RequiresBackgroundRemoval = true,
            InterpolationEngine = WalkInterpolationEngine.LandmarkMeshWarp,
            AutoFallbackToSource = false
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.Equal(8, result.Config.FrameCount);
        Assert.Equal(8 * 96, result.SheetBitmap.Width);
        Assert.Equal(96, result.SheetBitmap.Height);
        Assert.NotNull(result.GridDiagnostics);
        Assert.Equal("LandmarkMeshWarp", result.GridDiagnostics.InterpolatorName);
        Assert.Equal(4, result.GridDiagnostics.SourceFrameCount);
        Assert.Equal(8, result.GridDiagnostics.SynthesizedFrameCount);
        Assert.Equal(4, result.GridDiagnostics.PerPairDiagnostics.Count);
        Assert.False(result.GridDiagnostics.UsedFallbackToSource);

        // Verify outer background corners of the strip are cleanly transparent (no white/dark fringe).
        Assert.Equal(0, result.SheetBitmap.GetPixel(0, 0).Alpha);
        Assert.Equal(0, result.SheetBitmap.GetPixel(result.SheetBitmap.Width - 1, 0).Alpha);
    }

    [Fact]
    public void FlowMeshWarp_expands_grid_sheet_and_reports_per_pair_diagnostics()
    {
        using SKBitmap gridSheet = CreateSynthetic2x2GridSheet(256, 256, unevenScale: false);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 2,
            Rows = 2,
            FrameCount = 4,
            TargetFrameCount = 8,
            Fps = 10,
            FrameWidth = 80,
            FrameHeight = 80,
            RequiresBackgroundRemoval = true,
            InterpolationEngine = WalkInterpolationEngine.FlowMeshWarp,
            AutoFallbackToSource = false
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.Equal(8, result.Config.FrameCount);
        Assert.NotNull(result.GridDiagnostics);
        Assert.Equal("FlowMeshWarp", result.GridDiagnostics.InterpolatorName);
        Assert.Equal(4, result.GridDiagnostics.PerPairDiagnostics.Count);
        foreach (PairSynthesisDiagnostic pair in result.GridDiagnostics.PerPairDiagnostics)
        {
            Assert.InRange(pair.GhostingScore, 0.0, 1.0);
            Assert.InRange(pair.EdgeSharpnessDrop, 0.0, 1.0);
            Assert.InRange(pair.OcclusionRatio, 0.0, 1.0);
        }
    }

    [Fact]
    public void Pluggable_IFrameInterpolator_seam_can_be_swapped_without_modifying_baker()
    {
        using SKBitmap gridSheet = CreateSynthetic2x2GridSheet(256, 256, unevenScale: false);
        var baker = new WalkCycleBakerService(new ImageCleanupService());
        var customInterpolator = new StubPluginInterpolator();

        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 2,
            Rows = 2,
            FrameCount = 4,
            TargetFrameCount = 6,
            FrameWidth = 64,
            FrameHeight = 64,
            RequiresBackgroundRemoval = true,
            CustomInterpolator = customInterpolator
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.True(customInterpolator.WasInvoked);
        Assert.NotNull(result.GridDiagnostics);
        Assert.Equal("StubOnnxRifePlugin", result.GridDiagnostics.InterpolatorName);
        Assert.Equal(6, result.Config.FrameCount);
    }

    [Fact]
    public void Whole_sheet_autoFallbackToSource_triggers_on_threshold_failure_and_renders_overlay()
    {
        using SKBitmap gridSheet = CreateSynthetic2x2GridSheet(256, 256, unevenScale: true);
        var baker = new WalkCycleBakerService(new ImageCleanupService());

        var request = new WalkSheetImportRequest
        {
            GridSheetImage = gridSheet,
            Columns = 2,
            Rows = 2,
            FrameCount = 4,
            TargetFrameCount = 8,
            FrameWidth = 80,
            FrameHeight = 80,
            RequiresBackgroundRemoval = true,
            InterpolationEngine = WalkInterpolationEngine.LandmarkMeshWarp,
            AutoFallbackToSource = true,
            QualityThresholds = new SynthesisQualityThresholds
            {
                MaxGhostingScore = 0.01,
                MaxEdgeSharpnessDrop = 0.01,
                MaxOcclusionRatio = 0.01
            }
        };

        using WalkBakeResult result = baker.BakeFromGridSheet(request);

        Assert.NotNull(result.GridDiagnostics);
        Assert.True(result.GridDiagnostics.UsedFallbackToSource);
        Assert.False(string.IsNullOrWhiteSpace(result.GridDiagnostics.FallbackReason));
        // Whole-sheet fallback preserves uniform timing by returning all 4 source frames.
        Assert.Equal(4, result.Config.FrameCount);
        Assert.Equal(4 * 80, result.SheetBitmap.Width);

        var overlayRenderer = new DiagnosticOverlayRenderer();
        using SKBitmap overlay = overlayRenderer.RenderGridSheetOverlay(
            gridSheet,
            2,
            2,
            result.GridDiagnostics);
        Assert.Equal(gridSheet.Width, overlay.Width);
        Assert.Equal(gridSheet.Height, overlay.Height);
    }

    [Fact]
    public void Cli_and_mcp_walk_bake_grid_mode_execute_end_to_end()
    {
        string tempDir = CreateTempDir();
        try
        {
            string gridPath = Path.Combine(tempDir, "grid-2x2.png");
            using (SKBitmap sheet = CreateSynthetic2x2GridSheet(256, 256, unevenScale: true))
            {
                SavePng(sheet, gridPath);
            }

            var cleanup = new ImageCleanupService();
            var exporter = new AtomicPackExporter(cleanup);
            var projectService = new StudioProjectService();
            using (var workspace = new StudioWorkspaceService(cleanup, exporter))
            {
                workspace.LoadWalkSourceImage(gridPath);
                projectService.SaveProject(tempDir, workspace, "grid-cat", "Grid Cat");
            }

            // 1. CLI parse verification for grid mode flags.
            CliParseResult cliParsed = CliCommandParser.Parse(new[]
            {
                "walk_bake",
                "--project", tempDir,
                "--mode", "grid",
                "--grid-cols", "2",
                "--grid-rows", "2",
                "--source-frames", "4",
                "--target-frames", "8",
                "--interpolator", "LandmarkMeshWarp",
                "--no-auto-fallback",
                "--include-image"
            });

            Assert.Null(cliParsed.Error);
            Assert.NotNull(cliParsed.Request);
            Assert.Equal("walk_bake", cliParsed.Request.Command);

            // 2. Execute through StudioHostDispatcher.
            var dispatcher = new StudioHostDispatcher();
            HostCommandResponse cliResponse = dispatcher.Execute(cliParsed.Request);
            Assert.True(cliResponse.Success, cliResponse.Error);
            Assert.True(cliResponse.Payload.HasValue);

            JsonElement root = cliResponse.Payload.GetValueOrDefault();
            string? overlayPath = root.GetProperty("diagnosticOverlayPath").GetString();
            Assert.False(string.IsNullOrWhiteSpace(overlayPath));
            Assert.True(File.Exists(overlayPath));
            Assert.Equal("grid", root.GetProperty("mode").GetString());
            Assert.Equal(8, root.GetProperty("walkSheetConfig").GetProperty("frameCount").GetInt32());
            Assert.Equal(0.0, root.GetProperty("walkSheetConfig").GetProperty("walkTiltDegrees").GetDouble(), precision: 4);
            Assert.Equal(4, root.GetProperty("perPairDiagnostics").GetArrayLength());

            // 3. Execute walk_bake grid mode via MCP with explicit landmarks and verify Studio Project persistence.
            var mcp = new McpStdioServer(dispatcher);
            var customLandmarks = new[]
            {
                new { anchor = new { x = 0.48, y = 0.51 }, head = new { x = 0.66, y = 0.28 } },
                new { anchor = new { x = 0.50, y = 0.52 }, head = new { x = 0.68, y = 0.30 } },
                new { anchor = new { x = 0.52, y = 0.51 }, head = new { x = 0.67, y = 0.29 } },
                new { anchor = new { x = 0.49, y = 0.52 }, head = new { x = 0.69, y = 0.31 } }
            };
            string mcpCall = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 12,
                method = "tools/call",
                @params = new
                {
                    name = "walk_bake",
                    arguments = new
                    {
                        projectPath = tempDir,
                        mode = "grid",
                        gridColumns = 2,
                        gridRows = 2,
                        sourceFrames = 4,
                        targetFrames = 8,
                        interpolator = "FlowMeshWarp",
                        autoFallbackToSource = false,
                        landmarks = customLandmarks,
                        includeImage = true
                    }
                }
            });

            string? mcpResponseJson = mcp.ProcessMessage(mcpCall);
            Assert.NotNull(mcpResponseJson);
            using JsonDocument mcpDoc = JsonDocument.Parse(mcpResponseJson);
            JsonElement content = mcpDoc.RootElement.GetProperty("result").GetProperty("content");
            Assert.Equal(2, content.GetArrayLength());
            Assert.Equal("image", content[1].GetProperty("type").GetString());

            var reopenCleanup = new ImageCleanupService();
            using var reopenedWorkspace = new StudioWorkspaceService(reopenCleanup, new AtomicPackExporter(reopenCleanup));
            StudioProjectOpenResult reopened = new StudioProjectService().OpenProject(tempDir, reopenedWorkspace);
            Assert.Equal(4, reopened.Manifest.WalkSettings.GridSheetLandmarks.Count);
            Assert.Equal(0.48, reopened.Manifest.WalkSettings.GridSheetLandmarks[0].Anchor.X, precision: 3);
            Assert.Equal(0.69, reopened.Manifest.WalkSettings.GridSheetLandmarks[3].Head.X, precision: 3);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static SKBitmap CreateSynthetic2x2GridSheet(int width, int height, bool unevenScale)
    {
        var sheet = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(sheet);
        canvas.Clear(SolidWhite);

        int cellW = width / 2;
        int cellH = height / 2;
        double[] scales = unevenScale ? new[] { 0.80, 1.0, 1.20, 0.90 } : new[] { 1.0, 1.0, 1.0, 1.0 };

        for (int i = 0; i < 4; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float offsetY = (i % 2 == 0) ? -4f : 4f;
            SKPoint offset = unevenScale ? new SKPoint((i - 1.5f) * 4f, offsetY) : SKPoint.Empty;
            using SKBitmap cell = CreateSyntheticCharacterCell(
                cellW,
                cellH,
                scales[i],
                offset: offset,
                legSwingPx: (i - 1.5f) * 7f,
                addBorderBleed: i == 2);
            canvas.DrawBitmap(cell, col * cellW, row * cellH);
        }

        return sheet;
    }

    private static SKBitmap CreateSyntheticCharacterCell(
        int width,
        int height,
        double scale,
        SKPoint offset,
        float legSwingPx,
        bool addBorderBleed,
        bool transparentBackground = false)
    {
        var cell = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(cell);
        canvas.Clear(transparentBackground ? SKColors.Transparent : SolidWhite);

        float cx = (width * 0.5f) + offset.X;
        float cy = (height * 0.5f) + offset.Y;
        float s = (float)scale;

        using var fillPaint = new SKPaint { Color = FurFill, Style = SKPaintStyle.Fill, IsAntialias = true };
        using var outlinePaint = new SKPaint
        {
            Color = InkOutline,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(2f, 2.5f * s),
            IsAntialias = true
        };

        // Torso
        var torso = new SKRect(cx - (18f * s), cy - (12f * s), cx + (18f * s), cy + (10f * s));
        canvas.DrawRoundRect(torso, 8f * s, 8f * s, fillPaint);
        canvas.DrawRoundRect(torso, 8f * s, 8f * s, outlinePaint);

        // Head
        canvas.DrawCircle(cx + (16f * s), cy - (16f * s), 11f * s, fillPaint);
        canvas.DrawCircle(cx + (16f * s), cy - (16f * s), 11f * s, outlinePaint);

        // Legs (swinging across frames)
        canvas.DrawLine(cx - (10f * s), cy + (8f * s), cx - (10f * s) + (legSwingPx * s), cy + (28f * s), outlinePaint);
        canvas.DrawLine(cx + (10f * s), cy + (8f * s), cx + (10f * s) - (legSwingPx * s), cy + (28f * s), outlinePaint);

        if (addBorderBleed)
        {
            using var bleedPaint = new SKPaint { Color = BleedRed, Style = SKPaintStyle.Fill };
            canvas.DrawRect(0f, 12f, 2f, 14f, bleedPaint);
        }

        return cell;
    }

    private static int CountOpaquePixels(SKBitmap bitmap, byte alphaCutoff)
    {
        int count = 0;
        foreach (SKColor c in bitmap.Pixels)
        {
            if (c.Alpha > alphaCutoff)
            {
                count++;
            }
        }

        return count;
    }

    private static bool ContainsColorNear(SKBitmap bitmap, SKColor target, byte alphaCutoff)
    {
        foreach (SKColor c in bitmap.Pixels)
        {
            if ((c.Alpha > alphaCutoff)
                && (Math.Abs(c.Red - target.Red) < 25)
                && (Math.Abs(c.Green - target.Green) < 25)
                && (Math.Abs(c.Blue - target.Blue) < 25))
            {
                return true;
            }
        }

        return false;
    }

    private static void SavePng(SKBitmap bitmap, string path)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream fs = File.Create(path);
        data.SaveTo(fs);
    }

    private static string CreateTempDir()
    {
        string path = Path.Combine(Path.GetTempPath(), $"xiaohei-grid-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class StubPluginInterpolator : IFrameInterpolator
    {
        public bool WasInvoked { get; private set; }
        public string Name => "StubOnnxRifePlugin";

        public FrameInterpolationResult Interpolate(FrameInterpolationRequest request)
        {
            WasInvoked = true;
            var frames = new List<SKBitmap>(request.TargetFrameCount);
            for (int i = 0; i < request.TargetFrameCount; i++)
            {
                frames.Add(request.Keyframes[i % request.Keyframes.Count].Copy());
            }

            return new FrameInterpolationResult(Name, frames, Array.Empty<PairSynthesisDiagnostic>());
        }
    }
}
