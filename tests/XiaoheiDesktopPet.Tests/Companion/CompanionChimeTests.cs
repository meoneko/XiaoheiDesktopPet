using System;
using System.Linq;
using XiaoheiDesktopPet.Audio;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Platform;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.Settings;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionChimeTests : IDisposable
{
    private readonly GameGuardRig _rig = new();
    private readonly RuntimeCoordinator _coordinator;

    public CompanionChimeTests()
    {
        _coordinator = _rig.Start();
        _coordinator.Settings.Update(s => s.WithTypingAndEffectsMuted(true));
        _rig.Sound.PlayOut();
    }

    public void Dispose()
    {
        _coordinator.Stop();
        _rig.Dispose();
    }

    [Theory]
    [InlineData(CompanionState.WaitingApproval)]
    [InlineData(CompanionState.Done)]
    [InlineData(CompanionState.Error)]
    public void A_session_that_enters_a_state_that_calls_for_the_user_rings_once(CompanionState state)
    {
        Report(CompanionState.Coding);
        Assert.False(Rang());

        Report(state);
        Assert.True(Rang());

        _rig.Clock.Tick(2);
        Report(state);
        Assert.False(Rang());
    }

    [Theory]
    [InlineData(CompanionState.WaitingApproval)]
    [InlineData(CompanionState.Done)]
    [InlineData(CompanionState.Error)]
    public void A_session_first_heard_of_in_such_a_state_rings(CompanionState state)
    {
        Report(state);

        Assert.True(Rang());
    }

    [Fact]
    public void A_repeated_event_long_after_does_not_ring()
    {
        Report(CompanionState.WaitingApproval);
        Assert.True(Rang());

        _rig.Clock.Tick(600);
        Report(CompanionState.WaitingApproval);

        Assert.False(Rang());
    }

    [Fact]
    public void Thinking_and_coding_are_silent()
    {
        Report(CompanionState.Thinking);
        Report(CompanionState.Coding);
        Report(CompanionState.Thinking);

        Assert.False(Rang());
    }

    [Fact]
    public void Leaving_expiring_and_turning_the_server_off_are_silent()
    {
        Report(CompanionState.Coding, "leaves");
        Report(CompanionState.Ended, "leaves");
        Report(CompanionState.Ended, "never-seen");
        Assert.False(Rang());

        Report(CompanionState.Done, "expires");
        Report(CompanionState.WaitingApproval, "switched-off");
        Assert.True(Rang());
        _rig.Clock.Tick(10);
        _coordinator.Companion.Apply(isEnabled: false, PetSettings.DefaultCompanionPort);

        Assert.Empty(_coordinator.Companion.Sessions.All);
        Assert.False(Rang());
    }

    [Fact]
    public void Bouncing_between_waiting_and_coding_rings_again_only_after_a_while()
    {
        int chimes = 0;
        for (int bounce = 0; bounce < 9; bounce++)
        {
            Report(CompanionState.WaitingApproval);
            chimes += Rang() ? 1 : 0;
            _rig.Clock.Tick(2);
            Report(CompanionState.Coding);
        }

        Assert.Equal(1, chimes);
        _rig.Clock.Tick(2);
        Report(CompanionState.WaitingApproval);
        Assert.True(Rang());
    }

    [Fact]
    public void A_wait_answered_before_the_next_frame_has_still_rung()
    {
        Report(CompanionState.WaitingApproval);
        Report(CompanionState.Coding);

        Assert.True(Rang());
    }

    [Fact]
    public void Another_session_or_another_kind_of_news_is_not_held_back()
    {
        Report(CompanionState.WaitingApproval, "a");
        Assert.True(Rang());

        _rig.Clock.Tick(2);
        Report(CompanionState.WaitingApproval, "b");
        Assert.True(Rang());

        _rig.Clock.Tick(2);
        Report(CompanionState.Done, "a");
        Assert.True(Rang());
    }

    [Fact]
    public void Sessions_changing_at_once_make_one_chime()
    {
        short[] one = SoundRig.Mixed(sound => sound.PlayAlert());
        for (int index = 0; index < 6; index++)
        {
            Report(CompanionState.Done, $"s{index}");
        }

        Assert.Equal(SoundRig.Peak(one), SoundRig.Peak(_rig.Sound.PlayOut()));
    }

    [Fact]
    public void A_session_with_no_place_in_the_stack_still_rings()
    {
        for (int index = 0; index < CompanionStack.Capacity; index++)
        {
            Report(CompanionState.WaitingApproval, $"s{index}");
        }

        _rig.Sound.PlayOut();
        _rig.Clock.Tick(2);
        Report(CompanionState.WaitingApproval, "fifth");

        Assert.DoesNotContain(_coordinator.Companion.Stack.Badges, badge => badge.SessionId == "fifth");
        Assert.True(Rang());
    }

    [Theory]
    [InlineData(CompanionState.Done)]
    [InlineData(CompanionState.Error)]
    public void The_finished_chime_has_its_own_switch(CompanionState finished)
    {
        Assert.True(_coordinator.Settings.Current.CompanionFinishedChime);
        _coordinator.Settings.Update(s => s with { CompanionFinishedChime = false });

        Report(finished, "a");
        Assert.False(Rang());
        // A silent finish must not use up the quiet moment after a chime.
        Report(CompanionState.WaitingApproval, "b");
        Assert.True(Rang());
    }

    [Theory]
    [InlineData(true, 100)]
    [InlineData(false, 0)]
    public void The_alert_channel_is_what_silences_every_chime(bool isMuted, int volume)
    {
        _coordinator.Settings.Update(s => s with { AlertSound = new SoundLevel(volume, isMuted) });

        Report(CompanionState.WaitingApproval, "a");
        _rig.Clock.Tick(2);
        Report(CompanionState.Done, "b");

        Assert.False(Rang());
    }

    [Fact]
    public void It_rings_while_the_pet_is_hidden()
    {
        _coordinator.ToggleStageVisibility();
        _rig.RunUiQueue();
        Assert.False(_rig.Stage.IsVisible);

        Report(CompanionState.WaitingApproval);

        Assert.True(Rang());
    }

    [Fact]
    public void It_rings_in_safe_mode()
    {
        _coordinator.Settings.Update(s => s with { AntiCheatSafeMode = true });
        _rig.Sound.PlayOut();

        Report(CompanionState.Done);

        Assert.True(Rang());
    }

    [Fact]
    public void It_rings_while_game_guard_covers_the_stage()
    {
        _rig.SwitchTo(_rig.Open(Screens.Fullscreen(Screens.Primary)));
        _rig.Stage.Cover = new StageCover(new[] { Screens.Primary }, new[] { Screens.Fullscreen(Screens.Primary) });
        _rig.Run(3);
        int redraws = _rig.Stage.RedrawCount;
        _rig.Run(1);
        Assert.Equal(redraws, _rig.Stage.RedrawCount);
        _rig.Sound.PlayOut();

        Report(CompanionState.Error);

        Assert.True(Rang());
    }

    [Fact]
    public void It_rings_while_the_privacy_shield_is_up()
    {
        _coordinator.Settings.Update(s => s with { ManualShield = true });
        _rig.Sound.PlayOut();

        Report(CompanionState.WaitingApproval);

        Assert.True(Rang());
    }

    private void Report(CompanionState state, string id = "a")
        => _coordinator.Companion.Sessions.Apply(
            new CompanionEvent("manual", id, state, "demo"), _rig.Clock.ElapsedSeconds);

    private bool Rang() => _rig.Sound.PlayOut().Any(sample => sample != 0);
}
