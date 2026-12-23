using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Input parameters for Sheet Import walk cycle baking from a multi-frame grid image (e.g., 2x2 or 4x2).
/// </summary>
public sealed class WalkSheetImportRequest
{
    public const int DefaultColumns = 4;
    public const int DefaultRows = 2;

    public required SKBitmap GridSheetImage { get; init; }
    public int Columns { get; init; } = DefaultColumns;
    public int Rows { get; init; } = DefaultRows;

    /// <summary>
    /// Optional explicit frame count to extract in row-major order. Defaults to Columns * Rows.
    /// </summary>
    public int? FrameCount { get; init; }

    public int Fps { get; init; } = WalkMeshBakeRequest.DefaultFps;
    public int FrameWidth { get; init; } = WalkMeshBakeRequest.DefaultFrameWidth;
    public int FrameHeight { get; init; } = WalkMeshBakeRequest.DefaultFrameHeight;
    public bool RequiresBackgroundRemoval { get; init; } = true;
    public bool EyeTrackingInWalk { get; init; }
    public WalkEyeSocketSpec EyeSockets { get; init; } = new();
    public ImageCleanupOptions CleanupOptions { get; init; } = new();
    public string OutputFileName { get; init; } = WalkMeshBakeRequest.DefaultOutputFileName;
}
