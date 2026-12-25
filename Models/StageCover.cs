namespace XiaoheiDesktopPet.Models;

public sealed record StageCover(IReadOnlyList<Rect> Monitors, IReadOnlyList<WindowShape> WindowsAbove);
