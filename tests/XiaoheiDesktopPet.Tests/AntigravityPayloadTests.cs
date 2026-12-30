using System.Text.Json;
using XiaoheiDesktopPet.Companion;
using XiaoheiDesktopPet.Connectors;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class AntigravityPayloadTests
{
    private static RelayedHook? Read(string payload, string eventName)
    {
        using JsonDocument document = JsonDocument.Parse(payload);
        Assert.True(AntigravityPayload.TryRead(document.RootElement, eventName, out RelayedHook? hook));
        return hook;
    }

    private static CompanionState? StateOf(RelayedHook? hook)
        => hook == null ? null : CompanionEventMap.StateFor("antigravity", hook.Event);

    private static string Stop(string fields) => $"{{\"conversationId\":\"c1\",{fields}}}";

    [Theory]
    // The values the hooks page lists, and the older ones other pages quote.
    [InlineData("NO_TOOL_CALL", CompanionState.Done)]
    [InlineData("TERMINAL_STEP_TYPE", CompanionState.Done)]
    [InlineData("TERMINAL_CUSTOM_HOOK", CompanionState.Done)]
    [InlineData("INJECTED_RESPONSE", CompanionState.Done)]
    [InlineData("model_stop", CompanionState.Done)]
    [InlineData("ERROR", CompanionState.Error)]
    [InlineData("error", CompanionState.Error)]
    [InlineData("MAX_INVOCATIONS", CompanionState.Error)]
    [InlineData("MAX_FORCED_INVOCATIONS", CompanionState.Error)]
    [InlineData("MAX_TOKEN_BUDGET_EXCEEDED", CompanionState.Error)]
    [InlineData("max_steps_exceeded", CompanionState.Error)]
    [InlineData("USER_CANCELED", CompanionState.Ended)]
    [InlineData("USER_CANCELLED", CompanionState.Ended)]
    // A reason nobody has heard of claims neither success nor failure.
    [InlineData("SOMETHING_NEW", CompanionState.Ended)]
    [InlineData("", CompanionState.Ended)]
    public void The_reason_a_turn_ended_decides_what_the_badge_says(string reason, CompanionState expected)
    {
        RelayedHook? hook = Read(
            Stop($"\"terminationReason\":\"{reason}\",\"error\":\"\",\"fullyIdle\":true"), "Stop");

        Assert.Equal(expected, StateOf(hook));
        // One of our own names, never whatever the payload said.
        Assert.Contains(hook!.Event, new[] { "Stop", "StopFailure", "Leave" });
    }

    [Theory]
    [InlineData("\"terminationReason\":\"NO_TOOL_CALL\",\"error\":\"quota gone\"", CompanionState.Error)]
    [InlineData("\"terminationReason\":\"SOMETHING_NEW\",\"error\":{\"code\":1}", CompanionState.Error)]
    [InlineData("\"terminationReason\":\"USER_CANCELED\",\"error\":\"context canceled\"", CompanionState.Ended)]
    [InlineData("\"terminationReason\":\"NO_TOOL_CALL\",\"error\":null", CompanionState.Done)]
    [InlineData("\"terminationReason\":\"NO_TOOL_CALL\",\"fullyIdle\":false", CompanionState.Coding)]
    [InlineData("\"terminationReason\":\"ERROR\",\"fullyIdle\":false", CompanionState.Error)]
    [InlineData("\"terminationReason\":7", CompanionState.Ended)]
    public void An_error_text_or_work_still_running_changes_the_outcome(string fields, CompanionState expected)
        => Assert.Equal(expected, StateOf(Read(Stop(fields), "Stop")));

    [Theory]
    [InlineData("\"invocationNum\":0", CompanionState.Thinking)]
    [InlineData("\"initialNumSteps\":3", CompanionState.Thinking)]
    // Later model calls of a turn come between tools, where the badge would otherwise flick back to thinking.
    [InlineData("\"invocationNum\":1", CompanionState.Coding)]
    [InlineData("\"invocationNum\":12", CompanionState.Coding)]
    public void Only_the_first_model_call_of_a_turn_is_thinking(string fields, CompanionState expected)
        => Assert.Equal(expected, StateOf(Read($"{{\"conversationId\":\"c1\",{fields}}}", "PreInvocation")));

    [Fact]
    public void A_finished_tool_is_coding()
        => Assert.Equal(CompanionState.Coding, StateOf(Read("{\"conversationId\":\"c1\"}", "PostToolUse")));

    [Theory]
    [InlineData("PreInvocation", CompanionState.Coding)]
    [InlineData("PostToolUse", CompanionState.Coding)]
    [InlineData("Stop", null)]
    public void A_subagent_keeps_the_main_session_working_and_cannot_finish_it(
        string eventName, CompanionState? expected)
    {
        RelayedHook? hook = Read(
            "{\"conversationId\":\"child\",\"rootConversationId\":\"main\",\"invocationNum\":0,"
            + "\"terminationReason\":\"NO_TOOL_CALL\"}",
            eventName);

        Assert.Equal(expected, StateOf(hook));
        Assert.True((hook == null) || (hook.SessionId == "main"));
    }

    [Fact]
    public void A_subagent_working_elsewhere_does_not_rename_the_project()
    {
        RelayedHook? hook = Read(
            "{\"conversationId\":\"child\",\"rootConversationId\":\"main\",\"workspacePaths\":[\"C:\\\\other\"]}",
            "PostToolUse");

        Assert.Equal(string.Empty, hook!.Folder);
    }

    [Theory]
    [InlineData("\"conversationId\":\"c1\",\"rootConversationId\":\"c1\"", "c1")]
    [InlineData("\"conversationId\":\"c1\",\"rootConversationId\":\"\"", "c1")]
    [InlineData("\"conversationId\":\"c1\"", "c1")]
    [InlineData("\"rootConversationId\":\"main\"", "main")]
    public void The_session_is_the_top_level_conversation(string fields, string expected)
    {
        RelayedHook? hook = Read($"{{{fields}}}", "PostToolUse");

        Assert.Equal(expected, hook!.SessionId);
    }

    [Theory]
    [InlineData("\"workspacePaths\":[\"C:\\\\Work\\\\first\",\"C:\\\\Work\\\\second\"],\"cwd\":\"C:\\\\x\\\\sub\"",
        @"C:\Work\first")]
    [InlineData("\"workspacePaths\":[\"\",7,\"C:\\\\Work\\\\second\"]", @"C:\Work\second")]
    [InlineData("\"workspacePaths\":[],\"cwd\":\"C:\\\\x\\\\sub\"", @"C:\x\sub")]
    [InlineData("\"workspacePaths\":\"C:\\\\Work\"", "")]
    [InlineData("\"cwd\":\"\"", "")]
    public void The_project_is_the_first_workspace_folder(string fields, string expected)
        => Assert.Equal(expected, Read($"{{\"conversationId\":\"c1\",{fields}}}", "PostToolUse")!.Folder);

    [Fact]
    public void A_payload_without_a_conversation_is_answered_and_not_sent()
        => Assert.Null(Read("{\"workspacePaths\":[]}", "PostToolUse"));

    [Theory]
    [InlineData("PreToolUse", null)]
    [InlineData("PostInvocation", null)]
    [InlineData("SessionStart", null)]
    [InlineData("stop", null)]
    [InlineData("", null)]
    // Our command moved by hand onto another event.
    [InlineData("Stop", "PreToolUse")]
    public void Nothing_is_answered_or_sent_for_an_event_we_do_not_install_on(string option, string? named)
    {
        string payload = named == null
            ? "{\"conversationId\":\"c1\"}"
            : $"{{\"conversationId\":\"c1\",\"hookEventName\":\"{named}\"}}";
        using JsonDocument document = JsonDocument.Parse(payload);

        Assert.False(AntigravityPayload.TryRead(document.RootElement, option, out RelayedHook? hook));
        Assert.Null(hook);
    }
}
