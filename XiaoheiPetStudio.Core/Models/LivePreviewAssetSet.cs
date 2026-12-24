using SkiaSharp;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Non-owning bundle of preview bitmaps and walk-sheet metadata passed into <see cref="Services.LivePreviewRenderer"/>.
/// </summary>
public sealed class LivePreviewAssetSet
{
    public SKBitmap? IdleFallback { get; init; }
    public SplitPartSet? SplitParts { get; init; }
    public SKBitmap? SleepPose { get; init; }
    public SKBitmap? FlyPose { get; init; }
    public SKBitmap? WalkSheetBitmap { get; init; }
    public WalkSheetConfig? WalkSheetConfig { get; init; }
    public SKBitmap? MiniBase { get; init; }
    public SKBitmap? MiniHappy { get; init; }
    public SKBitmap? MiniSleep { get; init; }
    public SKBitmap? MiniFly { get; init; }
    public PreviewAnimationState MiniSubPose { get; init; } = PreviewAnimationState.Idle;
    public bool DrawEyesOnIdleFallback { get; init; } = true;
}
