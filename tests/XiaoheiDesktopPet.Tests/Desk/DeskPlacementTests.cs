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
    [InlineData(96, 100, 640, 520)]
    [InlineData(144, 100, 960, 780)]
    [InlineData(96, 50, 320, 260)]
    [InlineData(120, 150, 1200, 975)]
    public void An_activity_window_grows_around_the_middle_of_the_bottom_edge(int dpi, int zoom, int width, int height)
    {
        DeskMonitor[] only = { Main with { Dpi = dpi, WorkArea = new Rectangle(0, 0, 3840, 2100) } };
        var usual = new Rectangle(new Point(1500, 1000), DeskPlacement.SizeAt(dpi, zoom));

        Rectangle grown = DeskPlacement.Enlarge(usual, new Size(640, 520), only, zoom, DeskLayout.Compact65);

        Assert.Equal(new Size(width, height), grown.Size);
        Assert.Equal(usual.Left + (usual.Width / 2), grown.Left + (grown.Width / 2));
        Assert.Equal(usual.Bottom, grown.Bottom);
    }

    [Theory]
    [InlineData(5000, 5000, 860, 560)]
    [InlineData(1, 1, 420, 440)]
    public void The_size_an_activity_asks_for_is_held_between_the_usual_and_the_largest(
        int asked, int askedHeight, int width, int height)
    {
        Rectangle usual = DeskPlacement.Restore(null, Both, 100);

        Rectangle grown = DeskPlacement.Enlarge(usual, new Size(asked, askedHeight), Both, 100, DeskLayout.Compact65);

        Assert.Equal(new Size(width, height), grown.Size);
    }

    [Theory]
    [InlineData(0, 40)]
    [InlineData(1500, 40)]
    [InlineData(1500, 600)]
    public void An_activity_window_at_an_edge_stays_inside_the_work_area_and_the_usual_one_returns(int left, int top)
    {
        DeskMonitor[] only = { Main };
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(left, top, 420, 440), only);
        Rectangle usual = DeskPlacement.Restore(place, only, 100);

        Rectangle grown = DeskPlacement.Enlarge(usual, new Size(640, 520), only, 100, DeskLayout.Compact65);

        Assert.True(Main.WorkArea.Contains(grown), grown.ToString());
        Assert.Equal(usual, DeskPlacement.Restore(place, only, 100));
    }

    [Fact]
    public void An_activity_window_too_big_for_its_screen_is_shrunk_to_fit()
    {
        DeskMonitor[] only = { Main with { Dpi = 192 } };
        Rectangle usual = DeskPlacement.Restore(null, only, 150);

        Rectangle grown = DeskPlacement.Enlarge(usual, new Size(640, 520), only, 150, DeskLayout.Compact65);

        Assert.True(Main.WorkArea.Contains(grown), grown.ToString());
        Assert.Equal(1040, grown.Height);
    }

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
    [InlineData(DeskLayout.Compact65, 96, 100, 420, 440)]
    [InlineData(DeskLayout.MacBook, 96, 100, 420, 440)]
    [InlineData(DeskLayout.Full98, 96, 100, 480, 450)]
    [InlineData(DeskLayout.Full108, 96, 100, 540, 456)]
    [InlineData(DeskLayout.Full98, 144, 100, 720, 675)]
    [InlineData(DeskLayout.Full108, 120, 50, 338, 285)]
    [InlineData(DeskLayout.Full108, 144, 200, 1620, 1368)]
    public void Each_layout_has_its_own_size_at_every_zoom_and_scale(
        DeskLayout layout, int dpi, int zoom, int width, int height)
    {
        Assert.Equal(new Size(width, height), DeskPlacement.SizeAt(dpi, zoom, layout));
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    public void A_wider_layout_in_a_corner_stays_on_screen_and_the_narrow_one_returns(int dpi)
    {
        DeskMonitor[] only = { Main with { Dpi = dpi } };
        Rectangle narrow = DeskPlacement.Restore(null, only, 100);
        DeskPlace place = DeskPlacement.PlaceOf(narrow, only);

        Rectangle wide = DeskPlacement.Restore(place, only, 100, DeskLayout.Full108);

        Assert.True(Main.WorkArea.Contains(wide), wide.ToString());
        Assert.Equal(DeskPlacement.SizeAt(dpi, 100, DeskLayout.Full108), wide.Size);
        Assert.Equal(narrow, DeskPlacement.Restore(place, only, 100));
    }

    [Fact]
    public void With_no_place_yet_a_wider_layout_opens_flush_with_the_corner()
    {
        Rectangle window = DeskPlacement.Restore(null, new[] { Main }, 100, DeskLayout.Full108);

        Assert.Equal(new Rectangle(1380, 584, 540, 456), window);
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
        DeskMonitor[] only = { Main };
        DeskPlace place = DeskPlacement.PlaceOf(new Rectangle(1500, 600, 420, 440), only);

        Rectangle large = DeskPlacement.Restore(place, only, 200);

        Assert.Equal(new Rectangle(1080, 160, 840, 880), large);
        Assert.Equal(new Rectangle(1500, 600, 420, 440), DeskPlacement.Restore(place, only, 100));
    }

    [Fact]
    public void A_window_taller_than_the_screen_keeps_its_keyboard_on_it()
    {
        DeskMonitor small = Main with { Bounds = new Rectangle(0, 0, 1280, 720), WorkArea = new Rectangle(0, 0, 1280, 680) };

        Rectangle window = DeskPlacement.Restore(null, new[] { small }, 200);

        Assert.Equal(680, window.Bottom);
    }

    [Theory]
    [InlineData(-210, 500, 0, 500)]
    [InlineData(1700, 500, 1500, 500)]
    [InlineData(700, -100, 700, 0)]
    [InlineData(700, 800, 700, 600)]
    public void A_window_dropped_over_an_edge_is_pushed_back_on_screen(int x, int y, int keptX, int keptY)
    {
        Rectangle window = Dropped(new Rectangle(x, y, 420, 440), Main);

        Assert.Equal(new Rectangle(keptX, keptY, 420, 440), window);
    }

    [Fact]
    public void A_window_across_two_monitors_side_by_side_stays_where_it_was_dropped()
    {
        var across = new Rectangle(1700, 500, 420, 440);

        Assert.Equal(across, Dropped(across, Main, Beside(1920, 1080)));
    }

    [Theory]
    [InlineData(1920, 720)]
    [InlineData(2000, 1080)]
    public void A_window_partly_beside_a_shorter_monitor_or_over_a_gap_is_cut_off(int left, int height)
    {
        Rectangle window = Dropped(new Rectangle(1700, 500, 420, 440), Main, Beside(left, height));

        Assert.Equal(new Rectangle(1500, 500, 420, 440), window);
    }

    [Fact]
    public void A_saved_place_that_hangs_over_an_edge_returns_on_screen()
    {
        var place = new DeskPlace("main", 1920, 0);

        Assert.Equal(new Rectangle(0, 600, 420, 440), DeskPlacement.Restore(place, new[] { Main }, 100));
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
        var place = new DeskPlace("main", right, bottom);

        Rectangle window = DeskPlacement.Restore(place, new[] { Main }, 100);

        Assert.True(Main.WorkArea.Contains(window), window.ToString());
    }

    private static DeskMonitor Beside(int left, int height) => new(
        "beside", new Rectangle(left, 0, 1280, height), new Rectangle(left, 0, 1280, height - 40), 96, false);

    // What the end of a drag does: the place of the dropped window, restored.
    private static Rectangle Dropped(Rectangle window, params DeskMonitor[] monitors)
        => DeskPlacement.Restore(DeskPlacement.PlaceOf(window, monitors), monitors, 100);
}
