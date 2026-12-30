using System;
using System.Linq;
using System.Windows;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class GameGuardCoverTests : IDisposable
{
    private readonly GameGuardRig _rig = new();

    public static TheoryData<string, WindowShape> SeeThroughOrShell => new()
    {
        { "overlay that is see-through", Screens.Fullscreen(Screens.Primary) with { IsSeeThrough = true } },
        { "task switcher", Screens.Fullscreen(Screens.Primary, "XamlExplorerHostIslandWindow") },
        { "the pet's own window", Screens.Fullscreen(Screens.Primary) with { IsOwnProcess = true } },
        { "a smaller window", Screens.Windowed(Screens.Primary) }
    };

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void A_stage_under_a_fullscreen_window_stops_drawing_and_resumes_when_uncovered()
    {
        StartGuarded(Cover(new[] { Screens.Primary }, Screens.Fullscreen(Screens.Primary)));
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(seconds: 1);
        Assert.Equal(drawn, _rig.Stage.RedrawCount);

        _rig.Stage.Cover = Cover(new[] { Screens.Primary });
        _rig.Run(seconds: 1);
        Assert.True(_rig.Stage.RedrawCount > drawn);
    }

    [Fact]
    public void A_stage_across_screens_keeps_drawing_until_every_screen_is_covered()
    {
        Rect[] both = { Screens.Left, Screens.Primary };
        StartGuarded(Cover(both, Screens.Fullscreen(Screens.Primary)));
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(seconds: 1);
        Assert.True(_rig.Stage.RedrawCount > drawn);

        _rig.Stage.Cover = Cover(both, Screens.Fullscreen(Screens.Primary), Screens.Fullscreen(Screens.Left));
        _rig.Run(seconds: 1);
        drawn = _rig.Stage.RedrawCount;
        _rig.Run(seconds: 1);
        Assert.Equal(drawn, _rig.Stage.RedrawCount);
    }

    [Theory]
    [MemberData(nameof(SeeThroughOrShell))]
    public void A_window_that_may_leave_the_pet_visible_does_not_stop_drawing(string name, WindowShape above)
    {
        StartGuarded(Cover(new[] { Screens.Primary }, above));
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(seconds: 1);

        Assert.True(_rig.Stage.RedrawCount > drawn, name);
    }

    [Fact]
    public void Without_the_guard_nothing_asks_what_covers_the_stage()
    {
        _rig.Start();
        _rig.Stage.Cover = Cover(new[] { Screens.Primary }, Screens.Fullscreen(Screens.Primary));
        int drawn = _rig.Stage.RedrawCount;

        _rig.Run(seconds: 1);

        Assert.Equal(0, _rig.Stage.CoverReadCount);
        Assert.Equal(drawn + 60, _rig.Stage.RedrawCount);
    }

    [Fact]
    public void Typing_is_still_counted_and_heard_while_drawing_is_paused()
    {
        RuntimeCoordinator coordinator =
            StartGuarded(Cover(new[] { Screens.Primary }, Screens.Fullscreen(Screens.Primary)));
        _rig.Run(seconds: 1);

        _rig.Keyboard.Press();
        _rig.RunUiQueue();
        _rig.Run(seconds: 3);

        Assert.Equal(1, coordinator.Typing.Today);
        Assert.NotEmpty(_rig.Sound.PlayOut());
        // The world still ran, so the key's icon has come and gone instead of piling up.
        Assert.DoesNotContain(coordinator.World.Particles, particle => particle.Kind == ParticleKind.KeyPop);
    }

    [Fact]
    public void A_protected_app_covers_the_eyes_while_the_guard_is_on()
    {
        RuntimeCoordinator coordinator = StartGuarded(Cover(new[] { Screens.Primary }));

        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary), "KeePassXC"));

        Assert.True(coordinator.World.IsEyeCovered);
    }

    private static StageCover Cover(Rect[] monitors, params WindowShape[] windows)
        => new(monitors, windows.ToArray());

    private RuntimeCoordinator StartGuarded(StageCover cover)
    {
        RuntimeCoordinator coordinator = _rig.Start();
        _rig.Stage.Cover = cover;
        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        return coordinator;
    }
}
