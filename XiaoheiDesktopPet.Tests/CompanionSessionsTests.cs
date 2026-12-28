using System.Linq;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class CompanionSessionsTests
{
    private readonly CompanionSessions _sessions = new();
    private double _now;

    [Fact]
    public void The_number_of_sessions_is_capped_and_the_least_recently_updated_one_leaves()
    {
        Fill(CompanionState.Coding);
        Apply("s0", CompanionState.Thinking);

        Assert.True(Apply("new", CompanionState.Coding));

        Assert.Equal(CompanionSessions.Capacity, _sessions.All.Count);
        Assert.False(Holds("s1"));
        Assert.True(Holds("s0"));
        Assert.True(Holds("new"));
    }

    [Theory]
    [InlineData(CompanionState.Done)]
    [InlineData(CompanionState.Error)]
    public void Finished_sessions_leave_first(CompanionState finished)
    {
        Fill(CompanionState.Coding);
        Apply("s9", finished);

        Apply("new", CompanionState.Coding);

        Assert.False(Holds("s9"));
        Assert.True(Holds("s0"));
    }

    [Fact]
    public void A_session_waiting_for_approval_is_never_pushed_out()
    {
        Apply("waiting", CompanionState.WaitingApproval);
        for (int index = 1; index <= CompanionSessions.Capacity; index++)
        {
            Apply($"s{index}", CompanionState.Coding);
        }

        Assert.True(Holds("waiting"));
        Assert.False(Holds("s1"));
    }

    [Fact]
    public void When_every_session_is_waiting_a_new_one_is_left_out()
    {
        Fill(CompanionState.WaitingApproval);

        Assert.False(Apply("new", CompanionState.WaitingApproval));

        Assert.False(Holds("new"));
        Assert.True(Apply("s3", CompanionState.Coding));
    }

    [Fact]
    public void An_update_keeps_the_session_where_it_was()
    {
        Apply("a", CompanionState.Coding);
        Apply("b", CompanionState.Coding);

        Apply("a", CompanionState.Done);

        Assert.Equal(new[] { "a", "b" }, _sessions.All.Select(session => session.SessionId));
    }

    [Fact]
    public void The_same_id_from_two_tools_is_two_sessions()
    {
        _sessions.Apply(new CompanionEvent("one", "id", CompanionState.Coding, "demo"), 1);
        _sessions.Apply(new CompanionEvent("two", "id", CompanionState.Coding, "demo"), 2);

        Assert.Equal(2, _sessions.All.Count);
    }

    private void Fill(CompanionState state)
    {
        for (int index = 0; index < CompanionSessions.Capacity; index++)
        {
            Apply($"s{index}", state);
        }
    }

    private bool Apply(string id, CompanionState state)
        => _sessions.Apply(new CompanionEvent("manual", id, state, "demo"), ++_now);

    private bool Holds(string id) => _sessions.All.Any(session => session.SessionId == id);
}
