using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Orchestrates Grid Sheet walk cycle baking: cell extraction, 3-step pre-normalization,
/// pluggable <see cref="IFrameInterpolator"/> in-between synthesis, fixed Anchor Point alignment,
/// optional eye-socket clearing, and horizontal strip packing.
/// </summary>
public sealed class GridSheetWalkBaker
{
    private readonly ImageCleanupService _cleanupService;
    private readonly WalkFrameAligner _frameAligner;
    private readonly GridSheetPreNormalizer _preNormalizer;
    private readonly LandmarkMeshWarpInterpolator _landmarkInterpolator;
    private readonly FlowMeshWarpInterpolator _flowInterpolator;

    public GridSheetWalkBaker(
        ImageCleanupService cleanupService,
        WalkFrameAligner frameAligner)
    {
        _cleanupService = cleanupService ?? throw new ArgumentNullException(nameof(cleanupService));
        _frameAligner = frameAligner ?? throw new ArgumentNullException(nameof(frameAligner));
        _preNormalizer = new GridSheetPreNormalizer();
        _landmarkInterpolator = new LandmarkMeshWarpInterpolator();
        _flowInterpolator = new FlowMeshWarpInterpolator();
    }

    public WalkBakeResult Bake(WalkSheetImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        int sourceFrameCount = ValidateRequest(request);
        int targetFrameCount = request.TargetFrameCount ?? sourceFrameCount;
        if (targetFrameCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "TargetFrameCount must be positive.");
        }

        ImageCleanupOptions cellCleanup = CreateCellCleanupOptions(
            request.CleanupOptions,
            request.RequiresBackgroundRemoval);

        var cleanedCells = new List<SKBitmap>(sourceFrameCount);
        try
        {
            ExtractAndCleanGridCells(
                request.GridSheetImage,
                request.Columns,
                request.Rows,
                sourceFrameCount,
                cellCleanup,
                cleanedCells);

            using NormalizedGridCellSet normalizedSet = _preNormalizer.NormalizeCells(
                cleanedCells,
                request.AnchorPoint,
                request.CleanupOptions.AlphaCutoff,
                request.Landmarks);

            IFrameInterpolator interpolator = ResolveInterpolator(request);
            FrameInterpolationResult? interpResult = null;
            IReadOnlyList<SKBitmap> finalSourceFrames = normalizedSet.Cells;
            GridBakeDiagnostics diagnostics;

            if ((targetFrameCount > sourceFrameCount) || (request.CustomInterpolator is not null))
            {
                var interpRequest = new FrameInterpolationRequest
                {
                    Keyframes = normalizedSet.Cells,
                    TargetFrameCount = targetFrameCount,
                    Loop = request.Loop,
                    Landmarks = normalizedSet.NormalizedLandmarks,
                    AlphaCutoff = request.CleanupOptions.AlphaCutoff,
                    AutoFallbackToSource = request.AutoFallbackToSource,
                    Thresholds = request.QualityThresholds
                };

                interpResult = interpolator.Interpolate(interpRequest);
                finalSourceFrames = interpResult.Frames;
                diagnostics = new GridBakeDiagnostics
                {
                    InterpolatorName = interpResult.InterpolatorName,
                    SourceFrameCount = sourceFrameCount,
                    SynthesizedFrameCount = interpResult.Frames.Count,
                    UsedFallbackToSource = interpResult.UsedFallbackToSource,
                    FallbackReason = interpResult.FallbackReason,
                    PerPairDiagnostics = interpResult.PerPairDiagnostics
                };
            }
            else
            {
                diagnostics = new GridBakeDiagnostics
                {
                    InterpolatorName = interpolator.Name,
                    SourceFrameCount = sourceFrameCount,
                    SynthesizedFrameCount = sourceFrameCount,
                    UsedFallbackToSource = false,
                    PerPairDiagnostics = Array.Empty<PairSynthesisDiagnostic>()
                };
            }

            try
            {
                var anchorPoints = new SKPoint[finalSourceFrames.Count];
                Array.Fill(anchorPoints, normalizedSet.AnchorInWorkingCanvas);

                IReadOnlyList<WalkAlignedFrame> alignedFrames = _frameAligner.AlignFramesToAnchor(
                    finalSourceFrames,
                    anchorPoints,
                    request.FrameWidth,
                    request.FrameHeight,
                    request.CleanupOptions.AlphaCutoff,
                    out _);

                try
                {
                    IReadOnlyList<WalkFrameEyeSocket> frameEyes = Array.Empty<WalkFrameEyeSocket>();
                    if (request.EyeTrackingInWalk)
                    {
                        frameEyes = ApplyEyeSocketClearing(
                            alignedFrames,
                            request.EyeSockets,
                            request.FrameWidth,
                            request.FrameHeight);
                    }

                    SKBitmap strip = _frameAligner.PackHorizontalStrip(
                        alignedFrames,
                        request.FrameWidth,
                        request.FrameHeight);

                    string fileName = string.IsNullOrWhiteSpace(request.OutputFileName)
                        ? WalkMeshBakeRequest.DefaultOutputFileName
                        : request.OutputFileName.Trim();

                    var config = new WalkSheetConfig
                    {
                        File = fileName,
                        FrameCount = finalSourceFrames.Count,
                        Fps = request.Fps,
                        FrameWidth = request.FrameWidth,
                        FrameHeight = request.FrameHeight,
                        WalkTiltDegrees = 0.0,
                        EyeTrackingInWalk = request.EyeTrackingInWalk,
                        FrameEyes = frameEyes
                    };

                    return new WalkBakeResult(strip, config, diagnostics);
                }
                finally
                {
                    foreach (WalkAlignedFrame frame in alignedFrames)
                    {
                        frame.Dispose();
                    }
                }
            }
            finally
            {
                interpResult?.Dispose();
            }
        }
        finally
        {
            foreach (SKBitmap cell in cleanedCells)
            {
                cell.Dispose();
            }
        }
    }

    private IFrameInterpolator ResolveInterpolator(WalkSheetImportRequest request)
    {
        if (request.CustomInterpolator is not null)
        {
            return request.CustomInterpolator;
        }

        return request.InterpolationEngine == WalkInterpolationEngine.FlowMeshWarp
            ? _flowInterpolator
            : _landmarkInterpolator;
    }

    private void ExtractAndCleanGridCells(
        SKBitmap gridSheet,
        int columns,
        int rows,
        int frameCount,
        ImageCleanupOptions cellCleanup,
        List<SKBitmap> outputCells)
    {
        int sheetWidth = gridSheet.Width;
        int sheetHeight = gridSheet.Height;
        int extracted = 0;

        for (int row = 0; (row < rows) && (extracted < frameCount); row++)
        {
            int top = (int)Math.Round(row * (double)sheetHeight / rows);
            int bottom = (int)Math.Round((row + 1) * (double)sheetHeight / rows);
            int cellHeight = Math.Max(1, bottom - top);

            for (int col = 0; (col < columns) && (extracted < frameCount); col++)
            {
                int left = (int)Math.Round(col * (double)sheetWidth / columns);
                int right = (int)Math.Round((col + 1) * (double)sheetWidth / columns);
                int cellWidth = Math.Max(1, right - left);

                using SKBitmap rawCell = CopySubBitmap(gridSheet, left, top, cellWidth, cellHeight);
                outputCells.Add(_cleanupService.Process(rawCell, cellCleanup));
                extracted++;
            }
        }
    }

    private static SKBitmap CopySubBitmap(SKBitmap source, int left, int top, int width, int height)
    {
        var cell = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var canvas = new SKCanvas(cell);
        canvas.Clear(SKColors.Transparent);

        var srcRect = new SKRect(left, top, left + width, top + height);
        var dstRect = new SKRect(0, 0, width, height);
        canvas.DrawBitmap(source, srcRect, dstRect);
        return cell;
    }

    private static IReadOnlyList<WalkFrameEyeSocket> ApplyEyeSocketClearing(
        IReadOnlyList<WalkAlignedFrame> alignedFrames,
        WalkEyeSocketSpec rawSpec,
        int frameWidth,
        int frameHeight)
    {
        WalkEyeSocketSpec spec = rawSpec.Clamp();
        var frameEyes = new List<WalkFrameEyeSocket>(alignedFrames.Count);

        for (int i = 0; i < alignedFrames.Count; i++)
        {
            WalkAlignedFrame aligned = alignedFrames[i];
            SKRect dest = aligned.ContentDestBounds;

            float cellLeftX = dest.Left + (float)(spec.LeftX * dest.Width);
            float cellLeftY = dest.Top + (float)(spec.LeftY * dest.Height);
            float cellRightX = dest.Left + (float)(spec.RightX * dest.Width);
            float cellRightY = dest.Top + (float)(spec.RightY * dest.Height);
            float cellRx = Math.Max(1f, (float)(spec.Rx * dest.Width));
            float cellRy = Math.Max(1f, (float)(spec.Ry * dest.Height));

            using (var canvas = new SKCanvas(aligned.CellBitmap))
            using (var clearPaint = new SKPaint
            {
                Color = SKColors.Transparent,
                BlendMode = SKBlendMode.Clear,
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            })
            {
                canvas.DrawOval(cellLeftX, cellLeftY, cellRx, cellRy, clearPaint);
                canvas.DrawOval(cellRightX, cellRightY, cellRx, cellRy, clearPaint);
                canvas.Flush();
            }

            frameEyes.Add(new WalkFrameEyeSocket
            {
                LeftX = Math.Clamp(Math.Round(cellLeftX / frameWidth, 4), 0.0, 1.0),
                LeftY = Math.Clamp(Math.Round(cellLeftY / frameHeight, 4), 0.0, 1.0),
                RightX = Math.Clamp(Math.Round(cellRightX / frameWidth, 4), 0.0, 1.0),
                RightY = Math.Clamp(Math.Round(cellRightY / frameHeight, 4), 0.0, 1.0),
                Rx = Math.Clamp(Math.Round(cellRx / frameWidth, 4), 0.005, 0.25),
                Ry = Math.Clamp(Math.Round(cellRy / frameHeight, 4), 0.005, 0.25)
            });
        }

        return frameEyes;
    }

    private static ImageCleanupOptions CreateCellCleanupOptions(
        ImageCleanupOptions baseOptions,
        bool requiresBackgroundRemoval)
    {
        return new ImageCleanupOptions
        {
            BackgroundColorTolerance = baseOptions.BackgroundColorTolerance,
            AntiHaloPasses = baseOptions.AntiHaloPasses,
            AntiHaloColorTolerance = baseOptions.AntiHaloColorTolerance,
            AlphaCutoff = baseOptions.AlphaCutoff,
            SkipBackgroundRemoval = !requiresBackgroundRemoval,
            CropToContentBounds = false,
            CropPaddingPixels = 0,
            TargetMaxWidth = null,
            TargetMaxHeight = null
        };
    }

    private static int ValidateRequest(WalkSheetImportRequest request)
    {
        if (request.GridSheetImage is null)
        {
            throw new ArgumentException("GridSheetImage is required.", nameof(request));
        }

        if ((request.Columns <= 0) || (request.Rows <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Columns and Rows must be positive.");
        }

        int totalCells = request.Columns * request.Rows;
        int frameCount = request.FrameCount ?? totalCells;
        if ((frameCount <= 0) || (frameCount > totalCells))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                $"FrameCount must be between 1 and {totalCells}.");
        }

        if ((request.FrameWidth <= 0) || (request.FrameHeight <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Frame dimensions must be positive.");
        }

        if (request.Fps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Fps must be positive.");
        }

        return frameCount;
    }
}
