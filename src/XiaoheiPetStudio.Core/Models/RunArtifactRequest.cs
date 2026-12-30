using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Parameters controlling a headless Run Artifact preview render.
/// </summary>
public sealed class RunArtifactRequest
{
    public const int DefaultFrameCount = 8;
    public const int DefaultFps = 10;
    public const int DefaultFrameWidth = 240;
    public const int DefaultFrameHeight = 240;

    public PreviewAnimationState State { get; init; } = PreviewAnimationState.Idle;
    public int FrameCount { get; init; } = DefaultFrameCount;
    public int Fps { get; init; } = DefaultFps;
    public int FrameWidth { get; init; } = DefaultFrameWidth;
    public int FrameHeight { get; init; } = DefaultFrameHeight;
    public string? Label { get; init; }
    public bool IsPinned { get; init; }
    public string Kind { get; init; } = RunArtifactManifest.DefaultKind;
}
