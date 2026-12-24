using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) eye-socket placement on the source walk sprite used when
/// eyeTrackingInWalk is enabled to clear painted eyes and emit per-frame coordinates.
/// </summary>
public sealed class WalkEyeSocketSpec
{
    public double LeftX { get; init; } = 0.66;
    public double LeftY { get; init; } = 0.34;
    public double RightX { get; init; } = 0.80;
    public double RightY { get; init; } = 0.34;
    public double Rx { get; init; } = 0.055;
    public double Ry { get; init; } = 0.062;

    public WalkEyeSocketSpec WithLeftEye(WalkNormalizedPoint point)
    {
        WalkNormalizedPoint clamped = point.Clamp();
        return new WalkEyeSocketSpec
        {
            LeftX = clamped.X,
            LeftY = clamped.Y,
            RightX = RightX,
            RightY = RightY,
            Rx = Rx,
            Ry = Ry
        };
    }

    public WalkEyeSocketSpec WithRightEye(WalkNormalizedPoint point)
    {
        WalkNormalizedPoint clamped = point.Clamp();
        return new WalkEyeSocketSpec
        {
            LeftX = LeftX,
            LeftY = LeftY,
            RightX = clamped.X,
            RightY = clamped.Y,
            Rx = Rx,
            Ry = Ry
        };
    }

    public WalkEyeSocketSpec Clamp()
    {
        return new WalkEyeSocketSpec
        {
            LeftX = Math.Clamp(LeftX, 0.0, 1.0),
            LeftY = Math.Clamp(LeftY, 0.0, 1.0),
            RightX = Math.Clamp(RightX, 0.0, 1.0),
            RightY = Math.Clamp(RightY, 0.0, 1.0),
            Rx = Math.Clamp(Rx, 0.005, 0.25),
            Ry = Math.Clamp(Ry, 0.005, 0.25)
        };
    }
}
