namespace XiaoheiDesktopPet.Platform;

public sealed record StageCover(IReadOnlyList<Rect> Monitors, IReadOnlyList<WindowShape> WindowsAbove);
