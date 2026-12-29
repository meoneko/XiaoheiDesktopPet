using System.Drawing;
using XiaoheiDesktopPet.DeskStage;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class DeskPlacementTests
{
    private static readonly DeskMonitor Main = new(
        "main", new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);
    private static readonly DeskMonitor Scaled = new(
        "scaled", new Rectangle(1920, 0, 2880, 1800), new Rectangle(1920, 0, 2880, 1740), 144, false);
    private static readonly DeskMonitor[] Both = { Main, Scaled };

    [Theory]
    [InlineData(96, 100, 420, 440)]
    [InlineData(144, 100, 630, 660)]
    [InlineData(120, 100, 525, 550)]
    [InlineData(96, 50, 210, 220)]
    [InlineData(96, 200, 840, 880)]
    [InlineData(144, 150, 945, 990)]
    [InlineData(96, 10, 210, 220)]
    [InlineData(96, 900, 840, 880)]
    public void The_window_has_the_layout_size_at_its_zoom_and_the_scale_of_its_monitor(
        int dpi, int zoom, int width, int height)
    {
        Assert.Equal(new Size(width, height), DeskPlacement.SizeAt(dpi, zoom));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(120)]
    [InlineData(144)]
    [InlineData(168)]
    public void With_no_place_yet_it_opens_at_the_bottom_right_of_the_primary_monitor_above_the_taskbar(int dpi)
    {
        DeskMonitor primary = Main with { Dpi = dpi };
        Size size = DeskPlacement.SizeAt(dpi);

        Rectangle window = DeskPlacement.Restore(null, new[] { Scaled, primary }, 100);

        Assert.Equal(new Rectangle(1920 - size.Width, 1040 - size.Height, size.Width, size.Height), window);
    }

    [Theory]
    [InlineData(300, 200, 420, 440)]
    [InlineData(2500, 500, 630, 660)]
    public void A_place_is_restored_where_it_was_left_on_monitors_of_either_scale(int x, int y, int width, int height)
    {
        var left = new Rectangle(x, y, width, height);

        DeskPlace place = DeskPlacement.PlaceOf(left, Both);

        Assert.Equal(left, DeskPlacement.Restore(place, Both, 100));
    }

    [Fact]
    public void A_place_keeps_its_distance_to_the_corner_when_its_monitor_changes_scale()
    {
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(1290, 500, 420, 440), Both);

        Rectangle window = DeskPlacement.Restore(place, new[] { Main with { Dpi = 144 } }, 100);

        Assert.Equal(new Rectangle(1920 - 630 - 315, 1040 - 660 - 150, 630, 660), window);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(130)]
    [InlineData(200)]
    public void Zoom_keeps_the_bottom_centre_of_the_window(int zoom)
    {
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(700, 560, 420, 440), Both);

        Rectangle window = DeskPlacement.Restore(place, Both, zoom);

        Assert.Equal((910, 1000), (window.Left + (window.Width / 2), window.Bottom));
    }

    [Fact]
    public void Zoom_moves_a_window_in_a_corner_only_as_far_as_the_screen_needs_and_back_again()
    {
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(1500, 600, 420, 440), Both);

        Rectangle large = DeskPlacement.Restore(place, Both, 200);

        Assert.Equal(new Rectangle(1080, 160, 840, 880), large);
        Assert.Equal(new Rectangle(1500, 600, 420, 440), DeskPlacement.Restore(place, Both, 100));
    }

    [Fact]
    public void A_window_taller_than_the_screen_keeps_its_keyboard_on_it()
    {
        DeskMonitor small = Main with { Bounds = new Rectangle(0, 0, 1280, 720), WorkArea = new Rectangle(0, 0, 1280, 680) };

        Rectangle window = DeskPlacement.Restore(null, new[] { small }, 200);

        Assert.Equal(680, window.Bottom);
    }

    [Fact]
    public void A_window_left_hanging_over_an_edge_stays_that_way()
    {
        var left = new Rectangle(-150, 700, 420, 440);

        DeskPlace place = DeskPlacement.PlaceOf(left, Both);

        Assert.Equal(left, DeskPlacement.Restore(place, Both, 100));
    }

    [Fact]
    public void A_window_hanging_below_a_second_monitor_is_remembered_on_that_monitor()
    {
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(2500, 1450, 630, 660), Both);

        Assert.Equal("scaled", place.Monitor);
    }

    [Fact]
    public void A_place_on_a_missing_monitor_returns_to_the_primary_one()
    {
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(4100, 1000, 630, 660), Both);

        Rectangle window = DeskPlacement.Restore(place, new[] { Main }, 100);

        Assert.True(Main.WorkArea.Contains(window), window.ToString());
        Assert.Equal(new Size(420, 440), window.Size);
    }

    [Theory]
    [InlineData(-2000, 0)]
    [InlineData(0, -900)]
    [InlineData(2500, 500)]
    public void A_place_that_leaves_the_window_out_of_reach_returns_to_a_visible_one(int right, int bottom)
    {
        var place = new DeskPlace("main", right, bottom, false);

        Rectangle window = DeskPlacement.Restore(place, new[] { Main }, 100);

        Assert.True(Main.WorkArea.Contains(window), window.ToString());
    }
}
