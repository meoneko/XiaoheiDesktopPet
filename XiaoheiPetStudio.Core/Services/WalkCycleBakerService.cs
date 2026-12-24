using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiDesktopPet.Contracts;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Headless SkiaSharp walk cycle baker supporting Mesh/Bone vertex-warped gait generation
/// and multi-frame grid Sheet Import with baseline alignment and optional live eye tracking.
/// </summary>
public sealed class WalkCycleBakerService
{
    private readonly ImageCleanupService _cleanupService;
    private readonly WalkMeshDeformer _meshDeformer;
    private readonly WalkFrameAligner _frameAligner;

    public WalkCycleBakerService(ImageCleanupService cleanupService)
    {
        _cleanupService = cleanupService ?? throw new ArgumentNullException(nameof(cleanupService));
        _meshDeformer = new WalkMeshDeformer();
        _frameAligner = new WalkFrameAligner();
    }

    /// <summary>
    /// Bakes an 8-12 frame horizontal walk_sheet.png from a single side-view character image
    /// and 6 bone pins using SkiaSharp mesh deformation.
    /// </summary>
    public WalkBakeResult BakeFromMesh(WalkMeshBakeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateMeshRequest(request);

        ImageCleanupOptions sourceCleanup = CreateNoCropCleanupOptions(
            request.CleanupOptions,
            request.RequiresBackgroundRemoval);

        using SKBitmap cleanedSource = _cleanupService.Process(request.SourceImage, sourceCleanup);
        GaitProfile gaitProfile = (request.GaitProfile ?? GaitProfile.CreateDefault()).Normalized();

        var deformedFrames = new List<SKBitmap>(request.FrameCount);
        var canvasOffsets = new SKPoint[request.FrameCount];
        var anchorPoints = new SKPoint[request.FrameCount];
        try
        {
            for (int frameIndex = 0; frameIndex < request.FrameCount; frameIndex++)
            {
                double phase = (double)frameIndex / request.FrameCount;
                SKBitmap deformed = _meshDeformer.RenderDeformedFrame(
                    cleanedSource,
                    request.BoneRig,
                    gaitProfile,
                    phase,
                    out SKPoint originOffset);
                deformedFrames.Add(deformed);
                canvasOffsets[frameIndex] = originOffset;
                anchorPoints[frameIndex] = _meshDeformer.TransformSourcePointToDeformedCanvas(
                    gaitProfile.AnchorPoint,
                    cleanedSource.Width,
                    cleanedSource.Height,
                    request.BoneRig,
                    gaitProfile,
                    phase,
                    originOffset);
            }

            IReadOnlyList<WalkAlignedFrame> alignedFrames = _frameAligner.AlignFramesToAnchor(
                deformedFrames,
                anchorPoints,
                request.FrameWidth,
                request.FrameHeight,
                request.CleanupOptions.AlphaCutoff,
                out float uniformScale);

            try
            {
                IReadOnlyList<WalkFrameEyeSocket> frameEyes = Array.Empty<WalkFrameEyeSocket>();
                if (request.EyeTrackingInWalk)
                {
                    frameEyes = ApplyEyeSocketClearingForMesh(
                        alignedFrames,
                        cleanedSource.Width,
                        cleanedSource.Height,
                        request,
                        gaitProfile,
                        canvasOffsets);
                }

                SKBitmap strip = _frameAligner.PackHorizontalStrip(
                    alignedFrames,
                    request.FrameWidth,
                    request.FrameHeight);

                double strideWidthRatio = ComputeStrideWidthRatio(
                    request.BoneRig,
                    gaitProfile,
                    cleanedSource.Width,
                    uniformScale,
                    request.FrameWidth);

                var config = new WalkSheetConfig
                {
                    File = ResolveOutputFileName(request.OutputFileName),
                    FrameCount = request.FrameCount,
                    Fps = request.Fps,
                    FrameWidth = request.FrameWidth,
                    FrameHeight = request.FrameHeight,
                    EyeTrackingInWalk = request.EyeTrackingInWalk,
                    StrideWidthRatio = strideWidthRatio,
                    WalkTiltDegrees = 0.0,
                    FrameEyes = frameEyes
                };

                return new WalkBakeResult(strip, config);
            }
            finally
            {
                DisposeAlignedFrames(alignedFrames);
            }
        }
        finally
        {
            DisposeBitmaps(deformedFrames);
        }
    }

    /// <summary>
    /// Extracts frames from a multi-frame grid image (e.g., 2x2 or 4x2), strips solid backgrounds,
    /// aligns foot baselines and horizontal centers, and packs a uniform horizontal walk_sheet.png.
    /// </summary>
    public WalkBakeResult BakeFromGridSheet(WalkSheetImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        int frameCount = ValidateSheetImportRequest(request);

        ImageCleanupOptions cellCleanup = CreateNoCropCleanupOptions(
            request.CleanupOptions,
            request.RequiresBackgroundRemoval);

        var cleanedCells = new List<SKBitmap>(frameCount);
        try
        {
            ExtractAndCleanGridCells(
                request.GridSheetImage,
                request.Columns,
                request.Rows,
                frameCount,
                cellCleanup,
                cleanedCells);

            IReadOnlyList<WalkAlignedFrame> alignedFrames = _frameAligner.AlignFrames(
                cleanedCells,
                request.FrameWidth,
                request.FrameHeight,
                request.CleanupOptions.AlphaCutoff);

            try
            {
                IReadOnlyList<WalkFrameEyeSocket> frameEyes = Array.Empty<WalkFrameEyeSocket>();
                if (request.EyeTrackingInWalk)
                {
                    frameEyes = ApplyEyeSocketClearingForSheetImport(
                        alignedFrames,
                        request.EyeSockets,
                        request.FrameWidth,
                        request.FrameHeight);
                }

                SKBitmap strip = _frameAligner.PackHorizontalStrip(
                    alignedFrames,
                    request.FrameWidth,
                    request.FrameHeight);

                var config = new WalkSheetConfig
                {
                    File = ResolveOutputFileName(request.OutputFileName),
                    FrameCount = frameCount,
                    Fps = request.Fps,
                    FrameWidth = request.FrameWidth,
                    FrameHeight = request.FrameHeight,
                    EyeTrackingInWalk = request.EyeTrackingInWalk,
                    FrameEyes = frameEyes
                };

                return new WalkBakeResult(strip, config);
            }
            finally
            {
                DisposeAlignedFrames(alignedFrames);
            }
        }
        finally
        {
            DisposeBitmaps(cleanedCells);
        }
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
                SKBitmap cleanedCell = _cleanupService.Process(rawCell, cellCleanup);
                outputCells.Add(cleanedCell);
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

    private static IReadOnlyList<WalkFrameEyeSocket> ApplyEyeSocketClearingForSheetImport(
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

            ClearEyeEllipsesInPlace(aligned.CellBitmap, cellLeftX, cellLeftY, cellRightX, cellRightY, cellRx, cellRy);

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

    private static int ValidateSheetImportRequest(WalkSheetImportRequest request)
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

    private IReadOnlyList<WalkFrameEyeSocket> ApplyEyeSocketClearingForMesh(
        IReadOnlyList<WalkAlignedFrame> alignedFrames,
        int sourceWidth,
        int sourceHeight,
        WalkMeshBakeRequest request,
        GaitProfile gaitProfile,
        SKPoint[] canvasOffsets)
    {
        WalkEyeSocketSpec spec = request.EyeSockets.Clamp();
        var leftSource = new WalkNormalizedPoint(spec.LeftX, spec.LeftY);
        var rightSource = new WalkNormalizedPoint(spec.RightX, spec.RightY);

        var frameEyes = new List<WalkFrameEyeSocket>(alignedFrames.Count);
        for (int i = 0; i < alignedFrames.Count; i++)
        {
            double phase = (double)i / alignedFrames.Count;
            WalkAlignedFrame aligned = alignedFrames[i];

            SKPoint deformedLeft = _meshDeformer.TransformSourcePointToDeformedCanvas(
                leftSource,
                sourceWidth,
                sourceHeight,
                request.BoneRig,
                gaitProfile,
                phase,
                canvasOffsets[i]);

            SKPoint deformedRight = _meshDeformer.TransformSourcePointToDeformedCanvas(
                rightSource,
                sourceWidth,
                sourceHeight,
                request.BoneRig,
                gaitProfile,
                phase,
                canvasOffsets[i]);

            WalkFrameEyeSocket socket = ProjectAndClearEyes(
                aligned,
                deformedLeft,
                deformedRight,
                spec.Rx * sourceWidth,
                spec.Ry * sourceHeight,
                request.FrameWidth,
                request.FrameHeight);

            frameEyes.Add(socket);
        }

        return frameEyes;
    }

    private double ComputeStrideWidthRatio(
        WalkBoneRig boneRig,
        GaitProfile gaitProfile,
        int sourceWidth,
        float uniformScale,
        int frameWidth)
    {
        // One full cycle covers (actualStanceTravel / dutyFactor) so planted paws remain
        // stationary on the taskbar ground throughout stance duration (dutyFactor * T).
        double actualStanceTravelNormX = _meshDeformer.ComputeMeanRelativeStanceTravelNormX(boneRig, gaitProfile);
        double cycleTravelNormX = actualStanceTravelNormX / gaitProfile.DutyFactor;
        double cycleTravelPx = cycleTravelNormX * sourceWidth * uniformScale;
        double ratio = cycleTravelPx / Math.Max(1, frameWidth);
        return Math.Round(Math.Max(0.0, ratio), 4);
    }

    private static WalkFrameEyeSocket ProjectAndClearEyes(
        WalkAlignedFrame aligned,
        SKPoint sourceLeftPx,
        SKPoint sourceRightPx,
        double sourceRxPx,
        double sourceRyPx,
        int frameWidth,
        int frameHeight)
    {
        float scaleX = aligned.ContentDestBounds.Width / Math.Max(1f, aligned.ContentSourceBounds.Width);
        float scaleY = aligned.ContentDestBounds.Height / Math.Max(1f, aligned.ContentSourceBounds.Height);

        float cellLeftX = aligned.ContentDestBounds.Left
            + ((sourceLeftPx.X - aligned.ContentSourceBounds.Left) * scaleX);
        float cellLeftY = aligned.ContentDestBounds.Top
            + ((sourceLeftPx.Y - aligned.ContentSourceBounds.Top) * scaleY);

        float cellRightX = aligned.ContentDestBounds.Left
            + ((sourceRightPx.X - aligned.ContentSourceBounds.Left) * scaleX);
        float cellRightY = aligned.ContentDestBounds.Top
            + ((sourceRightPx.Y - aligned.ContentSourceBounds.Top) * scaleY);

        float cellRx = Math.Max(1f, (float)(sourceRxPx * scaleX));
        float cellRy = Math.Max(1f, (float)(sourceRyPx * scaleY));

        ClearEyeEllipsesInPlace(aligned.CellBitmap, cellLeftX, cellLeftY, cellRightX, cellRightY, cellRx, cellRy);

        return new WalkFrameEyeSocket
        {
            LeftX = Math.Clamp(Math.Round(cellLeftX / frameWidth, 4), 0.0, 1.0),
            LeftY = Math.Clamp(Math.Round(cellLeftY / frameHeight, 4), 0.0, 1.0),
            RightX = Math.Clamp(Math.Round(cellRightX / frameWidth, 4), 0.0, 1.0),
            RightY = Math.Clamp(Math.Round(cellRightY / frameHeight, 4), 0.0, 1.0),
            Rx = Math.Clamp(Math.Round(cellRx / frameWidth, 4), 0.005, 0.25),
            Ry = Math.Clamp(Math.Round(cellRy / frameHeight, 4), 0.005, 0.25)
        };
    }

    private static void ClearEyeEllipsesInPlace(
        SKBitmap cellBitmap,
        float leftX,
        float leftY,
        float rightX,
        float rightY,
        float rx,
        float ry)
    {
        using var canvas = new SKCanvas(cellBitmap);
        using var clearPaint = new SKPaint
        {
            Color = SKColors.Transparent,
            BlendMode = SKBlendMode.Clear,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        canvas.DrawOval(leftX, leftY, rx, ry, clearPaint);
        canvas.DrawOval(rightX, rightY, rx, ry, clearPaint);
        canvas.Flush();
    }

    private static ImageCleanupOptions CreateNoCropCleanupOptions(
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

    private static void ValidateMeshRequest(WalkMeshBakeRequest request)
    {
        if (request.SourceImage is null)
        {
            throw new ArgumentException("SourceImage is required.", nameof(request));
        }

        if ((request.FrameCount < WalkMeshBakeRequest.MinFrameCount)
            || (request.FrameCount > WalkMeshBakeRequest.MaxFrameCount))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                $"FrameCount must be between {WalkMeshBakeRequest.MinFrameCount} and {WalkMeshBakeRequest.MaxFrameCount}.");
        }

        if ((request.FrameWidth <= 0) || (request.FrameHeight <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Frame dimensions must be positive.");
        }

        if (request.Fps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Fps must be positive.");
        }
    }

    private static string ResolveOutputFileName(string? fileName)
    {
        return string.IsNullOrWhiteSpace(fileName)
            ? WalkMeshBakeRequest.DefaultOutputFileName
            : fileName.Trim();
    }

    private static void DisposeBitmaps(List<SKBitmap> bitmaps)
    {
        foreach (SKBitmap bitmap in bitmaps)
        {
            bitmap.Dispose();
        }
    }

    private static void DisposeAlignedFrames(IReadOnlyList<WalkAlignedFrame> frames)
    {
        foreach (WalkAlignedFrame frame in frames)
        {
            frame.Dispose();
        }
    }
}
