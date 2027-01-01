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
    // The largest an activity may ask for, at 100% zoom and scale.
    private static readonly Size LargestActivity = new(640, 520);

    public static Size SizeAt(int dpi, int zoom = FullZoom, DeskLayout layout = DeskLayout.Compact65)
    {
        Size full = FullSizeOf(layout);
        int percent = Math.Clamp(zoom, MinZoom, MaxZoom);
        return new(Scale(full.Width * percent / 100.0, dpi), Scale(full.Height * percent / 100.0, dpi));
    }

    // The bottom centre stays where it was left at every zoom, unless part of the window would then be off
    // every work area. Work areas and not monitor bounds, so the keyboard never goes under the taskbar.
    public static Rectangle Restore(
        DeskPlace? place, IReadOnlyList<DeskMonitor> monitors, int zoom, DeskLayout layout = DeskLayout.Compact65)
    {
        DeskMonitor primary = monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors[0];
        DeskPlace wanted = place ?? new DeskPlace(primary.Name, FullSizeOf(layout).Width / 2, 0);
        DeskMonitor target = monitors.FirstOrDefault(monitor => monitor.Name == wanted.Monitor) ?? primary;

        Size size = SizeAt(target.Dpi, zoom, layout);
        int centre = target.WorkArea.Right - Scale(wanted.Right, target.Dpi);
        int bottom = target.WorkArea.Bottom - Scale(wanted.Bottom, target.Dpi);
        var window = new Rectangle(new Point(centre - (size.Width / 2), bottom - size.Height), size);

        // The default corner is held to the pixel: rounding must not leave a sliver on a monitor next to it.
        bool isAsLeft = (place != null) && IsCovered(window, monitors);
        return isAsLeft ? window : PushInside(window, Nearest(window, monitors).WorkArea);
    }

    // The window of an activity, grown around the middle of the bottom edge of the usual one. The page asks
    // for a size; it is held between the usual size and the largest, and shrunk to fit a small screen.
    public static Rectangle Enlarge(
        Rectangle window, Size wanted, IReadOnlyList<DeskMonitor> monitors, int zoom, DeskLayout layout)
    {
        Size usual = FullSizeOf(layout);
        int percent = Math.Clamp(zoom, MinZoom, MaxZoom);
        DeskMonitor monitor = Nearest(window, monitors);
        double width = Math.Clamp(wanted.Width, usual.Width, LargestActivity.Width) * percent / 100.0;
        double height = Math.Clamp(wanted.Height, usual.Height, LargestActivity.Height) * percent / 100.0;
        var size = new Size(Scale(width, monitor.Dpi), Scale(height, monitor.Dpi));
        double fit = Math.Min(1, Math.Min(
            (double)monitor.WorkArea.Width / size.Width, (double)monitor.WorkArea.Height / size.Height));
        size = new Size((int)(size.Width * fit), (int)(size.Height * fit));
        var grown = new Rectangle(
            new Point(window.Left + (window.Width / 2) - (size.Width / 2), window.Bottom - size.Height), size);
        return IsCovered(grown, monitors) ? grown : PushInside(grown, Nearest(grown, monitors).WorkArea);
    }

    // Where a game of the teaser wand may put the window: the wanted corner, counted as WandView counts, held so
    // that all of the window stays in the work area.
    public static Point Roam(PointF wanted, Size window, DeskMonitor monitor)
    {
        Rectangle area = monitor.WorkArea;
        double scale = monitor.Dpi / (double)DotsPerInchAtFullSize;
        double x = Math.Clamp(area.Left + (wanted.X * scale), area.Left, Math.Max(area.Left, area.Right - window.Width));
        double y = Math.Clamp(area.Top + (wanted.Y * scale), area.Top, Math.Max(area.Top, area.Bottom - window.Height));
        return new Point((int)Math.Round(x), (int)Math.Round(y));
    }

    public static WandView View(Rectangle window, Point? pointer, DeskMonitor monitor)
    {
        Rectangle area = monitor.WorkArea;
        float scale = monitor.Dpi / (float)DotsPerInchAtFullSize;
        PointF At(Point point) => new((point.X - area.Left) / scale, (point.Y - area.Top) / scale);
        return new WandView(
            new SizeF(area.Width / scale, area.Height / scale),
            new RectangleF(At(window.Location), new SizeF(window.Width / scale, window.Height / scale)),
            (pointer is Point on) && monitor.Bounds.Contains(on) ? At(on) : null);
    }

    public static DeskPlace PlaceOf(Rectangle window, IReadOnlyList<DeskMonitor> monitors)
    {
        DeskMonitor monitor = Nearest(window, monitors);
        return new DeskPlace(
            monitor.Name,
            Unscale(monitor.WorkArea.Right - (window.Left + (window.Width / 2)), monitor.Dpi),
            Unscale(monitor.WorkArea.Bottom - window.Bottom, monitor.Dpi));
    }

    // At 100% zoom and scale.
    private static Size FullSizeOf(DeskLayout layout) => layout switch
    {
        DeskLayout.Full98 => new Size(480, 450),
        DeskLayout.Full108 => new Size(540, 456),
        _ => new Size(420, 440)
    };

    // The one that shows most of the window, or else the one closest to it.
    public static DeskMonitor Nearest(Rectangle window, IReadOnlyList<DeskMonitor> monitors) => monitors
        .OrderByDescending(monitor => Area(Rectangle.Intersect(monitor.WorkArea, window)))
        .ThenBy(monitor => SquaredDistance(monitor.WorkArea, window))
        .First();

    // Work areas do not overlap, so their shares of the window add up to all of it only when none is cut off.
    private static bool IsCovered(Rectangle window, IReadOnlyList<DeskMonitor> monitors)
        => monitors.Sum(monitor => Area(Rectangle.Intersect(monitor.WorkArea, window))) == Area(window);

    private static long Area(Rectangle area) => (long)area.Width * area.Height;

    private static long SquaredDistance(Rectangle area, Rectangle window)
    {
        int x = window.Left + (window.Width / 2);
        int y = window.Top + (window.Height / 2);
        long across = x - Math.Clamp(x, area.Left, area.Right);
        long down = y - Math.Clamp(y, area.Top, area.Bottom);
        return (across * across) + (down * down);
    }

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
