namespace XiaoheiDesktopPet.Platform;

// Bounds and monitor are in physical pixels, so they compare across screens of different scales.
public readonly record struct WindowShape(
    Rect Bounds,
    Rect Monitor,
    string ClassName,
    bool IsMaximized = false,
    bool HasFrame = false,
    bool IsOwnProcess = false,
    bool IsSeeThrough = false);
