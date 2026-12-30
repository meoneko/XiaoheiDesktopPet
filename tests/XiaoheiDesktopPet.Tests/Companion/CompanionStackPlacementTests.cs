using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionStackPlacementTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);
    private static readonly Size Stack = new(220, 116);
    private const double Margin = CompanionStackPlacement.ScreenMargin;
    private const double Gap = CompanionStackPlacement.CatGap;

    [Fact]
    public void It_sits_centred_above_the_cat()
    {
        CompanionStackSpot spot = Place(CatAt(960, floor: 1040));

        Assert.Equal(CompanionStackSide.Above, spot.Side);
        Assert.Equal(960, spot.Area.Left + (spot.Area.Width / 2));
        Assert.Equal(CatAt(960, floor: 1040).Top - Gap, spot.Area.Bottom);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(1900)]
    [InlineData(1920)]
    public void Above_it_stays_inside_the_screen_at_either_edge(double catX)
    {
        CompanionStackSpot spot = Place(CatAt(catX, floor: 1040));

        AssertInside(spot, Screen);
        Assert.Equal(CompanionStackSide.Above, spot.Side);
    }

    [Theory]
    [InlineData(300, CompanionStackSide.Right)]
    [InlineData(1600, CompanionStackSide.Left)]
    public void With_no_room_above_it_moves_to_the_side_with_more_room(double catX, CompanionStackSide expected)
    {
        Rect cat = CatAt(catX, floor: 110);

        CompanionStackSpot spot = Place(cat);

        Assert.Equal(expected, spot.Side);
        AssertInside(spot, Screen);
        Assert.False(Overlaps(spot.Area, cat));
    }

    [Fact]
    public void It_does_not_flip_back_and_forth_where_the_room_runs_out()
    {
        double justTooLow = Stack.Height + Margin + Gap - 1;
        double justEnough = justTooLow + 2;

        CompanionStackSpot spot = Place(WithTop(justTooLow));
        CompanionStackSpot next = Place(WithTop(justEnough), spot.Side);
        CompanionStackSpot clear = Place(WithTop(justEnough + CompanionStackPlacement.Slack), next.Side);

        Assert.NotEqual(CompanionStackSide.Above, spot.Side);
        Assert.Equal(spot.Side, next.Side);
        Assert.Equal(CompanionStackSide.Above, clear.Side);
    }

    [Fact]
    public void Beside_the_cat_it_keeps_its_side_while_that_side_has_room()
    {
        Rect cat = CatAt(1100, floor: 110);

        CompanionStackSpot spot = Place(cat, CompanionStackSide.Right);

        Assert.Equal(CompanionStackSide.Right, spot.Side);
        AssertInside(spot, Screen);
    }

    [Fact]
    public void A_stack_wider_than_either_side_still_stays_on_the_screen()
    {
        var narrow = new Rect(0, 0, 320, 240);
        Rect cat = new(130, 0, 114, 200);

        CompanionStackSpot spot = CompanionStackPlacement.Place(cat, new Size(280, 116), narrow, CompanionStackSide.Above);

        AssertInside(spot, narrow);
    }

    [Fact]
    public void On_a_second_screen_it_stays_on_that_screen()
    {
        var second = new Rect(1920, 200, 1280, 700);

        CompanionStackSpot spot = CompanionStackPlacement.Place(
            CatAt(1930, floor: 900), Stack, second, CompanionStackSide.Above);

        AssertInside(spot, second);
    }

    [Fact]
    public void Each_badge_is_centred_above_the_cat_and_lines_up_with_it_beside()
    {
        CompanionStackSpot above = Place(CatAt(960, floor: 1040));
        CompanionStackSpot left = Place(CatAt(1600, floor: 110));
        CompanionStackSpot right = Place(CatAt(300, floor: 110));

        Assert.Equal(910, CompanionStackPlacement.BadgeLeft(above, 960, 100, Screen));
        Assert.Equal(left.Area.Right - 100, CompanionStackPlacement.BadgeLeft(left, 1600, 100, Screen));
        Assert.Equal(right.Area.Left, CompanionStackPlacement.BadgeLeft(right, 300, 100, Screen));
    }

    [Fact]
    public void The_cat_is_measured_from_the_pose_drawn_now_and_grows_in_the_giant_form()
    {
        var world = TestSkins.World();
        // A new world starts with the minis stacked on the cat.
        world.SetFormation(FormationMode.FreeRoam);
        Rect normal = CompanionStackPlacement.CatArea(world);

        world.MainCat.X += 37;
        Rect moved = CompanionStackPlacement.CatArea(world);
        world.MainCat.VisualScale = 1.62;
        Rect giant = CompanionStackPlacement.CatArea(world);

        Assert.Equal(normal.Left + 37, moved.Left, 6);
        Assert.Equal(world.MainCat.Y, giant.Bottom, 6);
        Assert.Equal(normal.Height * 1.62, giant.Height, 6);
    }

    [Fact]
    public void Squashing_on_landing_does_not_shake_the_stack()
    {
        var world = TestSkins.World();
        Rect still = CompanionStackPlacement.CatArea(world);

        world.MainCat.ScaleY = 0.6;
        world.MainCat.TypingBounceTimer = 0.08;

        Assert.Equal(still, CompanionStackPlacement.CatArea(world));
    }

    [Fact]
    public void Above_a_tower_of_twelve_minis_it_clears_the_top_one()
    {
        var world = TestSkins.World(12);
        world.UpdateStageBounds(1920, 1080, 1040);
        // Long enough to settle, and over before the cat first does something of its own, which can topple the tower.
        for (int frame = 0; frame < 90; frame++)
        {
            world.Step(1.0 / 60.0);
        }

        PetEntity[] minis = world.Pets.Where(pet => pet.State == PetState.Stacked).ToArray();

        Assert.Equal(12, minis.Length);
        Assert.True(CompanionStackPlacement.CatArea(world).Top <= minis.Min(mini => mini.HeadTopY));
    }

    [Fact]
    public void Typing_does_not_shake_the_stack_above_a_tower()
    {
        var world = TestSkins.World(12);
        world.UpdateStageBounds(1920, 1080, 1040);
        Step(world, frames: 90);
        Rect still = CompanionStackPlacement.CatArea(world);

        world.OnGlobalKeyPressed();

        for (int frame = 0; frame < 10; frame++)
        {
            Step(world, frames: 1);
            Assert.Equal(still, CompanionStackPlacement.CatArea(world));
        }
    }

    [Theory]
    [InlineData(500, 0)]
    [InlineData(1900, 1080)]
    public void With_one_screen_above_another_it_takes_the_one_the_cat_is_on(double catY, double expectedTop)
    {
        var screens = new[]
        {
            new MonitorFloorBand(0, 1920, 1080, 2120, true),
            new MonitorFloorBand(0, 1920, 0, 1040, false)
        };
        var world = TestSkins.World();
        world.UpdateStageBounds(1920, 2160, 2120, screens);
        world.MainCat.X = 960;
        world.MainCat.Y = catY;

        Assert.Equal(expectedTop, CompanionStackPlacement.ScreenOf(world, screens).Top);
    }

    private static void Step(PetWorld world, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            world.Step(1.0 / 60.0);
        }
    }

    private static CompanionStackSpot Place(Rect cat, CompanionStackSide previous = CompanionStackSide.Above)
        => CompanionStackPlacement.Place(cat, Stack, Screen, previous);

    private static Rect CatAt(double x, double floor) => new(x - 57, floor - 99, 114, 99);

    private static Rect WithTop(double top) => new(900, top, 114, 99);

    private static bool Overlaps(Rect first, Rect second)
        => (first.Left < second.Right) && (second.Left < first.Right)
            && (first.Top < second.Bottom) && (second.Top < first.Bottom);

    private static void AssertInside(CompanionStackSpot spot, Rect screen)
    {
        Assert.InRange(spot.Area.Left, screen.Left, screen.Right - spot.Area.Width);
        Assert.InRange(spot.Area.Top, screen.Top, screen.Bottom - spot.Area.Height);
    }
}
