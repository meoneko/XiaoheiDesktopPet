using System;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Runtime;
using XiaoheiDesktopPet.World;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionPoseCoordinatorTests : IDisposable
{
    private readonly GameGuardRig _rig = new();
    private readonly RuntimeCoordinator _coordinator;

    public CompanionPoseCoordinatorTests()
    {
        _coordinator = _rig.Start();
        // Its own next move would take the cat off its seat in the middle of a test.
        Cat.StateTimer = 600;
    }

    public void Dispose()
    {
        _coordinator.Stop();
        _rig.Dispose();
    }

    private PetEntity Cat => _coordinator.World.MainCat;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_cat_types_while_any_session_codes_whatever_the_keyboard_reaction_is_set_to(bool reacts)
    {
        _coordinator.Settings.Update(s => s with { KeyboardReaction = reacts });
        Report(CompanionState.Coding, "a");
        Report(CompanionState.WaitingApproval, "b");

        _rig.Run(1);

        Assert.True(Cat.TypingPoseSeconds > 0.9);
        Assert.Equal(0, _coordinator.Typing.Total);

        Report(CompanionState.Done, "a");
        _rig.Run(0.05);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    // With the reaction off the pet sees no key, so it has nothing of its own to give way to.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void The_users_typing_takes_over_only_when_the_cat_reacts_to_it(bool reacts, bool keepsPosing)
    {
        _coordinator.Settings.Update(s => s with { KeyboardReaction = reacts });
        Report(CompanionState.Coding, "a");
        _rig.Run(1);

        _rig.Keyboard.Press();
        _rig.RunUiQueue();
        _rig.Run(0.05);

        Assert.Equal(keepsPosing, Cat.TypingPoseSeconds > 0);
        Assert.Equal(reacts ? 1 : 0, _coordinator.Typing.Total);
    }

    [Fact]
    public void A_coding_session_that_falls_silent_stops_the_typing_when_it_expires()
    {
        Report(CompanionState.Coding, "a");
        _rig.Run(1);

        _rig.Clock.Tick(180);

        Assert.Equal(0, Cat.TypingPoseSeconds);
    }

    [Fact]
    public void A_session_with_no_place_in_the_stack_still_makes_the_cat_type()
    {
        for (int index = 0; index < CompanionStack.Capacity; index++)
        {
            Report(CompanionState.WaitingApproval, $"s{index}");
        }

        Report(CompanionState.Coding, "hidden");
        _rig.Run(0.5);

        Assert.True(Cat.TypingPoseSeconds > 0);
    }

    private void Report(CompanionState state, string id)
        => _coordinator.Companion.Sessions.Apply(
            new CompanionEvent("manual", id, state, "demo"), _rig.Clock.ElapsedSeconds);
}
