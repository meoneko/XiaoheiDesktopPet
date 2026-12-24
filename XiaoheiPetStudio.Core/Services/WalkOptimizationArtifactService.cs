using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Generates comparative Run Artifacts for <c>walk_optimize</c> runs: a comparative top-K
/// Contact Sheet PNG, a winning walk Diagnostic Overlay PNG, an animated GIF preview,
/// and a compact <c>metrics.json</c> report.
/// </summary>
public sealed class WalkOptimizationArtifactService
{
    public const string WalkOptimizeKind = "walk_optimize";

    private const int CellPadding = 8;
    private const int HeaderHeight = 30;
    private const int LabelBarHeight = 22;
    private const int MaxPreviewColumns = 8;
    private const int MinCellSize = 64;
    private const int MaxCellSize = 200;
    private const float LabelFontSize = 13f;
    private const float HeaderBaselineY = 20f;
    private const float RowLabelBaselineY = 15f;

    private static readonly SKColor SheetBackgroundColor = new(0x1E, 0x20, 0x29);
    private static readonly SKColor DarkBackdropColor = new(0x18, 0x1A, 0x22);
    private static readonly SKColor LightBackdropColor = new(0xF3, 0xF5, 0xF9);
    private static readonly SKColor CellBorderColor = new(0x46, 0x4B, 0x5E);
    private static readonly SKColor HeaderTextColor = new(0xEB, 0xEE, 0xF5);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly WalkCycleBakerService _walkBaker;
    private readonly DiagnosticOverlayRenderer _diagnosticRenderer;
    private readonly AnimatedGifEncoder _gifEncoder;
    private readonly StudioProjectService _projectService;
    private readonly Func<DateTimeOffset> _utcNowProvider;

    public WalkOptimizationArtifactService(
        WalkCycleBakerService walkBaker,
        DiagnosticOverlayRenderer? diagnosticRenderer = null,
        AnimatedGifEncoder? gifEncoder = null,
        StudioProjectService? projectService = null,
        Func<DateTimeOffset>? utcNowProvider = null)
    {
        _walkBaker = walkBaker ?? throw new ArgumentNullException(nameof(walkBaker));
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _diagnosticRenderer = diagnosticRenderer ?? new DiagnosticOverlayRenderer();
        _gifEncoder = gifEncoder ?? new AnimatedGifEncoder();
        _projectService = projectService ?? new StudioProjectService(_utcNowProvider);
    }

    public WalkOptimizationArtifactReport Generate(
        WalkOptimizationRequest request,
        WalkOptimizationResult result,
        string projectDirectory,
        string? label = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            throw new ArgumentException("Project directory cannot be empty.", nameof(projectDirectory));
        }

        DateTimeOffset nowUtc = _utcNowProvider();
        string runId = $"{nowUtc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}-walk-optimize";
        string runDir = Path.Combine(
            Path.GetFullPath(projectDirectory),
            StudioProjectService.RunsFolderName,
            runId);
        Directory.CreateDirectory(runDir);

        string contactSheetPath = Path.Combine(runDir, PreviewArtifactService.ContactSheetFileName);
        string diagnosticPath = Path.Combine(runDir, PreviewArtifactService.DiagnosticOverlayFileName);
        string gifPath = Path.Combine(runDir, PreviewArtifactService.AnimatedPreviewFileName);
        string metricsPath = Path.Combine(runDir, PreviewArtifactService.MetricsFileName);

        RenderComparativeContactSheet(request, result, contactSheetPath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        using (SKBitmap overlay = _diagnosticRenderer.RenderWalkOverlay(
            request.SourceImage,
            request.BoneRig,
            result.Winner.GaitProfile))
        {
            AtomicFileWriter.WriteBitmapAsPng(overlay, diagnosticPath);
        }

        cancellationToken.ThrowIfCancellationRequested();
        List<SKBitmap> winnerDarkFrames = ExtractStripFrames(
            result.WinningBake.SheetBitmap,
            result.WinningBake.Config.FrameCount,
            result.WinningBake.Config.FrameWidth,
            result.WinningBake.Config.FrameHeight,
            DarkBackdropColor);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            _gifEncoder.EncodeToFile(gifPath, winnerDarkFrames, result.WinningBake.Config.Fps, loopForever: true);
        }
        finally
        {
            DisposeList(winnerDarkFrames);
        }

        double improvement = result.Baseline.TotalScore - result.Winner.TotalScore;
        var report = new WalkOptimizationArtifactReport
        {
            RunId = runId,
            GeneratedUtc = nowUtc,
            Seed = result.Seed,
            PresetName = result.PresetName,
            Tier1Evaluations = result.Tier1Evaluations,
            Tier2Evaluations = result.Tier2Evaluations,
            ScoreImprovement = Math.Round(improvement, 6),
            Baseline = result.Baseline,
            Winner = result.Winner,
            TopKCandidates = result.TopKCandidates,
            ContactSheetPath = contactSheetPath,
            DiagnosticOverlayPath = diagnosticPath,
            AnimatedPreviewPath = gifPath,
            MetricsPath = metricsPath
        };

        AtomicFileWriter.WriteJson(metricsPath, report, JsonOptions);

        var manifest = new RunArtifactManifest
        {
            RunId = runId,
            CreatedUtc = nowUtc,
            Kind = WalkOptimizeKind,
            Label = label ?? $"walk_optimize ({result.PresetName}, seed {result.Seed})",
            IsPinned = false,
            IsExported = false,
            ContactSheetRelativePath = PreviewArtifactService.ContactSheetFileName,
            DiagnosticOverlayRelativePath = PreviewArtifactService.DiagnosticOverlayFileName,
            AnimatedPreviewRelativePath = PreviewArtifactService.AnimatedPreviewFileName,
            MetricsRelativePath = PreviewArtifactService.MetricsFileName
        };

        _projectService.RecordRun(projectDirectory, manifest);
        return report;
    }

    private void RenderComparativeContactSheet(
        WalkOptimizationRequest request,
        WalkOptimizationResult result,
        string outputPath,
        CancellationToken cancellationToken)
    {
        var rows = new List<(string Title, List<SKBitmap> Frames)>();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            int frameCount = Math.Min(MaxPreviewColumns, Math.Max(1, result.WinningBake.Config.FrameCount));
            int cellW = Math.Clamp(result.WinningBake.Config.FrameWidth, MinCellSize, MaxCellSize);
            int cellH = Math.Clamp(result.WinningBake.Config.FrameHeight, MinCellSize, MaxCellSize);

            rows.Add((
                FormatCandidateRowLabel("Winner (Light)", result.Winner),
                ExtractStripFrames(
                    result.WinningBake.SheetBitmap,
                    frameCount,
                    result.WinningBake.Config.FrameWidth,
                    result.WinningBake.Config.FrameHeight,
                    LightBackdropColor)));

            rows.Add((
                FormatCandidateRowLabel("Winner (Dark)", result.Winner),
                ExtractStripFrames(
                    result.WinningBake.SheetBitmap,
                    frameCount,
                    result.WinningBake.Config.FrameWidth,
                    result.WinningBake.Config.FrameHeight,
                    DarkBackdropColor)));

            rows.Add((
                FormatCandidateRowLabel("Baseline", result.Baseline),
                BakeCandidateFrames(
                    request,
                    result.Baseline.GaitProfile,
                    frameCount,
                    DarkBackdropColor,
                    cancellationToken)));

            for (int i = 1; i < result.TopKCandidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WalkOptimizationCandidate cand = result.TopKCandidates[i];
                rows.Add((
                    FormatCandidateRowLabel($"Rank #{cand.Rank}", cand),
                    BakeCandidateFrames(
                        request,
                        cand.GaitProfile,
                        frameCount,
                        DarkBackdropColor,
                        cancellationToken)));
            }

            int totalWidth = (frameCount * (cellW + CellPadding)) + CellPadding;
            int rowHeight = LabelBarHeight + cellH;
            int totalHeight = HeaderHeight + (rows.Count * (rowHeight + CellPadding)) + CellPadding;

            using var surface = SKSurface.Create(
                new SKImageInfo(totalWidth, totalHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
            SKCanvas canvas = surface.Canvas;
            canvas.Clear(SheetBackgroundColor);

            using var textPaint = new SKPaint
            {
                Color = HeaderTextColor,
                TextSize = LabelFontSize,
                IsAntialias = true
            };
            using var borderPaint = new SKPaint
            {
                Color = CellBorderColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1f
            };
            using var bitmapPaint = new SKPaint
            {
                FilterQuality = SKFilterQuality.High,
                IsAntialias = true
            };

            string header = $"walk_optimize | Style: {result.PresetName} | Seed: {result.Seed} | "
                + $"T1: {result.Tier1Evaluations} | T2: {result.Tier2Evaluations} | "
                + $"Baseline: {result.Baseline.TotalScore:F3} -> Winner: {result.Winner.TotalScore:F3}";
            canvas.DrawText(header, CellPadding, HeaderBaselineY, textPaint);

            for (int r = 0; r < rows.Count; r++)
            {
                int rowTop = HeaderHeight + CellPadding + (r * (rowHeight + CellPadding));
                canvas.DrawText(rows[r].Title, CellPadding, rowTop + RowLabelBaselineY, textPaint);
                int imgTop = rowTop + LabelBarHeight;

                for (int c = 0; c < rows[r].Frames.Count; c++)
                {
                    int x = CellPadding + (c * (cellW + CellPadding));
                    var dest = SKRect.Create(x, imgTop, cellW, cellH);
                    canvas.DrawBitmap(rows[r].Frames[c], dest, bitmapPaint);
                    canvas.DrawRect(dest, borderPaint);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            using SKImage image = surface.Snapshot();
            AtomicFileWriter.WriteImageAsPng(image, outputPath);
        }
        finally
        {
            foreach (var row in rows)
            {
                DisposeList(row.Frames);
            }
        }
    }

    private List<SKBitmap> BakeCandidateFrames(
        WalkOptimizationRequest request,
        GaitProfile profile,
        int maxFrames,
        SKColor backdrop,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using WalkBakeResult baked = _walkBaker.BakeFromMesh(new WalkMeshBakeRequest
        {
            SourceImage = request.SourceImage,
            BoneRig = request.BoneRig,
            GaitProfile = profile,
            FrameCount = request.FrameCount,
            Fps = request.Fps,
            FrameWidth = request.FrameWidth,
            FrameHeight = request.FrameHeight,
            RequiresBackgroundRemoval = request.RequiresBackgroundRemoval,
            EyeTrackingInWalk = request.EyeTrackingInWalk,
            EyeSockets = request.EyeSockets,
            CleanupOptions = request.CleanupOptions
        }, cancellationToken);

        return ExtractStripFrames(
            baked.SheetBitmap,
            maxFrames,
            baked.Config.FrameWidth,
            baked.Config.FrameHeight,
            backdrop);
    }

    private static List<SKBitmap> ExtractStripFrames(
        SKBitmap strip,
        int frameCount,
        int frameWidth,
        int frameHeight,
        SKColor backdrop)
    {
        int count = Math.Max(1, Math.Min(frameCount, strip.Width / Math.Max(1, frameWidth)));
        var frames = new List<SKBitmap>(count);
        for (int i = 0; i < count; i++)
        {
            var bmp = new SKBitmap(frameWidth, frameHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(backdrop);
            var src = new SKRectI(i * frameWidth, 0, (i + 1) * frameWidth, frameHeight);
            var dst = new SKRect(0, 0, frameWidth, frameHeight);
            canvas.DrawBitmap(strip, src, dst);
            frames.Add(bmp);
        }

        return frames;
    }

    private static string FormatCandidateRowLabel(string prefix, WalkOptimizationCandidate candidate)
    {
        double jitter = candidate.Tier2Metrics?.BodyAnchorJitter ?? 0.0;
        double seam = candidate.Tier2Metrics?.LoopSeam ?? 0.0;
        return $"{prefix} | Score: {candidate.TotalScore:F3} | Slide: {candidate.Tier1Metrics.FootSlide:F3} "
            + $"| Jitter: {jitter:F2} | Seam: {seam:F2}";
    }

    private static void DisposeList(List<SKBitmap> bitmaps)
    {
        foreach (SKBitmap bmp in bitmaps)
        {
            bmp.Dispose();
        }
    }
}
