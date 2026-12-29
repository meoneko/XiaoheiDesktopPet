using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace XiaoheiDesktopPet.DeskStage;

public static class DeskPlacement
{
    public const int MinZoom = 50;
    public const int MaxZoom = 200;
    public const int FullZoom = 100;
    private const int DotsPerInchAtFullSize = 96;
    // The keyboard fills the bottom of the window; this far up from the bottom edge is always part of it.
    private const int GrabHeightDivisor = 5;
    // The 65% keyboard layout at 100% zoom.
    private static readonly Size LayoutSize = new(420, 440);

    public static Size SizeAt(int dpi, int zoom = FullZoom)
    {
        int percent = Math.Clamp(zoom, MinZoom, MaxZoom);
        return new(Scale(LayoutSize.Width * percent / 100.0, dpi), Scale(LayoutSize.Height * percent / 100.0, dpi));
    }

    // The bottom centre stays where it was left at every zoom, unless that would push a window that was
    // fully on screen over an edge.
    public static Rectangle Restore(DeskPlace? place, IReadOnlyList<DeskMonitor> monitors, int zoom)
    {
        DeskMonitor primary = monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors[0];
        DeskPlace wanted = place ?? new DeskPlace(primary.Name, LayoutSize.Width / 2, 0, true);
        DeskMonitor? remembered = monitors.FirstOrDefault(monitor => monitor.Name == wanted.Monitor);
        DeskMonitor target = remembered ?? primary;

        Size size = SizeAt(target.Dpi, zoom);
        int centre = target.WorkArea.Right - Scale(wanted.Right, target.Dpi);
        int bottom = target.WorkArea.Bottom - Scale(wanted.Bottom, target.Dpi);
        var window = new Rectangle(new Point(centre - (size.Width / 2), bottom - size.Height), size);

        bool isLeftAsItIs = (remembered != null) && !wanted.IsInside && IsReachable(window, monitors);
        return isLeftAsItIs ? window : PushInside(window, target.WorkArea);
    }

    public static DeskPlace PlaceOf(Rectangle window, IReadOnlyList<DeskMonitor> monitors)
    {
        DeskMonitor monitor = monitors
            .OrderByDescending(candidate => Area(Rectangle.Intersect(candidate.Bounds, window)))
            .ThenByDescending(candidate => candidate.IsPrimary)
            .First();
        return new DeskPlace(
            monitor.Name,
            Unscale(monitor.WorkArea.Right - (window.Left + (window.Width / 2)), monitor.Dpi),
            Unscale(monitor.WorkArea.Bottom - window.Bottom, monitor.Dpi),
            monitor.WorkArea.Contains(window));
    }

    private static long Area(Rectangle area) => (long)area.Width * area.Height;

    private static Point GrabPoint(Rectangle window)
        => new(window.Left + (window.Width / 2), window.Bottom - (window.Height / GrabHeightDivisor));

    private static bool IsReachable(Rectangle window, IReadOnlyList<DeskMonitor> monitors)
        => monitors.Any(monitor => monitor.Bounds.Contains(GrabPoint(window)));

    // A window bigger than the area keeps its bottom, where the keyboard is.
    private static Rectangle PushInside(Rectangle window, Rectangle area)
    {
        int left = Math.Max(area.Left, Math.Min(window.Left, area.Right - window.Width));
        int top = Math.Min(area.Bottom - window.Height, Math.Max(window.Top, area.Top));
        return new Rectangle(new Point(left, top), window.Size);
    }

    private static int Scale(double length, int dpi) => (int)Math.Round(length * dpi / DotsPerInchAtFullSize);

    // Not rounded, so that a place read back on the same monitor is the same pixel.
    private static double Unscale(int pixels, int dpi) => pixels * (double)DotsPerInchAtFullSize / dpi;
}
