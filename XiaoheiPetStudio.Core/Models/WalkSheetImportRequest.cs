using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Input parameters for Sheet Import walk cycle baking from a multi-frame grid image (e.g., 2x2 or 4x2),
/// including 3-step pre-normalization and pluggable in-between synthesis options.
/// </summary>
public sealed class WalkSheetImportRequest
{
    public const int DefaultColumns = 4;
    public const int DefaultRows = 2;

    public required SKBitmap GridSheetImage { get; init; }
    public int Columns { get; init; } = DefaultColumns;
    public int Rows { get; init; } = DefaultRows;

    /// <summary>
    /// Optional explicit source frame count to extract in row-major order. Defaults to Columns * Rows.
    /// </summary>
    public int? FrameCount { get; init; }

    /// <summary>
    /// Optional target frame count after in-between synthesis (e.g., expanding 4 source frames to 8).
    /// Defaults to the extracted source frame count (no expansion).
    /// </summary>
    public int? TargetFrameCount { get; init; }

    public int Fps { get; init; } = WalkMeshBakeRequest.DefaultFps;
    public int FrameWidth { get; init; } = WalkMeshBakeRequest.DefaultFrameWidth;
    public int FrameHeight { get; init; } = WalkMeshBakeRequest.DefaultFrameHeight;
    public bool RequiresBackgroundRemoval { get; init; } = true;
    public bool EyeTrackingInWalk { get; init; }
    public WalkEyeSocketSpec EyeSockets { get; init; } = new();
    public ImageCleanupOptions CleanupOptions { get; init; } = new();
    public string OutputFileName { get; init; } = WalkMeshBakeRequest.DefaultOutputFileName;

    public WalkNormalizedPoint AnchorPoint { get; init; } = new(0.50, 0.52);
    public WalkInterpolationEngine InterpolationEngine { get; init; } = WalkInterpolationEngine.LandmarkMeshWarp;
    public IFrameInterpolator? CustomInterpolator { get; init; }
    public IReadOnlyList<GridFrameLandmarks>? Landmarks { get; init; }
    public bool Loop { get; init; } = true;
    public bool AutoFallbackToSource { get; init; } = true;
    public SynthesisQualityThresholds QualityThresholds { get; init; } = new();
}
