using System;
using System.Collections.Generic;
using System.Linq;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class GameGuardCadenceTests : IDisposable
{
    private const double WalkSpeed = 60;
    private const double Seconds = 4;

    private readonly GameGuardRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Theory]
    [InlineData(30, 30)]
    [InlineData(48, 30)]
    [InlineData(50, 30)]
    [InlineData(60, 30)]
    [InlineData(75, 30)]
    [InlineData(120, 30)]
    [InlineData(144, 30)]
    [InlineData(165, 30)]
    public void A_guarded_pet_draws_30_times_a_second_on_any_display(int displayHertz, int expected)
    {
        StartGuarded();
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(Seconds, displayHertz);

        double perSecond = (_rig.Stage.RedrawCount - drawn) / Seconds;
        Assert.InRange(perSecond, expected - 0.5, expected + 0.25);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void An_unguarded_pet_draws_every_frame(int displayHertz)
    {
        _rig.Start();
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(Seconds, displayHertz);

        Assert.Equal(Seconds * displayHertz, _rig.Stage.RedrawCount - drawn);
    }

    [Theory]
    [InlineData(48)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(144)]
    public void A_guarded_pet_walks_as_far_as_real_time_says(int displayHertz)
    {
        RuntimeCoordinator coordinator = StartGuarded();
        PetEntity cat = OnlyTheCat(coordinator);
        cat.State = PetState.Walking;
        cat.X = 200;
        cat.Vx = WalkSpeed;
        cat.TargetWalkVx = WalkSpeed;
        cat.StateTimer = 60;
        double start = cat.X;
        double startSeconds = _rig.Clock.ElapsedSeconds;
        double drawnSeconds = startSeconds;
        double drawnX = start;
        int drawn = _rig.Stage.RedrawCount;

        for (int frame = 0; frame < (Seconds * displayHertz); frame++)
        {
            _rig.Clock.Tick(1.0 / displayHertz);
            if (_rig.Stage.RedrawCount > drawn)
            {
                drawn = _rig.Stage.RedrawCount;
                drawnSeconds = _rig.Clock.ElapsedSeconds;
                drawnX = cat.X;
            }
        }

        Assert.Equal(WalkSpeed * (drawnSeconds - startSeconds), drawnX - start, tolerance: 0.5);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(144)]
    public void A_thrown_pet_flies_the_same_path_guarded_or_not(int displayHertz)
    {
        Assert.Equal(ThrowAndRecord(guarded: false, displayHertz), ThrowAndRecord(guarded: true, displayHertz));
    }

    // 50 ms apart is just past the world's own limit between two key reactions.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fast_typing_is_answered_key_for_key_guarded_or_not(bool guarded)
    {
        RuntimeCoordinator coordinator = guarded ? StartGuarded() : _rig.Start();
        _rig.Run(seconds: 0.5);

        for (int press = 0; press < 6; press++)
        {
            _rig.Keyboard.Press();
            _rig.RunUiQueue();
            _rig.Run(seconds: 0.05);
        }

        Assert.Equal(6, coordinator.World.Particles.Count(particle => particle.Kind == ParticleKind.KeyPop));
    }

    private static List<(double X, double Y)> ThrowAndRecord(bool guarded, int framesPerSecond)
    {
        using var rig = new GameGuardRig();
        RuntimeCoordinator coordinator = rig.Start();
        if (guarded)
        {
            rig.SwitchTo(rig.Open(Screens.Fullscreen(Screens.Primary)));
        }

        PetEntity cat = OnlyTheCat(coordinator);
        coordinator.World.UpdateStageBounds(4000, 2000, 1900);
        cat.State = PetState.Flying;
        cat.X = 500;
        cat.Y = 1900;
        cat.Vx = 400;
        cat.Vy = -900;

        var path = new List<(double X, double Y)>();
        for (int frame = 0; frame < framesPerSecond; frame++)
        {
            rig.Clock.Tick(1.0 / framesPerSecond);
            path.Add((cat.X, cat.Y));
        }

        return path;
    }

    private RuntimeCoordinator StartGuarded()
    {
        RuntimeCoordinator coordinator = _rig.Start();
        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        return coordinator;
    }

    // The others are random and would push it around.
    private static PetEntity OnlyTheCat(RuntimeCoordinator coordinator)
    {
        foreach (PetEntity pet in coordinator.World.Pets.Where(pet => pet.Kind != PetKind.MainCat))
        {
            pet.State = PetState.Merged;
        }

        return coordinator.World.MainCat;
    }
}
