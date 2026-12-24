using System;

namespace XiaoheiPetStudio.Models;

/// <summary>
/// Normalized (0..1) axis-aligned rectangle within a frame cell, used to report
/// diagnostic problem zones on the Diagnostic Overlay.
/// </summary>
public readonly record struct WalkNormalizedRect(double Left, double Top, double Right, double Bottom)
{
    public double Width => Math.Max(0.0, Right - Left);
    public double Height => Math.Max(0.0, Bottom - Top);

    public WalkNormalizedRect Clamp()
    {
        double l = Math.Clamp(Left, 0.0, 1.0);
        double t = Math.Clamp(Top, 0.0, 1.0);
        double r = Math.Clamp(Math.Max(l, Right), 0.0, 1.0);
        double b = Math.Clamp(Math.Max(t, Bottom), 0.0, 1.0);
        return new WalkNormalizedRect(l, t, r, b);
    }
}
