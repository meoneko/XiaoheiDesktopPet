using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using XiaoheiDesktopPet.Models;
using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

[Collection(CompanionSockets.Name)]
public sealed class CompanionEventTests : IDisposable
{
    private readonly CompanionHubRig _rig = CompanionHubRig.Started();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void The_first_event_creates_a_session_and_the_next_one_updates_it()
    {
        _rig.Now = 1;
        _rig.Send(CompanionWire.Event(eventName: "thinking"));
        _rig.Now = 2;
        _rig.Send(CompanionWire.Event(eventName: "waiting-approval", project: ""));

        CompanionSession session = Assert.Single(_rig.Sessions);
        Assert.Equal(new CompanionSession("manual", "s1", CompanionState.WaitingApproval, "demo", 2), session);
    }

    [Theory]
    [InlineData("thinking", CompanionState.Thinking)]
    [InlineData("coding", CompanionState.Coding)]
    [InlineData("waiting-approval", CompanionState.WaitingApproval)]
    [InlineData("done", CompanionState.Done)]
    [InlineData("error", CompanionState.Error)]
    public void An_event_sent_by_hand_names_its_state(string eventName, CompanionState state)
    {
        _rig.Send(CompanionWire.Event(eventName: eventName));

        Assert.Equal(state, Assert.Single(_rig.Sessions).State);
    }

    [Theory]
    [InlineData("UserPromptSubmit", CompanionState.Thinking)]
    [InlineData("PermissionDenied", CompanionState.Thinking)]
    [InlineData("PreToolUse", CompanionState.Coding)]
    [InlineData("PostToolUse", CompanionState.Coding)]
    [InlineData("PostToolUseFailure", CompanionState.Coding)]
    [InlineData("PermissionRequest", CompanionState.WaitingApproval)]
    [InlineData("Stop", CompanionState.Done)]
    [InlineData("StopFailure", CompanionState.Error)]
    public void A_Claude_Code_event_names_its_state(string eventName, CompanionState state)
    {
        _rig.Send(CompanionWire.Event(eventName: eventName, source: "claude-code"));

        Assert.Equal(state, Assert.Single(_rig.Sessions).State);
    }

    [Theory]
    [InlineData("Interrupt")]
    [InlineData("SessionEnd")]
    public void A_Claude_Code_session_that_is_interrupted_or_closed_leaves(string eventName)
    {
        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: "PreToolUse"));

        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: eventName));

        Assert.Empty(_rig.Sessions);
    }

    // Tools called together: another one starts while the first still waits for its answer.
    [Theory]
    [InlineData("PreToolUse", CompanionState.WaitingApproval)]
    [InlineData("PostToolUse", CompanionState.Coding)]
    [InlineData("UserPromptSubmit", CompanionState.Thinking)]
    public void Only_a_tool_that_starts_leaves_a_request_for_approval_open(string eventName, CompanionState state)
    {
        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: "PermissionRequest"));

        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: eventName));

        Assert.Equal(state, Assert.Single(_rig.Sessions).State);
    }

    [Theory]
    [InlineData("SubagentStop")]
    [InlineData("SubagentStart")]
    [InlineData("Notification")]
    [InlineData("SessionStart")]
    public void Other_Claude_Code_events_change_nothing(string eventName)
    {
        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: "PreToolUse"));

        _rig.Send(CompanionWire.Event(source: "claude-code", eventName: eventName));

        Assert.Equal(CompanionState.Coding, Assert.Single(_rig.Sessions).State);
    }

    [Fact]
    public void An_end_event_removes_the_session()
    {
        _rig.Send(CompanionWire.Event("s1"));
        _rig.Send(CompanionWire.Event("s2"));

        _rig.Send(CompanionWire.Event("s1", "end"));
        _rig.Send(CompanionWire.Event("never-seen", "end"));

        Assert.Equal("s2", Assert.Single(_rig.Sessions).SessionId);
    }

    [Theory]
    [InlineData("manual", "SubagentStop")]
    [InlineData("manual", "Coding")]
    [InlineData("unknown-tool", "coding")]
    public void An_unknown_event_or_source_is_accepted_and_changes_nothing(string source, string eventName)
    {
        _rig.Send(CompanionWire.Event(eventName: "thinking"));
        int changes = 0;
        _rig.Hub.Changed += () => changes++;

        int status = _rig.Send(CompanionWire.Event(eventName: eventName, source: source));

        Assert.Equal(204, status);
        Assert.Equal(0, changes);
        Assert.Equal(CompanionState.Thinking, Assert.Single(_rig.Sessions).State);
    }

    [Fact]
    public void Other_fields_are_dropped_and_nothing_about_a_session_reaches_the_disk()
    {
        int status = _rig.Send(
            "{\"source\":\"manual\",\"sessionId\":\"secret-session\",\"event\":\"coding\","
            + "\"project\":\"secret-project\",\"prompt\":\"secret-prompt\",\"cwd\":\"C:/secret\"}");

        Assert.Equal(204, status);
        Assert.Equal(
            new CompanionSession("manual", "secret-session", CompanionState.Coding, "secret-project", 0),
            Assert.Single(_rig.Sessions));
        string file = Assert.Single(Directory.GetFiles(_rig.DataRoot.Path, "*", SearchOption.AllDirectories));
        Assert.Equal(CompanionToken.FileName, Path.GetFileName(file));
        Assert.Matches("^[0-9A-F]{64}$", File.ReadAllText(file));
    }

    [Theory]
    [InlineData("C:\\\\Users\\\\someone\\\\work\\\\demo", "demo")]
    [InlineData("/home/someone/demo/", "demo")]
    [InlineData("demo\\\\", "demo")]
    [InlineData("C:demo", "demo")]
    [InlineData("C:\\\\", "C")]
    [InlineData("work/..", "")]
    [InlineData(".\\u200B.", "")]
    [InlineData("  dự án  ", "dự án")]
    public void The_project_is_kept_as_a_folder_name_never_a_path(string sent, string kept)
    {
        _rig.Send(CompanionWire.Event(project: sent));

        Assert.Equal(kept, Assert.Single(_rig.Sessions).Project);
    }

    [Fact]
    public void Long_text_is_cut_short()
    {
        _rig.Send(CompanionWire.Event(new string('s', 1000), project: new string('p', 1000)));

        CompanionSession session = Assert.Single(_rig.Sessions);
        Assert.Equal(128, session.SessionId.Length);
        Assert.Equal(64, session.Project.Length);
    }

    [Fact]
    public void Events_wait_for_the_ui_thread_behind_a_single_posted_action()
    {
        for (int index = 0; index < 40; index++)
        {
            string eventName = index % 2 == 0 ? "coding" : "thinking";
            CompanionWire.Send(_rig.Port, _rig.Token, CompanionWire.Event($"s{index % 4}", eventName));
        }

        Assert.Empty(_rig.Sessions);
        Assert.Single(_rig.UiQueue);
        int changes = 0;
        _rig.Hub.Changed += () => changes++;
        _rig.RunUiQueue();

        Assert.Equal(1, changes);
        Assert.Equal(4, _rig.Sessions.Count);
        Assert.Equal(CompanionState.Thinking, _rig.Sessions.Single(s => s.SessionId == "s3").State);
    }

    [Fact]
    public void While_the_ui_thread_is_busy_only_the_newest_events_are_kept()
    {
        string token = _rig.Token;
        CompanionWire.Send(_rig.Port, token, CompanionWire.Event("oldest"));
        for (int index = 0; index < 256; index++)
        {
            CompanionWire.Send(_rig.Port, token, CompanionWire.Event("newer"));
        }

        _rig.RunUiQueue();

        Assert.Equal("newer", Assert.Single(_rig.Sessions).SessionId);
    }

    [Fact]
    public void An_event_still_waiting_when_the_server_is_turned_off_is_dropped()
    {
        Assert.Equal(204, CompanionWire.Send(_rig.Port, _rig.Token, CompanionWire.Event()));
        Assert.Single(_rig.UiQueue);

        _rig.Hub.Apply(isEnabled: false, _rig.Port);
        _rig.RunUiQueue();

        Assert.Empty(_rig.Sessions);
    }
}
