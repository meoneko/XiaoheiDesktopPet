using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using XiaoheiDesktopPet.Models;

namespace XiaoheiDesktopPet.Services;

public static class MonitorFloors
{
    private const double DefaultTaskbarHeight = 40.0;
    private const double SmallestTaskbarHeight = 4.0;
    private const double HighestFloor = 120.0;
    private const double InsideTaskbarMargin = 2.0;
    private const double AboveTaskbarOverlap = 3.0;
    private const double AboveTaskbarMargin = 36.0;

    // For a window that is not created yet, which has no scale of its own.
    public static Matrix DeviceToDip(double primaryPixelWidth, double primaryDipWidth)
    {
        double scale = primaryDipWidth / primaryPixelWidth;
        return new Matrix(scale, 0, 0, scale, 0, 0);
    }

    // The monitor a point is on, or the nearest one.
    public static MonitorFloorBand At(IReadOnlyList<MonitorFloorBand> bands, double x, double y)
    {
        MonitorFloorBand nearest = bands[0];
        (double, double) shortest = (double.PositiveInfinity, double.PositiveInfinity);
        // A plain loop: the physics asks hundreds of times a frame, and LINQ would allocate each time.
        for (int index = 0; index < bands.Count; index++)
        {
            MonitorFloorBand band = bands[index];
            (double, double) distance = (Outside(x, band.Left, band.Right), Outside(y, band.Top, band.FloorY));
            if (distance.CompareTo(shortest) < 0)
            {
                shortest = distance;
                nearest = band;
            }
        }

        return nearest;
    }

    private static double Outside(double value, double from, double to) => Math.Max(0, Math.Max(from - value, value - to));

    /// <summary>
    /// Where the pets stand on each monitor, in the coordinates of a window that covers <paramref name="stage"/>.
    /// Monitors and taskbar are in pixels, the stage in DIPs.
    /// </summary>
    public static List<MonitorFloorBand> Measure(
        IReadOnlyList<MonitorArea> monitors,
        Rect? primaryTaskbar,
        Matrix deviceToDip,
        Rect stage,
        bool walkInsideTaskbar)
    {
        Rect ToStage(Rect pixels)
        {
            Rect dips = Rect.Transform(pixels, deviceToDip);
            dips.Offset(-stage.Left, -stage.Top);
            return dips;
        }

        return monitors.Select(monitor =>
        {
            Rect bounds = ToStage(monitor.Bounds);
            Rect work = ToStage(monitor.WorkingArea);
            bool showsTaskbar = work.Bottom < (bounds.Bottom - SmallestTaskbarHeight);
            double taskbarTop = showsTaskbar ? work.Bottom : (bounds.Bottom - DefaultTaskbarHeight);
            double taskbarBottom = bounds.Bottom;
            // A taskbar on another edge starts at the top of the monitor and holds no floor.
            if (monitor.IsPrimary && (primaryTaskbar != null) && (ToStage(primaryTaskbar.Value) is Rect taskbar)
                && (taskbar.Top > bounds.Top))
            {
                taskbarTop = taskbar.Top;
                taskbarBottom = taskbar.Bottom;
            }

            double wanted = walkInsideTaskbar
                ? (taskbarBottom - InsideTaskbarMargin)
                : (taskbarTop + AboveTaskbarOverlap);
            double lowest = stage.Height - (walkInsideTaskbar ? InsideTaskbarMargin : AboveTaskbarMargin);
            // Not Math.Clamp: while a monitor is plugged in, the stage can still be too short to reach it.
            double floorY = Math.Min(Math.Max(wanted, bounds.Top + HighestFloor), lowest);
            return new MonitorFloorBand(bounds.Left, bounds.Right, bounds.Top, floorY, monitor.IsPrimary);
        }).OrderBy(band => band.Left).ToList();
    }
}
