using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) visual split guide positions used to slice a cleaned character image
/// into articulated layers (head, head core, left/right ears, body, and tail).
/// </summary>
public sealed class PartSplitBounds
{
    public const double MinNormalizedCoord = 0.05;
    public const double MaxNormalizedCoord = 0.95;
    public const double MinBandGap = 0.04;

    public double EarBottomY { get; init; } = 0.28;
    public double HeadBottomY { get; init; } = 0.56;
    public double LeftEarRightX { get; init; } = 0.42;
    public double RightEarLeftX { get; init; } = 0.58;
    public double TailSplitX { get; init; } = 0.72;

    /// <summary>
    /// Returns a clamped copy that guarantees non-overlapping anatomical bands.
    /// </summary>
    public PartSplitBounds Normalized()
    {
        double headY = Math.Clamp(HeadBottomY, MinNormalizedCoord + MinBandGap, MaxNormalizedCoord);
        double earY = Math.Clamp(EarBottomY, MinNormalizedCoord, headY - MinBandGap);
        double leftEarX = Math.Clamp(LeftEarRightX, MinNormalizedCoord, MaxNormalizedCoord - MinBandGap);
        double rightEarX = Math.Clamp(RightEarLeftX, leftEarX + MinBandGap, MaxNormalizedCoord);
        double tailX = Math.Clamp(TailSplitX, MinNormalizedCoord, MaxNormalizedCoord);

        return new PartSplitBounds
        {
            EarBottomY = earY,
            HeadBottomY = headY,
            LeftEarRightX = leftEarX,
            RightEarLeftX = rightEarX,
            TailSplitX = tailX
        };
    }
}
