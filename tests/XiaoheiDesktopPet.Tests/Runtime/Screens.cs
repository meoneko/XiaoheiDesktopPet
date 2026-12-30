using System.Windows;
using XiaoheiDesktopPet.Platform;

namespace XiaoheiDesktopPet.Tests;

internal static class Screens
{
    public const string AppClass = "Chrome_WidgetWin_1";

    public static readonly Rect Primary = new(0, 0, 1920, 1080);
    public static readonly Rect Left = new(-2560, -200, 2560, 1440);
    public static readonly Rect Above = new(0, -1080, 1920, 1080);

    public static WindowShape Fullscreen(Rect monitor, string className = AppClass)
        => new(monitor, monitor, className);

    // Windows puts the resize border of a maximized window just outside the screen.
    public static WindowShape Maximized(Rect monitor, double taskbarHeight)
    {
        var bounds = new Rect(monitor.X - 8, monitor.Y - 8, monitor.Width + 16, monitor.Height + 16 - taskbarHeight);
        return new WindowShape(bounds, monitor, AppClass, IsMaximized: true, HasFrame: true);
    }

    public static WindowShape Windowed(Rect monitor)
        => new(new Rect(monitor.X + 100, monitor.Y + 100, 800, 600), monitor, AppClass, HasFrame: true);
}
