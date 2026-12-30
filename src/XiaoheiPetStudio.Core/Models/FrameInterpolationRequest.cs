using System.Collections.Generic;
using SkiaSharp;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Input parameters passed to an <see cref="Services.IFrameInterpolator"/> implementation.
/// All keyframes must already be pre-normalized to identical pixel dimensions and aligned to a fixed Anchor Point.
/// </summary>
public sealed class FrameInterpolationRequest
{
    public const int DefaultEdgeDilationRadiusPx = 3;
    public const double DefaultOcclusionThresholdPx = 2.5;

    public required IReadOnlyList<SKBitmap> Keyframes { get; init; }
    public required int TargetFrameCount { get; init; }
    public bool Loop { get; init; } = true;
    public IReadOnlyList<GridFrameLandmarks>? Landmarks { get; init; }
    public byte AlphaCutoff { get; init; } = ImageCleanupOptions.DefaultAlphaCutoff;
    public int EdgeDilationRadiusPx { get; init; } = DefaultEdgeDilationRadiusPx;
    public double OcclusionThresholdPx { get; init; } = DefaultOcclusionThresholdPx;
    public bool AutoFallbackToSource { get; init; } = true;
    public SynthesisQualityThresholds Thresholds { get; init; } = new();
}
