using System.Collections.Generic;
using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Settings;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class PetFloorTests
{
    private const double UpperFloor = 1040;
    private const double LowerFloor = 2120;
    private const double RightFloor = 700;

    private static readonly MonitorFloorBand Upper = new(0, 1920, 0, UpperFloor, false);
    private static readonly MonitorFloorBand Lower = new(0, 1920, 1080, LowerFloor, true);

    [Theory]
    [InlineData(FormationMode.TowerStack)]
    [InlineData(FormationMode.MegaMerged)]
    public void The_pets_gather_on_the_floor_of_the_monitor_the_cat_is_on(FormationMode formation)
    {
        PetWorld world = WorldWithALowerFloorOnTheRight();
        world.MainCat.X = 2800;
        world.MainCat.Y = RightFloor;

        world.SetFormation(formation);

        Assert.Equal(RightFloor, world.MainCat.Y);
        StepAndFindLowest(world, seconds: 1);
        Assert.All(world.Pets, pet => Assert.True(pet.Y <= RightFloor + 1));
    }

    [Fact]
    public void New_minis_and_the_recall_text_appear_above_the_floor_of_the_cat()
    {
        PetWorld world = WorldWithALowerFloorOnTheRight();
        world.MainCat.X = 2800;
        world.MainCat.Y = RightFloor;
        world.SetMiniBlobCount(PetSettings.MinMiniCount);
        PetEntity[] earlier = world.Pets.ToArray();
        Particle[] earlierParticles = world.Particles.ToArray();

        world.SetMiniBlobCount(PetSettings.MaxMiniCount);
        world.RecallAll();

        Assert.All(world.Pets.Except(earlier), pet => Assert.True(pet.Y <= RightFloor));
        Assert.All(world.Particles.Except(earlierParticles), particle => Assert.True(particle.Y <= RightFloor));
    }

    [Fact]
    public void Each_mini_peeks_out_of_the_floor_of_its_own_monitor()
    {
        PetWorld world = WorldWithALowerFloorOnTheRight();

        world.SetFormation(FormationMode.PeekSquad);

        PetEntity[] minis = world.Pets.Where(pet => pet.Kind == PetKind.MiniBlob).ToArray();
        Assert.Contains(minis, mini => mini.X > 1920);
        Assert.All(minis, mini => Assert.Equal(mini.X > 1920 ? RightFloor : UpperFloor, mini.Y));
    }

    [Theory]
    [InlineData(FormationMode.TowerStack)]
    [InlineData(FormationMode.ParadeLine)]
    [InlineData(FormationMode.BowlingGame)]
    public void Minis_that_peeked_out_stand_up_whole_in_the_next_formation(FormationMode next)
    {
        PetWorld world = WorldWithALowerFloorOnTheRight();
        world.SetFormation(FormationMode.PeekSquad);
        StepAndFindLowest(world, seconds: 1);

        world.SetFormation(next);

        Assert.All(world.Pets, pet => Assert.Equal(0, pet.PeekProgress));
    }

    [Fact]
    public void Each_pet_naps_on_the_floor_of_its_own_monitor()
    {
        PetWorld world = WorldWithALowerFloorOnTheRight();
        PetEntity mini = world.Pets.First(pet => pet.Kind == PetKind.MiniBlob);
        world.MainCat.X = 400;
        mini.X = 2800;

        world.TriggerNapTime();

        Assert.Equal(UpperFloor, world.MainCat.Y);
        Assert.Equal(RightFloor, mini.Y);
    }

    [Theory]
    [InlineData(500, UpperFloor)]
    [InlineData(1500, LowerFloor)]
    public void With_one_monitor_above_another_a_falling_cat_lands_on_the_one_it_is_on(double from, double floor)
    {
        foreach (PetWorld world in WorldsWithStackedMonitors())
        {
            world.MainCat.Y = from;
            world.MainCat.State = PetState.Flying;

            double lowest = StepAndFindLowest(world, seconds: 3);

            Assert.Equal(floor, lowest, precision: 3);
        }
    }

    [Fact]
    public void A_cat_standing_on_the_upper_monitor_stays_there()
    {
        foreach (PetWorld world in WorldsWithStackedMonitors())
        {
            world.MainCat.Y = UpperFloor;

            world.UpdateStageBounds(1920, 2160, LowerFloor, new[] { Lower, Upper });

            Assert.InRange(StepAndFindLowest(world, seconds: 5), UpperFloor - 1, UpperFloor + 1);
        }
    }

    [Theory]
    [InlineData(1500, 1500)]
    [InlineData(600, 600)]
    [InlineData(1075, UpperFloor)]
    public void A_cat_can_be_dragged_from_one_monitor_to_the_one_above_and_back(double pointerY, double expected)
    {
        foreach (PetWorld world in WorldsWithStackedMonitors())
        {
            world.MainCat.Y = LowerFloor;
            var grip = new Point(world.MainCat.X, LowerFloor);
            world.BeginPointerInteraction(world.MainCat, grip, shiftHeld: false);

            world.UpdatePointerInteraction(new Point(grip.X, pointerY), 1.0 / 60.0);

            Assert.Equal(expected, world.MainCat.Y);
        }
    }

    [Fact]
    public void A_cat_thrown_up_through_the_floor_above_keeps_rising_and_lands_there()
    {
        foreach (PetWorld world in WorldsWithStackedMonitors())
        {
            world.MainCat.Y = UpperFloor + 100;
            world.MainCat.State = PetState.Flying;
            world.MainCat.Vy = -1300;

            for (int frame = 0; frame < 15; frame++)
            {
                world.Step(1.0 / 60.0);
            }

            Assert.True(world.MainCat.Y < UpperFloor - 50);
            Assert.Equal(UpperFloor, StepAndFindLowest(world, seconds: 3), precision: 3);
        }
    }

    private static double StepAndFindLowest(PetWorld world, double seconds)
    {
        double lowest = 0;
        for (int frame = 0; frame < seconds * 60; frame++)
        {
            world.Step(1.0 / 60.0);
            lowest = System.Math.Max(lowest, world.MainCat.Y);
        }

        return lowest;
    }

    private static PetWorld WorldWithALowerFloorOnTheRight()
    {
        var world = TestSkins.World();
        world.UpdateStageBounds(3840, 1080, UpperFloor, new[]
        {
            new MonitorFloorBand(0, 1920, 0, UpperFloor, true),
            new MonitorFloorBand(1920, 3840, 0, RightFloor, false)
        });
        return world;
    }

    // Windows lists the monitors in any order.
    private static IEnumerable<PetWorld> WorldsWithStackedMonitors()
    {
        foreach (MonitorFloorBand[] monitors in new[] { new[] { Upper, Lower }, new[] { Lower, Upper } })
        {
            var world = TestSkins.World();
            world.UpdateStageBounds(1920, 2160, LowerFloor, monitors);
            world.MainCat.X = 960;
            yield return world;
        }
    }
}
