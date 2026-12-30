using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) 2D coordinate within a source image or frame cell.
/// </summary>
public readonly record struct WalkNormalizedPoint(double X, double Y)
{
    public WalkNormalizedPoint Clamp()
    {
        return new WalkNormalizedPoint(
            Math.Clamp(X, 0.0, 1.0),
            Math.Clamp(Y, 0.0, 1.0));
    }
}
