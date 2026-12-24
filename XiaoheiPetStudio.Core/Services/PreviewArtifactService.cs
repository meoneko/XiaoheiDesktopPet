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
/// Renders headless Run Artifacts (Dark + Light Contact Sheet PNG, pure-C# animated GIF preview,
/// and compact metrics JSON) for any <see cref="PreviewAnimationState"/>.
/// </summary>
public sealed class PreviewArtifactService
{
    public const string ContactSheetFileName = "contact-sheet.png";
    public const string DiagnosticOverlayFileName = "diagnostic-overlay.png";
    public const string AnimatedPreviewFileName = "preview.gif";
    public const string MetricsFileName = "metrics.json";

    private const int CellPadding = 8;
    private const int HeaderHeight = 28;
    private const int LabelBarHeight = 22;
    private const int PngQuality = 100;

    private static readonly SKColor SheetBackgroundColor = new(0x1E, 0x20, 0x29);
    private static readonly SKColor CellBorderColor = new(0x46, 0x4B, 0x5E);
    private static readonly SKColor HeaderTextColor = new(0xEB, 0xEE, 0xF5);
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly LivePreviewAssetBuilder _assetBuilder;
    private readonly LivePreviewRenderer _renderer;
    private readonly DiagnosticOverlayRenderer _diagnosticRenderer;
    private readonly AnimatedGifEncoder _gifEncoder;
    private readonly StudioProjectService _projectService;
    private readonly Func<DateTimeOffset> _utcNowProvider;

    public PreviewArtifactService(
        LivePreviewAssetBuilder? assetBuilder = null,
        LivePreviewRenderer? renderer = null,
        AnimatedGifEncoder? gifEncoder = null,
        StudioProjectService? projectService = null,
        Func<DateTimeOffset>? utcNowProvider = null,
        DiagnosticOverlayRenderer? diagnosticRenderer = null)
    {
        _utcNowProvider = utcNowProvider ?? (() => DateTimeOffset.UtcNow);
        _assetBuilder = assetBuilder ?? new LivePreviewAssetBuilder();
        _renderer = renderer ?? new LivePreviewRenderer();
        _diagnosticRenderer = diagnosticRenderer ?? new DiagnosticOverlayRenderer();
        _gifEncoder = gifEncoder ?? new AnimatedGifEncoder();
        _projectService = projectService ?? new StudioProjectService(_utcNowProvider);
    }

    public RunArtifactResult GenerateRunArtifact(
        StudioWorkspaceService workspace,
        RunArtifactRequest request,
        string? projectDirectory = null,
        string? standaloneRunDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        int frameCount = Math.Clamp(request.FrameCount, 1, 64);
        int fps = Math.Clamp(request.Fps, 1, 60);
        int frameWidth = Math.Clamp(request.FrameWidth, 64, 1024);
        int frameHeight = Math.Clamp(request.FrameHeight, 64, 1024);

        DateTimeOffset nowUtc = _utcNowProvider();
        string runId = BuildRunId(nowUtc, request.State);
        string runDir = ResolveRunDirectory(projectDirectory, standaloneRunDirectory, runId);
        Directory.CreateDirectory(runDir);

        string contactSheetPath = Path.Combine(runDir, ContactSheetFileName);
        string diagnosticOverlayPath = Path.Combine(runDir, DiagnosticOverlayFileName);
        string gifPath = Path.Combine(runDir, AnimatedPreviewFileName);
        string metricsPath = Path.Combine(runDir, MetricsFileName);

        using LivePreviewAssetBundle bundle = _assetBuilder.Build(workspace);
        var darkFrames = new List<SKBitmap>(frameCount);
        var lightFrames = new List<SKBitmap>(frameCount);

        try
        {
            SampleFrames(
                workspace,
                bundle.Assets,
                request.State,
                frameCount,
                fps,
                frameWidth,
                frameHeight,
                darkFrames,
                lightFrames,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            RenderContactSheet(contactSheetPath, darkFrames, lightFrames, request.State, fps);
            string? writtenDiagnosticPath = TryWriteDiagnosticOverlay(
                workspace,
                request.State,
                diagnosticOverlayPath);
            _gifEncoder.EncodeToFile(gifPath, darkFrames, fps, loopForever: true);

            PreviewMetricsReport metrics = ComputeMetrics(
                runId,
                request.State,
                fps,
                frameWidth,
                frameHeight,
                bundle.Assets,
                darkFrames,
                contactSheetPath,
                writtenDiagnosticPath,
                gifPath,
                metricsPath);

            WriteMetricsAtomically(metricsPath, metrics);

            var manifest = new RunArtifactManifest
            {
                RunId = runId,
                CreatedUtc = nowUtc,
                Kind = string.IsNullOrWhiteSpace(request.Kind) ? RunArtifactManifest.DefaultKind : request.Kind,
                Label = request.Label,
                IsPinned = request.IsPinned,
                IsExported = false,
                ContactSheetRelativePath = ContactSheetFileName,
                DiagnosticOverlayRelativePath = writtenDiagnosticPath is not null ? DiagnosticOverlayFileName : null,
                AnimatedPreviewRelativePath = AnimatedPreviewFileName,
                MetricsRelativePath = MetricsFileName
            };

            if (!string.IsNullOrWhiteSpace(projectDirectory))
            {
                _projectService.RecordRun(projectDirectory, manifest);
            }
            else
            {
                WriteJsonAtomically(Path.Combine(runDir, RunArtifactManifest.FileName), manifest);
            }

            return new RunArtifactResult
            {
                RunId = runId,
                RunDirectory = runDir,
                ContactSheetPath = contactSheetPath,
                DiagnosticOverlayPath = writtenDiagnosticPath,
                AnimatedPreviewPath = gifPath,
                MetricsPath = metricsPath,
                Manifest = manifest,
                Metrics = metrics
            };
        }
        finally
        {
            DisposeFrames(darkFrames);
            DisposeFrames(lightFrames);
        }
    }

    private void SampleFrames(
        StudioWorkspaceService workspace,
        LivePreviewAssetSet assets,
        PreviewAnimationState state,
        int frameCount,
        int fps,
        int frameWidth,
        int frameHeight,
        List<SKBitmap> darkFrames,
        List<SKBitmap> lightFrames,
        CancellationToken cancellationToken)
    {
        var engine = new LivePreviewEngine();
        engine.SetState(state);
        engine.AutoOrbitCursor = state != PreviewAnimationState.Sleep;

        double deltaSeconds = 1.0 / fps;
        for (int i = 0; i < frameCount; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LivePreviewFramePose pose = engine.Step(i == 0 ? 0.0 : deltaSeconds, assets.WalkSheetConfig);
            darkFrames.Add(RenderSingleFrame(pose, PreviewBackdropTheme.Dark, frameWidth, frameHeight, workspace, assets));
            lightFrames.Add(RenderSingleFrame(pose, PreviewBackdropTheme.Light, frameWidth, frameHeight, workspace, assets));
        }
    }

    private SKBitmap RenderSingleFrame(
        LivePreviewFramePose basePose,
        PreviewBackdropTheme backdrop,
        int width,
        int height,
        StudioWorkspaceService workspace,
        LivePreviewAssetSet assets)
    {
        var themedPose = new LivePreviewFramePose
        {
            State = basePose.State,
            Backdrop = backdrop,
            ElapsedSeconds = basePose.ElapsedSeconds,
            BodyBobY = basePose.BodyBobY,
            HeadTiltDegrees = basePose.HeadTiltDegrees,
            LeftEarTwitchDegrees = basePose.LeftEarTwitchDegrees,
            RightEarTwitchDegrees = basePose.RightEarTwitchDegrees,
            TailWagDegrees = basePose.TailWagDegrees,
            EyeOffsetX = basePose.EyeOffsetX,
            EyeOffsetY = basePose.EyeOffsetY,
            BlinkProgress = basePose.BlinkProgress,
            BlushIntensity = basePose.BlushIntensity,
            WalkFrameIndex = basePose.WalkFrameIndex,
            ActiveWalkEyeSocket = basePose.ActiveWalkEyeSocket,
            SimulatedCursorNormalizedX = basePose.SimulatedCursorNormalizedX,
            SimulatedCursorNormalizedY = basePose.SimulatedCursorNormalizedY
        };

        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        _renderer.Render(canvas, width, height, themedPose, workspace.RigConfig, assets);
        return bitmap;
    }

    private static void RenderContactSheet(
        string outputPath,
        IReadOnlyList<SKBitmap> darkFrames,
        IReadOnlyList<SKBitmap> lightFrames,
        PreviewAnimationState state,
        int fps)
    {
        int cols = darkFrames.Count;
        int cellWidth = darkFrames[0].Width;
        int cellHeight = darkFrames[0].Height;
        int totalWidth = (cols * (cellWidth + CellPadding)) + CellPadding;
        int rowHeight = LabelBarHeight + cellHeight;
        int totalHeight = HeaderHeight + (2 * rowHeight) + (3 * CellPadding);

        using var surface = SKSurface.Create(new SKImageInfo(totalWidth, totalHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(SheetBackgroundColor);

        using var textPaint = new SKPaint
        {
            Color = HeaderTextColor,
            TextSize = 13f,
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

        string headerText = $"State: {state} | Frames: {cols} | FPS: {fps} | Top: Dark, Bottom: Light";
        canvas.DrawText(headerText, CellPadding, 19f, textPaint);

        int darkRowTop = HeaderHeight + CellPadding;
        DrawContactRow(
            canvas,
            darkFrames,
            "Dark",
            darkRowTop,
            cellWidth,
            cellHeight,
            textPaint,
            borderPaint,
            bitmapPaint);
        int lightRowY = HeaderHeight + CellPadding + rowHeight + CellPadding;
        DrawContactRow(canvas, lightFrames, "Light", lightRowY, cellWidth, cellHeight, textPaint, borderPaint, bitmapPaint);

        using SKImage image = surface.Snapshot();
        using SKData data = image.Encode(SKEncodedImageFormat.Png, PngQuality);
        using FileStream stream = File.Create(outputPath);
        data.SaveTo(stream);
    }

    private static void DrawContactRow(
        SKCanvas canvas,
        IReadOnlyList<SKBitmap> frames,
        string themeLabel,
        int rowTop,
        int cellWidth,
        int cellHeight,
        SKPaint textPaint,
        SKPaint borderPaint,
        SKPaint bitmapPaint)
    {
        for (int i = 0; i < frames.Count; i++)
        {
            int x = CellPadding + (i * (cellWidth + CellPadding));
            int imageTop = rowTop + LabelBarHeight;
            canvas.DrawText($"{themeLabel} #{i}", x + 2, rowTop + 15f, textPaint);
            var destRect = SKRect.Create(x, imageTop, cellWidth, cellHeight);
            canvas.DrawBitmap(frames[i], destRect, bitmapPaint);
            canvas.DrawRect(destRect, borderPaint);
        }
    }

    private string? TryWriteDiagnosticOverlay(
        StudioWorkspaceService workspace,
        PreviewAnimationState state,
        string outputPath)
    {
        if ((state == PreviewAnimationState.Walk) && (workspace.WalkSourceBitmap is not null))
        {
            using SKBitmap overlay = _diagnosticRenderer.RenderWalkOverlay(
                workspace.WalkSourceBitmap,
                workspace.WalkSettings.BoneRig,
                workspace.WalkSettings.GaitProfile);
            AtomicFileWriter.WriteBitmapAsPng(overlay, outputPath);
            return outputPath;
        }

        if (workspace.CleanedPreviewBitmap is not null)
        {
            using SKBitmap overlay = _diagnosticRenderer.Render(
                workspace.CleanedPreviewBitmap,
                workspace.SplitBounds,
                workspace.RigConfig);
            AtomicFileWriter.WriteBitmapAsPng(overlay, outputPath);
            return outputPath;
        }

        return null;
    }

    private static PreviewMetricsReport ComputeMetrics(
        string runId,
        PreviewAnimationState state,
        int fps,
        int frameWidth,
        int frameHeight,
        LivePreviewAssetSet assets,
        IReadOnlyList<SKBitmap> darkFrames,
        string contactSheetPath,
        string? diagnosticOverlayPath,
        string gifPath,
        string metricsPath)
    {
        int nonEmptyCount = 0;
        double deltaSum = 0.0;
        int pairCount = 0;

        for (int i = 0; i < darkFrames.Count; i++)
        {
            if (HasVisualContent(darkFrames[i]))
            {
                nonEmptyCount++;
            }

            if (i > 0)
            {
                deltaSum += ComputeMeanChannelDelta(darkFrames[i - 1], darkFrames[i]);
                pairCount++;
            }
        }

        double meanDelta = pairCount > 0 ? Math.Round(deltaSum / pairCount, 3) : 0.0;
        return new PreviewMetricsReport
        {
            RunId = runId,
            State = state,
            FrameCount = darkFrames.Count,
            Fps = fps,
            DurationSeconds = Math.Round((double)darkFrames.Count / fps, 3),
            FrameWidth = frameWidth,
            FrameHeight = frameHeight,
            HasSplitParts = assets.SplitParts is not null,
            HasWalkSheet = assets.WalkSheetBitmap is not null,
            HasSleepPose = assets.SleepPose is not null,
            HasFlyPose = assets.FlyPose is not null,
            HasMiniBase = assets.MiniBase is not null,
            NonEmptyFrameCount = nonEmptyCount,
            MeanFrameDelta = meanDelta,
            ContactSheetPath = contactSheetPath,
            DiagnosticOverlayPath = diagnosticOverlayPath,
            AnimatedPreviewPath = gifPath,
            MetricsPath = metricsPath
        };
    }

    private static bool HasVisualContent(SKBitmap bitmap)
    {
        SKColor[] pixels = bitmap.Pixels;
        if (pixels.Length == 0)
        {
            return false;
        }

        SKColor corner = pixels[0];
        for (int i = 0; i < pixels.Length; i += 7)
        {
            if (pixels[i] != corner)
            {
                return true;
            }
        }

        return false;
    }

    private static double ComputeMeanChannelDelta(SKBitmap previous, SKBitmap current)
    {
        SKColor[] prevPixels = previous.Pixels;
        SKColor[] currPixels = current.Pixels;
        int length = Math.Min(prevPixels.Length, currPixels.Length);
        if (length == 0)
        {
            return 0.0;
        }

        long diffSum = 0;
        int samples = 0;
        for (int i = 0; i < length; i += 4)
        {
            SKColor a = prevPixels[i];
            SKColor b = currPixels[i];
            diffSum += Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue);
            samples++;
        }

        return samples > 0 ? diffSum / (samples * 3.0) : 0.0;
    }

    private static string ResolveRunDirectory(
        string? projectDirectory,
        string? standaloneRunDirectory,
        string runId)
    {
        if (!string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Path.Combine(
                Path.GetFullPath(projectDirectory),
                StudioProjectService.RunsFolderName,
                runId);
        }

        if (!string.IsNullOrWhiteSpace(standaloneRunDirectory))
        {
            return Path.GetFullPath(standaloneRunDirectory);
        }

        return Path.Combine(Path.GetTempPath(), "xiaohei-studio-runs", runId);
    }

    private static string BuildRunId(DateTimeOffset nowUtc, PreviewAnimationState state)
    {
        string timestamp = nowUtc.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture);
        string stateSlug = state.ToString().ToLowerInvariant();
        string suffix = Guid.NewGuid().ToString("N")[..6];
        return $"{timestamp}-{stateSlug}-{suffix}";
    }

    private static void WriteMetricsAtomically(string targetPath, PreviewMetricsReport metrics)
    {
        WriteJsonAtomically(targetPath, metrics);
    }

    private static void WriteJsonAtomically<T>(string targetPath, T value)
    {
        AtomicFileWriter.WriteJson(targetPath, value, JsonOptions);
    }

    private static void DisposeFrames(List<SKBitmap> frames)
    {
        foreach (SKBitmap frame in frames)
        {
            frame.Dispose();
        }

        frames.Clear();
    }
}
