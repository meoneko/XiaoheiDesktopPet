using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using XiaoheiDesktopPet.Engine;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class TypingPoseTests
{
    private const double Frame = 1.0 / 60;

    private readonly PetWorld _world = new();
    private readonly TypingPose _pose = new();

    public static IEnumerable<object[]> BusyStates()
        => Enum.GetValues<PetState>().Where(state => state != PetState.Idle)
            .Select(state => new object[] { state });

    public static IEnumerable<object[]> Skins()
    {
        foreach (string skin in new[] { "xiaohei", "mochi", "calico" })
        {
            yield return new object[] { skin, 1.0 };
            yield return new object[] { skin, -1.0 };
        }
    }

    private PetEntity Cat => _world.MainCat;

    [Fact]
    public void An_idle_cat_types_while_an_agent_is_coding_and_stops_at_once_when_it_is_not()
    {
        Step(isCoding: true, seconds: 1);
        Assert.InRange(Cat.TypingPoseSeconds, 0.9, 1.1);

        Step(isCoding: false, Frame);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Theory]
    [MemberData(nameof(BusyStates))]
    public void It_interrupts_nothing_the_cat_is_doing(PetState state)
    {
        Cat.State = state;

        Step(isCoding: true, seconds: 1);

        Assert.Equal(0, Cat.TypingPoseSeconds);
        Assert.Equal(state, Cat.State);
    }

    [Fact]
    public void A_cat_still_sliding_does_not_type()
    {
        Cat.Vx = 40;

        Step(isCoding: true, Frame);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Theory]
    [InlineData(FormationMode.TowerStack, true)]
    [InlineData(FormationMode.OrbitRing, true)]
    [InlineData(FormationMode.PeekSquad, true)]
    [InlineData(FormationMode.MegaMerged, true)]
    [InlineData(FormationMode.ParadeLine, false)]
    [InlineData(FormationMode.BowlingGame, false)]
    public void It_types_in_every_formation_that_leaves_it_sitting(FormationMode formation, bool types)
    {
        _world.SetFormation(FormationMode.FreeRoam);
        _world.SetFormation(formation);
        // Making the tower and the giant give the cat one frame of its own.
        Step(isCoding: true, seconds: 0.5);

        Assert.Equal(types, Cat.TypingPoseSeconds > 0);
    }

    [Fact]
    public void It_does_not_type_while_the_slingshot_is_armed()
    {
        _world.ToggleSlingshotMode();

        Step(isCoding: true, Frame);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Fact]
    public void It_does_not_type_while_the_user_has_hold_of_it()
    {
        _world.BeginPointerInteraction(Cat, new Point(Cat.X, Cat.Y), shiftHeld: false);
        Cat.State = PetState.Idle;

        Step(isCoding: true, Frame);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Fact]
    public void A_startled_cat_does_not_type()
    {
        Cat.SurprisedTimer = 0.6;

        Step(isCoding: true, Frame);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Fact]
    public void Under_the_privacy_shield_it_covers_its_eyes_instead()
    {
        _world.IsEyeCovered = true;

        Step(isCoding: true, seconds: 1);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Fact]
    public void The_users_own_typing_wins_and_the_pose_waits_for_a_pause()
    {
        Step(isCoding: true, seconds: 1);
        _world.Step(0.04);
        _world.Step(0.04);
        _world.OnGlobalKeyPressed();

        _pose.Step(_world, isAgentCoding: true, Frame);
        Assert.Equal(0, Cat.TypingPoseSeconds);

        // Longer than the hop of one key, shorter than the pause that is waited for.
        Cat.TypingBounceTimer = 0;
        Step(isCoding: true, seconds: 1);
        Assert.Equal(0, Cat.TypingPoseSeconds);

        Step(isCoding: true, seconds: 1.5);
        Assert.True(Cat.TypingPoseSeconds > 0);
    }

    [Fact]
    public void The_pose_is_not_a_key_press()
    {
        int particles = _world.Particles.Count;

        Step(isCoding: true, seconds: 5);

        Assert.Equal(particles, _world.Particles.Count);
        Assert.Equal(0, Cat.TypingBounceTimer);
        Assert.Equal(0, Cat.HappyTimer);
        Assert.Equal(1, Cat.ScaleX);
    }

    [Fact]
    public void A_typing_cat_never_hops_on_its_own()
    {
        for (int choice = 0; choice < 500; choice++)
        {
            var world = new PetWorld();
            world.MainCat.StateTimer = 0;
            world.MainCat.TypingPoseSeconds = 1;

            world.Step(Frame);

            Assert.NotEqual(PetState.Flying, world.MainCat.State);
        }
    }

    [Theory]
    [MemberData(nameof(Skins))]
    public void Every_character_types_on_a_keyboard_with_alternating_paws(string skinId, double facing)
    {
        int index = SpritePackLoader.Skins.ToList().FindIndex(skin => skin.Id == skinId);
        Assert.True(index >= 0, skinId);
        _world.SelectSkin(index);
        Cat.Facing = facing;
        var renderer = new PetRenderer();
        Assert.Empty(Keyboard(renderer));

        Cat.TypingPoseSeconds = 0.05;
        Rect[] first = Paws(renderer);
        Assert.NotEmpty(Keyboard(renderer));
        Cat.TypingPoseSeconds += TypingPoseRenderer.TapSeconds;
        Rect[] second = Paws(renderer);

        Assert.Equal(2, first.Length);
        Assert.True(first[0].Top < first[1].Top);
        Assert.True(second[0].Top > second[1].Top);
    }

    [Fact]
    public void The_paws_rest_between_bursts()
    {
        var renderer = new PetRenderer();
        Cat.TypingPoseSeconds = TypingPoseRenderer.BurstSeconds + 0.05;
        Rect[] paws = Paws(renderer);

        Assert.Equal(paws[0].Top, paws[1].Top);
    }

    private void Step(bool isCoding, double seconds)
    {
        for (double spent = 0; spent < seconds; spent += Frame)
        {
            _pose.Step(_world, isCoding, Frame);
        }
    }

    private GeometryDrawing[] Keyboard(PetRenderer renderer)
        => Render(renderer).Where(d => ReferenceEquals(d.Brush, TypingPoseRenderer.KeyboardBrush)).ToArray();

    // Left to right as the cat is drawn, which is mirrored for no sprite: the keyboard does not turn with it.
    private Rect[] Paws(PetRenderer renderer)
        => Render(renderer)
            .Where(d => ReferenceEquals(d.Brush, renderer.EyeCoverBrush) && (d.Geometry is EllipseGeometry))
            .Select(d => d.Geometry.Bounds)
            .OrderBy(bounds => bounds.Left)
            .ToArray();

    private GeometryDrawing[] Render(PetRenderer renderer)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            renderer.Render(dc, _world, dpiScale: 1.0);
        }

        return Flatten(VisualTreeHelper.GetDrawing(visual)).OfType<GeometryDrawing>().ToArray();
    }

    private static IEnumerable<Drawing> Flatten(Drawing drawing)
        => drawing is DrawingGroup group ? group.Children.SelectMany(Flatten) : new[] { drawing };
}
