using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Immutable per-frame pose snapshot produced by <see cref="Services.LivePreviewEngine"/>.
/// </summary>
public sealed class LivePreviewFramePose
{
    public PreviewAnimationState State { get; init; } = PreviewAnimationState.Idle;
    public PreviewBackdropTheme Backdrop { get; init; } = PreviewBackdropTheme.Dark;
    public double ElapsedSeconds { get; init; }
    public float BodyBobY { get; init; }
    public float HeadTiltDegrees { get; init; }
    public float LeftEarTwitchDegrees { get; init; }
    public float RightEarTwitchDegrees { get; init; }
    public float TailWagDegrees { get; init; }
    public float EyeOffsetX { get; init; }
    public float EyeOffsetY { get; init; }
    public float BlinkProgress { get; init; }
    public float BlushIntensity { get; init; }
    public int WalkFrameIndex { get; init; }
    public WalkFrameEyeSocket? ActiveWalkEyeSocket { get; init; }
    public float SimulatedCursorNormalizedX { get; init; } = 0.5f;
    public float SimulatedCursorNormalizedY { get; init; } = 0.5f;
}
