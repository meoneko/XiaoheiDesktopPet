namespace XiaoheiDesktopPet.Contracts;

/// <summary>
/// Normalized (0..1) eye-socket coordinates for a single frame of a baked walk sprite sheet.
/// </summary>
public sealed class WalkFrameEyeSocket
{
    public double LeftX { get; init; }
    public double LeftY { get; init; }
    public double RightX { get; init; }
    public double RightY { get; init; }
    public double Rx { get; init; }
    public double Ry { get; init; }
}
