using System.Windows;

namespace XiaoheiDesktopPet.Models;

public sealed record MonitorArea(Rect Bounds, Rect WorkingArea, bool IsPrimary);
