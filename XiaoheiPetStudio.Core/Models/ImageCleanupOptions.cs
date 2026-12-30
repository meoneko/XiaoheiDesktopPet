namespace XiaoheiPetStudio.Models;

/// <summary>
/// Configuration parameters for the SkiaSharp background removal, anti-halo de-fringing,
/// tight bounding-box cropping, and high-quality downscaling pipeline.
/// </summary>
public sealed class ImageCleanupOptions
{
    public const int DefaultBackgroundColorTolerance = 20;
    public const int DefaultAntiHaloPasses = 2;
    public const int DefaultAntiHaloColorTolerance = 52;
    public const byte DefaultAlphaCutoff = 12;

    /// <summary>
    /// Maximum Euclidean RGB distance from the detected border background color
    /// for border-seeded flood-fill removal.
    /// </summary>
    public int BackgroundColorTolerance { get; init; } = DefaultBackgroundColorTolerance;

    /// <summary>
    /// Number of symmetric edge de-fringing passes applied after flood-fill removal.
    /// </summary>
    public int AntiHaloPasses { get; init; } = DefaultAntiHaloPasses;

    /// <summary>
    /// Maximum Euclidean RGB distance from the background color treated as a halo fringe
    /// on pixels adjacent to transparency.
    /// </summary>
    public int AntiHaloColorTolerance { get; init; } = DefaultAntiHaloColorTolerance;

    /// <summary>
    /// Pixels with alpha at or below this threshold are treated as transparent when
    /// computing tight bounding boxes.
    /// </summary>
    public byte AlphaCutoff { get; init; } = DefaultAlphaCutoff;

    /// <summary>
    /// When true, skips border-seeded flood-fill and anti-halo passes (e.g., for
    /// externally edited transparent PNG part overrides).
    /// </summary>
    public bool SkipBackgroundRemoval { get; init; }

    /// <summary>
    /// When true, crops the output bitmap tightly to the opaque content bounding box.
    /// </summary>
    public bool CropToContentBounds { get; init; } = true;

    /// <summary>
    /// Optional transparent padding pixels preserved around the tight bounding box.
    /// </summary>
    public int CropPaddingPixels { get; init; }

    /// <summary>
    /// Optional maximum output width in pixels. Aspect ratio is preserved when downscaling.
    /// </summary>
    public int? TargetMaxWidth { get; init; }

    /// <summary>
    /// Optional maximum output height in pixels. Aspect ratio is preserved when downscaling.
    /// </summary>
    public int? TargetMaxHeight { get; init; }

    public ImageCleanupOptions ForPart(CharacterPartKind kind, bool requiresBackgroundRemoval) => new()
    {
        BackgroundColorTolerance = BackgroundColorTolerance,
        AntiHaloPasses = AntiHaloPasses,
        AntiHaloColorTolerance = AntiHaloColorTolerance,
        AlphaCutoff = AlphaCutoff,
        SkipBackgroundRemoval = !requiresBackgroundRemoval,
        CropToContentBounds = CropToContentBounds && !CharacterPartCatalog.IsBodyLayer(kind),
        CropPaddingPixels = CropPaddingPixels,
        TargetMaxWidth = TargetMaxWidth,
        TargetMaxHeight = TargetMaxHeight
    };
}
