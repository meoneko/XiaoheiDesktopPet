using System;
using System.Collections.Generic;

namespace XiaoheiDesktopPet.Contracts;

/// <summary>
/// Metadata describing a baked horizontal walk-cycle sprite sheet and optional live eye tracking.
/// </summary>
public sealed class WalkSheetConfig
{
    public string File { get; init; } = "walk_sheet.png";
    public int FrameCount { get; init; }
    public int Fps { get; init; } = 12;
    public int FrameWidth { get; init; }
    public int FrameHeight { get; init; }
    public bool EyeTrackingInWalk { get; init; }
    public double? StrideWidthRatio { get; init; }
    public double? WalkTiltDegrees { get; init; }
    public IReadOnlyList<WalkFrameEyeSocket> FrameEyes { get; init; } = Array.Empty<WalkFrameEyeSocket>();
}
