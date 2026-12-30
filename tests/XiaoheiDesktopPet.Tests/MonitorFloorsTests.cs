using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class MonitorFloorsTests
{
    private const double Scale = 1.5;
    private const double TaskbarPixels = 60;

    private static readonly MonitorArea Primary = Monitor(new Rect(0, 0, 3840, 2160), isPrimary: true);
    private static readonly MonitorArea Below = Monitor(new Rect(0, 2160, 1920, 1080), isPrimary: false);

    // The pet measures its floor once before its window exists, when Windows cannot say how the window scales.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_scaled_monitor_below_the_primary_has_its_floor_before_the_window_exists(bool walkInsideTaskbar)
    {
        MonitorFloorBand[] bands = Measure(WithoutWindow(), new Rect(0, 0, 2560, 2160), walkInsideTaskbar, Primary, Below);

        Assert.Equal(walkInsideTaskbar ? 1438 : 1403, bands.Single(band => band.IsPrimary).FloorY, precision: 6);
        Assert.Equal(walkInsideTaskbar ? 2158 : 2123, bands.Single(band => !band.IsPrimary).FloorY, precision: 6);
    }

    [Fact]
    public void Monitors_measure_the_same_before_and_after_the_window_exists()
    {
        MonitorArea right = Monitor(new Rect(3840, 0, 1920, 1080), isPrimary: false);
        var stage = new Rect(0, 0, 3840, 1440);
        Matrix withWindow = Matrix.Identity;
        withWindow.Scale(1 / Scale, 1 / Scale);

        MonitorFloorBand[] before = Measure(WithoutWindow(), stage, false, Primary, right);

        Assert.Equal(Measure(withWindow, stage, false, Primary, right), before);
        Assert.Equal(2560, before[0].Right, precision: 6);
    }

    // The monitors and the size of the stage come from two sources, which can disagree while a monitor is plugged in.
    [Fact]
    public void A_stage_that_does_not_reach_a_new_monitor_yet_still_gets_a_floor()
    {
        MonitorFloorBand[] bands = Measure(WithoutWindow(), new Rect(0, 0, 2560, 1440), true, Primary, Below);

        Assert.All(bands, band => Assert.InRange(band.FloorY, 0, 1440));
    }

    [Theory]
    [InlineData(0, 0, 1920, 40)]
    [InlineData(0, -38, 1920, 40)]
    [InlineData(0, 0, 62, 1080)]
    [InlineData(1858, 0, 62, 1080)]
    public void A_taskbar_on_another_edge_leaves_the_floor_at_the_bottom(double left, double top, double width, double height)
    {
        var bounds = new Rect(0, 0, 1920, 1080);
        var monitor = new MonitorArea(bounds, bounds, IsPrimary: true);

        MonitorFloorBand band = Assert.Single(MonitorFloors.Measure(
            new[] { monitor }, new Rect(left, top, width, height), Matrix.Identity, bounds, walkInsideTaskbar: false));

        Assert.Equal(1043, band.FloorY);
    }

    private static Matrix WithoutWindow() => MonitorFloors.DeviceToDip(3840, 3840 / Scale);

    private static MonitorArea Monitor(Rect bounds, bool isPrimary)
        => new(bounds, new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height - TaskbarPixels), isPrimary);

    private static MonitorFloorBand[] Measure(Matrix toDip, Rect stage, bool walkInsideTaskbar, params MonitorArea[] monitors)
        => MonitorFloors.Measure(monitors, primaryTaskbar: null, toDip, stage, walkInsideTaskbar).ToArray();
}
