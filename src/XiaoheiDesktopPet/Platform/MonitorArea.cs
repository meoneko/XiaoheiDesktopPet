using System.Windows;

namespace XiaoheiDesktopPet.Platform;

public sealed record MonitorArea(Rect Bounds, Rect WorkingArea, bool IsPrimary);
