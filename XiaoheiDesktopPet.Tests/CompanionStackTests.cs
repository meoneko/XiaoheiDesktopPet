using System.Linq;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionStackTests
{
    private readonly CompanionSessions _sessions = new();
    private readonly CompanionStack _stack = new();
    private double _now;

    [Fact]
    public void Badges_are_in_the_order_the_sessions_arrived_and_keep_their_place()
    {
        Report("a", CompanionState.Coding);
        Report("b", CompanionState.Coding);
        Report("c", CompanionState.Thinking);

        Report("a", CompanionState.Done);
        Report("b", CompanionState.WaitingApproval);

        Assert.Equal("a b c", Shown());
        Assert.Equal(CompanionState.Done, _stack.Badges[0].State);
        Assert.Equal(0, _stack.HiddenCount);
    }

    [Fact]
    public void A_fifth_session_takes_the_place_of_a_finished_one()
    {
        ReportAll(CompanionState.Coding, "a", "b", "c", "d");
        Report("c", CompanionState.Done);
        Report("a", CompanionState.Coding);

        Report("e", CompanionState.Coding);

        Assert.Equal("a b e d", Shown());
        Assert.Equal(0, _stack.HiddenCount);
    }

    [Fact]
    public void With_nothing_finished_the_least_recently_updated_one_leaves()
    {
        ReportAll(CompanionState.Coding, "a", "b", "c", "d");
        Report("a", CompanionState.Coding);

        Report("e", CompanionState.Coding);

        Assert.Equal("a e c d", Shown());
    }

    [Fact]
    public void A_waiting_session_is_never_pushed_out()
    {
        Report("a", CompanionState.WaitingApproval);
        ReportAll(CompanionState.Coding, "b", "c", "d", "e");

        Assert.Equal("a e c d", Shown());
    }

    [Fact]
    public void When_all_four_are_waiting_the_rest_are_counted()
    {
        ReportAll(CompanionState.WaitingApproval, "a", "b", "c", "d");
        Report("e", CompanionState.Coding);
        Report("f", CompanionState.WaitingApproval);

        Assert.Equal("a b c d", Shown());
        Assert.Equal(2, _stack.HiddenCount);
    }

    [Fact]
    public void A_session_that_was_pushed_out_does_not_come_back_by_working_on()
    {
        ReportAll(CompanionState.Coding, "a", "b", "c", "d", "e");

        Report("a", CompanionState.Thinking);
        Report("a", CompanionState.Coding);

        Assert.Equal("e b c d", Shown());
    }

    [Theory]
    [InlineData(CompanionState.WaitingApproval)]
    [InlineData(CompanionState.Done)]
    [InlineData(CompanionState.Error)]
    public void It_comes_back_when_it_has_something_to_tell(CompanionState state)
    {
        ReportAll(CompanionState.Coding, "a", "b", "c", "d", "e");

        Report("a", state);

        Assert.Equal("e a c d", Shown());
    }

    [Fact]
    public void It_comes_back_when_a_place_is_free()
    {
        ReportAll(CompanionState.Coding, "a", "b", "c", "d", "e");

        Report("c", CompanionState.Ended);

        Assert.Equal("e b a d", Shown());
    }

    [Fact]
    public void A_hidden_waiting_session_gets_a_place_as_soon_as_one_stops_waiting()
    {
        ReportAll(CompanionState.WaitingApproval, "a", "b", "c", "d", "e");

        Report("b", CompanionState.Coding);

        Assert.Equal("a e c d", Shown());
        Assert.Equal(1, _stack.HiddenCount);
    }

    [Fact]
    public void A_free_place_goes_to_a_waiting_session_before_a_newer_one()
    {
        ReportAll(CompanionState.WaitingApproval, "a", "b", "c", "d", "e");
        Report("f", CompanionState.Coding);

        Report("a", CompanionState.Ended);

        Assert.Equal("e b c d", Shown());
        Assert.Equal(1, _stack.HiddenCount);
    }

    [Fact]
    public void When_one_leaves_with_nobody_waiting_behind_it_only_the_badges_above_move()
    {
        ReportAll(CompanionState.Coding, "a", "b", "c");

        Report("b", CompanionState.Ended);

        Assert.Equal("a c", Shown());
    }

    [Theory]
    [InlineData("manual", CompanionState.Thinking, 180)]
    [InlineData("manual", CompanionState.Coding, 180)]
    [InlineData("manual", CompanionState.Done, 6.5)]
    [InlineData("manual", CompanionState.Error, 8.5)]
    [InlineData("manual", CompanionState.WaitingApproval, 1800)]
    [InlineData("antigravity", CompanionState.Thinking, 60)]
    [InlineData("antigravity", CompanionState.Coding, 60)]
    [InlineData("antigravity", CompanionState.Done, 6.5)]
    public void A_session_expires_after_its_time_without_an_update(
        string source, CompanionState state, double lifetime)
    {
        _sessions.Apply(new CompanionEvent(source, "a", state, "demo"), 100);

        Assert.False(_sessions.Expire(100 + lifetime - 0.01));
        Assert.Single(_sessions.All);
        Assert.True(_sessions.Expire(100 + lifetime));
        Assert.Empty(_sessions.All);
    }

    [Fact]
    public void An_update_starts_the_time_again_and_only_the_late_ones_leave()
    {
        _sessions.Apply(new CompanionEvent("manual", "a", CompanionState.Coding, "demo"), 0);
        _sessions.Apply(new CompanionEvent("manual", "b", CompanionState.Coding, "demo"), 0);
        _sessions.Apply(new CompanionEvent("manual", "b", CompanionState.Coding, "demo"), 100);

        _sessions.Expire(180);

        Assert.Equal("b", _sessions.All.Single().SessionId);
    }

    private void ReportAll(CompanionState state, params string[] ids)
    {
        foreach (string id in ids)
        {
            Report(id, state);
        }
    }

    private void Report(string id, CompanionState state)
    {
        _sessions.Apply(new CompanionEvent("manual", id, state, "demo"), ++_now);
        _stack.Update(_sessions.All);
    }

    private string Shown() => string.Join(' ', _stack.Badges.Select(badge => badge.SessionId));
}
