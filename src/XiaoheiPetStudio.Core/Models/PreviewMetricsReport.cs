namespace XiaoheiPetStudio.Models;

/// <summary>
/// Compact structured metrics report written alongside each Run Artifact.
/// </summary>
public sealed class PreviewMetricsReport
{
    public string RunId { get; init; } = string.Empty;
    public PreviewAnimationState State { get; init; }
    public int FrameCount { get; init; }
    public int Fps { get; init; }
    public double DurationSeconds { get; init; }
    public int FrameWidth { get; init; }
    public int FrameHeight { get; init; }
    public bool HasSplitParts { get; init; }
    public bool HasWalkSheet { get; init; }
    public bool HasSleepPose { get; init; }
    public bool HasFlyPose { get; init; }
    public bool HasMiniBase { get; init; }
    public int NonEmptyFrameCount { get; init; }
    public double MeanFrameDelta { get; init; }
    public string ContactSheetPath { get; init; } = string.Empty;
    public string? DiagnosticOverlayPath { get; init; }
    public string AnimatedPreviewPath { get; init; } = string.Empty;
    public string MetricsPath { get; init; } = string.Empty;
}
