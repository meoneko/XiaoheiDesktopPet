using System;
using XiaoheiDesktopPet.Models;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class GameGuardWindowOrderTests : IDisposable
{
    private readonly GameGuardRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void The_pet_is_raised_as_soon_as_it_opens()
    {
        _rig.Start();

        Assert.Equal(1, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void Switching_to_a_fullscreen_app_stops_every_call_before_the_next_frame()
    {
        _rig.Start();
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        _rig.Stage.DisturbOrder();
        _rig.Coordinator.ToggleStageVisibility();
        _rig.Coordinator.ToggleStageVisibility();
        _rig.Coordinator.BringForward();
        _rig.RunUiQueue();
        _rig.Run(seconds: 1);

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
        Assert.True(_rig.Stage.IsVisible);
    }

    [Fact]
    public void A_window_that_goes_fullscreen_in_place_is_noticed_without_an_event()
    {
        _rig.Start();
        _rig.Run(seconds: 1);

        _rig.Foreground.Resize(_rig.Editor, Screens.Fullscreen(Screens.Primary));
        int raised = _rig.Stage.KeepOnTopCount;
        _rig.Run(seconds: 1);

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void A_fullscreen_app_that_has_not_announced_itself_is_still_not_raised_over()
    {
        _rig.Start();
        _rig.Foreground.Resize(_rig.Editor, Screens.Fullscreen(Screens.Primary));
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Stage.DisturbOrder();

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void A_short_focus_change_does_not_end_the_guard()
    {
        _rig.Start();
        nint video = _rig.Open(Screens.Fullscreen(Screens.Primary));
        _rig.SwitchTo(video);
        _rig.Run(seconds: 1);
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.SwitchTo(_rig.Editor);
        _rig.Run(seconds: 1);
        _rig.SwitchTo(video);
        _rig.Run(seconds: 1);
        _rig.SwitchTo(_rig.Editor);
        _rig.Run(seconds: 1);

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void Leaving_fullscreen_raises_the_pet_again_within_two_seconds()
    {
        _rig.Start();
        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        _rig.Run(seconds: 1);
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.SwitchTo(_rig.Editor);
        _rig.Run(seconds: 2);

        Assert.True(_rig.Stage.KeepOnTopCount > raised);
    }

    [Fact]
    public void A_hidden_pet_is_not_raised()
    {
        _rig.Start();
        _rig.Coordinator.ToggleStageVisibility();
        _rig.RunUiQueue();
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Run(seconds: 1);
        _rig.Stage.DisturbOrder();

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void Switching_the_guard_off_raises_the_pet_at_once_and_on_stops_it_again()
    {
        _rig.Start();
        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Coordinator.Settings.Update(settings => settings with { GameGuard = false });
        Assert.Equal(raised + 1, _rig.Stage.KeepOnTopCount);
        _rig.Run(seconds: 1);
        Assert.True(_rig.Stage.KeepOnTopCount > (raised + 1));

        _rig.Coordinator.Settings.Update(settings => settings with { GameGuard = true });
        raised = _rig.Stage.KeepOnTopCount;
        _rig.Run(seconds: 1);

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }

    [Fact]
    public void Nothing_is_raised_after_exit()
    {
        _rig.Start();
        int raised = _rig.Stage.KeepOnTopCount;

        _rig.Coordinator.Exit();
        _rig.RunUiQueue();
        _rig.Stage.DisturbOrder();

        Assert.Equal(raised, _rig.Stage.KeepOnTopCount);
    }
}
